"""Release packaging: Windows .zip and Linux .tar.gz/.AppImage (stdlib only, Python 3.10+).

Replaces Scripts/CI/Package-Builds.ps1 and Scripts/Linux/package-appimage.sh.
"""
from __future__ import annotations

import argparse
import contextlib
import os
import re
import shutil
import stat
import subprocess
import sys
import tarfile
import uuid
import zipfile
from collections.abc import Iterator
from pathlib import Path
from typing import Any

from capsule.common import (
    VerificationError,
    assert_artifact,
    build_root,
    is_windows,
    project_release,
    project_root,
    resolve_target,
)

KINDS = ("client", "server")

# The Windows launchers use CRLF line endings; the Linux launchers use LF.
START_CLIENT_BAT = b'@echo off\r\nsetlocal\r\n"%~dp0CapsuleLab.exe" -screen-fullscreen 0 %*\r\n'
START_SERVER_BAT = b'@echo off\r\nsetlocal\r\n"%~dp0CapsuleLab.exe" -batchmode -nographics -server %*\r\n'

_CLIENT_WINDOW_ARGS = b"""choose_window_backend() {
    local socket=${WAYLAND_DISPLAY:-} arg
    [[ ${XDG_SESSION_TYPE:-} == wayland && -n $socket ]] || return 0
    if [[ $socket != /* ]]; then
        [[ -n ${XDG_RUNTIME_DIR:-} ]] || return 0
        socket="$XDG_RUNTIME_DIR/$socket"
    fi
    [[ -S $socket ]] || return 0
    for arg in "$@"; do
        case "$arg" in
            -batchmode|-nographics|-force-wayland) return 0 ;;
        esac
    done
    window_args=(-force-wayland)
}
window_args=()
choose_window_backend "$@"
"""

START_CLIENT_SH = b"""#!/usr/bin/env bash
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
""" + _CLIENT_WINDOW_ARGS + b"""exec "$HERE/CapsuleLab.x86_64" -screen-fullscreen 0 "${window_args[@]}" "$@"
"""

START_SERVER_SH = b"""#!/usr/bin/env bash
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
exec "$HERE/CapsuleLab.x86_64" -batchmode -nographics -server "$@"
"""

# AppDir entry points and desktop entries (AppImage only).
APPRUN_CLIENT = b"""#!/usr/bin/env bash
set -euo pipefail
HERE="$(dirname "$(readlink -f "$0")")"
""" + _CLIENT_WINDOW_ARGS + b"""exec "$HERE/usr/bin/CapsuleLab.x86_64" "${window_args[@]}" "$@"
"""

APPRUN_SERVER = b"""#!/usr/bin/env bash
set -euo pipefail
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/CapsuleLab.x86_64" -batchmode -nographics -server "$@"
"""

DESKTOP_CLIENT = b"""[Desktop Entry]
Type=Application
Name=CapsuleLab
Exec=CapsuleLab.x86_64
Icon=capsule-lab
Categories=Game;
"""

DESKTOP_SERVER = b"""[Desktop Entry]
Type=Application
Name=CapsuleLab Server
Exec=CapsuleLab.x86_64
Icon=capsule-lab
Categories=Game;
Terminal=true
"""


def package(project: Path, target: str, output_directory: Path | None = None, release: str = "") -> list[Path]:
    """Package the release builds for `target` and return the archives written.

    Windows yields one .zip per kind. Linux yields a .tar.gz per kind, plus an .AppImage when appimagetool is found.
    """
    project = Path(project).resolve()
    if not project.is_dir():
        raise VerificationError(f"Project path does not exist: {project}")
    resolved = resolve_target(target)
    release = release or project_release(project)
    output = Path(output_directory).resolve() if output_directory else project / "Dist"
    output.mkdir(parents=True, exist_ok=True)

    release_root = build_root(project, release, "release", resolved)
    for kind in KINDS:
        assert_artifact(project, release_root / kind, kind, False, "", resolved)

    if resolved == "Linux":
        if is_windows():
            raise VerificationError("Linux AppImage/tar.gz packaging must execute on a Linux host.")
        tool = _appimagetool()
        created: list[Path] = []
        for kind in KINDS:
            created.extend(_package_linux(project, release, kind, release_root / kind, output, tool))
        return created
    return [_package_windows(project, release, kind, release_root / kind, output) for kind in KINDS]


def _package_windows(project: Path, release: str, kind: str, source: Path, output: Path) -> Path:
    bundle = f"CapsuleLab-win64-{kind}-v{release}"
    archive = output / f"{bundle}.zip"
    launcher, text = ("start-server.bat", START_SERVER_BAT) if kind == "server" else ("start-client.bat", START_CLIENT_BAT)
    with _scratch_directory(output, f".stage-{kind}") as stage:
        bundle_dir = _stage_bundle(project, source, stage, bundle)
        _write_bytes(bundle_dir / launcher, text)
        _write_zip(archive, stage, bundle)
    print(f"Created portable Windows package: {archive}", flush=True)
    return archive


