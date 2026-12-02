"""Controlled input-timing probe and matrix (port of Scripts/CI/Invoke-InputTimingProbe.ps1 and
Scripts/CI/Invoke-InputTimingMatrix.ps1; stdlib only, Linux and Windows).

    python3 -B Scripts/capsule.py input-timing-probe --target Linux [--client-fps 30] [--stalls 0 25 ...]
    python3 -B Scripts/capsule.py input-timing-matrix --target Linux [--impaired-first]
"""
from __future__ import annotations

import argparse
import json
import time
import uuid
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Callable, Sequence

from . import common
from .common import VerificationError
from .peers import Peers

# Analysis contract (Scripts/capsule/analysis.py, written by another agent; the matrix imports it lazily):
#     analyze_input_timing(report_root, ...) -> dict
# It must write <report_root>/pipeline-analysis.json (and pipeline-trials.csv), as Scripts/CI/Analyze-InputTiming.ps1
# did. The matrix reads that JSON back and applies the PowerShell acceptance checks to it.

PRODUCTION_ONLY = "This runner supports the shipping SDK timing fixture only."
TARGET_CHOICES = ["", "Windows", "Linux"]
DEFAULT_STALLS = (0, 0, 25, 50, 75, 100, 125, 150, 200, 250, 350, 0)
DENSE_STALLS = (0, 0, 25, 50, 75, 90, 100, 110, 125, 140, 150, 175, 200, 250, 350, 500, 750, 1000, 0)
IMPAIRED_STALLS = (0, 0, 50, 100, 125, 150, 250, 350, 500, 750, 1000, 0)
SCOPE = "Controlled intentional stalls in client1 only; validation of application-side input capture timing"


# --------------------------------------------------------------------------- evidence helpers

def _utc_now() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="microseconds").replace("+00:00", "Z")


def _get(value: Any, *keys: str) -> Any:
    """PowerShell-style property walk: a missing property or null anywhere along the path yields None."""
    for key in keys:
        if not isinstance(value, dict):
            return None
        value = value.get(key)
    return value


def _items(value: Any) -> list:
    """PowerShell pipeline semantics: null is no items, a scalar or object is one item, an array is its elements."""
    if value is None:
        return []
    return list(value) if isinstance(value, list) else [value]


