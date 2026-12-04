"""Full verification: repository checks, tool tests, Unity regression, builds, assemblies and smokes."""
from __future__ import annotations

import hashlib
import hmac
import json
import os
import re
import secrets
import socket
import subprocess
import sys
import time
import unittest
import uuid
import xml.etree.ElementTree as ET
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from . import common, lint
from .common import VerificationError

REQUIRED_SUITES = ("motor", "combat", "training", "shield", "modifier", "authority", "input-timing", "input-clock-sdk",
                   "tooling", "ability-example", "ability-next", "session-network", "golden")


RECEIPT_KEY = "receipt-key"  # in the tooling cache, outside the repository: keys the address digests


class _PhaseClock:
    """The phase a verification is in and the wall-clock seconds each phase took, for the receipt."""

    def __init__(self, first: str, clock: Callable[[], float] = time.monotonic) -> None:
        self.current = first
        self.seconds: dict[str, float] = {}
        self._clock = clock
        self._begun = clock()
        self._since = self._begun

    def enter(self, name: str) -> None:
        self.finish()
        self.current = name

    def finish(self) -> None:
        now = self._clock()
        self.seconds[self.current] = round(self.seconds.get(self.current, 0.0) + now - self._since, 3)
        self._since = now

    def total(self) -> float:
        return round(self._clock() - self._begun, 3)


def address_digest(address: str, key: bytes) -> str:
    """Keyed digest of the non-loopback address: receipts from one machine stay comparable, the address is not written."""
    if not address:
        return ""
    return "hmac-sha256:" + hmac.new(key, address.encode("utf-8"), hashlib.sha256).hexdigest()[:16]


def receipt_key() -> bytes:
    """The machine's secret for address digests, created once with owner-only permissions."""
    path = lint.cache_root() / RECEIPT_KEY
    if not path.exists():
        path.parent.mkdir(parents=True, exist_ok=True)
        try:
            descriptor = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        except FileExistsError:
            pass  # created by another run in the meantime
        else:
            with os.fdopen(descriptor, "wb") as handle:
                handle.write(secrets.token_bytes(32))
    key = path.read_bytes()
    if len(key) != 32:
        raise VerificationError(f"{path} does not hold a 32-byte receipt key; move it to the trash and retry.")
    return key


def local_ipv4() -> str:
    """Primary outbound IPv4 address of this machine (no packet is sent)."""
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        try:
            sock.connect(("192.0.2.1", 9))
            address = sock.getsockname()[0]
        except OSError:
            address = ""
    if not address or address.startswith(("127.", "169.254.")):
        raise VerificationError("Full verification requires an active non-loopback IPv4 address belonging to this machine; no remote host is probed.")
    return address


def run_tool_tests(project: Path) -> None:
    suite = unittest.defaultTestLoader.discover(str(project / "Scripts" / "tests"), top_level_dir=str(project / "Scripts"))
    result = unittest.TextTestRunner(stream=sys.stdout, verbosity=1).run(suite)
    if not result.wasSuccessful():
        raise VerificationError("Verification tool tests failed.")


def assert_editmode_report(path: Path, started: float) -> dict[str, Any]:
    if not path.is_file() or path.stat().st_mtime < started:
        raise VerificationError(f"Missing/stale EditMode report: {path}")
    try:
        report = ET.parse(path).getroot()
        cases = report.findall(".//test-case")
        total = int(report.get("total", "0"))
        passed = int(report.get("passed", "0"))
    except (ET.ParseError, ValueError) as error:
        raise VerificationError(f"Invalid EditMode report: {path}") from error
    if (report.tag != "test-run" or report.get("result") != "Passed" or total < 1 or passed != total or
            len(cases) != total or any(case.get("result") != "Passed" for case in cases)):
        raise VerificationError(f"EditMode tests failed or incomplete: {path}")
    return {"suite": "EditMode", "tests": total, "passed": True, "report": str(path)}