def _package_linux(project: Path, release: str, kind: str, source: Path, output: Path, tool: str | None) -> list[Path]:
    executable = source / "CapsuleLab.x86_64"
    if not executable.is_file():
        raise VerificationError(f"Missing Linux {kind} executable: {executable}")
    _add_execute_bits(executable)

    bundle = f"CapsuleLab-linux-x86_64-{kind}-v{release}"
    launcher, text = ("start-server.sh", START_SERVER_SH) if kind == "server" else ("start-client.sh", START_CLIENT_SH)
    archive = output / f"{bundle}.tar.gz"
    created: list[Path] = []
    with _scratch_directory(output, f".stage-{kind}") as stage:
        bundle_dir = _stage_bundle(project, source, stage, bundle)
        _write_bytes(bundle_dir / launcher, text, mode=0o755)
        _write_tar(archive, stage, bundle)
        print(f"Created portable archive: {archive}", flush=True)
        created.append(archive)
        if tool:
            appimage = output / f"{bundle}.AppImage"
            _write_appimage(project, kind, bundle_dir, output, appimage, tool)
            print(f"Created AppImage: {appimage}", flush=True)
            created.append(appimage)
        else:
            print("NOTE: appimagetool not found; skipped .AppImage generation (portable .tar.gz created).", file=sys.stderr)
    return created


def _write_appimage(project: Path, kind: str, bundle_dir: Path, output: Path, appimage: Path, tool: str) -> None:
    with _scratch_directory(output, f".AppDir-{kind}") as appdir:
        shutil.copytree(bundle_dir, appdir / "usr" / "bin", symlinks=True)
        if kind == "server":
            _write_bytes(appdir / "AppRun", APPRUN_SERVER, mode=0o755)
            _write_bytes(appdir / "capsule-lab-server.desktop", DESKTOP_SERVER)
        else:
            _write_bytes(appdir / "AppRun", APPRUN_CLIENT, mode=0o755)
            _write_bytes(appdir / "capsule-lab-client.desktop", DESKTOP_CLIENT)
        shutil.copy2(project / "Scripts" / "Linux" / "capsule-lab.svg", appdir / "capsule-lab.svg")
        env = {**os.environ, "APPIMAGE_EXTRACT_AND_RUN": "1", "ARCH": "x86_64"}
        result = subprocess.run([tool, "--no-appstream", str(appdir), str(appimage)], env=env, check=False)
        if result.returncode != 0:
            raise VerificationError(f"Linux packaging failed: {result.returncode}")
        _add_execute_bits(appimage)


def _stage_bundle(project: Path, source: Path, stage: Path, bundle: str) -> Path:
    """Copy one build to stage/<bundle>, adding the example server config when the project has one."""
    bundle_dir = stage / bundle
    shutil.copytree(source, bundle_dir, symlinks=True)
    config = _example_config(project)
    if config is not None:
        shutil.copy2(config, bundle_dir / "server-config.example.json")
    return bundle_dir


def _example_config(project: Path) -> Path | None:
    candidates = (project / "server-config.example.json", project / "Scripts" / "Linux" / "server-config.example.json")
    return next((path for path in candidates if path.is_file()), None)


def _write_tar(archive: Path, stage: Path, bundle: str) -> None:
    # Same settings as `tar -czf` in the original script (GNU format, gzip level 6). Member names, sizes,
    # modes and contents match it; the compressed bytes differ slightly from GNU gzip's output.
    with tarfile.open(archive, "w:gz", format=tarfile.GNU_FORMAT, compresslevel=6) as tar:
        tar.add(stage / bundle, arcname=bundle)


def _write_zip(archive: Path, stage: Path, bundle: str) -> None:
    with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for current, dirs, files in os.walk(stage / bundle):
            dirs.sort()
            folder = Path(current)
            # Compress-Archive wrote a directory entry only for a folder with no files of its own; the file
            # entries imply the rest. Keeping that rule makes the listing identical to the shipped packages.
            if not files:
                zf.write(folder, folder.relative_to(stage).as_posix())
            for name in sorted(files):
                path = folder / name
                zf.write(path, path.relative_to(stage).as_posix())


def _appimagetool() -> str | None:
    """Path of appimagetool from $APPIMAGETOOL or PATH, or None when it is not installed."""
    return shutil.which(os.environ.get("APPIMAGETOOL") or "appimagetool")


def _write_bytes(path: Path, data: bytes, mode: int | None = None) -> None:
    path.write_bytes(data)  # bytes: no newline translation on Windows
    if mode is not None:
        os.chmod(path, mode)


def _add_execute_bits(path: Path) -> None:
    """Same effect as `chmod +x`."""
    os.chmod(path, path.stat().st_mode | 0o111)


@contextlib.contextmanager
def _scratch_directory(parent: Path, label: str) -> Iterator[Path]:
    """Yield a new, uniquely named directory under `parent` and remove it on exit.

    Only the directory created here is removed; anything already in `parent` is left alone.
    """
    path = parent / f"{label}-{uuid.uuid4().hex[:12]}"
    path.mkdir()
    try:
        yield path
    finally:
        _remove_tree(path)


