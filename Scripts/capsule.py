#!/usr/bin/env python3
"""Single entry point for every repository tool: `python3 -B Scripts/capsule.py <command> --help`."""
from __future__ import annotations

import argparse
import importlib
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

# Command modules; each exposes register(subparsers) that adds its subcommand(s).
MODULES = (
    "repo_checks", "environment", "verification", "release_assemblies", "smoke", "authority_smoke", "input_timing",
    "load", "analysis", "qualification", "packaging", "package_smoke", "s4a", "checkout", "governance", "launch",
    "windows_validation", "sync_version", "sync_delay", "capacity_ramp", "bot", "editor_probe", "golden", "lint", "drift",
)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(prog="capsule", description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    for name in MODULES:
        try:
            module = importlib.import_module(f"capsule.{name}")
        except ModuleNotFoundError as exc:
            if exc.name == f"capsule.{name}":
                continue  # command not available in this checkout
            raise
        module.register(sub)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = build_parser().parse_args(argv)
    try:
        return int(args.func(args) or 0)
    except Exception as exc:
        print(f"FAIL {type(exc).__name__}: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
