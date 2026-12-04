"""Shared evidence, platform and process helpers (stdlib only, Python 3.10+)."""
from __future__ import annotations

import contextlib
import csv
import hashlib
import json
import os
import platform
import re
import socket
import struct
import subprocess
import sys
import time
import uuid
import xml.etree.ElementTree as ET
from collections.abc import Iterable, Sequence
from datetime import datetime
from pathlib import Path
from typing import Any

TOOLS_ROOT = Path(__file__).resolve().parent.parent  # <project>/Scripts
PROVENANCE_SCOPE = "all-assets+scripts+project-settings+embedded-sdk-v4"
UINT32_MAX = 0xFFFFFFFF
UINT64_MAX = 0xFFFFFFFFFFFFFFFF


class VerificationError(RuntimeError):
    """Raised when evidence is missing, malformed or fails an acceptance rule."""


# --------------------------------------------------------------------------- platform

def is_windows() -> bool:
    return os.name == "nt"


def is_linux() -> bool:
    return sys.platform.startswith("linux")


def resolve_target(target: str = "") -> str:
    if target:
        if target in ("Windows", "Linux"):
            return target
        raise VerificationError(f"Unsupported target platform: {target}")
    if is_linux():
        return "Linux"
    if is_windows():
        return "Windows"
    raise VerificationError(f"Unsupported host platform {platform.system()}; pass --target Windows or --target Linux.")


def executable_name(target: str = "") -> str:
    return "CapsuleLab.x86_64" if resolve_target(target) == "Linux" else "CapsuleLab.exe"


def project_root(path: str | os.PathLike[str] | None = None) -> Path:
    """Resolve the Unity project root (default: the checkout that contains these tools)."""
    return Path(path).resolve() if path else TOOLS_ROOT.parent


def project_release(project: Path) -> str:
    contract = Path(project) / "Assets/Game/Runtime/ControllerContract.cs"
    if not contract.is_file():
        raise VerificationError(f"Missing ControllerContract.cs at {contract}")
    match = re.search(r'public const string Release = "([^"]+)"', contract.read_text(encoding="utf-8"))
    if not match:
        raise VerificationError("Cannot parse ControllerContract.Release.")
    return match.group(1).strip()


def editor_version(project: Path) -> str:
    text = (Path(project) / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8")
    match = re.search(r"^m_EditorVersion: (.+)$", text, re.MULTILINE)
    if not match:
        raise VerificationError("Cannot parse m_EditorVersion.")
    return match.group(1).strip()


def build_root(project: Path, release: str = "", variant: str = "smoke", target: str = "") -> Path:
    resolved = resolve_target(target)
    release = release or project_release(project)
    if resolved == "Linux":
        return Path(project) / "Build" / "Linux" / f"V{release}" / variant
    return Path(project) / "Build" / f"V{release}" / variant


def utc_now() -> datetime:
    return datetime.utcnow()


# --------------------------------------------------------------------------- processes

def start_peer(file_path: str | os.PathLike[str], args: Sequence[str], cwd: str | os.PathLike[str], headless: bool = False) -> subprocess.Popen:
    """Start a player process detached from stdio; headless removes the display variables."""
    env = os.environ.copy()
    if headless:
        env.pop("DISPLAY", None)
        env.pop("WAYLAND_DISPLAY", None)
    kwargs: dict[str, Any] = {"cwd": str(cwd), "env": env, "stdout": subprocess.DEVNULL, "stderr": subprocess.DEVNULL}
    if os.name == "nt":  # same test as is_windows(), written so the type checker narrows STARTUPINFO to Windows
        startup = subprocess.STARTUPINFO()
        startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startup.wShowWindow = 0  # SW_HIDE
        kwargs["startupinfo"] = startup
    return subprocess.Popen([str(file_path), *args], **kwargs)


def stop_peer(process: subprocess.Popen, quit_file: str | os.PathLike[str], timeout_ms: int = 8000) -> str | None:
    """Ask a peer to quit through its control file; return a problem description or None."""
    try:
        if process.poll() is None:
            Path(quit_file).write_text("", encoding="utf-8")
            try:
                process.wait(timeout=timeout_ms / 1000)
            except subprocess.TimeoutExpired:
                process.kill()
                with contextlib.suppress(subprocess.TimeoutExpired):
                    process.wait(timeout=2)
                return f"Peer {process.pid} required forced termination."
        if process.returncode not in (0, None):
            return f"Peer {process.pid} exited with code {process.returncode}."
    except OSError as exc:
        return f"Peer cleanup failed: {exc}"
    return None


def free_udp_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.bind(("127.0.0.1", 0))
        return sock.getsockname()[1]


def write_control(path: str | os.PathLike[str], text: str) -> None:
    """Atomically create or replace a control file so readers never see a partial write."""
    target = Path(path).resolve()
    temporary = target.parent / f".control-{uuid.uuid4().hex}.tmp"
    try:
        temporary.write_text(text, encoding="utf-8")
        for attempt in range(40):
            try:
                os.replace(temporary, target)
                return
            except OSError:
                if attempt == 39:
                    raise
                time.sleep(0.025)
    finally:
        if temporary.exists():
            temporary.unlink()


# --------------------------------------------------------------------------- machine metrics

def machine_memory() -> tuple[int, int]:
    """Return (total, available) physical memory in bytes."""
    if is_windows():
        import ctypes

        class Status(ctypes.Structure):
            _fields_ = [("length", ctypes.c_uint32), ("load", ctypes.c_uint32), ("totalPhys", ctypes.c_uint64),
                        ("availablePhys", ctypes.c_uint64), ("totalPage", ctypes.c_uint64), ("availablePage", ctypes.c_uint64),
                        ("totalVirtual", ctypes.c_uint64), ("availableVirtual", ctypes.c_uint64), ("extended", ctypes.c_uint64)]

        status = Status()
        status.length = ctypes.sizeof(Status)
        if not ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status)):  # type: ignore[attr-defined]
            raise VerificationError("GlobalMemoryStatusEx failed")
        return int(status.totalPhys), int(status.availablePhys)
    total = available = 0
    for line in Path("/proc/meminfo").read_text(encoding="utf-8").splitlines():
        match = re.match(r"^(MemTotal|MemAvailable):\s+(\d+)\s+kB", line)
        if match:
            value = int(match.group(2)) * 1024
            if match.group(1) == "MemTotal":
                total = value
            else:
                available = value
        if total and available:
            break
    if not total or not available:
        raise VerificationError("Cannot read MemTotal/MemAvailable from /proc/meminfo.")
    return total, available


