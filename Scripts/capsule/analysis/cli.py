"""Command line of the input analysis: register adds the analysis subcommands and run executes them."""

from __future__ import annotations

import argparse
from collections.abc import Sequence
from typing import Any

from ..common import VerificationError
from .constants import PIPELINE_OUTPUT, PROFILES
from .evidence import _csv_text, _root
from .pipeline import analyze_input_pipeline
from .reliability import _canonical_profile, measure_load_reliability
from .timing import analyze_input_timing

# --------------------------------------------------------------------------- command line

def run(args: argparse.Namespace) -> int:
    if args.analysis == "timing":
        result = analyze_input_timing(args.report_root)
        _print_trials(result["trials"])
    elif args.analysis == "pipeline":
        result = analyze_input_pipeline(args.report_root)
        output = _root(args.report_root) / PIPELINE_OUTPUT
        print(f"Analyzed pipeline cohort: {result['cohort']} requests; retained per-identity stage coverage: {output}")
    else:
        result = measure_load_reliability(args.report_root, allow_unaccepted=args.allow_unaccepted, profile=args.profile)
        print(f"{result['status']} unique request/acceptance identities: {result['acceptedUnique']}/{result['attemptedUnique']}")
    return 0


def _print_trials(rows: Sequence[dict[str, Any]]) -> None:
    """The console table Analyze-InputTiming.ps1 prints after writing its files."""
    columns = ("trial", "requestedStallMs", "sanitizerReceipts", "accepted", "captureToAcceptanceMs")
    table = [[_csv_text(row[name]) for name in columns] for row in rows]
    widths = [max([len(name)] + [len(line[index]) for line in table]) for index, name in enumerate(columns)]
    print("  ".join(name.ljust(width) for name, width in zip(columns, widths, strict=True)).rstrip())
    for line in table:
        print("  ".join(text.ljust(width) for text, width in zip(line, widths, strict=True)).rstrip())


def _profile_argument(text: str) -> str:
    try:
        _canonical_profile(text)
    except VerificationError:
        raise argparse.ArgumentTypeError(f"invalid choice: {text!r} (choose from {', '.join(PROFILES)})") from None
    return text


def register(subparsers: Any) -> None:
    timing = subparsers.add_parser("analyze-timing", help="Analyze input timing probe evidence.")
    timing.add_argument("--report-root", required=True, help="Directory holding the timing probe evidence.")
    timing.set_defaults(func=run, analysis="timing")

    pipeline = subparsers.add_parser("analyze-pipeline", help="Analyze the input pipeline journals of a load run.")
    pipeline.add_argument("--report-root", required=True, help="Directory holding the load run evidence.")
    pipeline.set_defaults(func=run, analysis="pipeline")

    reliability = subparsers.add_parser("measure-reliability", help="Measure action acceptance reliability and latency.")
    reliability.add_argument("--report-root", required=True, help="Directory holding the load run evidence.")
    reliability.add_argument("--allow-unaccepted", action="store_true",
                             help="Report unaccepted requests without failing the qualification rule.")
    reliability.add_argument("--profile", type=_profile_argument, default="Qualification",
                             help="Qualification (default) or Diagnostic.")
    reliability.set_defaults(func=run, analysis="reliability")
