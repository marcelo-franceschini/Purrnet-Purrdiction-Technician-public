"""Static repository integrity checks (replaces Test-Repository.ps1 and verify_repo.py)."""
from __future__ import annotations

import json
import os
import re
import subprocess
from pathlib import Path

from .common import VerificationError, project_root

ESSENTIAL_FILES = (
    "Assets/Game/Scenes/ControllerLab.unity",
    "Packages/manifest.json",
    "Packages/packages-lock.json",
    "ProjectSettings/ProjectVersion.txt",
    "Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs",
    "Assets/Game/Runtime/CapsuleGame.Runtime.asmdef",
    "Assets/Game/Editor/CapsuleGame.Editor.asmdef",
    "Documentation/README.md",
    "Documentation/GettingStarted.md",
    ".gitignore",
    ".gitattributes",
)

ESSENTIAL_TRACKED = (
    "Packages/manifest.json",
    "Packages/packages-lock.json",
    "Assets/Game/Runtime/CapsuleMotor.cs",
    "Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs",
    "ProjectSettings/ProjectVersion.txt",
)

ROOT_FILES = {
    "README.md", "CONTRIBUTING.md", "CHANGELOG.md", "THIRD_PARTY_NOTICES.md", ".gitignore", ".gitattributes",
    ".editorconfig", "release-please-config.json", ".release-please-manifest.json", "server-config.example.json",
    "ruff.toml", "pyrightconfig.json",
}

TRACKED_ROOTS = re.compile(r"^(Assets|Packages|ProjectSettings|Scripts|Documentation|\.github)/")
GUID_VALUE = re.compile(r"^guid:\s*([0-9a-f]{32})$", re.MULTILINE)
GUID_LINE = re.compile(r"^\s*guid\s*:", re.MULTILINE)
MACHINE_PATH = re.compile(r"([A-Za-z]:\\Users\\[A-Za-z0-9._ -]+\\|/home/[A-Za-z0-9._-]+/|/Users/[A-Za-z0-9._-]+/)")
GENERATED = re.compile(r"(^|/)(Library|Temp|Logs|UserSettings|TestResults|Builds?|\.plastic|\.vs|__pycache__|[^/]*_clone_\d+)(/|$)")
SCANNED_FOLDERS = ("Assets/Game", "Scripts", ".github")
SCANNED_EXTENSIONS = {".cs", ".py", ".yml", ".yaml", ".ps1", ".sh"}
FORBIDDEN_TOOLING = {".ps1", ".sh"}  # Python-only tooling policy
RELEASE_MARKER = "x-release-please-version"
RUNTIME_FOLDER = "Assets/Game/Runtime"
# The allocating physics queries return a new array on every call; the NonAlloc overloads write into a reusable buffer.
ALLOCATING_PHYSICS = re.compile(r"\bPhysics\.(OverlapSphere|OverlapCapsule|OverlapBox|RaycastAll|SphereCastAll|CapsuleCastAll|BoxCastAll)\s*\(")


def _check_essential_files(root: Path, problems: list[str]) -> None:
    for rel in ESSENTIAL_FILES:
        if not (root / rel).exists():
            problems.append(f"Missing essential file: {rel}")


def _check_package_pins(root: Path, problems: list[str]) -> None:
    manifest_path, lock_path = root / "Packages/manifest.json", root / "Packages/packages-lock.json"
    if not (manifest_path.is_file() and lock_path.is_file()):
        return
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    lock = json.loads(lock_path.read_text(encoding="utf-8-sig"))
    network = manifest.get("dependencies", {}).get("dev.purrnet.purrnet", "")
    pinned = re.search(r"#([0-9a-f]{40})$", network)
    recorded = lock.get("dependencies", {}).get("dev.purrnet.purrnet", {}).get("hash")
    if not pinned or pinned.group(1) != recorded:
        problems.append("PurrNet must be pinned to the full revision recorded by Package Manager.")
    if lock.get("dependencies", {}).get("dev.purrnet.purrdiction", {}).get("source") != "embedded":
        problems.append("Patched PurrDiction must remain embedded.")


