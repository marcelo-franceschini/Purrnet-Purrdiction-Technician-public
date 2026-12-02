"""Full verification: repository checks, tool tests, Unity regression, builds, assemblies and smokes."""
from __future__ import annotations

import json
import socket
import subprocess
import sys
import unittest
import uuid
from datetime import datetime, timezone
from pathlib import Path

from . import common
from .common import VerificationError

REQUIRED_SUITES = ("motor", "combat", "training", "shield", "modifier", "authority", "input-timing", "input-clock-sdk",
                   "tooling", "ability-example", "ability-next", "session-network", "golden")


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


def verify(project: Path | None = None, editor_path: str = "", target: str = "", checks_only: bool = False, full: bool = False,
           editor_allocation_diagnostics: bool = False, non_loopback_address: str = "") -> dict:
    from . import environment, release_assemblies, repo_checks
    if checks_only and full:
        raise VerificationError("checks-only and full are separate verification scopes.")
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    release = common.project_release(root)
    common.assert_runner(root)
    print(json.dumps(repo_checks.check(root)))
    env = environment.check(root, editor_path, resolved)
    (root / "TestResults").mkdir(exist_ok=True)

    started = datetime.now(timezone.utc).timestamp()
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
                                   "sourceDigest": digest, "sourceCommit": commit}), encoding="utf-8")
    phase, failure, passed, suites = "tool-tests", None, False, []
    address = non_loopback_address
    try:
        if full:
            phase = "local-network-address-discovery"
            address = address or local_ipv4()
        phase = "tool-tests"
        run_tool_tests(root)
        method = "ControllerBuild.RunChecksBatch" if checks_only else ("ControllerBuild.RunLinuxBatch" if resolved == "Linux" else "ControllerBuild.RunBatch")
        phase = "unity-regression-and-build"
        arguments = [env["editorPath"], "-batchmode", "-quit", "-projectPath", str(root), "-executeMethod", method, "-logFile", str(editor_log)]
        if editor_allocation_diagnostics:
            arguments += ["-diag-temp-memory-leak-validation", "-diag-job-temp-memory-leak-validation"]
        done = subprocess.run(arguments)
        if done.returncode != 0:
            raise VerificationError(f"Unity batch verification failed: {done.returncode}")
        phase = "regression-report-validation"
        for suite in REQUIRED_SUITES:
            report = root / "TestResults" / f"{suite}-checks.xml"
            if not report.is_file() or report.stat().st_mtime < started:
                raise VerificationError(f"Missing/stale {suite} regression report.")
            suites.append(common.assert_junit(report, started))
        if not checks_only:
            from . import authority_smoke, input_timing, smoke
            phase = "release-assembly-inspection"
            release_assemblies.inspect(root, release, resolved)
            phase = "standalone-movement-and-lifecycle"
            smoke.standalone_smoke(root, resolved, release)
            phase = "combat-baseline"
            smoke.combat_smoke(root, resolved, release)
            if full:
                phase = "authority"
                authority_smoke.authority_smoke(root, resolved, release, non_loopback_address=address)
                phase = "combat-impaired"
                smoke.combat_smoke(root, resolved, release, latency=80, jitter=20, loss=2)
                phase = "modifiers-baseline"
                smoke.combat_smoke(root, resolved, release, modifier_matrix=True)
                phase = "modifiers-impaired"
                smoke.combat_smoke(root, resolved, release, modifier_matrix=True, latency=80, jitter=20, loss=2)
                phase = "input-timing-matrix"
                input_timing.input_timing_matrix(root, resolved, release, impaired_first=True)
        phase = "final-source-integrity"
        if common.source_digest(root) != digest:
            raise VerificationError("Source changed during verification.")
        phase, passed = "completed", True
    except Exception as exc:  # noqa: BLE001 - evidence must be written for any failure
        failure = f"{type(exc).__name__}: {exc}"
        raise
    finally:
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
        data = {"runId": run_id, "target": resolved, "utc": datetime.now(timezone.utc).isoformat(), "passed": passed,
                "sourceCommit": commit, "sourceDigest": digest, "phase": phase, "editorLog": str(editor_log),
                "editorAllocationDiagnostics": editor_allocation_diagnostics, "nonLoopbackAddress": address,
                "status": "PASS" if passed else "FAIL",
                "scope": "regression" if checks_only else ("functional-build-authority-modifiers-timing" if full else "regression-build-smoke"),
                "capacityQualified": False, "ordinaryReleaseInteractionQualified": False, "secondPhysicalPcQualified": False,
                "suites": suites, "failure": failure}
        receipt.write_text(json.dumps(data, indent=2), encoding="utf-8")
    return data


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


def run(args) -> int:
    result = verify(args.project_path, args.editor_path, args.target, args.checks_only, args.full,
                    args.editor_allocation_diagnostics, args.non_loopback_address)
    print(f"{result['status']} {result['scope']} target={result['target']} commit={result['sourceCommit']}")
    for suite in result["suites"]:
        print(f"  {suite.get('suite')}: tests={suite.get('tests')} passed={suite.get('passed')}")
    return 0
