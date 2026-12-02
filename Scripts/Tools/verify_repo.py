#!/usr/bin/env python3
"""Cross-platform repository integrity check mirroring Scripts/Tools/Test-Repository.ps1.

Runs cleanly with `python3 -B` on Linux/Windows even when `pwsh` is not installed.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys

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

ROOT_FILES = {
    "README.md",
    "CONTRIBUTING.md",
    "CHANGELOG.md",
    "THIRD_PARTY_NOTICES.md",
    ".gitignore",
    ".gitattributes",
    ".editorconfig",
    "release-please-config.json",
    ".release-please-manifest.json",
    "server-config.example.json",
}

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})$", re.MULTILINE)
GUID_LINE_RE = re.compile(r"^\s*guid\s*:", re.MULTILINE)
MACHINE_PATH_RE = re.compile(r"([A-Za-z]:\\Users\\[A-Za-z0-9._ -]+\\|/home/[A-Za-z0-9._-]+/|/Users/[A-Za-z0-9._-]+/)")
GENERATED_TRACKED_RE = re.compile(
    r"(^|/)(Library|Temp|Logs|UserSettings|TestResults|Builds?|\.plastic|\.vs|__pycache__|[^/]*_clone_\d+)(/|$)"
)


def check_repository(project_path: str, skip_git_index: bool = False) -> dict:
    root = os.path.abspath(project_path)
    problems: list[str] = []

    for rel in ESSENTIAL_FILES:
        if not os.path.exists(os.path.join(root, rel)):
            problems.append(f"Missing essential file: {rel}")

    manifest_path = os.path.join(root, "Packages", "manifest.json")
    lock_path = os.path.join(root, "Packages", "packages-lock.json")
    if os.path.isfile(manifest_path) and os.path.isfile(lock_path):
        with open(manifest_path, encoding="utf-8") as f:
            manifest = json.load(f)
        with open(lock_path, encoding="utf-8") as f:
            lock = json.load(f)
        net = manifest.get("dependencies", {}).get("dev.purrnet.purrnet", "")
        m = re.search(r"#([0-9a-f]{40})$", net)
        lock_hash = lock.get("dependencies", {}).get("dev.purrnet.purrnet", {}).get("hash")
        if not m or m.group(1) != lock_hash:
            problems.append("PurrNet must be pinned to the full revision recorded by Package Manager.")
        if lock.get("dependencies", {}).get("dev.purrnet.purrdiction", {}).get("source") != "embedded":
            problems.append("Patched PurrDiction must remain embedded.")

    runtime_asmdef = os.path.join(root, "Assets", "Game", "Runtime", "CapsuleGame.Runtime.asmdef")
    if os.path.isfile(runtime_asmdef):
        with open(runtime_asmdef, encoding="utf-8") as f:
            refs = json.load(f).get("references", [])
        if "CapsuleGame.Editor" in refs or "ParrelSync" in refs:
            problems.append("Runtime asmdef must not reference Editor assemblies.")

    guids: dict[str, str] = {}
    asset_count = 0
    assets_root = os.path.join(root, "Assets")
    if os.path.isdir(assets_root):
        for dirpath, dirnames, filenames in os.walk(assets_root):
            dirnames[:] = [d for d in dirnames if not d.startswith(".")]
            for name in sorted(dirnames) + sorted(filenames):
                if name.startswith("."):
                    continue
                full = os.path.join(dirpath, name)
                if name.endswith(".meta"):
                    with open(full, encoding="utf-8", errors="replace") as f:
                        content = f.read()
                    gm = GUID_RE.findall(content)
                    gl = GUID_LINE_RE.findall(content)
                    if len(gm) != 1 or len(gl) != 1:
                        problems.append(f"Metadata must contain exactly one valid GUID: {full}")
                    else:
                        guid = gm[0]
                        if guid in guids:
                            problems.append(f"Duplicate asset GUID: {full}")
                        guids[guid] = full
                    target = full[: -len(".meta")]
                    if not os.path.exists(target):
                        problems.append(f"Orphan metadata: {full}")
                else:
                    asset_count += 1
                    if not os.path.exists(full + ".meta"):
                        problems.append(f"Missing metadata: {full}")

    for folder in ("Assets/Game", "Scripts", ".github"):
        folder_path = os.path.join(root, folder)
        if not os.path.isdir(folder_path):
            continue
        for dirpath, _, filenames in os.walk(folder_path):
            for fname in filenames:
                full = os.path.join(dirpath, fname)
                norm = full.replace("\\", "/")
                if "/__pycache__/" in norm or fname.endswith((".pyc", ".pyo")):
                    problems.append(f"Python bytecode artifact in maintained directory: {full}")
                    continue
                if os.path.splitext(fname)[1] in {".cs", ".ps1", ".py", ".sh", ".yml", ".yaml"}:
                    with open(full, encoding="utf-8", errors="replace") as f:
                        text = f.read()
                    if MACHINE_PATH_RE.search(text):
                        problems.append(f"Machine-specific path in maintained code: {full}")

    if not skip_git_index:
        proc = subprocess.run(["git", "-C", root, "ls-files"], capture_output=True, text=True)
        if proc.returncode != 0:
            raise RuntimeError("Cannot inspect Git index.")
        files = [line for line in proc.stdout.splitlines() if line]
        if not files:
            problems.append("Git index contains no files.")
        for rel in files:
            if rel not in ROOT_FILES and not re.match(
                r"^(Assets|Packages|ProjectSettings|Scripts|Documentation|\.github)/", rel
            ):
                problems.append(f"Unclassified tracked path: {rel}")
            if GENERATED_TRACKED_RE.search(rel) and not rel.startswith("Assets/"):
                problems.append(f"Generated/local output is tracked: {rel}")
            if rel.endswith((".pyc", ".pyo")):
                problems.append(f"Compiled Python cache tracked: {rel}")
        for req in (
            "Packages/manifest.json",
            "Packages/packages-lock.json",
            "Assets/Game/Runtime/CapsuleMotor.cs",
            "Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs",
            "ProjectSettings/ProjectVersion.txt",
        ):
            if req not in files:
                problems.append(f"Essential file missing from Git index: {req}")

        rp_manifest_path = os.path.join(root, ".release-please-manifest.json")
        rp_config_path = os.path.join(root, "release-please-config.json")
        if os.path.isfile(rp_manifest_path) and os.path.isfile(rp_config_path):
            with open(rp_manifest_path, encoding="utf-8") as f:
                rp_manifest = json.load(f)
            with open(rp_config_path, encoding="utf-8") as f:
                json.load(f)
            rp_version = str(rp_manifest.get(".", ""))
            if not re.match(r"^\d+\.\d+\.\d+$", rp_version):
                problems.append(f"Invalid SemVer in .release-please-manifest.json: {rp_version}")
            contract_path = os.path.join(root, "Assets", "Game", "Runtime", "ControllerContract.cs")
            if os.path.isfile(contract_path):
                with open(contract_path, encoding="utf-8") as f:
                    contract_text = f.read()
                m = re.search(r'public const string Release = "([^"]+)"[^\r\n]*', contract_text)
                if not m:
                    problems.append("Missing ControllerContract.Release constant.")
                else:
                    if m.group(1) != rp_version:
                        problems.append(f"Version mismatch: ControllerContract.Release={m.group(1)} vs manifest={rp_version}")
                    if "x-release-please-version" not in m.group(0):
                        problems.append("ControllerContract.Release line missing x-release-please-version marker.")
            ps_path = os.path.join(root, "ProjectSettings", "ProjectSettings.asset")
            if os.path.isfile(ps_path):
                with open(ps_path, encoding="utf-8") as f:
                    ps_text = f.read()
                m = re.search(r"^\s*bundleVersion:\s*([^\s#\r\n]+)([^\r\n]*)$", ps_text, re.MULTILINE)
                if not m:
                    problems.append("Missing bundleVersion in ProjectSettings/ProjectSettings.asset.")
                else:
                    if m.group(1) != rp_version:
                        problems.append(f"Version mismatch: ProjectSettings bundleVersion={m.group(1)} vs manifest={rp_version}")
                    if "x-release-please-version" not in m.group(2):
                        problems.append("ProjectSettings/ProjectSettings.asset bundleVersion missing x-release-please-version marker.")

    if problems:
        raise RuntimeError("\n".join(problems))

    return {
        "passed": True,
        "assetEntries": asset_count,
        "assetGuids": len(guids),
        "gitIndexChecked": not skip_git_index,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--project-path", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
    parser.add_argument("--skip-git-index", action="store_true")
    args = parser.parse_args()
    result = check_repository(args.project_path, args.skip_git_index)
    print(json.dumps(result, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
