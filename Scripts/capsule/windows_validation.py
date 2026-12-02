"""One command that runs every Windows-only validation and writes a single receipt to send back.

    python Scripts\\capsule.py windows-validation                   # full: Unity builds + smokes + packages
    python Scripts\\capsule.py windows-validation --dist C:\\dl      # no Unity: only the downloaded release packages
"""
from __future__ import annotations

import json
import platform
import subprocess
import sys
import time
import traceback
import uuid
from datetime import datetime, timezone
from pathlib import Path
from typing import Callable

from . import common
from .common import VerificationError


def _run_step(results: list[dict], name: str, action: Callable[[], object]) -> bool:
    print(f"\n=== {name}")
    started = time.time()
    try:
        detail = action()
        results.append({"step": name, "status": "PASS", "seconds": round(time.time() - started, 1), "detail": detail})
        print(f"PASS {name}")
        return True
    except Exception as exc:  # noqa: BLE001 - every failure must be recorded, never hide the rest
        results.append({"step": name, "status": "FAIL", "seconds": round(time.time() - started, 1),
                        "error": f"{type(exc).__name__}: {exc}", "trace": traceback.format_exc(limit=6)})
        print(f"FAIL {name}: {exc}")
        return False


def _skip(results: list[dict], name: str, reason: str) -> None:
    results.append({"step": name, "status": "SKIPPED", "reason": reason})
    print(f"SKIPPED {name}: {reason}")


def validate(project: Path | None = None, dist: str = "", editor_path: str = "", skip_unity: bool = False,
             require_windows: bool = True) -> dict:
    root = common.project_root(project)
    if require_windows and not common.is_windows():
        raise VerificationError("windows-validation must run on a Windows host (use --allow-non-windows only to rehearse the steps).")
    from . import environment, package_smoke, packaging, release_assemblies, repo_checks, verification
    results: list[dict] = []
    run_id = uuid.uuid4().hex
    out = root / "TestResults" / "WindowsValidation"
    out.mkdir(parents=True, exist_ok=True)
    receipt = out / f"{run_id}.json"
    commit = subprocess.run(["git", "-C", str(root), "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()

    _run_step(results, "repository checks", lambda: repo_checks.check(root))
    _run_step(results, "tool tests", lambda: verification.run_tool_tests(root))
    dist_dir = Path(dist) if dist else root / "Dist"

    unity_ready = False
    if skip_unity or dist:
        _skip(results, "unity environment", "--dist or --skip-unity given")
    else:
        unity_ready = _run_step(results, "unity environment (Windows target)", lambda: environment.check(root, editor_path, "Windows"))

    if unity_ready:
        _run_step(results, "unity regression, Windows builds, assemblies and smokes",
                  lambda: {k: v for k, v in verification.verify(root, editor_path, "Windows").items() if k in ("status", "scope", "suites")})
        _run_step(results, "package Windows zips", lambda: [str(p) for p in packaging.package(root, "Windows", dist_dir)])
    else:
        _skip(results, "unity regression and builds", "no Unity: validating packages only")
        _skip(results, "package Windows zips", "no Unity: using the packages already present")

    if any(dist_dir.glob("CapsuleLab-win64-*-v*.zip")):
        _run_step(results, "release package smoke (server + client, token, shutdown)",
                  lambda: package_smoke.package_smoke(str(dist_dir), "Windows", None, root))
    else:
        _skip(results, "release package smoke", f"no CapsuleLab-win64-*.zip in {dist_dir}")

    failed = [r for r in results if r["status"] == "FAIL"]
    data = {"runId": run_id, "utc": datetime.now(timezone.utc).isoformat(), "host": platform.platform(), "python": platform.python_version(),
            "sourceCommit": commit, "passed": not failed, "steps": results,
            "note": "Send this file back. Windows<->Linux over two networks and the visual UI check are still manual."}
    receipt.write_text(json.dumps(data, indent=2), encoding="utf-8")
    print(f"\n{'PASS' if not failed else 'FAIL'}: {len(results) - len(failed)}/{len(results)} steps ok. Receipt: {receipt}")
    return data


def register(subparsers) -> None:
    parser = subparsers.add_parser("windows-validation", help="Run every Windows-only validation and write one receipt")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--dist", default="", help="folder with downloaded CapsuleLab-win64-*.zip (skips Unity)")
    parser.add_argument("--editor-path", default="")
    parser.add_argument("--skip-unity", action="store_true")
    parser.add_argument("--allow-non-windows", action="store_true", help="rehearse the steps on another OS")
    parser.set_defaults(func=run)


def run(args) -> int:
    data = validate(args.project_path, args.dist, args.editor_path, args.skip_unity, not args.allow_non_windows)
    return 0 if data["passed"] else 1