def _check_assembly_boundary(root: Path, problems: list[str]) -> None:
    asmdef = root / "Assets/Game/Runtime/CapsuleGame.Runtime.asmdef"
    if asmdef.is_file():
        references = json.loads(asmdef.read_text(encoding="utf-8-sig")).get("references", [])
        if "CapsuleGame.Editor" in references or "ParrelSync" in references:
            problems.append("Runtime asmdef must not reference Editor assemblies.")


def _check_parrelsync_removed(root: Path, problems: list[str]) -> None:
    """ParrelSync was replaced by Multiplayer Play Mode: neither a vendored copy nor a package pin may come back."""
    for rel in ("Assets/ParrelSync", "Assets/Plugins/ParrelSync"):
        if (root / rel).exists():
            problems.append(f"ParrelSync was removed; do not bring back {rel} (use Multiplayer Play Mode).")
    manifest = root / "Packages/manifest.json"
    if manifest.is_file() and "parrelsync" in manifest.read_text(encoding="utf-8-sig").lower():
        problems.append("ParrelSync must not be listed in Packages/manifest.json (use Multiplayer Play Mode).")


def _check_runtime_physics_nonalloc(root: Path, problems: list[str]) -> None:
    """Runtime code runs its physics queries every tick, so it uses only the NonAlloc or out-parameter overloads."""
    for path in sorted((root / RUNTIME_FOLDER).rglob("*.cs")):
        for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), start=1):
            match = ALLOCATING_PHYSICS.search(line.split("//", 1)[0])
            if match:
                problems.append(f"{path.relative_to(root).as_posix()}:{number}: Physics.{match.group(1)} allocates an array on every call; "
                                "use the NonAlloc overload with a reusable buffer")


def _check_asset_metadata(root: Path, problems: list[str]) -> tuple[int, int]:
    guids: dict[str, str] = {}
    assets = 0
    assets_root = root / "Assets"
    if not assets_root.is_dir():
        return 0, 0
    for current, dirs, files in os.walk(assets_root):
        dirs[:] = [d for d in dirs if not d.startswith(".")]
        for name in sorted(dirs) + sorted(files):
            if name.startswith("."):
                continue
            full = Path(current) / name
            if name.endswith(".meta"):
                content = full.read_text(encoding="utf-8", errors="replace")
                values, lines = GUID_VALUE.findall(content), GUID_LINE.findall(content)
                if len(values) != 1 or len(lines) != 1:
                    problems.append(f"Metadata must contain exactly one valid GUID: {full}")
                else:
                    if values[0] in guids:
                        problems.append(f"Duplicate asset GUID: {full}")
                    guids[values[0]] = str(full)
                if not Path(str(full)[: -len(".meta")]).exists():
                    problems.append(f"Orphan metadata: {full}")
            else:
                assets += 1
                if not Path(str(full) + ".meta").exists():
                    problems.append(f"Missing metadata: {full}")
    return assets, len(guids)


def _check_maintained_sources(root: Path, problems: list[str]) -> None:
    for folder in SCANNED_FOLDERS:
        base = root / folder
        if not base.is_dir():
            continue
        for current, _dirs, files in os.walk(base):
            for name in files:
                full = Path(current) / name
                norm = str(full).replace("\\", "/")
                if "/__pycache__/" in norm or name.endswith((".pyc", ".pyo")):
                    problems.append(f"Python bytecode artifact in maintained directory: {full}")
                    continue
                if full.suffix in SCANNED_EXTENSIONS and MACHINE_PATH.search(full.read_text(encoding="utf-8", errors="replace")):
                    problems.append(f"Machine-specific path in maintained code: {full}")