def _sample(root: Path, role: str) -> dict | None:
    """Read-Sample: the newest <role>.json, or None while it is missing or still being written."""
    try:
        value = json.loads((root / f"{role}.json").read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return None
    return value if isinstance(value, dict) else None


def _owned_pawns(sample: dict | None, owner: str) -> int:
    return sum(1 for pawn in _items(_get(sample, "pawns"))
               if isinstance(pawn, dict) and pawn.get("mine") and pawn.get("owner") == owner)


def _write_json(path: Path, value: Any) -> None:
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def _print_table(headers: list[str], rows: list[list[Any]]) -> None:
    """Format-Table -AutoSize look: all-numeric columns right-aligned, other columns left-aligned."""
    text = [[str(value) for value in row] for row in rows]
    numeric = [all(isinstance(row[i], (int, float)) and not isinstance(row[i], bool) for row in rows)
               for i in range(len(headers))]
    widths = [max([len(headers[i])] + [len(row[i]) for row in text]) for i in range(len(headers))]

    def line(cells: list[str]) -> str:
        parts = [cell.rjust(widths[i]) if numeric[i] else cell.ljust(widths[i]) for i, cell in enumerate(cells)]
        return " ".join(parts).rstrip()

    print(line(headers))
    print(" ".join("-" * width for width in widths))
    for row in text:
        print(line(row))


# --------------------------------------------------------------------------- waiting on peers

def _assert_running(peers: Peers, root: Path) -> None:
    if any(process.poll() is not None for process in peers.procs.values()):
        raise VerificationError("Unexpected owned diagnostic process exit")
    if next(root.glob("*.error.txt"), None) is not None:
        raise VerificationError("Runtime error; inspect retained logs")


def _wait_until(peers: Peers, root: Path, condition: Callable[[], bool], description: str, seconds: float = 30) -> None:
    until = time.monotonic() + seconds
    while time.monotonic() < until:
        _assert_running(peers, root)
        if condition():
            return
        time.sleep(0.1)
    raise VerificationError(f"Timeout: {description}")


def _server_ready(root: Path) -> bool:
    sample = _sample(root, "server")
    return bool(sample and sample.get("server"))


def _attempted_at_least(root: Path, expected: float) -> bool:
    attempted = _get(_sample(root, "client1"), "load", "attempted")
    return attempted is not None and attempted >= expected


def _fixture_ready(root: Path) -> bool:
    server = _sample(root, "server")
    return (_get(server, "players") == 2 and len(_items(_get(server, "pawns"))) == 2
            and _owned_pawns(_sample(root, "client1"), "001") == 1
            and _owned_pawns(_sample(root, "client2"), "002") == 1)


def _client_fps_error(value: int) -> str:
    if value < 15:
        bound = ("less than the minimum allowed range of 15. Supply an argument that is greater than or equal to 15 "
                 "and then try the command again.")
    else:
        bound = ("greater than the maximum allowed range of 120. Supply an argument that is less than or equal to 120 "
                 "and then try the command again.")
    return f"Cannot validate argument on parameter 'ClientFps'. The {value} argument is {bound}"


# --------------------------------------------------------------------------- probe

def input_timing_probe(project: str | None = None, target: str = "", release: str = "", client_fps: int = 30,
                       latency: int = 0, jitter: int = 0, loss: int = 0, stalls: Sequence[int] = DEFAULT_STALLS,
                       production: bool = True) -> dict:
    """One controlled timing run: server + traced client1 (owner 001) + control client2 (owner 002).

    Returns {"reportRoot": <run folder>, "completed": True}. Raises VerificationError when a check fails; the
    run folder keeps result.json either way.
    """
    if not 15 <= client_fps <= 120:
        raise VerificationError(_client_fps_error(client_fps))
    project_path = common.project_root(project)
    if not project_path.exists():
        raise VerificationError(f"Cannot find path '{project}' because it does not exist.")
    if not production:
        raise VerificationError(PRODUCTION_ONLY)
    stalls = [int(stall) for stall in stalls]
    if not stalls:
        raise VerificationError("At least one stall is required; an empty pause sequence would pass without measuring.")
    resolved = common.resolve_target(target)

    root = project_path / "TestResults" / "InputFix" / "Controlled" / uuid.uuid4().hex
    # Peers checks the build with common.assert_peers and creates the run folder (root) before the endpoint check below.
    peers = Peers("input-timing-probe", project=project_path, variant="smoke", target=resolved, reports=root,
                  release=release)
    client, server = peers.manifest["client"], peers.manifest["server"]
    if (client.get("status") != "completed" or server.get("status") != "completed"
            or not client.get("smokeHooks") or not server.get("smokeHooks")
            or client.get("sourceDigest") != server.get("sourceDigest")
            or client.get("configuration") != server.get("configuration")):
        raise VerificationError("Two completed matching diagnostic endpoints required")

    peer_args = ["-job-worker-count", "1", "-capsuleLoad", "1", "-capsuleLoadMode", "burst",
                 "-capsuleClientFps", str(client_fps), "-capsuleLatency", str(latency), "-capsuleJitter", str(jitter),
                 "-capsuleLoss", str(loss), "-capsuleInputProbe", "1", "-capsuleSoakSeconds", "180",
                 "-capsuleTrace", "0"]
    failure: str | None = None
    trials: list[dict] = []
    try:
        peers.start("server", peer_args)
        _wait_until(peers, root, lambda: _server_ready(root), "server ready")
        peers.start("client1", peer_args)
        _wait_until(peers, root, lambda: _owned_pawns(_sample(root, "client1"), "001") == 1,
                    "traced client1 connected as owner 001")
        peers.start("client2", peer_args)
        _wait_until(peers, root, lambda: _owned_pawns(_sample(root, "client2"), "002") == 1,
                    "control client2 connected as owner 002")
        _wait_until(peers, root, lambda: _fixture_ready(root), "two actual owned clients with verified trace identities")
        (root / "load-start").write_text("", encoding="utf-8")
        (root / "measurement.start").write_text("", encoding="utf-8")
        time.sleep(4)
        for index, stall in enumerate(stalls, start=1):
            expected = (_get(_sample(root, "client1"), "load", "attempted") or 0) + 1
            common.write_control(root / f"client1.probe-request-{index:03d}", f"{index},{stall}")
            _wait_until(peers, root, lambda expected=expected: _attempted_at_least(root, expected),
                        f"one emitted Press for trial{index}", 12)
            time.sleep(2)
            _assert_running(peers, root)
            server_sample = _sample(root, "server")
            actor = next((a for a in _items(_get(server_sample, "combat", "actors"))
                          if isinstance(a, dict) and a.get("owner") == "001"), None)
            trials.append({
                "trial": index, "requestedStallMs": stall,
                "clientAttempted": _get(_sample(root, "client1"), "load", "attempted"),
                "serverAccepted": _get(actor, "casts"), "serverRejections": _get(actor, "rejections"),
                "serverLastFailure": _get(actor, "lastFailure"), "serverTick": _get(server_sample, "simulationTick"),
                "utc": _utc_now(),
            })
            _write_json(root / "trial-observations.json", trials)
        (root / "load-stop").write_text("", encoding="utf-8")
        time.sleep(3)
        for role in ("server", "client1", "client2"):
            _write_json(root / f"{role}-final.json", _sample(root, role))
    except Exception as exc:  # noqa: BLE001 - PowerShell catch-all: recorded in result.json, then re-raised below
        failure = f"{type(exc).__name__}: {exc}"
    finally:
        for role in ("client2", "client1", "server"):
            process = peers.procs.get(role)
            if process is not None:
                cleanup = common.stop_peer(process, root / f"{role}.quit")
                if cleanup and not failure:
                    failure = cleanup
        late = common.runtime_error(root)
        if late and not failure:
            failure = late
        if not failure:
            try:
                meta = common.read_json(root / "client1.input-probe.json")
                if _get(meta, "faults") != 0 or _get(meta, "trialCount") != len(stalls):
                    raise VerificationError("Production timing fixture fault/count mismatch")
            except Exception as exc:  # noqa: BLE001
                failure = f"{type(exc).__name__}: {exc}"
        _write_json(root / "result.json", {
            "completed": failure is None, "target": resolved, "sourceDigest": client.get("sourceDigest"),
            "configuration": client.get("configuration"), "clientFps": client_fps, "latency": latency,
            "jitter": jitter, "loss": loss, "failure": failure, "artifacts": str(root), "trials": trials,
            "scope": SCOPE,
        })
    if failure:
        raise VerificationError(f"{failure}\n{root}")
    return {"reportRoot": str(root), "completed": True}


# --------------------------------------------------------------------------- matrix

def input_timing_matrix(project: str | None = None, target: str = "", release: str = "",
                        impaired_first: bool = False, production: bool = True) -> dict:
    """Run the three timing profiles, analyse each run and check its cohort (Invoke-InputTimingMatrix.ps1).

    Writes TestResults/InputFix/matrices/<runId>.json and TestResults/InputFix/timing-matrix.json (the fixed path is
    overwritten on every run, as in the PowerShell original). Returns the receipt; on failure a FAIL receipt is
    written and VerificationError (or the underlying error) is re-raised.
    """
    from .analysis import analyze_input_timing  # lazy: analysis.py is written in parallel; contract at module top

    project_path = common.project_root(project)
    if not project_path.exists():
        raise VerificationError(f"Cannot find path '{project}' because it does not exist.")
    if not production:
        raise VerificationError(PRODUCTION_ONLY)
    resolved = common.resolve_target(target)
    release = release or common.project_release(project_path)
    source_digest = common.source_digest(project_path)
    run_id = uuid.uuid4().hex
    fixed = project_path / "TestResults" / "InputFix"
    receipt_path = fixed / "matrices" / f"{run_id}.json"
    receipt_path.parent.mkdir(parents=True, exist_ok=True)
    profiles = [
        {"fps": 30, "latency": 0, "jitter": 0, "loss": 0, "stalls": DEFAULT_STALLS},
        {"fps": 15, "latency": 0, "jitter": 0, "loss": 0, "stalls": DENSE_STALLS},
        {"fps": 60, "latency": 80, "jitter": 20, "loss": 2, "stalls": IMPAIRED_STALLS},
    ]
    if impaired_first:
        profiles = [profiles[2], profiles[0], profiles[1]]
    summary: list[dict] = []

    def save_receipt(status: str, failure: str) -> dict:
        receipt = {
            "runId": run_id, "target": resolved, "status": status, "passed": status == "PASS",
            "sourceDigest": source_digest, "expectedProfiles": len(profiles),
            "expectedTrials": sum(len(p["stalls"]) for p in profiles), "completedProfiles": len(summary),
            "profiles": list(summary), "failure": failure,
        }
        text = json.dumps(receipt, indent=2) + "\n"
        receipt_path.write_text(text, encoding="utf-8")
        (fixed / "timing-matrix.json").write_text(text, encoding="utf-8")
        return receipt

    save_receipt("INCOMPLETE", "")
    try:
        for profile in profiles:
            probe = input_timing_probe(project=str(project_path), target=resolved, release=release,
                                       client_fps=profile["fps"], latency=profile["latency"],
                                       jitter=profile["jitter"], loss=profile["loss"],
                                       stalls=profile["stalls"], production=production)
            if not isinstance(probe, dict) or not probe.get("completed") or not probe.get("reportRoot"):
                raise VerificationError("Missing exact timing-run receipt.")
            run = Path(probe["reportRoot"])
            if not run.is_dir():
                raise VerificationError("Missing timing run")
            analyze_input_timing(str(run))
            analysis = common.read_json(run / "pipeline-analysis.json")
            trials = _items(analysis.get("trials"))
            if not analysis.get("analysisCompleted") or len(trials) != len(profile["stalls"]):
                raise VerificationError("Incomplete timing analysis/cohort.")
            if analysis.get("sourceDigest") != source_digest:
                raise VerificationError("Timing matrix source identity mismatch.")
            ordered = sorted(trials, key=lambda trial: trial.get("trial"))
            for index, stall in enumerate(profile["stalls"]):
                if ordered[index].get("trial") != index + 1 or ordered[index].get("requestedStallMs") != stall:
                    raise VerificationError("Executed timing fixture does not match the requested pause sequence.")
            accepted = sum(1 for trial in trials if bool(trial.get("accepted")))
            summary.append({
                "fps": profile["fps"], "latency": profile["latency"], "jitter": profile["jitter"],
                "loss": profile["loss"], "attempted": len(trials), "accepted": accepted,
                "passed": accepted == len(trials), "artifacts": str(run), "sourceDigest": analysis.get("sourceDigest"),
            })
            save_receipt("INCOMPLETE", "")
            if accepted != len(trials):
                raise VerificationError("Candidate failed controlled acceptance; keep failure and inspect pipeline")
        if common.source_digest(project_path) != source_digest:
            raise VerificationError("Source changed during timing matrix.")
        result = save_receipt("PASS", "")
    except Exception as exc:  # noqa: BLE001 - recorded as FAIL, then re-raised like the PowerShell `throw`
        save_receipt("FAIL", str(exc))
        raise
    return result


# --------------------------------------------------------------------------- CLI

def _add_peer_options(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("--project-path", default=None, help="Unity project root (default: this checkout)")
    parser.add_argument("--target", default="", choices=TARGET_CHOICES, help="Windows or Linux (default: host platform)")
    parser.add_argument("--release", default="", help="release version (default: ControllerContract.Release)")


def register(subparsers) -> None:
    probe = subparsers.add_parser("input-timing-probe",
                                  help="Controlled client input-capture timing run (Linux or Windows)")
    _add_peer_options(probe)
    probe.add_argument("--client-fps", type=int, default=30, help="client frame rate, 15 to 120")
    probe.add_argument("--latency", type=int, default=0, help="simulated latency passed to the peers")
    probe.add_argument("--jitter", type=int, default=0, help="simulated jitter passed to the peers")
    probe.add_argument("--loss", type=int, default=0, help="simulated packet loss passed to the peers")
    probe.add_argument("--stalls", type=int, nargs="+", default=list(DEFAULT_STALLS),
                       help="client1 pauses in ms, one trial each")
    probe.add_argument("--production", action=argparse.BooleanOptionalAction, default=True,
                       help="shipping SDK fixture only (default: on)")
    probe.set_defaults(func=run, timing_command="probe")

    matrix = subparsers.add_parser("input-timing-matrix",
                                   help="Run the three timing profiles and write timing-matrix.json")
    _add_peer_options(matrix)
    matrix.add_argument("--impaired-first", action="store_true",
                        help="run the 60 fps / 80 ms / 20 ms / 2 percent profile first")
    matrix.add_argument("--production", action=argparse.BooleanOptionalAction, default=True,
                        help="shipping SDK fixture only (default: on)")
    matrix.set_defaults(func=run, timing_command="matrix")


def run(args) -> int:
    if getattr(args, "timing_command", "probe") == "matrix":
        result = input_timing_matrix(project=args.project_path, target=args.target, release=args.release,
                                     impaired_first=args.impaired_first, production=args.production)
        _print_table(["fps", "latency", "attempted", "accepted", "passed"],
                     [[p["fps"], p["latency"], p["attempted"], p["accepted"], p["passed"]] for p in result["profiles"]])
        return 0
    receipt = input_timing_probe(project=args.project_path, target=args.target, release=args.release,
                                 client_fps=args.client_fps, latency=args.latency, jitter=args.jitter, loss=args.loss,
                                 stalls=args.stalls, production=args.production)
    print(f"Completed controlled input pipeline experiment: {receipt['reportRoot']}")
    _print_table(["reportRoot", "completed"], [[receipt["reportRoot"], receipt["completed"]]])
    return 0
