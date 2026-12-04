"""Command line of the combat load run: register adds the combat-load subcommand and run executes it."""

from __future__ import annotations

import argparse
import sys
from typing import Any

from ..common import VerificationError
from .combat import combat_load
from .constants import MODES, PROFILES


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser("combat-load", help="Run one server plus separate headless clients and grade it")
    parser.add_argument("--project", default=None, help="Unity project root (default: this checkout)")
    parser.add_argument("--target", default="", choices=("", "Windows", "Linux"))
    parser.add_argument("--release", default="")
    parser.add_argument("--clients", type=int, required=True)
    parser.add_argument("--seconds", type=int, default=120)
    parser.add_argument("--fps", "--client-fps", dest="fps", type=int, default=None,
                        help="Client frame rate (default: qualification profile clientFrameRate)")
    parser.add_argument("--latency", type=int, default=0)
    parser.add_argument("--jitter", type=int, default=0)
    parser.add_argument("--loss", type=int, default=0)
    parser.add_argument("--mode", default="mixed", choices=MODES)
    parser.add_argument("--sample", "--sample-seconds", dest="sample", type=float, default=2)
    parser.add_argument("--ramp", "--ramp-seconds", dest="ramp", type=int, default=30)
    parser.add_argument("--recovery", action="store_true", help="Outage and churn run (diagnostic)")
    parser.add_argument("--skip-full-admission", action="store_true")
    parser.add_argument("--profile", type=str.capitalize, choices=PROFILES, default="Qualification")
    parser.add_argument("--variant", default="smoke")
    parser.add_argument("--server-bots", type=int, default=0, help="Unowned server-driven pawns (capacity diagnostics only)")
    parser.add_argument("--sync-probe", action="store_true", help="Collect same-host bot synchronization traces")
    parser.add_argument("--stages", default="2,8,16")
    parser.add_argument("--input-trace", action="store_true", help="Enable the O0-O9 input pipeline journal")
    parser.add_argument("--allow-unaccepted", action="store_true",
                        help="Permit unaccepted requests (diagnostic; not a qualification result)")
    parser.add_argument("--report-root", "--report-directory", dest="report_root", default=None,
                        help="New <32-hex runId> directory under TestResults/<Target>/Load-<variant>")
    parser.set_defaults(func=run)


def run(args: argparse.Namespace) -> int:
    try:
        result = combat_load(
            project=args.project, target=args.target, release=args.release, clients=args.clients,
            seconds=args.seconds, fps=args.fps, latency=args.latency, jitter=args.jitter, loss=args.loss,
            mode=args.mode, sample=args.sample, ramp=args.ramp, recovery=args.recovery,
            skip_full_admission=args.skip_full_admission, profile=args.profile, variant=args.variant,
            stages=args.stages, input_trace=args.input_trace, allow_unaccepted=args.allow_unaccepted,
            report_root=args.report_root, server_bots=args.server_bots, sync_probe=args.sync_probe)
    except VerificationError as exc:
        print(str(exc), file=sys.stderr)
        return 1
    print(f"{result['status']} {result['clients']} real clients,{result['seconds']}s,{result['mode']}; "
          f"latency/reliability evidence: {result['artifacts']}")
    return 0