def _remove_tree(path: Path) -> None:
    def make_writable(function: Any, target: str, *_: Any) -> None:
        # Read-only files (possible on Windows) would otherwise block the removal.
        os.chmod(target, os.stat(target).st_mode | stat.S_IWRITE)
        function(target)

    if sys.version_info >= (3, 12):
        shutil.rmtree(path, onexc=make_writable)
    else:
        shutil.rmtree(path, onerror=make_writable)


def _target_arg(value: str) -> str:
    return {"windows": "Windows", "linux": "Linux"}.get(value.lower(), value)


# Names the packager writes: the archives of one release, and the scratch folders it creates and removes.
ARCHIVE = re.compile(r"^CapsuleLab-(?:win64|linux-x86_64)-(?:client|server)-v(?P<release>.+?)\.(?:zip|tar\.gz|AppImage)$")
SCRATCH = re.compile(r"^\.(?:stage|AppDir)-(?:client|server)-[0-9a-f]{12}$")


def prune_candidates(output: Path, release: str, keep_previous: int | None) -> list[Path]:
    """Stale scratch folders, plus the archives of earlier releases beyond the retention.

    The current release is never listed. With keep_previous=N the N most recent earlier releases are kept, ranked by
    the newest modification time of their archives. With None no archive is listed, only scratch folders.
    """
    if not output.is_dir():
        return []
    scratch = sorted(path for path in output.iterdir() if path.is_dir() and SCRATCH.match(path.name))
    if keep_previous is None:
        return scratch
    members: dict[str, list[Path]] = {}
    newest: dict[str, float] = {}
    for path in output.iterdir():
        match = ARCHIVE.match(path.name) if path.is_file() else None
        if match is None or match["release"] == release:
            continue
        version = match["release"]
        members.setdefault(version, []).append(path)
        newest[version] = max(newest.get(version, 0.0), path.stat().st_mtime)
    ranked = sorted(newest, key=newest.__getitem__, reverse=True)
    expired = sorted(path for version in ranked[keep_previous:] for path in members[version])
    return scratch + expired


def trash(path: Path) -> None:
    """Move `path` to the desktop trash with gio. Packaging never deletes permanently."""
    if not sys.platform.startswith("linux") or shutil.which("gio") is None:
        raise VerificationError(f"Cannot move {path} to the trash here: that needs gio on Linux. Move it by hand instead.")
    done = subprocess.run(["gio", "trash", str(path)], check=False)
    if done.returncode != 0:
        raise VerificationError(f"gio could not trash {path} (exit {done.returncode}); the paths after it were not touched.")


def prune(project: Path, output_directory: Path | None, keep_previous: int | None, apply: bool) -> list[Path]:
    """List what the retention would remove. With apply, move exactly those paths to the trash."""
    output = Path(output_directory).resolve() if output_directory else project / "Dist"
    candidates = prune_candidates(output, project_release(project), keep_previous)
    verb = "trash" if apply else "would trash"
    for path in candidates:
        print(f"{verb}: {path}")
    if not apply:
        print(f"Dry run: {len(candidates)} path(s) listed. Re-run with --apply to move them to the trash.")
        return candidates
    for path in candidates:
        trash(path)
    print(f"Moved {len(candidates)} path(s) to the trash.")
    return candidates


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser(
        "package", help="Create the Windows .zip and Linux .tar.gz/.AppImage release packages.")
    parser.add_argument("--project-path", default=None,
                        help="Unity project root (default: the checkout that contains these tools).")
    parser.add_argument("--target", type=_target_arg, choices=("", "Windows", "Linux"), metavar="{Windows,Linux}",
                        default="", help="Platform to package (default: the host platform).")
    parser.add_argument("--output-directory", default=None, help="Where to write packages (default: <project>/Dist).")
    parser.add_argument("--release", default="", help="Release version (default: ControllerContract.Release).")
    parser.set_defaults(func=run)
    parser = subparsers.add_parser(
        "package-prune", help="List stale packaging scratch folders and old release archives; --apply trashes them.")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--output-directory", default=None, help="Folder that holds the packages (default: <project>/Dist).")
    parser.add_argument("--keep-previous", type=int, default=None, metavar="N",
                        help="Keep the N most recent releases other than the current one (default: keep every archive).")
    parser.add_argument("--apply", action="store_true", help="Move the listed paths to the trash (Linux, gio). Without it nothing changes.")
    parser.set_defaults(func=run_prune)


def run(args: argparse.Namespace) -> int:
    try:
        package(
            project_root(args.project_path),
            args.target,
            Path(args.output_directory) if args.output_directory else None,
            args.release,
        )
    except (VerificationError, OSError) as exc:
        print(exc, file=sys.stderr)
        return 1
    return 0


def run_prune(args: argparse.Namespace) -> int:
    if args.keep_previous is not None and args.keep_previous < 0:
        print("--keep-previous must be 0 or more.", file=sys.stderr)
        return 1
    try:
        prune(
            project_root(args.project_path),
            Path(args.output_directory) if args.output_directory else None,
            args.keep_previous,
            args.apply,
        )
    except (VerificationError, OSError) as exc:
        print(exc, file=sys.stderr)
        return 1
    return 0
