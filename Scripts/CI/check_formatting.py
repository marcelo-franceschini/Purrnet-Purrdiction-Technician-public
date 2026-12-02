#!/usr/bin/env python3
"""Validate .editorconfig formatting rules on changed/added lines and files."""
from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys

TEXT_EXTS = {
    ".cs", ".py", ".md", ".json", ".yml", ".yaml",
    ".asmdef", ".asmref", ".uxml", ".uss", ".tss", ".txt", ".bat", ".svg",
}
NO_TRAILING_WS_EXCLUDE = {".md"}
# Evidence imported byte-for-byte from the upstream repository. Some of these files are pinned by
# sha256 entries in the evidence manifests (for example combat-checks.txt and motor-checks.txt), so
# the gate must not ask for an edit that adds a final newline or removes trailing spaces. Only those
# two rules are relaxed for these paths; CRLF, UTF-8 and tab checks still apply to them.
VERBATIM_PREFIXES = ("Documentation/SideTask-2026-12-01/",)
VERBATIM_FILES = frozenset({"Documentation/TestRun-AbilityCorrections-2026-11-10.md"})
TWO_SPACE_EXTS = {".md", ".json", ".yml", ".yaml", ".asmdef", ".asmref", ".uxml", ".uss"}
HUNK_RE = re.compile(r"^@@ -\d+(?:,\d+)? \+(\d+)(?:,\d+)? @@")


def list_changed_files(root: str, base: str | None) -> tuple[list[str], dict[str, set[int]]]:
    added_lines: dict[str, set[int]] = {}
    if base:
        proc = subprocess.run(
            ["git", "-C", root, "diff", "--name-only", "--diff-filter=ACMRT", f"{base}...HEAD"],
            capture_output=True, text=True,
        )
        if proc.returncode == 0:
            files = [f for f in proc.stdout.splitlines() if f]
            if files:
                diff_proc = subprocess.run(
                    ["git", "-C", root, "diff", "-U0", "--diff-filter=ACMRT", f"{base}...HEAD"],
                    capture_output=True, text=True, errors="replace",
                )
                _collect_added_lines(diff_proc.stdout, added_lines)
                return files, added_lines
    proc = subprocess.run(["git", "-C", root, "status", "--porcelain"], capture_output=True, text=True)
    files: list[str] = []
    for line in proc.stdout.splitlines():
        if len(line) < 4:
            continue
        status = line[:2]
        if "D" in status:
            continue
        path = line[3:].split(" -> ")[-1].strip()
        if path:
            files.append(path)
    for diff_cmd in (["git", "-C", root, "diff", "-U0"], ["git", "-C", root, "diff", "--cached", "-U0"]):
        diff_proc = subprocess.run(diff_cmd, capture_output=True, text=True, errors="replace")
        _collect_added_lines(diff_proc.stdout, added_lines)
    return files, added_lines


def _collect_added_lines(diff_text: str, added_lines: dict[str, set[int]]) -> None:
    current_file: str | None = None
    line_no = 0
    for line in diff_text.splitlines():
        if line.startswith("+++ b/"):
            current_file = line[6:]
            added_lines.setdefault(current_file, set())
        elif line.startswith("@@"):
            m = HUNK_RE.match(line)
            if m:
                line_no = int(m.group(1))
        elif current_file is not None and line.startswith("+") and not line.startswith("+++"):
            added_lines[current_file].add(line_no)
            line_no += 1


def check_file(root: str, rel: str, touched_lines: set[int] | None) -> list[str]:
    full = os.path.join(root, rel)
    if not os.path.isfile(full):
        return []
    ext = os.path.splitext(rel)[1].lower()
    if ext not in TEXT_EXTS and os.path.basename(rel) not in {".editorconfig", ".gitignore", ".gitattributes"}:
        return []
    raw = open(full, "rb").read()
    issues: list[str] = []
    if b"\r\n" in raw and ext != ".bat":
        issues.append(f"{rel}: CRLF line endings found (expected LF)")
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError:
        return [f"{rel}: file is not valid UTF-8"]
    verbatim = rel.startswith(VERBATIM_PREFIXES) or rel in VERBATIM_FILES
    if raw and not text.endswith("\n") and not verbatim:
        issues.append(f"{rel}: missing final newline")
    if ext not in NO_TRAILING_WS_EXCLUDE and not verbatim:
        lines = text.splitlines()
        for idx, line in enumerate(lines, start=1):
            if touched_lines and idx not in touched_lines:
                continue
            if line != line.rstrip(" \t"):
                issues.append(f"{rel}:{idx}: trailing whitespace")
                break
    if ext in TWO_SPACE_EXTS and "\t" in text and ext != ".md":
        issues.append(f"{rel}: tab character found in space-indented file")
    return issues


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--project-path", default=".")
    parser.add_argument("--base", default=None)
    parser.add_argument("--files", nargs="*", default=None)
    args = parser.parse_args()
    root = os.path.abspath(args.project_path)
    if args.files is not None:
        files, added_lines = args.files, {}
    else:
        files, added_lines = list_changed_files(root, args.base)
    all_issues: list[str] = []
    for rel in files:
        all_issues.extend(check_file(root, rel, added_lines.get(rel)))
    if all_issues:
        for item in all_issues:
            print("FORMAT ERROR:", item, file=sys.stderr)
        return 1
    print(f"PASS formatting checks on {len(files)} file(s).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
