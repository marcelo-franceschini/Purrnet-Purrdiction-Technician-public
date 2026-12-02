#!/usr/bin/env python3
"""Offline structural validation of GitHub workflow files and JSON configs."""
from __future__ import annotations

import json
import os
import re
import sys

WORKFLOW_REQUIRED_KEYS = ("name:", "on:", "jobs:")
SHA_USES_RE = re.compile(r"uses:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+(?:/[A-Za-z0-9_.-]+)?)@([^\s#]+)")
HEX40_RE = re.compile(r"^[0-9a-f]{40}$")


def check_yaml_basic(path: str) -> list[str]:
    issues: list[str] = []
    with open(path, encoding="utf-8") as f:
        text = f.read()
    if "\t" in text:
        issues.append(f"{path}: tab character in YAML")
    lines = text.splitlines()
    for key in WORKFLOW_REQUIRED_KEYS:
        if not any(line.startswith(key) or line.strip() == key for line in lines):
            issues.append(f"{path}: missing top-level `{key}`")
    for idx, line in enumerate(lines, start=1):
        stripped = line.lstrip()
        if stripped.startswith("#"):
            continue
        m = SHA_USES_RE.search(stripped)
        if m:
            action, ref = m.group(1), m.group(2)
            if not action.startswith("./") and not HEX40_RE.match(ref):
                issues.append(f"{path}:{idx}: action {action}@{ref} must be pinned to a 40-char commit SHA")
    return issues


def main() -> int:
    root = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else ".")
    issues: list[str] = []

    wf_dir = os.path.join(root, ".github", "workflows")
    if os.path.isdir(wf_dir):
        for name in sorted(os.listdir(wf_dir)):
            if name.endswith((".yml", ".yaml")):
                issues.extend(check_yaml_basic(os.path.join(wf_dir, name)))

    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in {".git", ".vscode", ".idea", "Library", "Temp", "Logs", "TestResults", "Build", "__pycache__"}]
        for name in filenames:
            if name.endswith((".json", ".asmdef", ".asmref")):
                full = os.path.join(dirpath, name)
                rel = os.path.relpath(full, root).replace("\\", "/")
                enc = "utf-8-sig" if rel.startswith("Documentation/Evidence/") else "utf-8"
                try:
                    with open(full, encoding=enc) as f:
                        json.load(f)
                except Exception as exc:
                    issues.append(f"{full}: invalid JSON ({exc})")

    if issues:
        for item in issues:
            print("LINT ERROR:", item, file=sys.stderr)
        return 1
    print("PASS offline workflow SHA pinning and JSON syntax checks.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
