"""Independent verification checkout at an exact Git revision.

Port of Scripts/CI/New-VerificationCheckout.ps1 (PowerShell is being retired; the .ps1 stays until cutover).
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
from pathlib import Path
from typing import Any

from .common import VerificationError, is_windows

MAX_WINDOWS_PATH = 97
# PowerShell -match and -ne are case-insensitive, so a revision in either hex case is accepted, as before.
_REVISION = re.compile(r"[a-fA-F0-9]{40}")


def _git(*args: str, env: dict[str, str] | None = None) -> subprocess.CompletedProcess:
    # stderr is inherited so git's own diagnostics reach the console, as they did under PowerShell.
    try:
        return subprocess.run(["git", *args], env=env, stdout=subprocess.PIPE, encoding="utf-8", errors="replace", check=False)
    except FileNotFoundError:
        raise VerificationError("git was not found on PATH.") from None


def new_checkout(source: Path, destination: Path, revision: str) -> dict[str, Any]:
    """Clone `source` into the new directory `destination` (shared objects, no checkout) and detach it at `revision`."""
    if not os.path.exists(source):
        raise VerificationError(f"Cannot find path '{os.fspath(source)}' because it does not exist.")
    source = Path(os.path.abspath(source))
    destination = Path(os.path.abspath(destination))
    if (is_windows() and len(str(destination)) > MAX_WINDOWS_PATH) or os.path.lexists(destination):
        raise VerificationError("Verification requires a new checkout path (at most 97 characters on Windows); "
                                "existing attempts are preserved.")
    if not _REVISION.fullmatch(revision):
        raise VerificationError("An exact Git revision is required.")
    head = _git("-C", str(source), "rev-parse", "HEAD")
    if head.returncode != 0 or head.stdout.strip().lower() != revision.lower():
        raise VerificationError("Source checkout does not match the requested revision.")
    status = _git("-C", str(source), "status", "--porcelain")
    if status.returncode != 0 or status.stdout.strip():
        raise VerificationError("Source checkout must be clean before preparing verification.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    lfs_skip = {**os.environ, "GIT_LFS_SKIP_SMUDGE": "1"}
    if _git("clone", "--shared", "--no-checkout", "--quiet", str(source), str(destination), env=lfs_skip).returncode != 0:
        raise VerificationError("Cannot create the independent verification checkout.")
    if is_windows() and _git("-C", str(destination), "config", "core.longpaths", "true", env=lfs_skip).returncode != 0:
        raise VerificationError("Cannot configure verification checkout paths.")
    if _git("-C", str(destination), "checkout", "--detach", "--quiet", revision, env=lfs_skip).returncode != 0:
        raise VerificationError("Cannot check out the exact verification revision.")
    return {"projectPath": str(destination), "sourceCommit": revision, "libraryInherited": False, "buildsInherited": False}


def register(subparsers) -> None:
    parser = subparsers.add_parser("checkout", help="Create an independent verification checkout at an exact revision")
    parser.add_argument("--source-path", type=Path, required=True,
                        help="Clean Git checkout to clone; its HEAD must equal --revision")
    parser.add_argument("--destination-path", type=Path, required=True, help="New checkout directory (must not exist)")
    parser.add_argument("--revision", required=True, help="Exact 40-character Git commit")
    parser.set_defaults(func=run)


def run(args: argparse.Namespace) -> int:
    print(json.dumps(new_checkout(args.source_path, args.destination_path, args.revision), indent=2))
    return 0