class CpuSampler:
    """Machine CPU percentage between two consecutive calls (first call returns 0)."""

    def __init__(self) -> None:
        self._prior: tuple[int, int] | None = None

    def percent(self) -> float:
        total, idle = self._read()
        load = 0.0
        if self._prior is not None:
            delta_total = total - self._prior[0]
            delta_idle = idle - self._prior[1]
            if delta_total > 0:
                load = 100.0 * (delta_total - delta_idle) / delta_total
        self._prior = (total, idle)
        return load

    @staticmethod
    def _read() -> tuple[int, int]:
        if is_windows():
            import ctypes
            from ctypes import wintypes

            idle, kernel, user = wintypes.FILETIME(), wintypes.FILETIME(), wintypes.FILETIME()
            if not ctypes.windll.kernel32.GetSystemTimes(ctypes.byref(idle), ctypes.byref(kernel), ctypes.byref(user)):  # type: ignore[attr-defined]
                raise VerificationError("GetSystemTimes failed")

            def ticks(value: Any) -> int:
                return (value.dwHighDateTime << 32) | value.dwLowDateTime

            # kernel time already includes idle time on Windows.
            return ticks(kernel) + ticks(user), ticks(idle)
        first = Path("/proc/stat").read_text(encoding="utf-8").splitlines()[0]
        match = re.match(r"^cpu\s+(.+)$", first)
        if not match:
            raise VerificationError("Cannot read cpu line from /proc/stat.")
        parts = [int(p) for p in match.group(1).split()]
        if len(parts) < 5:
            raise VerificationError("Unexpected /proc/stat cpu field count.")
        return sum(parts), parts[3] + parts[4]


