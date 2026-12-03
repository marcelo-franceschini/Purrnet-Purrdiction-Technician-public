"""Load-qualification gates: observer comparison, per-run budget check and capacity ledger.

Port of Scripts/CI/Compare-InputObservation.ps1, Scripts/CI/Test-LoadQualification.ps1 and
Scripts/CI/Invoke-CapacityQualification.ps1. The PowerShell originals stay until cutover.

Contract with capsule.load (written in parallel; imported lazily inside invoke_capacity_qualification):

    capsule.load.combat_load(
        project_path: Path,            # resolved project root
        release: str,                  # never empty (from Assets/Game/Runtime/ControllerContract.cs)
        target: str,                   # "Windows" or "Linux", resolved, never empty
        clients: int,                  # 2..30
        seconds: int,                  # 30..7200
        mode: str,                     # "burst" or "mixed"
        client_fps: int,               # profile clientFrameRate
        latency: int,                  # milliseconds
        jitter: int,                   # milliseconds
        loss: int,                     # percent
        report_directory: Path,        # new directory under <project>/TestResults; must not exist yet
        *,                             # defaults match Invoke-CombatLoad.ps1 when the capacity runner omits them
        sample_seconds: int = 2,
        ramp_seconds: int = 30,
        profile: str = "Qualification",  # test_load_qualification rejects any other profile
        recovery: bool = False,
        skip_full_admission: bool = False,
        input_trace: bool = False,
    ) -> None

    It raises VerificationError on failure. On success it leaves in report_directory the files this module
    reads: result.json, metrics.json, server.performance.json, action-reliability.json, and
    input-pipeline-analysis.json when input_trace is set. capsule.analysis is not imported here.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import traceback
import uuid
from collections.abc import Iterable
from pathlib import Path
from typing import Any

from .common import (
    TOOLS_ROOT,
    VerificationError,
    assert_fields,
    assert_peers,
    build_root,
    file_sha256,
    number,
    project_release,
    project_root,
    read_json,
    resolve_target,
    source_digest,
)

DEFAULT_PROFILE = TOOLS_ROOT / "CI" / "qualification-profile.json"
MIB = 1 << 20  # PowerShell's 1MB literal
_HEX64 = re.compile(r"[a-fA-F0-9]{64}")  # PowerShell -match is case-insensitive, so hex in either case passes

OBSERVER_FIELDS = ("passed", "sourceDigest", "configuration", "clients", "seconds", "latency", "jitter", "loss",
                   "mode", "recovery", "inputTrace", "clientFrameRate")
RESULT_FIELDS = ("passed", "status", "qualification", "profile", "sourceDigest", "configuration", "clients", "seconds",
                 "latency", "jitter", "loss", "mode", "recovery", "inputTrace", "clientFrameRate", "sampleSeconds")
METRICS_FIELDS = ("serverTickRateMean", "minimumFreePhysicalMiB", "machineCpuPercentMean", "steadySamples",
                  "sampledSteadySeconds", "serverForward", "serverManagedGrowthMiB", "serverNativeGrowthMiB",
                  "serverPrivateGrowthMiB", "serverPayloadSentBytesPerSecond", "serverPayloadReceivedBytesPerSecond",
                  "clients")
RELIABILITY_FIELDS = ("passed", "qualification", "status", "attemptedUnique", "acceptedUnique", "unacceptedUnique",
                      "localEmissionToServerAcceptanceMs")
BUDGET_FIELDS = ("minimumMeanServerHz", "minimumFreePhysicalMiB", "maximumMeanMachineCpuPercent", "maximumForwardP99Ms",
                 "maximumManagedWindowGrowthMiB", "maximumNativeWindowGrowthMiB", "maximumPrivateWindowGrowthMiB",
                 "maximumServerPayloadSentMiBPerSecond", "maximumServerPayloadReceivedMiBPerSecond")
CAPACITY_PROFILE_FIELDS = ("schemaVersion", "clientFrameRate", "progressionClients", "reproductionSeconds",
                           "profileSeconds", "profileRepetitions", "modes", "networkProfiles", "soakSeconds")
LEDGER_SCOPE = ("Local sequential capacity qualification only; does not qualify arbitrary WAN latency, "
                "ordinary release interaction or a second physical PC.")


# --------------------------------------------------------------------------- helpers

def _profile_file(profile_path: str | os.PathLike[str] | None) -> Path:
    return DEFAULT_PROFILE if profile_path is None else Path(profile_path)


def _existing(path: str | os.PathLike[str]) -> Path:
    """Resolve-Path: a missing path is an error; otherwise return the absolute form without resolving symlinks."""
    if not os.path.exists(path):
        raise VerificationError(f"Cannot find path '{os.fspath(path)}' because it does not exist.")
    return Path(os.path.abspath(path))


def _project(project_path: str | os.PathLike[str] | None) -> Path:
    return project_root() if project_path is None else _existing(project_path)


def _write_json(path: Path, value: dict[str, Any]) -> None:
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def _ps_text(value: Any) -> str:
    """Text PowerShell string interpolation gives a value: $null is empty and a double keeps 15 significant digits."""
    if value is None:
        return ""
    if isinstance(value, bool):
        return "True" if value else "False"
    if isinstance(value, float):
        return format(value, ".15g").replace("e", "E")
    return str(value)


def _number(value: Any, context: str) -> float:
    if value is None:  # PowerShell's Get-VerificationNumber reports a $null as an empty value
        raise VerificationError(f"Invalid finite number {context}: ")
    return number(value, context)


def _same_number(left: Any, right: Any) -> bool:
    """PowerShell -eq / -ne for numbers: a value that is not a finite number never matches."""
    try:
        return number(left, "left") == number(right, "right")
    except VerificationError:
        return False


def _numeric_in(value: Any, candidates: Any) -> bool:
    return any(_same_number(value, candidate) for candidate in _as_list(candidates))


def _has_samples(value: Any) -> bool:
    """PowerShell '-lt 1' on a sample count: a missing ($null) count fails."""
    return value is not None and _number(value, "count") >= 1


def _as_list(value: Any) -> list[Any]:
    """PowerShell @(...): arrays stay as they are, $null is empty and a lone object is a one-item list."""
    if value is None:
        return []
    return value if isinstance(value, list) else [value]


def _get(value: Any, key: str) -> Any:
    """PowerShell member access: a missing member reads as $null."""
    return value.get(key) if isinstance(value, dict) else None


def _dig(value: Any, *keys: str) -> Any:
    for key in keys:
        value = _get(value, key)
    return value


def _distinct(values: Iterable[Any]) -> list[Any]:
    unique: list[Any] = []
    for value in values:
        if value not in unique:
            unique.append(value)
    return unique


# --------------------------------------------------------------------------- profile

def load_qualification_profile(profile_path: str | os.PathLike[str] | None = None, fields: Iterable[str] = ()) -> dict[str, Any]:
    """Read the fixed qualification profile (default: Scripts/CI/qualification-profile.json).

    Callers pass the fields they need, so a missing field fails with the same message as the PowerShell scripts.
    """
    return read_json(_profile_file(profile_path), fields)


# --------------------------------------------------------------------------- observer comparison

def compare_input_observation(control_root: str | os.PathLike[str], observed_root: str | os.PathLike[str],
                              profile_path: str | os.PathLike[str] | None = None) -> dict[str, Any]:
    """Bound the observer's mean forward overhead using one paired control (observer off) and observed (on) run."""
    control_dir, observed_dir = Path(control_root), Path(observed_root)
    output = observed_dir / "observer-comparison.json"
    _write_json(output, {"passed": False, "status": "INCOMPLETE"})
    try:
        control = read_json(control_dir / "result.json", OBSERVER_FIELDS)
        observed = read_json(observed_dir / "result.json", OBSERVER_FIELDS)
        if not control["passed"] or not observed["passed"] or control["inputTrace"] or not observed["inputTrace"]:
            raise VerificationError("Completed control-off and observer-on runs required.")
        for field in OBSERVER_FIELDS:
            if field not in ("passed", "inputTrace") and control[field] != observed[field]:
                raise VerificationError(f"Observer comparison workload mismatch: {field}")
        analysis = read_json(observed_dir / "input-pipeline-analysis.json",
                             ("analysisCompleted", "cohort", "accepted", "journals"))
        if (not analysis["analysisCompleted"] or _number(analysis["cohort"], "cohort") <= 0
                or not _same_number(analysis["accepted"], analysis["cohort"])
                or len(_as_list(analysis["journals"])) != _number(observed["clients"], "clients") + 1):
            raise VerificationError("Observer did not retain the full accepted cohort.")
        control_perf = read_json(control_dir / "server.performance.json", ("forward",))
        observed_perf = read_json(observed_dir / "server.performance.json", ("forward",))
        mean_off = _number(_dig(control_perf, "forward", "totalMs", "mean"), "control mean")
        mean_on = _number(_dig(observed_perf, "forward", "totalMs", "mean"), "observed mean")
        if (mean_off <= 0 or mean_on <= 0 or not _has_samples(_dig(control_perf, "forward", "totalMs", "count"))
                or not _has_samples(_dig(observed_perf, "forward", "totalMs", "count"))):
            raise VerificationError("Positive forward measurements required.")
        overhead = 100 * (mean_on / mean_off - 1)
        profile_file = _profile_file(profile_path)
        budgets = load_qualification_profile(profile_file, ("budgets",))["budgets"]
        assert_fields(budgets, ("maximumObserverMeanForwardOverheadPercent",), f"{profile_file}.budgets")
        if overhead > _number(budgets["maximumObserverMeanForwardOverheadPercent"], "observer overhead budget"):
            raise VerificationError(f"Observer exceeds fixed mean forward overhead: {_ps_text(overhead)} percent")
        result = {
            "passed": True,
            "status": "PASS",
            "sourceDigest": observed["sourceDigest"],
            "meanForwardOverheadPercent": overhead,
            "controlMeanMs": mean_off,
            "observedMeanMs": mean_on,
            "control": str(control_root),
            "observed": str(observed_root),
            "scope": ("Sequential paired local experiment; scheduling noise remains. "
                      "This does not establish overhead for every population."),
        }
        _write_json(output, result)
        return result
    except Exception as exc:
        _write_json(output, {"passed": False, "status": "FAIL", "failure": str(exc)})
        raise


