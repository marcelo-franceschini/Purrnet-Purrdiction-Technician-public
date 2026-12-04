"""Unity Editor and platform-module preflight (port of Scripts/Tools/Test-Environment.ps1)."""
from __future__ import annotations

import json
import os
import platform
import re
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Any

from .common import VerificationError, is_linux, is_windows, project_root, resolve_target

MIN_PYTHON = (3, 10)
MAX_WINDOWS_ROOT_LENGTH = 97


def check(project: Path, editor_path: str = "", target: str = "") -> dict[str, Any]:
    windows_host = is_windows()
    linux_host = not windows_host and is_linux()
    if not windows_host and not linux_host:
        host = "Unix" if os.name == "posix" else platform.system()  # .NET PlatformID name used by the PS original
        raise VerificationError(f"Unsupported host platform {host}; Windows x64 or Linux x86_64 is required.")
    target = resolve_target(target)  # "" -> Linux on a Linux host, Windows otherwise

    root = Path(os.path.abspath(project))
    if not root.exists():
        raise VerificationError(f"Cannot find path '{project}' because it does not exist.")
    root_length = _utf16_length(str(root).rstrip("\\/"))
    if windows_host and root_length > MAX_WINDOWS_ROOT_LENGTH:
        raise VerificationError(
            "Unity Mono import/build paths require a shorter checkout for these pinned packages: "
            f"project root is {root_length} characters; maximum {MAX_WINDOWS_ROOT_LENGTH}. "
            "Use a fresh short checkout instead of changing Windows-wide path settings."
        )
    if sys.version_info < MIN_PYTHON:
        raise VerificationError("Python 3.10 or newer is required.")
    if shutil.which("git") is None:
        raise VerificationError("Install Git and add it to PATH before launching Unity.")

    version = _project_editor_version(root)
    editor = _locate_editor(version, target, linux_host, editor_path)
    data_root = _data_root(editor)
    _check_playback_modules(data_root, target, version)
    installed = _installed_version(editor, data_root, version, windows_host)
    if installed and not installed.startswith(version):
        raise VerificationError(f"Expected Unity {version}, found {installed} at the supplied EditorPath.")
    return {
        "passed": True,
        "editorVersion": version,
        "editorPath": str(editor),
        "hostPlatform": "Linux" if linux_host else "Windows",
        "target": target,
        "platform": "Linux x86_64 Mono" if target == "Linux" else "Windows x64 Mono",
        "python": platform.python_version(),
    }


def _utf16_length(text: str) -> int:
    """Length in UTF-16 code units, which is what .NET String.Length (used by the PS original) counts."""
    return len(text.encode("utf-16-le", "surrogatepass")) // 2


def _project_editor_version(root: Path) -> str:
    version_file = root / "ProjectSettings" / "ProjectVersion.txt"
    try:
        text = version_file.read_text(encoding="utf-8-sig", errors="replace")
    except OSError as exc:
        raise VerificationError(f"The file {version_file} cannot be read: {exc.strerror or exc}.") from None
    match = re.search(r"^m_EditorVersion: (.+)$", text, re.MULTILINE | re.IGNORECASE)  # Select-String ignores case
    if not match:
        raise VerificationError("Cannot parse ProjectSettings/ProjectVersion.txt.")
    return match.group(1).strip()


def _locate_editor(version: str, target: str, linux_host: bool, editor_path: str) -> Path:
    if not editor_path:
        editor_path = _editor_from_unity_cli(version)
    if not editor_path:
        editor_path = next((str(c) for c in _editor_candidates(version, linux_host) if c.is_file()), "")
    if not editor_path or not Path(editor_path).is_file():
        binary = "Unity" if linux_host else "Unity.exe"
        raise VerificationError(
            f"Install Unity {version} with {target} Dedicated Server Build Support, "
            f"or supply -EditorPath '<path to {binary}>'."
        )
    return Path(os.path.abspath(editor_path))


def _editor_from_unity_cli(version: str) -> str:
    """Location of the installed editor matching `version` as reported by the `unity` CLI, or ''."""
    unity = shutil.which("unity")
    if not unity:
        return ""
    try:
        completed = subprocess.run(
            [unity, "editors", "--installed", "--format", "json"],
            stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, encoding="utf-8", errors="replace", check=False,
        )
        response = json.loads(completed.stdout)
    except Exception:  # the PS original swallows every failure in this lookup
        return ""
    if completed.returncode != 0 or not isinstance(response, dict) or not response.get("success"):
        return ""
    data = response.get("data")
    items = data.get("items") if isinstance(data, dict) else None  # PS: $response.data.items
    if isinstance(items, dict):
        items = [items]
    for item in items if isinstance(items, list) else []:
        if isinstance(item, dict) and str(item.get("version") or "").lower() == version.lower():  # -eq is case-insensitive
            return str(item.get("location") or "")
    return ""


