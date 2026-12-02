"""Golden master of the deterministic simulation core: compare (default) or regenerate (--update).

Run it from the unchanged code before a refactor, then after every refactoring step. See
Assets/Game/Editor/GoldenMasterChecks.cs for what is recorded.
"""
from __future__ import annotations

import json
import os
import subprocess
from pathlib import Path

from . import common, environment
from .common import VerificationError

GOLDEN = Path("Scripts/golden/golden-master.json")
ACTUAL = Path("TestResults/golden-actual.json")


def _read(path: Path) -> dict[str, str]:
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    return dict(zip(data["keys"], data["values"]))


def run_golden(project: Path | None = None, update: bool = False, editor_path: str = "", target: str = "") -> dict:
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    editor = environment.check(root, editor_path, resolved)["editorPath"]
    (root / "TestResults").mkdir(exist_ok=True)
    before = _read(root / GOLDEN) if (root / GOLDEN).is_file() else {}
    log = root / "TestResults" / "golden.log"
    env = dict(os.environ)
    if update:
        env["CAPSULE_GOLDEN_UPDATE"] = "1"
    done = subprocess.run([editor, "-batchmode", "-quit", "-projectPath", str(root), "-executeMethod", "ControllerBuild.RunGoldenBatch",
                           "-logFile", str(log)], env=env)
    actual = _read(root / ACTUAL) if (root / ACTUAL).is_file() else {}
    changed = sorted(k for k in set(before) | set(actual) if before.get(k) != actual.get(k))
    result = {"update": update, "entries": len(actual), "changed": changed, "unityExit": done.returncode}
    if update:
        if done.returncode != 0:
            raise VerificationError(f"Unity failed while regenerating the golden master (exit {done.returncode}); see {log}")
        return result
    if done.returncode != 0 or changed:
        raise VerificationError(f"Golden master differs in {len(changed)} entr{'y' if len(changed) == 1 else 'ies'}: {', '.join(changed[:8])}"
                                f" (Unity exit {done.returncode}; see {log}). If the change is intended, run `golden --update` and review the diff.")
    return result


def register(subparsers) -> None:
    parser = subparsers.add_parser("golden", help="Compare or regenerate the deterministic simulation golden master")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--editor-path", default="")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.add_argument("--update", action="store_true", help="regenerate Scripts/golden/golden-master.json (review the diff!)")
    parser.set_defaults(func=run)


def run(args) -> int:
    result = run_golden(args.project_path, args.update, args.editor_path, args.target)
    print(json.dumps(result, indent=2))
    return 0