# --------------------------------------------------------------------------- per-run budget gate

def test_load_qualification(report_root: str | os.PathLike[str], project_path: str | os.PathLike[str] | None = None,
                            profile_path: str | os.PathLike[str] | None = None) -> dict[str, Any]:
    """Check one completed, untraced, lossless Qualification run against the fixed budgets.

    Writes qualification.json into report_root and returns the same content.
    """
    root = _existing(report_root)
    output = root / "qualification.json"
    _write_json(output, {"passed": False, "status": "INCOMPLETE", "qualification": False})
    problems: list[str] = []

    def check_bound(value: Any, name: str, limit: Any, *, minimum: bool = False, exclusive: bool = False) -> None:
        measured, bound = _number(value, name), _number(limit, name)
        if minimum:
            failed = measured < bound
        elif exclusive:
            failed = measured >= bound
        else:
            failed = measured > bound
        if failed:
            problems.append(f"{name} outside fixed budget: {_ps_text(measured)} (limit {_ps_text(bound)})")

    try:
        profile_file = _profile_file(profile_path)
        profile = load_qualification_profile(profile_file, ("schemaVersion", "clientFrameRate", "budgets", "networkProfiles"))
        if not _same_number(profile["schemaVersion"], 1):
            raise VerificationError("Unsupported qualification profile schema.")
        result = read_json(root / "result.json", RESULT_FIELDS)
        if (not result["passed"] or result["status"] != "PASS" or not result["qualification"]
                or result["profile"] != "Qualification" or result["recovery"] or result["inputTrace"]):
            raise VerificationError("Qualification requires an untraced, completed, lossless Qualification run.")
        if result["sourceDigest"] != source_digest(_project(project_path)):
            raise VerificationError("Qualification report does not match the current candidate source.")
        if (not _HEX64.fullmatch(str(result["configuration"]))
                or not _same_number(result["clientFrameRate"], profile["clientFrameRate"])
                or not _numeric_in(result["clients"], _get(profile, "progressionClients"))
                or result["mode"] not in _as_list(_get(profile, "modes"))):
            raise VerificationError("Run identity or workload does not match the fixed qualification profile.")
        network = [entry for entry in _as_list(profile["networkProfiles"])
                   if _same_number(_get(entry, "latencyMs"), result["latency"])
                   and _same_number(_get(entry, "jitterMs"), result["jitter"])
                   and _same_number(_get(entry, "lossPercent"), result["loss"])]
        if len(network) != 1:
            raise VerificationError("Unknown qualification network profile.")
        metrics = read_json(root / "metrics.json", METRICS_FIELDS)
        reliability = read_json(root / "action-reliability.json", RELIABILITY_FIELDS)
        if (not reliability["passed"] or not reliability["qualification"] or reliability["status"] != "PASS"
                or _number(reliability["attemptedUnique"], "attemptedUnique") <= 0
                or not _same_number(reliability["acceptedUnique"], reliability["attemptedUnique"])
                or not _same_number(reliability["unacceptedUnique"], 0)):
            raise VerificationError("Incomplete or non-lossless action evidence.")
        clients = _as_list(metrics["clients"])
        if (not _same_number(len(clients), result["clients"])
                or not _same_number(len(_distinct(_get(client, "role") for client in clients)), result["clients"])):
            raise VerificationError("Incomplete client cohort.")
        for client in clients:
            assert_fields(client, ("attempted", "accepted", "finalPoseError"), "client summary")
            if (_number(client["attempted"], "attempted") <= 0
                    or not _same_number(client["accepted"], client["attempted"])
                    or _number(client["finalPoseError"], "finalPoseError") > 0.08):
                raise VerificationError("Per-client action or settled-pose invariant failed.")
        expected_roles = [f"client{i}" for i in range(1, int(_number(result["clients"], "clients")) + 1)]
        attempted = sum(_number(client["attempted"], "attempted") for client in clients)
        accepted = sum(_number(client["accepted"], "accepted") for client in clients)
        if (any(_get(client, "role") not in expected_roles for client in clients)
                or not _same_number(attempted, reliability["attemptedUnique"])
                or not _same_number(accepted, reliability["acceptedUnique"])):
            raise VerificationError("Request journals and the full per-client telemetry cohort disagree.")
        budgets = profile["budgets"]
        assert_fields(budgets, BUDGET_FIELDS, "qualification budgets")
        assert_fields(metrics["serverForward"], ("count", "p99"), "server forward")
        assert_fields(reliability["localEmissionToServerAcceptanceMs"], ("p95",), "acceptance latency")
        assert_fields(network[0], ("acceptanceP95BudgetMs",), "network budget")
        check_bound(metrics["serverTickRateMean"], "server mean Hz", budgets["minimumMeanServerHz"], minimum=True)
        check_bound(metrics["minimumFreePhysicalMiB"], "minimum available RAM MiB", budgets["minimumFreePhysicalMiB"],
                    minimum=True)
        check_bound(metrics["machineCpuPercentMean"], "whole-machine mean CPU percent", budgets["maximumMeanMachineCpuPercent"])
        check_bound(metrics["serverForward"]["p99"], "server forward p99 ms", budgets["maximumForwardP99Ms"], exclusive=True)
        if (_number(metrics["serverForward"]["count"], "server forward count") <= 0
                or _number(metrics["serverForward"]["p99"], "server forward p99 ms") <= 0):
            raise VerificationError("Missing forward simulation samples.")
        check_bound(metrics["serverManagedGrowthMiB"], "managed window growth MiB", budgets["maximumManagedWindowGrowthMiB"])
        check_bound(metrics["serverNativeGrowthMiB"], "native window growth MiB", budgets["maximumNativeWindowGrowthMiB"])
        check_bound(metrics["serverPrivateGrowthMiB"], "private window growth MiB", budgets["maximumPrivateWindowGrowthMiB"])
        check_bound(_number(metrics["serverPayloadSentBytesPerSecond"], "server payload sent") / MIB,
                    "server sent payload MiB/s", budgets["maximumServerPayloadSentMiBPerSecond"])
        check_bound(_number(metrics["serverPayloadReceivedBytesPerSecond"], "server payload received") / MIB,
                    "server received payload MiB/s", budgets["maximumServerPayloadReceivedMiBPerSecond"])
        check_bound(reliability["localEmissionToServerAcceptanceMs"]["p95"], "local emission/acceptance p95 ms",
                    network[0]["acceptanceP95BudgetMs"])
        if (_number(metrics["steadySamples"], "steadySamples") < 5
                or _number(metrics["sampledSteadySeconds"], "sampledSteadySeconds")
                < _number(result["seconds"], "seconds") - 12 - 2 * _number(result["sampleSeconds"], "sampleSeconds")):
            raise VerificationError("Insufficient steady measurement coverage.")
        if problems:
            raise VerificationError("; ".join(problems))
        summary = {
            "passed": True,
            "status": "PASS",
            "qualification": True,
            "sourceDigest": result["sourceDigest"],
            "configuration": result["configuration"],
            "clients": result["clients"],
            "seconds": result["seconds"],
            "mode": result["mode"],
            "networkProfile": _get(network[0], "name"),
            "profileSha256": file_sha256(profile_file),
            "scope": "One run only; progression, repetitions and soak require a completed capacity ledger.",
        }
        _write_json(output, summary)
        return summary
    except Exception as exc:
        _write_json(output, {"passed": False, "status": "FAIL", "qualification": False, "failure": str(exc)})
        raise