def _check_git_index(root: Path, problems: list[str]) -> list[str]:
    done = subprocess.run(["git", "-C", str(root), "ls-files"], capture_output=True, text=True, encoding="utf-8")
    if done.returncode != 0:
        raise VerificationError("Cannot inspect Git index.")
    files = [line for line in done.stdout.splitlines() if line]
    if not files:
        problems.append("Git index contains no files.")
    for rel in files:
        if rel not in ROOT_FILES and not TRACKED_ROOTS.match(rel):
            problems.append(f"Unclassified tracked path: {rel}")
        if GENERATED.search(rel) and not rel.startswith("Assets/"):
            problems.append(f"Generated/local output is tracked: {rel}")
        if rel.endswith((".pyc", ".pyo")):
            problems.append(f"Compiled Python cache tracked: {rel}")
        if TRACKED_ROOTS.match(rel) and Path(rel).suffix in FORBIDDEN_TOOLING and rel.split("/")[0] in ("Scripts", ".github"):
            problems.append(f"Tooling must be Python (no PowerShell/shell): {rel}")
    for required in ESSENTIAL_TRACKED:
        if required not in files:
            problems.append(f"Essential file missing from Git index: {required}")
    return files


def _check_versions(root: Path, problems: list[str]) -> None:
    manifest_path, config_path = root / ".release-please-manifest.json", root / "release-please-config.json"
    if not (manifest_path.is_file() and config_path.is_file()):
        return
    version = str(json.loads(manifest_path.read_text(encoding="utf-8-sig")).get(".", ""))
    json.loads(config_path.read_text(encoding="utf-8-sig"))
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        problems.append(f"Invalid SemVer in .release-please-manifest.json: {version}")
    contract = root / "Assets/Game/Runtime/ControllerContract.cs"
    if contract.is_file():
        match = re.search(r'public const string Release = "([^"]+)"[^\r\n]*', contract.read_text(encoding="utf-8"))
        if not match:
            problems.append("Missing ControllerContract.Release constant.")
        else:
            if match.group(1) != version:
                problems.append(f"Version mismatch: ControllerContract.Release={match.group(1)} vs manifest={version}")
            if RELEASE_MARKER not in match.group(0):
                problems.append(f"ControllerContract.Release line missing {RELEASE_MARKER} marker.")
    settings = root / "ProjectSettings/ProjectSettings.asset"
    if settings.is_file():
        match = re.search(r"^\s*bundleVersion:\s*([^\s#\r\n]+)", settings.read_text(encoding="utf-8"), re.MULTILINE)
        if not match:
            problems.append("Missing bundleVersion in ProjectSettings/ProjectSettings.asset.")
        elif match.group(1) != version:
            problems.append(f"Version mismatch: ProjectSettings bundleVersion={match.group(1)} vs manifest={version}")


def check(project: str | os.PathLike[str] | None = None, skip_git_index: bool = False) -> dict:
    """Run every static check; raise VerificationError listing all problems, or return the summary."""
    root = project_root(project)
    problems: list[str] = []
    _check_essential_files(root, problems)
    _check_package_pins(root, problems)
    _check_assembly_boundary(root, problems)
    _check_parrelsync_removed(root, problems)
    _check_runtime_physics_nonalloc(root, problems)
    assets, guids = _check_asset_metadata(root, problems)
    _check_maintained_sources(root, problems)
    if not skip_git_index:
        _check_git_index(root, problems)
        _check_versions(root, problems)
    if problems:
        raise VerificationError("\n".join(problems))
    return {"passed": True, "assetEntries": assets, "assetGuids": guids, "gitIndexChecked": not skip_git_index}


def register(subparsers) -> None:
    parser = subparsers.add_parser("check", help="Static repository integrity checks")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--skip-git-index", action="store_true")
    parser.set_defaults(func=run)


def run(args) -> int:
    print(json.dumps(check(args.project_path, args.skip_git_index), indent=2))
    return 0
