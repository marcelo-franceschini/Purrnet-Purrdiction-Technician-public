"""Keep ProjectSettings bundleVersion equal to the release version tracked by Release Please.

Release Please updates ControllerContract.Release (it has a marker) and the manifest, but Unity strips comments from
ProjectSettings.asset on every save, so the asset cannot carry a marker. This command closes that gap.
"""
from __future__ import annotations

import json
import re
from pathlib import Path

from .common import VerificationError, project_root

BUNDLE_VERSION = re.compile(r"^(\s*bundleVersion:\s*)([^\s#\r\n]+)", re.MULTILINE)
SEMVER = re.compile(r"\d+\.\d+\.\d+")


def sync(project: str | Path | None = None, check_only: bool = False) -> dict:
    root = project_root(project)
    manifest = json.loads((root / ".release-please-manifest.json").read_text(encoding="utf-8-sig"))
    version = str(manifest.get(".", ""))
    if not SEMVER.fullmatch(version):
        raise VerificationError(f"Invalid SemVer in .release-please-manifest.json: {version}")
    settings = root / "ProjectSettings" / "ProjectSettings.asset"
    text = settings.read_text(encoding="utf-8")
    match = BUNDLE_VERSION.search(text)
    if not match:
        raise VerificationError("Missing bundleVersion in ProjectSettings/ProjectSettings.asset.")
    current = match.group(2)
    result = {"version": version, "previous": current, "changed": current != version}
    if current != version:
        if check_only:
            raise VerificationError(f"bundleVersion {current} differs from the release version {version}.")
        settings.write_text(BUNDLE_VERSION.sub(lambda m: m.group(1) + version, text, count=1), encoding="utf-8", newline="")
    return result


def register(subparsers) -> None:
    parser = subparsers.add_parser("sync-version", help="Set ProjectSettings bundleVersion to the Release Please version")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--check", action="store_true", help="fail instead of writing when they differ")
    parser.set_defaults(func=run)


def run(args) -> int:
    print(json.dumps(sync(args.project_path, args.check)))
    return 0