# --------------------------------------------------------------------------- capacity ledger

def invoke_capacity_qualification(project_path: str | os.PathLike[str] | None = None, release: str = "",
                                  target: str = "", profile_path: str | os.PathLike[str] | None = None) -> dict[str, Any]:
    """Run the baseline progression, the repeated burst/mixed matrix and the soak, recording every run in one ledger.

    Returns the final ledger (also written to TestResults/CapacityQualification/<runId>/ledger.json).
    A failing run is recorded with status FAIL in the ledger and the error is re-raised.
    """
    project = _project(project_path)
    resolved_target = resolve_target(target)
    release = release or project_release(project)
    assert_peers(project, build_root(project, release, "smoke", resolved_target), resolved_target)
    profile_file = _profile_file(profile_path)
    profile = load_qualification_profile(profile_file, CAPACITY_PROFILE_FIELDS)
    if not _same_number(profile["schemaVersion"], 1):
        raise VerificationError("Unsupported qualification profile schema.")
    run_id = uuid.uuid4().hex
    root = project / "TestResults" / "CapacityQualification" / run_id
    root.mkdir(parents=True, exist_ok=True)
    digest = source_digest(project)
    runs: list[dict[str, Any]] = []
    failure: str | None = None

    def save(status: str) -> dict[str, Any]:
        ledger = {
            "runId": run_id,
            "target": resolved_target,
            "status": status,
            "passed": status == "PASS",
            "sourceDigest": digest,
            "profileSha256": file_sha256(profile_file),
            "runs": runs,
            "failure": failure,
            "scope": LEDGER_SCOPE,
        }
        _write_json(root / "ledger.json", ledger)
        return ledger

    def run_case(name: str, clients: int, seconds: int, mode: str, network: Any) -> None:
        path = root / name
        entry = {"name": name, "reportRoot": str(path), "status": "INCOMPLETE"}
        runs.append(entry)
        save("RUNNING")
        try:
            from . import load  # capsule.load: contract in the module docstring

            try:
                result = load.combat_load(
                    project=project, release=release, target=resolved_target, clients=clients, seconds=seconds, mode=mode,
                    fps=int(profile["clientFrameRate"]), latency=int(network["latencyMs"]), jitter=int(network["jitterMs"]),
                    loss=int(network["lossPercent"]))
            except VerificationError as load_error:
                produced = getattr(load_error, "result", None) or {}
                if produced.get("artifacts"):
                    entry["reportRoot"] = str(produced["artifacts"])
                raise
            path = Path(result["artifacts"])  # the load runner owns the run directory (name must equal its runId)
            entry["reportRoot"] = str(path)
            test_load_qualification(path, project, profile_file)
            entry["status"] = "PASS"
            save("RUNNING")
        except Exception:
            entry["status"] = "FAIL"
            raise

    save("RUNNING")
    try:
        assert_fields(profile, ("clients",), str(profile_file))
        baseline = next((entry for entry in _as_list(profile["networkProfiles"]) if _get(entry, "name") == "baseline"), None)
        if baseline is None:
            raise VerificationError("Missing baseline network profile.")
        for clients in _as_list(profile["progressionClients"]):
            run_case(f"progression-{_ps_text(clients)}", int(clients), int(profile["reproductionSeconds"]), "burst", baseline)
        for mode in _as_list(profile["modes"]):
            for network in _as_list(profile["networkProfiles"]):
                for repeat in range(1, int(profile["profileRepetitions"]) + 1):
                    name = f"matrix-{_ps_text(mode)}-{_ps_text(_get(network, 'name'))}-{repeat}"
                    run_case(name, int(profile["clients"]), int(profile["profileSeconds"]), mode, network)
        run_case("soak-mixed-baseline", int(profile["clients"]), int(profile["soakSeconds"]), "mixed", baseline)
    except Exception as exc:
        failure = "".join(traceback.format_exception(exc))
        save("FAIL")
        raise
    return save("PASS")


