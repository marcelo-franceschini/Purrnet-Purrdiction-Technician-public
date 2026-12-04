"""Run diagnostic capacity stages with real clients and server-driven bots."""
from __future__ import annotations

import argparse
import json
import uuid
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from .common import VerificationError, project_root
from .load.combat import combat_load
from .sync_delay import fit, read_trace


def run(args: argparse.Namespace) -> int:
    root = project_root(args.project_path)
    try:
        totals = [int(value.strip()) for value in args.totals.split(",")]
    except ValueError as error:
        raise VerificationError("Totals must be comma-separated integers.") from error
    if not 2 <= args.clients <= 30 or not totals or any(t < args.clients or t > 100 for t in totals):
        raise VerificationError("Use 2..30 clients and totals between the client count and 100.")
    if totals != sorted(set(totals)):
        raise VerificationError("Totals must be distinct and in increasing order.")
    run_id = uuid.uuid4().hex
    directory = root / "TestResults" / "Linux" / "CapacityRamp" / run_id
    directory.mkdir(parents=True)
    report: dict[str, Any] = {"runId": run_id, "utc": datetime.now(UTC).isoformat(), "qualification": False,
                              "realClients": args.clients, "stages": [], "status": "INCOMPLETE"}
    try:
        for total in totals:
            bots = total - args.clients
            try:
                result = combat_load(project=root, target="Linux", clients=args.clients, seconds=args.seconds,
                                     variant="capacity", profile="Diagnostic", skip_full_admission=True,
                                     server_bots=bots, sync_probe=bots > 0, stages=str(args.clients))
            except VerificationError as error:
                result = getattr(error, "result", None)
                report["stages"].append({"total": total, "serverBots": bots, "status": "FAIL",
                                         "error": str(error), "result": result})
                raise
            stage: dict[str, Any] = {"total": total, "serverBots": bots, "status": result["status"],
                                     "artifacts": result["artifacts"]}
            report["stages"].append(stage)
            if bots:
                trace_dir = Path(result["artifacts"])
                stage["syncDelay"] = fit(read_trace(trace_dir / "server.sync-trace.csv"),
                                         read_trace(trace_dir / "client1.sync-trace.csv"))
        report["status"] = "DIAGNOSTIC"
        return 0
    except Exception as error:
        report["error"] = str(error)
        raise
    finally:
        (directory / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        print(f"Capacity ramp report: {directory}")


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser("capacity-ramp", help="Run diagnostic stages using real clients and server bots")
    parser.add_argument("--project-path", type=Path)
    parser.add_argument("--clients", type=int, required=True)
    parser.add_argument("--totals", required=True, help="Increasing comma-separated total pawn counts")
    parser.add_argument("--seconds", type=int, default=120)
    parser.set_defaults(func=run)
