"""Orchestrates one dedicated server plus clients for smoke, combat and load runs (Linux and Windows)."""
from __future__ import annotations

import json
import math
import os
import subprocess
import time
import uuid
from collections.abc import Callable, Iterable
from pathlib import Path

from . import common
from .common import VerificationError

DEFAULT_MIN_FREE_MIB = 768


def distance(a: dict, b: dict) -> float:
    return math.sqrt((a["x"] - b["x"]) ** 2 + (a["y"] - b["y"]) ** 2 + (a["z"] - b["z"]) ** 2)


def _cpu_set(role: str) -> str | None:
    count = os.cpu_count() or 1
    if count < 2:
        return None
    return "0" if role == "server" else f"1-{count - 1}"


class Peers:
    """Run directory, peer processes and the sampling/quit protocol shared by every runner."""

    def __init__(self, name: str, project: Path | None = None, variant: str = "smoke", target: str = "",
                 port: int | None = None, reports: str | os.PathLike[str] | None = None, release: str = "") -> None:
        self.project = common.project_root(project)
        self.target = common.resolve_target(target)
        self.variant = variant
        self.release = release or common.project_release(self.project)
        self.build = common.build_root(self.project, self.release, variant, self.target)
        common.assert_peers(self.project, self.build, self.target)
        self.manifest = {kind: common.read_json(self.build / kind / "build-manifest.json") for kind in ("client", "server")}
        self.port = port or common.free_udp_port()
        if not 1 <= self.port <= 65535:
            raise VerificationError("Invalid smoke-test port.")
        self.reports = Path(reports) if reports else self.project / "TestResults" / self.target / name / uuid.uuid4().hex
        self.reports.mkdir(parents=True, exist_ok=True)
        self.procs: dict[str, subprocess.Popen] = {}
        self.expected_exit: set[str] = set()

    # ------------------------------------------------------------------ lifecycle
    def executable(self, role: str) -> Path:
        kind = "server" if role == "server" else "client"
        path = self.build / kind / common.executable_name(self.target)
        if not path.is_file():
            raise VerificationError(f"Missing build: {path}")
        return path

    def start(self, role: str, extra: Iterable[str] = ()) -> subprocess.Popen:
        args = ["-batchmode", "-nographics", "-capsuleSmoke", role, "-capsulePort", str(self.port),
                "-capsuleReports", str(self.reports), "-logFile", str(self.reports / f"{role}.log"), *extra]
        command = [str(self.executable(role)), *args]
        if common.is_linux():
            if os.environ.get("LAB_PIN") == "1" and _cpu_set(role):
                command = ["taskset", "-c", _cpu_set(role), *command]
            if os.environ.get("LAB_HIDE_INPUT") == "1" and role != "server":
                # Hide evdev/hidraw devices in a private mount namespace for headless load runners.
                hide = 'mount -t tmpfs none /dev/input; mount -t tmpfs none /sys/class/input; mount -t tmpfs none /sys/class/hidraw; exec "$@"'
                command = ["unshare", "-rm", "bash", "-c", hide, "bash", *command]
        process = common.start_peer(command[0], command[1:], self.project, headless=True)
        self.procs[role] = process
        return process

    def quit(self, role: str) -> None:
        (self.reports / f"{role}.quit").write_text("", encoding="utf-8")

    def stop_all(self, wait: float = 5.0) -> list[str]:
        for role in self.procs:
            self.quit(role)
        end = time.time() + wait
        for process in self.procs.values():
            try:
                process.wait(timeout=max(0.1, end - time.time()))
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
        return [f"{role}={p.returncode}" for role, p in self.procs.items()
                if p.returncode not in (0, None) and role not in self.expected_exit]

    # ------------------------------------------------------------------ observation
    def sample(self, role: str) -> dict | None:
        path = self.reports / f"{role}.json"
        for _ in range(4):
            try:
                data = json.loads(path.read_text(encoding="utf-8-sig"))
                if data and data.get("role") == role:
                    return data
            except (OSError, ValueError):
                pass
            time.sleep(0.02)
        return None

    def runtime_error(self) -> str | None:
        found = sorted(self.reports.glob("*.error.txt"))
        return str(found[0]) if found else None

    def assert_running(self, min_free_mib: float = DEFAULT_MIN_FREE_MIB) -> None:
        for role, process in self.procs.items():
            if process.poll() is not None and role not in self.expected_exit and process.returncode != 0:
                raise VerificationError(f"Peer {role} exited {process.returncode}")
        error = self.runtime_error()
        if error:
            raise VerificationError("Player runtime error: " + error)
        free = common.machine_memory()[1] / 2**20
        if free < min_free_mib:
            raise MemoryError(f"Host memory pressure: {free:.0f} MiB available (< {min_free_mib})")

    def wait_until(self, condition: Callable[[], object], what: str, seconds: float = 75) -> None:
        end = time.time() + seconds
        while time.time() < end:
            self.assert_running()
            if condition():
                return
            time.sleep(0.2)
        raise TimeoutError(f"Timed out: {what}; reports: {self.reports}")

    # ------------------------------------------------------------------ result
    def write_result(self, checks: list[str], failure: str | None, extra: dict | None = None) -> dict:
        client = self.manifest["client"]
        result = {"release": client["release"], "target": self.target, "utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
                  "port": self.port, "passed": failure is None, "sourceDigest": client["sourceDigest"],
                  "configuration": client["configuration"], "checks": checks, "failure": failure,
                  "artifacts": str(self.reports), **(extra or {})}
        (self.reports / "result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
        return result
