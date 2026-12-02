"""S4-a observer-overhead matrix: client frame rate x network profile x input observer off/on.

Each cell is one combat load run. Contract with the runners (other modules, imported lazily):
  load.combat_load(project=, target=, clients=, seconds=, fps=, latency=, jitter=, loss=, variant="smoke",
                   stages=, input_trace=, allow_unaccepted=True) -> dict with 'artifacts' (the run's report
      directory, named by its runId). It returns normally when actions were lost (allow_unaccepted=True), so the
      directory is harvested either way; 'status' (default PASS) and 'failure' describe a non-PASS run. The run
      directory is expected to hold metrics.json and action-reliability.json.
  analysis.analyze_input_pipeline(report_root) -> writes input-pipeline-analysis.json (with etapaDesconhecida) into
      report_root. It must run on the ORIGINAL run directory because its name must equal the runId; the cell
      directory is only a copy made afterwards.

Outputs: TestResults/S4a/<cellId>/ (copy of the run directory) and TestResults/S4a/s4a-summary.json with runs[] and
observerOverhead[] (the same keys as the PowerShell script it replaces).
"""
from __future__ import annotations

import json
import os
import shutil
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Iterable

from . import common
from .common import VerificationError

FRAME_RATES = (15, 60, 120)
CLIENTS = 2
SECONDS = 120
QUICK_SECONDS = 30
MEMORY_FLOOR_MIB = 768.0
OVERHEAD_BUDGET_PERCENT = 5.0
PROFILES = (
    {"name": "baseline", "latency": 0, "jitter": 0, "loss": 0},
    {"name": "moderate", "latency": 80, "jitter": 20, "loss": 2},
    {"name": "severe", "latency": 150, "jitter": 50, "loss": 5},
)


# --------------------------------------------------------------------------- metric extraction

def _as_float(value: Any) -> float | None:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        return None
    return float(value)


def latency_p95(reliability: dict | None) -> float | None:
    """p95 emission-to-acceptance latency; the local-to-server block is preferred when present."""
    for key in ("localEmissionToServerAcceptanceMs", "emissionToAcceptanceMs"):
        block = reliability.get(key) if reliability else None
        if isinstance(block, dict) and block:
            return _as_float(block.get("p95"))
    return None


def min_free_mib(metrics: dict | None) -> float | None:
    """minimumFreeMiB (current load runner), falling back to the older minimumFreePhysicalMiB key."""
    for key in ("minimumFreeMiB", "minimumFreePhysicalMiB"):
        value = _as_float(metrics.get(key) if metrics else None)
        if value is not None:
            return value
    return None


def server_forward_p99(metrics: dict | None) -> float | None:
    forward = metrics.get("serverForward") if metrics else None
    return _as_float(forward.get("p99")) if isinstance(forward, dict) else None


def cell_row(*, cell_id: str, fps: int, network: dict, trace: bool, errors: list[str], metrics: dict | None,
             reliability: dict | None, pipeline: dict | None) -> dict:
    free = min_free_mib(metrics)
    return {
        "cellId": cell_id,
        "fps": fps,
        "network": network["name"],
        "latencyMs": network["latency"],
        "jitterMs": network["jitter"],
        "lossPercent": network["loss"],
        "inputTrace": trace,
        "passed": not errors,
        "error": "; ".join(errors),
        "cpuMeanPercent": _as_float(metrics.get("machineCpuPercentMean") if metrics else None),
        "minimumFreePhysicalMiB": free,
        "memoryFloor768Ok": free is not None and free >= MEMORY_FLOOR_MIB,
        "serverForwardP99Ms": server_forward_p99(metrics),
        "emissionToAcceptanceP95Ms": latency_p95(reliability),
        "attemptedUnique": reliability.get("attemptedUnique") if reliability else None,
        "acceptedUnique": reliability.get("acceptedUnique") if reliability else None,
        "etapaDesconhecida": pipeline.get("etapaDesconhecida") if pipeline else None,
    }


# --------------------------------------------------------------------------- observer overhead