def process_stats(pid: int) -> tuple[float, float] | None:
    """Return (resident MiB, cumulative CPU seconds) for one process, or None when it is gone."""
    if is_windows():
        import ctypes
        from ctypes import wintypes

        class Counters(ctypes.Structure):
            _fields_ = [("cb", wintypes.DWORD), ("PageFaultCount", wintypes.DWORD), ("PeakWorkingSetSize", ctypes.c_size_t),
                        ("WorkingSetSize", ctypes.c_size_t), ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaPagedPoolUsage", ctypes.c_size_t), ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaNonPagedPoolUsage", ctypes.c_size_t), ("PagefileUsage", ctypes.c_size_t),
                        ("PeakPagefileUsage", ctypes.c_size_t)]

        kernel32, psapi = ctypes.windll.kernel32, ctypes.windll.psapi  # type: ignore[attr-defined]
        handle = kernel32.OpenProcess(0x1000 | 0x0400, False, pid)  # QUERY_LIMITED_INFORMATION | QUERY_INFORMATION
        if not handle:
            return None
        try:
            counters = Counters()
            counters.cb = ctypes.sizeof(Counters)
            created, exited, kernel, user = (wintypes.FILETIME() for _ in range(4))
            if not psapi.GetProcessMemoryInfo(handle, ctypes.byref(counters), counters.cb):
                return None
            if not kernel32.GetProcessTimes(handle, ctypes.byref(created), ctypes.byref(exited), ctypes.byref(kernel), ctypes.byref(user)):
                return None

            def seconds(value: Any) -> float:
                return ((value.dwHighDateTime << 32) | value.dwLowDateTime) / 1e7

            return counters.WorkingSetSize / 2**20, seconds(kernel) + seconds(user)
        finally:
            kernel32.CloseHandle(handle)
    try:
        fields = Path(f"/proc/{pid}/stat").read_text(encoding="utf-8").rsplit(")", 1)[1].split()
        cpu = (int(fields[11]) + int(fields[12])) / os.sysconf("SC_CLK_TCK")
        rss = next(int(line.split()[1]) for line in Path(f"/proc/{pid}/status").read_text(encoding="utf-8").splitlines()
                   if line.startswith("VmRSS:")) / 1024
        return rss, cpu
    except (OSError, StopIteration, IndexError):
        return None


def process_private_mib(pid: int) -> float | None:
    """Private (non-shared) memory of one process in MiB, or None when it is gone."""
    if is_windows():
        import ctypes
        from ctypes import wintypes

        class Counters(ctypes.Structure):
            _fields_ = [("cb", wintypes.DWORD), ("PageFaultCount", wintypes.DWORD), ("PeakWorkingSetSize", ctypes.c_size_t),
                        ("WorkingSetSize", ctypes.c_size_t), ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaPagedPoolUsage", ctypes.c_size_t), ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaNonPagedPoolUsage", ctypes.c_size_t), ("PagefileUsage", ctypes.c_size_t),
                        ("PeakPagefileUsage", ctypes.c_size_t)]

        kernel32, psapi = ctypes.windll.kernel32, ctypes.windll.psapi  # type: ignore[attr-defined]
        handle = kernel32.OpenProcess(0x1000 | 0x0400, False, pid)
        if not handle:
            return None
        try:
            counters = Counters()
            counters.cb = ctypes.sizeof(Counters)
            if not psapi.GetProcessMemoryInfo(handle, ctypes.byref(counters), counters.cb):
                return None
            return counters.PagefileUsage / 2**20  # committed private bytes, as Process.PrivateMemorySize64
        finally:
            kernel32.CloseHandle(handle)
    try:
        total_kib = 0
        for line in Path(f"/proc/{pid}/smaps_rollup").read_text(encoding="utf-8").splitlines():
            if line.startswith(("Private_Clean:", "Private_Dirty:")):
                total_kib += int(line.split()[1])
        return total_kib / 1024
    except (OSError, ValueError):
        return None


def assert_runner(project: Path) -> None:
    expected = (Path(project).resolve() / "Scripts").resolve()
    if expected != TOOLS_ROOT.resolve():
        raise VerificationError("Qualification must run the verification tools from the same candidate checkout as the players.")


# --------------------------------------------------------------------------- evidence parsing

def assert_fields(value: Any, fields: Iterable[str], context: str) -> dict[str, Any]:
    """Return `value` after checking that it is an object holding every field; raise VerificationError otherwise."""
    if value is None:
        raise VerificationError(f"Missing {context}.")
    for field in fields:
        if not isinstance(value, dict) or field not in value or value[field] is None:
            raise VerificationError(f"Missing field {context}.{field}.")
    return value


def _reject_constant(token: str) -> None:
    raise VerificationError(f"Non-finite JSON number: {token}")


def read_json(path: str | os.PathLike[str], fields: Iterable[str] = ()) -> Any:
    path = Path(path)
    if not path.is_file():
        raise VerificationError(f"Missing evidence: {path}")
    value = json.loads(path.read_text(encoding="utf-8-sig"), parse_constant=_reject_constant)
    assert_fields(value, fields, str(path))
    return value