def verify(project: Path | None = None, editor_path: str = "", target: str = "", checks_only: bool = False, full: bool = False,
           editor_allocation_diagnostics: bool = False, non_loopback_address: str = "") -> dict:
    phases = _PhaseClock("setup")
    from . import environment, release_assemblies, repo_checks
    if checks_only and full:
        raise VerificationError("checks-only and full are separate verification scopes.")
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    release = common.project_release(root)
    repro = reproducibility(root, resolved)
    common.assert_runner(root)
    print(json.dumps(repo_checks.check(root)))
    env = environment.check(root, editor_path, resolved)
    (root / "TestResults").mkdir(exist_ok=True)

    started = datetime.now(UTC).timestamp()
    run_id = uuid.uuid4().hex
    receipt_dir = root / "TestResults" / "Verification"
    receipt_dir.mkdir(parents=True, exist_ok=True)
    receipt = receipt_dir / f"{run_id}.json"
    editor_log = receipt_dir / f"{run_id}.editor.log"
    digest = common.source_digest(root)
    commit = subprocess.run(["git", "-C", str(root), "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()
    if len(commit) != 40:
        raise VerificationError("Cannot determine verification source revision.")
    receipt.write_text(json.dumps({"runId": run_id, "target": resolved, "status": "INCOMPLETE", "passed": False,
                                   "sourceDigest": digest, "sourceCommit": commit, "reproducibility": repro}), encoding="utf-8")
    failure, passed, suites = None, False, []
    editmode_suite: dict[str, Any] = {"suite": "EditMode", "passed": False, "status": "NOT RUN"}
    address = non_loopback_address
    try:
        if full:
            phases.enter("local-network-address-discovery")
            address = address or local_ipv4()
        phases.enter("tool-tests")
        run_tool_tests(root)
        phases.enter("unity-editmode")
        editmode_report = receipt_dir / f"{run_id}.editmode.xml"
        editmode_log = receipt_dir / f"{run_id}.editmode.log"
        editmode_suite = {"suite": "EditMode", "passed": False, "status": "FAIL", "report": str(editmode_report)}
        editmode = [env["editorPath"], "-batchmode", "-projectPath", str(root), "-runTests", "-testPlatform", "EditMode",
                    "-assemblyNames", "CapsuleGame.EditModeTests", "-testResults", str(editmode_report), "-logFile", str(editmode_log)]
        if subprocess.run(editmode).returncode != 0:
            raise VerificationError(f"Unity EditMode tests failed; see {editmode_log}")
        editmode_suite = assert_editmode_report(editmode_report, started)
        method = "ControllerBuild.RunChecksBatch" if checks_only else ("ControllerBuild.RunLinuxBatch" if resolved == "Linux" else "ControllerBuild.RunBatch")
        phases.enter("unity-regression-and-build")
        arguments = [env["editorPath"], "-batchmode", "-quit", "-projectPath", str(root), "-executeMethod", method, "-logFile", str(editor_log)]
        if editor_allocation_diagnostics:
            arguments += ["-diag-temp-memory-leak-validation", "-diag-job-temp-memory-leak-validation"]
        done = subprocess.run(arguments)
        if done.returncode != 0:
            raise VerificationError(f"Unity batch verification failed: {done.returncode}")
        phases.enter("regression-report-validation")
        for suite in REQUIRED_SUITES:
            report = root / "TestResults" / f"{suite}-checks.xml"
            if not report.is_file() or report.stat().st_mtime < started:
                raise VerificationError(f"Missing/stale {suite} regression report.")
            suites.append(common.assert_junit(report, started))
        if not checks_only:
            from . import authority_smoke, input_timing, smoke
            phases.enter("release-assembly-inspection")
            release_assemblies.inspect(root, release, resolved)
            phases.enter("standalone-movement-and-lifecycle")
            smoke.standalone_smoke(root, resolved, release)
            phases.enter("combat-baseline")
            smoke.combat_smoke(root, resolved, release)
            if full:
                phases.enter("authority")
                authority_smoke.authority_smoke(root, resolved, release, non_loopback_address=address)
                phases.enter("combat-impaired")
                smoke.combat_smoke(root, resolved, release, latency=80, jitter=20, loss=2)
                phases.enter("modifiers-baseline")
                smoke.combat_smoke(root, resolved, release, modifier_matrix=True)
                phases.enter("modifiers-impaired")
                smoke.combat_smoke(root, resolved, release, modifier_matrix=True, latency=80, jitter=20, loss=2)
                phases.enter("input-timing-matrix")
                input_timing.input_timing_matrix(root, resolved, release, impaired_first=True)
        phases.enter("final-source-integrity")
        if common.source_digest(root) != digest:
            raise VerificationError("Source changed during verification.")
        phases.enter("completed")
        passed = True
    except Exception as exc:
        failure = f"{type(exc).__name__}: {exc}"
        raise
    finally:
        phases.finish()
        if len(suites) < len(REQUIRED_SUITES):
            suites = []
            for suite in REQUIRED_SUITES:
                report = root / "TestResults" / f"{suite}-checks.xml"
                if report.is_file() and report.stat().st_mtime >= started:
                    try:
                        suites.append(common.assert_junit(report, started))
                    except VerificationError as err:
                        suites.append({"suite": suite, "passed": False, "status": "FAIL", "error": str(err)})
                else:
                    suites.append({"suite": suite, "passed": False, "status": "NOT RUN"})
        suites.append(editmode_suite)
        data = {"runId": run_id, "target": resolved, "utc": datetime.now(UTC).isoformat(), "passed": passed,
                "sourceCommit": commit, "sourceDigest": digest, "phase": phases.current, "editorLog": str(editor_log),
                "phaseSeconds": phases.seconds, "totalSeconds": phases.total(), "reproducibility": repro,
                "editorAllocationDiagnostics": editor_allocation_diagnostics,
                "nonLoopbackAddress": address_digest(address, receipt_key() if address else b""),
                "status": "PASS" if passed else "FAIL",
                "scope": "regression" if checks_only else ("functional-build-authority-modifiers-timing" if full else "regression-build-smoke"),
                "capacityQualified": False, "ordinaryReleaseInteractionQualified": False, "secondPhysicalPcQualified": False,
                "suites": suites, "failure": failure}
        receipt.write_text(json.dumps(data, indent=2), encoding="utf-8")
    return data


BACKENDS = {"0": "Mono", "1": "IL2CPP"}  # ScriptingImplementation values in ProjectSettings.asset


def _platform_pairs(settings: str, key: str) -> dict[str, str]:
    """The `Platform: value` lines under one two-space `key:` entry of ProjectSettings.asset."""
    match = re.search(rf"^  {re.escape(key)}:\n((?:    \S[^\n]*\n?)*)", settings, re.MULTILINE)
    pairs: dict[str, str] = {}
    for line in (match.group(1).splitlines() if match else []):
        name, _, value = line.strip().partition(":")
        pairs[name.strip()] = value.strip()
    return pairs


def reproducibility(project: Path, target: str) -> dict[str, Any]:
    """The build inputs besides the source: editor version, scripting backend, define symbols and package pins."""
    settings = (project / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    manifest = json.loads((project / "Packages" / "manifest.json").read_text(encoding="utf-8-sig"))
    lock = (project / "Packages" / "packages-lock.json").read_bytes()
    return {
        "target": target,
        "editor": common.editor_version(project),
        "scriptingBackend": {name: BACKENDS.get(value, value) for name, value in _platform_pairs(settings, "scriptingBackend").items()},
        "scriptingDefines": {name: sorted(part for part in value.split(";") if part)
                             for name, value in _platform_pairs(settings, "scriptingDefineSymbols").items()},
        "purrnetPin": manifest.get("dependencies", {}).get("dev.purrnet.purrnet", ""),
        "packagesLockSha256": hashlib.sha256(lock).hexdigest()[:16],
    }


def compare_receipts(first: dict[str, Any], second: dict[str, Any]) -> list[str]:
    """Differences that decide whether two verifications used the same source and build inputs."""
    differences = [f"{key}: {first.get(key)} != {second.get(key)}"
                   for key in ("sourceCommit", "sourceDigest") if first.get(key) != second.get(key)]
    left, right = first.get("reproducibility") or {}, second.get("reproducibility") or {}
    differences += [f"reproducibility.{key}: {left.get(key)} != {right.get(key)}"
                    for key in sorted(set(left) | set(right)) if left.get(key) != right.get(key)]
    return differences


def run_compare(args) -> int:
    first, second = (json.loads(Path(path).read_text(encoding="utf-8")) for path in (args.first, args.second))
    differences = compare_receipts(first, second)
    print(f"{first.get('runId')} vs {second.get('runId')}")
    for line in differences:
        print(f"DIFF {line}")
    print("Same source and build inputs." if not differences else f"{len(differences)} difference(s).")
    return 0 if not differences else 1


def register(subparsers) -> None:
    parser = subparsers.add_parser("verify", help="Unity regression, builds, assembly audit and smokes")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--editor-path", default="")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.add_argument("--checks-only", action="store_true")
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--editor-allocation-diagnostics", action="store_true")
    parser.add_argument("--non-loopback-address", default="")
    parser.set_defaults(func=run)
    compare = subparsers.add_parser("compare-receipts", help="Compare two verification receipts: source and build inputs")
    compare.add_argument("first", help="Receipt JSON from TestResults/Verification")
    compare.add_argument("second", help="Receipt JSON from TestResults/Verification")
    compare.set_defaults(func=run_compare)


def run(args) -> int:
    result = verify(args.project_path, args.editor_path, args.target, args.checks_only, args.full,
                    args.editor_allocation_diagnostics, args.non_loopback_address)
    print(f"{result['status']} {result['scope']} target={result['target']} commit={result['sourceCommit']}")
    for suite in result["suites"]:
        print(f"  {suite.get('suite')}: tests={suite.get('tests')} passed={suite.get('passed')}")
    return 0
