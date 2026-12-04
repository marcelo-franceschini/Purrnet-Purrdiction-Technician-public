"""Golden master of the deterministic simulation core: compare (default) or regenerate (--update).

Run it from the unchanged code before a refactor, then after every refactoring step. See
Assets/Game/Editor/GoldenMasterChecks.cs for what is recorded.
"""
from __future__ import annotations

import json
import subprocess
from pathlib import Path

from . import common, environment
from .common import VerificationError

GOLDEN = Path("Scripts/golden/golden-master.json")
ACTUAL = Path("TestResults/golden-actual.json")
COMBAT_WORLD_GOLDEN = Path("Scripts/golden/combat-world-golden.json")
COMBAT_WORLD_ACTUAL = Path("TestResults/combat-world-golden-actual.json")
# Each golden file is written by the same Unity run, next to its actual values.
FILES = ((GOLDEN, ACTUAL), (COMBAT_WORLD_GOLDEN, COMBAT_WORLD_ACTUAL))


def _read(path: Path) -> dict[str, str]:
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    return dict(zip(data["keys"], data["values"], strict=True))


def run_golden(project: Path | None = None, update: bool = False, editor_path: str = "", target: str = "") -> dict:
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    editor = environment.check(root, editor_path, resolved)["editorPath"]
    (root / "TestResults").mkdir(exist_ok=True)
    before = {golden: _read(root / golden) if (root / golden).is_file() else {} for golden, _ in FILES}
    log = root / "TestResults" / "golden.log"
    arguments = [editor, "-batchmode", "-quit", "-projectPath", str(root), "-executeMethod", "ControllerBuild.RunGoldenBatch", "-logFile", str(log)]
    if update:
        arguments.append("-capsuleGoldenUpdate")
    done = subprocess.run(arguments)
    changed, entries = [], 0
    for golden, actual in FILES:
        now = _read(root / actual) if (root / actual).is_file() else {}
        entries += len(now)
        changed += [k for k in set(before[golden]) | set(now) if before[golden].get(k) != now.get(k)]
    changed = sorted(changed)
    result = {"update": update, "entries": entries, "changed": changed, "unityExit": done.returncode}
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
    parser.add_argument("--update", action="store_true", help="regenerate Scripts/golden/golden-master.json and combat-world-golden.json (review the diff!)")
    parser.set_defaults(func=run)


def run(args) -> int:
    result = run_golden(args.project_path, args.update, args.editor_path, args.target)
    print(json.dumps(result, indent=2))
    return 0