def read_csv(path: str | os.PathLike[str], fields: Sequence[str]) -> list[dict[str, str]]:
    path = Path(path)
    if not path.is_file():
        raise VerificationError(f"Missing journal: {path}")
    with path.open(encoding="utf-8-sig", newline="") as handle:
        reader = csv.reader(handle)
        header = next(reader, None)
        if not header:
            raise VerificationError(f"Missing CSV header: {path}")
        columns = [c.strip().strip('"') for c in header]
        if len(set(columns)) != len(columns):
            raise VerificationError(f"Duplicate CSV columns: {path}")
        for field in fields:
            if field not in columns:
                raise VerificationError(f"Missing CSV column {field}: {path}")
        rows = []
        for raw in reader:
            row = dict(zip(columns, raw, strict=False))
            for field in fields:
                if not str(row.get(field, "")).strip():
                    raise VerificationError(f"Empty CSV field {field}: {path}")
            rows.append(row)
    return rows


def uint64(value: Any, context: str) -> int:
    text = str(value)
    if not re.fullmatch(r"[0-9]+", text) or int(text) > UINT64_MAX:
        raise VerificationError(f"Invalid unsigned integer {context}: {value}")
    return int(text)


def number(value: Any, context: str) -> float:
    try:
        parsed = float(str(value) if not isinstance(value, (int, float)) or isinstance(value, bool) else value)
    except ValueError:
        raise VerificationError(f"Invalid finite number {context}: {value}") from None
    if parsed != parsed or parsed in (float("inf"), float("-inf")):
        raise VerificationError(f"Invalid finite number {context}: {value}")
    return parsed


def command_key(value: dict[str, Any]) -> str:
    assert_fields(value, ("actor", "life", "sequence"), "command identity")
    actor, life, sequence = (uint64(value[k], k) for k in ("actor", "life", "sequence"))
    if max(actor, life, sequence) > UINT32_MAX:
        raise VerificationError("Command identity exceeds its uint wire representation.")
    return f"{actor}|{life}|{sequence}"


def percentile(values: Iterable[float], fraction: float) -> float | None:
    ordered = sorted(values)
    if not ordered:
        return None
    import math

    return ordered[max(0, math.ceil(fraction * len(ordered)) - 1)]


# --------------------------------------------------------------------------- source identity

def is_source_file(relative: str) -> bool:
    if "/__pycache__/" in f"/{relative}" or relative.lower().endswith((".pyc", ".pyo")):
        return False
    name = relative.rsplit("/", 1)[-1]
    return name != ".DS_Store" and name.lower() != "thumbs.db"


def _write_string(buffer: bytearray, text: str) -> None:
    """BinaryWriter.Write(string): 7-bit encoded byte length followed by UTF-8 bytes."""
    data = text.encode("utf-8")
    length = len(data)
    while length >= 0x80:
        buffer.append((length & 0x7F) | 0x80)
        length >>= 7
    buffer.append(length)
    buffer.extend(data)


def source_digest(project: Path) -> str:
    """SHA-256 of all source inputs; byte-identical to ControllerBuild.SourceDigest()."""
    root = Path(project).resolve()
    paths: list[str] = []
    for folder in ("Assets", "Scripts", "ProjectSettings", "Packages/dev.purrnet.purrdiction"):
        base = root / folder
        if not base.exists():
            continue
        for current, _dirs, files in os.walk(base):
            for name in files:
                rel = (Path(current) / name).relative_to(root).as_posix()
                if is_source_file(rel):
                    paths.append(rel)
    paths.extend(["Packages/manifest.json", "Packages/packages-lock.json"])
    paths.sort(key=lambda p: p.encode("utf-8"))
    buffer = bytearray()
    _write_string(buffer, PROVENANCE_SCOPE)
    for rel in paths:
        content = (root / rel).read_bytes()
        _write_string(buffer, rel)
        buffer.extend(struct.pack("<i", len(content)))
        buffer.extend(content)
    return hashlib.sha256(bytes(buffer)).hexdigest()


def file_sha256(path: str | os.PathLike[str]) -> str:
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


# --------------------------------------------------------------------------- artifacts and reports

def runtime_error(report_root: str | os.PathLike[str]) -> str | None:
    files = sorted(p.name for p in Path(report_root).glob("*.error.txt"))
    return ("Runtime error evidence: " + ", ".join(files)) if files else None