def _editor_candidates(version: str, linux_host: bool) -> list[Path]:
    if linux_host:
        return [
            Path.home() / "Unity/Hub/Editor" / version / "Editor/Unity",
            Path("/opt/unity/Editor") / version / "Editor/Unity",
            Path("/opt/Unity/Hub/Editor") / version / "Editor/Unity",
            Path("/opt/unity/Editor/Unity"),
        ]
    bases = (os.environ.get("PROGRAMFILES", ""), os.environ.get("PROGRAMFILES(X86)", ""))
    return [Path(base) / "Unity/Hub/Editor" / version / "Editor/Unity.exe" for base in bases if base]


def _data_root(editor: Path) -> Path:
    data = editor.parent / "Data"
    return data if data.exists() else editor.parent.parent / "Data"


def _check_playback_modules(data_root: Path, target: str, version: str) -> None:
    if target == "Linux":
        playback = data_root / "PlaybackEngines/LinuxStandaloneSupport"
        variations = ("linux64_server_development_mono", "linux64_server_nondevelopment_mono")
        message = f"Install Linux Build Support (Mono) and Linux Dedicated Server Build Support for Unity {version}."
    else:
        playback = data_root / "PlaybackEngines/WindowsStandaloneSupport"
        variations = ("win64_server_development_mono", "win64_server_nondevelopment_mono")
        message = f"Install Windows Dedicated Server Build Support for Unity {version}."
    if not playback.exists() or not any((playback / "Variations" / name).exists() for name in variations):
        raise VerificationError(message)


def _installed_version(editor: Path, data_root: Path, version: str, windows_host: bool) -> str | None:
    if windows_host:
        return _product_version(str(editor))
    # Mirrors the PS original's `Split-Path (Split-Path $EditorPath) -Leaf`, which returns the folder that holds the
    # binary ("Editor" in the standard layout), not the version folder. NOTE: because of this, the version mismatch
    # is never reported on Linux for the standard <version>/Editor/Unity layout.
    parent_name = editor.parent.name
    if re.match(r"\d+\.\d+\.\d+", parent_name):
        return parent_name
    return version if (data_root / "PlaybackEngines").exists() else None


def _product_version(path: str) -> str | None:
    """ProductVersion from the file's version resource (what PS FileInfo.VersionInfo reads). Windows only."""
    if os.name != "nt":
        return None
    import ctypes

    version_dll = ctypes.WinDLL("version")
    size = version_dll.GetFileVersionInfoSizeW(path, None)
    if not size:
        return None
    block = ctypes.create_string_buffer(size)
    if not version_dll.GetFileVersionInfoW(path, 0, size, block):
        return None

    def query(sub_block: str) -> tuple[int, int] | None:
        pointer, length = ctypes.c_void_p(), ctypes.c_uint()
        if not version_dll.VerQueryValueW(block, sub_block, ctypes.byref(pointer), ctypes.byref(length)) or not pointer.value:
            return None
        return pointer.value, length.value

    languages = ["040904b0"]  # fallback: US English, Unicode
    table = query("\\VarFileInfo\\Translation")
    if table and table[1] >= 4:
        words = (ctypes.c_uint16 * (table[1] // 2)).from_address(table[0])
        languages = [f"{words[i]:04x}{words[i + 1]:04x}" for i in range(0, len(words) - 1, 2)] + languages
    for language in languages:
        found = query(f"\\StringFileInfo\\{language}\\ProductVersion")
        value = ctypes.wstring_at(found[0]) if found else ""
        if value:
            return value
    return None


def register(subparsers) -> None:
    parser = subparsers.add_parser("environment", help="Check the Unity Editor and platform modules for a build target")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--editor-path", default="")
    parser.add_argument("--target", default="", choices=["Windows", "Linux"])
    parser.set_defaults(func=run)


def run(args) -> int:
    try:
        result = check(project_root(args.project_path), args.editor_path, args.target)
    except (VerificationError, OSError) as exc:
        print(exc, file=sys.stderr)
        return 1
    print(json.dumps(result, indent=2))
    return 0