def overhead_check(fps: int, network: str, off: dict | None, on: dict | None) -> dict | None:
    """Observer cost for one (fps, network) pair; None when the observer-off CPU baseline cannot support a ratio."""
    if not off or not on:
        return None
    off_cpu, on_cpu = off.get("cpuMeanPercent"), on.get("cpuMeanPercent")
    if off_cpu is None or on_cpu is None or off_cpu <= 0:
        return None
    cpu_delta = (on_cpu - off_cpu) / off_cpu * 100.0
    off_p95, on_p95 = off.get("emissionToAcceptanceP95Ms"), on.get("emissionToAcceptanceP95Ms")
    if off_p95 and off_p95 > 0 and on_p95 is not None:
        latency_delta = (on_p95 - off_p95) / off_p95 * 100.0
    else:
        latency_delta = 0.0
    return {
        "fps": fps,
        "network": network,
        "cpuDeltaPercent": round(cpu_delta, 2),
        "latencyP95DeltaPercent": round(latency_delta, 2),
        "withinFivePercentBudget": cpu_delta <= OVERHEAD_BUDGET_PERCENT and latency_delta <= OVERHEAD_BUDGET_PERCENT,
    }


def observer_overhead(rows: Iterable[dict]) -> list[dict]:
    """Pair observer-off and observer-on rows per (fps, network), in matrix order, and compare them."""
    pairs: dict[tuple[int, str], dict[bool, dict]] = {}
    for row in rows:
        pairs.setdefault((row["fps"], row["network"]), {})[bool(row["inputTrace"])] = row
    checks: list[dict] = []
    for (fps, network), pair in pairs.items():
        check = overhead_check(fps, network, pair.get(False), pair.get(True))
        if check is not None:
            checks.append(check)
    return checks


def build_summary(*, release: str, target: str, clients: int, seconds: int, rows: list[dict]) -> dict:
    return {
        "experiment": "S4-a",
        "release": release,
        "target": target,
        "utc": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.%fZ"),
        "clients": clients,
        "seconds": seconds,
        "runs": rows,
        "observerOverhead": observer_overhead(rows),
    }


# --------------------------------------------------------------------------- one cell

def _optional_json(path: Path, errors: list[str]) -> dict | None:
    if not path.is_file():
        return None
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as exc:
        errors.append(f"unreadable {path.name}: {exc}")
        return None
    return value if isinstance(value, dict) else None


def run_cell(*, project: Path, target: str, cell_id: str, fps: int, network: dict, trace: bool, clients: int,
             seconds: int, out_root: Path, load_runner: Any, analysis_runner: Any) -> dict:
    """Run one load cell, analyse its original run directory, harvest it into the cell directory, return the row."""
    errors: list[str] = []
    cell_dir = out_root / cell_id
    cell_dir.mkdir(parents=True, exist_ok=True)
    run_dir: Path | None = None
    try:
        result = load_runner.combat_load(
            project=project, target=target, clients=clients, seconds=seconds, fps=fps,
            latency=network["latency"], jitter=network["jitter"], loss=network["loss"], variant="smoke",
            stages=clients, input_trace=trace, allow_unaccepted=True)
        if not isinstance(result, dict) or not result.get("artifacts"):
            raise VerificationError("load.combat_load returned no artifacts directory")
        run_dir = Path(result["artifacts"])
        status = str(result.get("status") or "PASS")
        if status != "PASS":
            detail = f": {result['failure']}" if result.get("failure") else ""
            errors.append(f"load status {status}{detail}")
    except Exception as exc:  # the cell is recorded as failed and the matrix keeps going
        errors.append(f"{type(exc).__name__}: {exc}")
        # A failed load run still wrote evidence: lost actions are what S4-a measures.
        produced = getattr(exc, "result", None)
        if isinstance(produced, dict) and produced.get("artifacts"):
            run_dir = Path(produced["artifacts"])

    if run_dir is not None and trace:
        try:
            # Original directory on purpose: analysis checks that its name equals the runId.
            analysis_runner.analyze_input_pipeline(run_dir)
        except Exception as exc:
            errors.append(f"input pipeline analysis: {type(exc).__name__}: {exc}")

    if run_dir is not None:
        if run_dir.is_dir():
            try:
                shutil.copytree(run_dir, cell_dir, dirs_exist_ok=True)
            except OSError as exc:
                errors.append(f"harvest failed: {exc}")
        else:
            errors.append(f"artifacts directory missing: {run_dir}")

    metrics = _optional_json(cell_dir / "metrics.json", errors)
    reliability = _optional_json(cell_dir / "action-reliability.json", errors)
    pipeline = _optional_json(cell_dir / "input-pipeline-analysis.json", errors) if trace else None
    return cell_row(cell_id=cell_id, fps=fps, network=network, trace=trace, errors=errors, metrics=metrics,
                    reliability=reliability, pipeline=pipeline)