def assert_artifact(project: Path, directory: Path, kind: str, smoke: bool, expected_digest: str = "", target: str = "") -> dict[str, Any]:
    resolved = resolve_target(target)
    directory = Path(directory)
    manifest = read_json(directory / "build-manifest.json", (
        "status", "kind", "release", "configuration", "sourceDigest", "smokeHooks", "diagnosticHooks",
        "schemaVersion", "runId", "sourceCommit", "files", "unity", "provenanceScope"))
    if (manifest["schemaVersion"] != 2 or manifest["status"] != "completed" or manifest["kind"] != kind
            or not isinstance(manifest["smokeHooks"], bool) or manifest["smokeHooks"] != smoke
            or not isinstance(manifest["diagnosticHooks"], bool) or manifest["diagnosticHooks"] != smoke
            or not re.fullmatch(r"[0-9a-f]{64}", str(manifest["sourceDigest"]))
            or not re.fullmatch(r"[0-9a-f]{64}", str(manifest["configuration"]))
            or not re.fullmatch(r"[0-9a-f]{32}", str(manifest["runId"]))
            or not re.fullmatch(r"[0-9a-f]{40}", str(manifest["sourceCommit"]))
            or manifest["provenanceScope"] != PROVENANCE_SCOPE):
        raise VerificationError(f"Invalid/incomplete artifact manifest: {directory}")
    if manifest.get("target") and manifest["target"] != resolved.lower():
        raise VerificationError(f"Artifact target mismatch ({manifest['target']} vs {resolved}): {directory}")
    expected_digest = expected_digest or source_digest(project)
    if manifest["sourceDigest"] != expected_digest:
        raise VerificationError(f"Artifact does not match current source: {directory}")
    if manifest["unity"] != editor_version(project):
        raise VerificationError(f"Artifact Editor version mismatch: {directory}")
    root = directory.resolve()
    seen: set[str] = set()
    for record in manifest["files"]:
        assert_fields(record, ("path", "bytes", "sha256"), "artifact file")
        rel = str(record["path"])
        if (not re.fullmatch(r"[^\\:]+", rel) or rel.startswith("/") or re.search(r"(^|/)\.\.?(/|$)", rel)
                or not re.fullmatch(r"[0-9a-f]{64}", str(record["sha256"]))):
            raise VerificationError("Unsafe or malformed artifact file record.")
        path = (root / rel).resolve()
        if root not in path.parents or rel in seen or not path.is_file():
            raise VerificationError(f"Missing/duplicate/outside artifact file: {rel}")
        seen.add(rel)
        if path.stat().st_size != uint64(record["bytes"], "artifact bytes") or file_sha256(path) != record["sha256"]:
            raise VerificationError(f"Artifact file identity mismatch: {rel}")
    for required in (executable_name(resolved), "CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll", "CapsuleLab_Data/Managed/PurrNet.Prediction.dll"):
        if required not in seen:
            raise VerificationError(f"Artifact inventory missing {required}")
    actual = [p for p in root.rglob("*") if p.is_file() and p != root / "build-manifest.json"]
    if len(actual) != len(seen):
        raise VerificationError(f"Unmanifested artifact files: {directory}")
    return manifest


def assert_peers(project: Path, build_root_path: Path, target: str = "") -> None:
    resolved = resolve_target(target)
    assert_runner(project)
    digest = source_digest(project)
    client = assert_artifact(project, Path(build_root_path) / "client", "client", True, digest, resolved)
    server = assert_artifact(project, Path(build_root_path) / "server", "server", True, digest, resolved)
    if client["configuration"] != server["configuration"] or client["release"] != server["release"] or client["runId"] != server["runId"]:
        raise VerificationError("Endpoints must belong to the same completed build run and configuration.")


def assert_junit(path: str | os.PathLike[str], not_before: datetime | float) -> dict[str, Any]:
    path = Path(path)
    threshold = not_before.timestamp() if isinstance(not_before, datetime) else float(not_before)
    if not path.is_file() or path.stat().st_mtime < threshold:
        raise VerificationError(f"Missing/stale regression report: {path}")
    root = ET.parse(path).getroot()
    if root.tag != "testsuite" or "tests" not in root.attrib or "failures" not in root.attrib:
        raise VerificationError(f"Invalid JUnit schema: {path}")
    tests = uint64(root.get("tests"), "JUnit tests")
    failures = uint64(root.get("failures"), "JUnit failures")
    cases = root.findall("testcase")
    hidden = [c for c in cases if c.find("failure") is not None or c.find("error") is not None or c.find("skipped") is not None]
    if tests < 1 or failures != 0 or len(cases) != tests or hidden:
        raise VerificationError(f"JUnit suite failed or incomplete: {path}")
    for attribute in ("errors", "skipped", "disabled"):
        if attribute in root.attrib and uint64(root.get(attribute), f"JUnit {attribute}") != 0:
            raise VerificationError(f"JUnit {attribute} is not zero: {path}")
    if any(not c.get("name") for c in cases):
        raise VerificationError(f"Unnamed JUnit cases: {path}")
    return {"suite": root.get("name"), "tests": tests, "passed": True, "report": str(path)}
