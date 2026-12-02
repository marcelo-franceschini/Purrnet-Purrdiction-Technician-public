#!/usr/bin/env python3
"""Offline structural validation of GitHub workflow files and JSON configs."""
from __future__ import annotations

import json
import os
import re
import subprocess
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
    issues.extend(find_duplicate_keys(text, path))
    return issues


KEY_RE = re.compile(r"^(\s*)(-\s+)?([A-Za-z_][\w.-]*):(\s|$)")


def find_duplicate_keys(text: str, path: str) -> list[str]:
    """Report a mapping key that appears twice in the same block (GitHub rejects the whole workflow)."""
    issues: list[str] = []
    scopes: dict[int, set[str]] = {}
    skip_below: int | None = None  # inside a `|` / `>` block scalar: ignore deeper lines
    for number, raw in enumerate(text.splitlines(), start=1):
        if not raw.strip() or raw.lstrip().startswith("#"):
            continue
        indent = len(raw) - len(raw.lstrip())
        if skip_below is not None:
            if indent > skip_below:
                continue
            skip_below = None
        match = KEY_RE.match(raw)
        if not match:
            continue
        key_indent = indent + (len(match.group(2)) if match.group(2) else 0)
        for deeper in [i for i in scopes if i > key_indent]:
            del scopes[deeper]
        if match.group(2):  # a list item starts a new mapping
            scopes[key_indent] = set()
        seen = scopes.setdefault(key_indent, set())
        key = match.group(3)
        if key in seen:
            issues.append(f"{path}:{number}: duplicate key `{key}` in the same block")
        seen.add(key)
        rest = raw[match.end():].strip()
        if rest in ("|", ">", "|-", ">-", "|+", ">+"):
            skip_below = indent
    return issues


def check_pinned_shas_exist(root: str) -> list[str]:
    """Online guard: every `uses: owner/repo@sha` must be a real commit (needs the gh CLI and a token)."""
    issues: list[str] = []
    seen: set[tuple[str, str]] = set()
    wf_dir = os.path.join(root, ".github", "workflows")
    for name in sorted(os.listdir(wf_dir)):
        if not name.endswith((".yml", ".yaml")):
            continue
        with open(os.path.join(wf_dir, name), encoding="utf-8") as f:
            for number, line in enumerate(f, start=1):
                m = SHA_USES_RE.search(line)
                if not m or m.group(1).startswith("./") or not HEX40_RE.match(m.group(2)):
                    continue
                repo = "/".join(m.group(1).split("/")[:2])
                if (repo, m.group(2)) in seen:
                    continue
                seen.add((repo, m.group(2)))
                done = subprocess.run(["gh", "api", f"repos/{repo}/commits/{m.group(2)}", "--jq", ".sha"], capture_output=True, text=True)
                if done.returncode != 0:
                    issues.append(f"{name}:{number}: {repo}@{m.group(2)} is not a commit that exists")
    return issues


def main() -> int:
    arguments = [a for a in sys.argv[1:] if not a.startswith("--")]
    online = "--online" in sys.argv[1:]
    root = os.path.abspath(arguments[0] if arguments else ".")
    issues: list[str] = []

    wf_dir = os.path.join(root, ".github", "workflows")
    if os.path.isdir(wf_dir):
        for name in sorted(os.listdir(wf_dir)):
            if name.endswith((".yml", ".yaml")):
                issues.extend(check_yaml_basic(os.path.join(wf_dir, name)))

    if online:
        issues.extend(check_pinned_shas_exist(root))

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