# --------------------------------------------------------------------------- matrix

def _out_root(root: Path, output_directory: str | os.PathLike[str] | None) -> Path:
    return Path(output_directory).resolve() if output_directory else root / "TestResults" / "S4a"


def run_matrix(project: str | os.PathLike[str] | None = None, target: str = "",
               client_frame_rates: Iterable[int] = FRAME_RATES, clients: int = CLIENTS, seconds: int = SECONDS,
               quick: bool = False, output_directory: str | os.PathLike[str] | None = None, *,
               load_runner: Any = None, analysis_runner: Any = None) -> dict:
    """Run every (frame rate, profile, observer off/on) cell and write s4a-summary.json; returns the summary.

    load_runner / analysis_runner default to the capsule.load and capsule.analysis modules (imported here, so the
    summary math can be used without them); tests pass stand-ins.
    """
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    release = common.project_release(root)
    if load_runner is None:
        try:
            from . import load as load_runner
        except ImportError as exc:
            raise VerificationError(f"S4-a needs the combat load runner (capsule/load.py): {exc}") from exc
    if analysis_runner is None:
        try:
            from . import analysis as analysis_runner
        except ImportError as exc:
            raise VerificationError(f"S4-a needs the input pipeline analysis (capsule/analysis.py): {exc}") from exc
    out_root = _out_root(root, output_directory)
    out_root.mkdir(parents=True, exist_ok=True)
    if quick:
        seconds = QUICK_SECONDS

    rows: list[dict] = []
    for fps in client_frame_rates:
        for network in PROFILES:
            for trace in (False, True):
                cell_id = f"fps{fps}-{network['name']}-{'obs-on' if trace else 'obs-off'}"
                print(f"=== S4-a Cell: {cell_id} (target={resolved}, clients={clients}, seconds={seconds}) ===",
                      flush=True)
                rows.append(run_cell(project=root, target=resolved, cell_id=cell_id, fps=fps, network=network,
                                     trace=trace, clients=clients, seconds=seconds, out_root=out_root,
                                     load_runner=load_runner, analysis_runner=analysis_runner))
    summary = build_summary(release=release, target=resolved, clients=clients, seconds=seconds, rows=rows)
    (out_root / "s4a-summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    return summary


def _frame_rates(values: Any) -> tuple[int, ...]:
    """Accept '15,60,120' or ['15', '60', '120'] (or a mix)."""
    if isinstance(values, str):
        values = [values]
    rates: list[int] = []
    for value in values:
        for part in str(value).split(","):
            part = part.strip()
            if not part:
                continue
            try:
                rate = int(part)
            except ValueError:
                raise VerificationError(f"Invalid client frame rate: {part}") from None
            if rate <= 0:
                raise VerificationError(f"Client frame rate must be positive: {rate}")
            rates.append(rate)
    if not rates:
        raise VerificationError("No client frame rates given.")
    return tuple(rates)


def register(subparsers) -> None:
    parser = subparsers.add_parser("s4a", help="S4-a observer-overhead matrix (frame rate x network x observer off/on)")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.add_argument("--client-frame-rates", nargs="+", default="15,60,120",
                        help="Client frame rates, space or comma separated (default: 15,60,120)")
    parser.add_argument("--clients", type=int, default=CLIENTS)
    parser.add_argument("--seconds", type=int, default=SECONDS)
    parser.add_argument("--quick", action="store_true", help=f"Run {QUICK_SECONDS} seconds per cell")
    parser.add_argument("--output-directory", default="")
    parser.set_defaults(func=run)


def run(args) -> int:
    summary = run_matrix(project=args.project_path, target=args.target,
                         client_frame_rates=_frame_rates(args.client_frame_rates), clients=args.clients,
                         seconds=args.seconds, quick=args.quick, output_directory=args.output_directory or None)
    out = _out_root(common.project_root(args.project_path), args.output_directory or None) / "s4a-summary.json"
    failed = [row["cellId"] for row in summary["runs"] if not row["passed"]]
    print(f"S4-a summary written to {out} ({len(failed)} of {len(summary['runs'])} cells failed)")
    return 0
