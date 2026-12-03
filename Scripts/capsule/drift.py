"""Report how far the pinned PurrNet revision is behind upstream. A warning, never a failure.

The pin lives in Packages/manifest.json as a git URL whose fragment is a full commit SHA. The comparison asks the GitHub
compare API through the gh CLI (GH_TOKEN in CI). When upstream cannot be reached the result is a warning too, so a
scheduled check never turns the repository red by itself. A pin that is not a full SHA is an error: drift cannot be
measured for it.
"""
from __future__ import annotations

import json
import os
import re
import subprocess
from collections.abc import Callable
from pathlib import Path

from .common import VerificationError, project_root

UPSTREAM = "PurrNet/PurrNet"
PACKAGE = "dev.purrnet.purrnet"
PIN = re.compile(r"#([0-9a-f]{40})$")

Runner = Callable[[list[str]], subprocess.CompletedProcess]


def gh(args: list[str]) -> subprocess.CompletedProcess:
    return subprocess.run(["gh", *args], capture_output=True, text=True, check=False)


def pinned_revision(manifest: Path) -> str:
    dependencies = json.loads(manifest.read_text(encoding="utf-8")).get("dependencies", {})
    source = dependencies.get(PACKAGE)
    if not isinstance(source, str):
        raise VerificationError(f"{PACKAGE} is not listed in {manifest}.")
    match = PIN.search(source)
    if not match:
        raise VerificationError(f"{PACKAGE} is not pinned to a full commit SHA: {source}")
    return match.group(1)


def upstream_drift(pinned: str, run: Runner = gh) -> dict:
    """Commits on upstream's default branch that the pinned revision does not have."""
    branch_lookup = run(["api", f"repos/{UPSTREAM}", "--jq", ".default_branch"])
    if branch_lookup.returncode != 0:
        return {"status": "unavailable", "detail": branch_lookup.stderr.strip()}
    branch = branch_lookup.stdout.strip()
    compare = run(["api", f"repos/{UPSTREAM}/compare/{pinned}...{branch}", "--jq", "{ahead_by: .ahead_by}"])
    if compare.returncode != 0:
        return {"status": "unavailable", "detail": compare.stderr.strip()}
    behind = int(json.loads(compare.stdout)["ahead_by"])
    return {"status": "behind" if behind else "current", "branch": branch, "commitsBehind": behind}


def write_summary(result: dict, path: str) -> None:
    rows = [
        "| Pinned revision | Upstream branch | Commits behind | Status |",
        "| --- | --- | --- | --- |",
        f"| `{result['pinned']}` | {result.get('branch', '-')} | {result.get('commitsBehind', '-')} | {result['status']} |",
    ]
    with open(path, "a", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(rows) + "\n")


def check(project: str | Path | None = None, run: Runner = gh) -> dict:
    root = project_root(project)
    result = {"pinned": pinned_revision(root / "Packages" / "manifest.json")}
    result.update(upstream_drift(result["pinned"], run))
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        write_summary(result, summary)
    return result


def run(args) -> int:
    result = check(args.project_path)
    if result["status"] == "current":
        print(f"PASS PurrNet pin {result['pinned']} is the head of {result['branch']}.")
    elif result["status"] == "behind":
        print(f"WARN PurrNet pin {result['pinned']} is {result['commitsBehind']} commit(s) behind {result['branch']}.")
    else:
        print(f"WARN PurrNet upstream could not be compared: {result.get('detail', 'no detail')}")
    print(json.dumps(result, sort_keys=True))
    return 0


def register(subparsers) -> None:
    parser = subparsers.add_parser("purrnet-drift", help="Warn when the pinned PurrNet revision is behind upstream")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run)