# --------------------------------------------------------------------------- CLI

def register(subparsers) -> None:
    compare = subparsers.add_parser("compare-observation",
                                    help="Bound the observer's mean forward overhead from a paired run")
    compare.add_argument("--control-root", type=Path, required=True, help="Completed observer-off run")
    compare.add_argument("--observed-root", type=Path, required=True,
                         help="Completed observer-on run; receives observer-comparison.json")
    compare.add_argument("--profile-path", type=Path, default=None,
                         help="Qualification profile (default: Scripts/CI/qualification-profile.json)")
    compare.set_defaults(func=run, gate="compare-observation")

    load_parser = subparsers.add_parser("load-qualification",
                                        help="Check one completed Qualification run against the fixed budgets")
    load_parser.add_argument("--report-root", type=Path, required=True,
                             help="Run report directory; receives qualification.json")
    load_parser.add_argument("--project-path", type=Path, default=None,
                             help="Candidate project root (default: this checkout)")
    load_parser.add_argument("--profile-path", type=Path, default=None,
                             help="Qualification profile (default: Scripts/CI/qualification-profile.json)")
    load_parser.set_defaults(func=run, gate="load-qualification")

    capacity = subparsers.add_parser("capacity-qualification",
                                     help="Run the capacity progression, repeated matrix and soak")
    capacity.add_argument("--project-path", type=Path, default=None,
                          help="Candidate project root (default: this checkout)")
    capacity.add_argument("--release", default="", help="Release version (default: ControllerContract.Release)")
    capacity.add_argument("--target", default="", choices=["", "Windows", "Linux"], help="Target platform (default: host)")
    capacity.add_argument("--profile-path", type=Path, default=None,
                          help="Qualification profile (default: Scripts/CI/qualification-profile.json)")
    capacity.set_defaults(func=run, gate="capacity-qualification")


def run(args: argparse.Namespace) -> int:
    if args.gate == "compare-observation":
        evidence = compare_input_observation(args.control_root, args.observed_root, args.profile_path)
    elif args.gate == "load-qualification":
        evidence = test_load_qualification(args.report_root, args.project_path, args.profile_path)
    else:
        evidence = invoke_capacity_qualification(args.project_path, args.release, args.target, args.profile_path)
    print(json.dumps(evidence, indent=2))
    return 0
