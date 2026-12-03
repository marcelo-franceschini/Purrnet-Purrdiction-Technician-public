"""C# layout rules checked by the formatting gate (Scripts/CI/check_formatting.py).

The .editorconfig puts every opening brace on its own line and does not keep single-line blocks or
statements, so these rules apply to every C# file:

1. No line longer than MAX_LINE characters, unless the line lies inside an interpolated or verbatim
   string literal. Splitting such a literal changes its value or its type (an interpolated string can
   be a FormattableString, a joined string cannot), and holes format with the current culture, so the
   literal stays whole.
2. A brace block that holds statements is not written on one line. Accessor lists (get, set, init,
   add, remove) and "= { ... }" initializers are exempt. A switch body that holds case labels is not
   written on one line either: each case label starts its own line.
3. No statement shares its line with the code after it. Statements inside a switch body are exempt,
   so a case may keep its statements on its own line (case A: x = 1; break;).

Only code is checked: comments and preprocessor lines are blanked, and the contents of string and
char literals are replaced, so a brace or a semicolon inside a literal never counts.
"""
from __future__ import annotations

import bisect
import re

MAX_LINE = 160
ACCESSOR_CALL = r"(get|set|init|add|remove)\s*(;|\{|=>)"
ACCESSOR_HEAD = re.compile(r"\b(get|set|init|add|remove)$")
ACCESSOR_BODY = re.compile(ACCESSOR_CALL)
ACCESSOR_START = re.compile(r"\s*" + ACCESSOR_CALL)
SWITCH_BEFORE_BRACE = re.compile(r"\bswitch\s*(\([^;{}]*\))?\s*$")
CASE_LABEL = re.compile(r"\bcase\b|\bdefault\s*:")
MSG_LONG = f"longer than {MAX_LINE} characters outside an interpolated or verbatim string"
MSG_BLOCK = "brace block with statements on one line: put each statement on its own line"
MSG_SWITCH = "switch body with case labels on one line: put each case label on its own line"
MSG_SAME_LINE = "code after a statement on the same line: put each statement on its own line"


def _line_end(text: str, i: int) -> int:
    end = text.find("\n", i)
    return len(text) if end < 0 else end


def _skip_plain(text: str, i: int) -> int:
    """Index just past the ordinary string or char literal opened at i; stops before an unescaped newline."""
    quote = text[i]
    j = i + 1
    while j < len(text) and text[j] not in (quote, "\n"):
        j += 2 if text[j] == "\\" else 1
    return j + 1 if j < len(text) and text[j] == quote else j


def _skip_verbatim_body(text: str, j: int) -> int:
    """Index just past a verbatim string whose content starts at j (doubled quotes are escapes)."""
    while j < len(text):
        if text[j] == '"':
            if text[j + 1 : j + 2] == '"':
                j += 2
                continue
            return j + 1
        j += 1
    return len(text)


def _skip_hole(text: str, j: int) -> int:
    """Index just past the brace that closes an interpolation hole whose content starts at j."""
    depth = 1
    while j < len(text):
        if text.startswith(('$"', '$@"', '@$"'), j):
            j = _skip_interpolated(text, j)
            continue
        if text.startswith('@"', j):
            j = _skip_verbatim_body(text, j + 2)
            continue
        if text[j] in "\"'":
            j = _skip_plain(text, j)
            continue
        if text[j] == "{":
            depth += 1
        elif text[j] == "}":
            depth -= 1
            if depth == 0:
                return j + 1
        j += 1
    return len(text)


def _skip_interpolated(text: str, i: int) -> int:
    """Index just past the interpolated string opened at i ($", $@" or @$"); holes may hold literals."""
    verbatim = text[i : i + 3] in ('$@"', '@$"')
    j = i + (3 if verbatim else 2)
    while j < len(text):
        c = text[j]
        if c == '"':
            if verbatim and text[j + 1 : j + 2] == '"':
                j += 2
                continue
            return j + 1
        if c == "\\" and not verbatim:
            j += 2
            continue
        if c == "{":
            if text[j + 1 : j + 2] == "{":
                j += 2
                continue
            j = _skip_hole(text, j + 1)
            continue
        j += 1
    return len(text)


def _fill(out: list[str], start: int, end: int, fill: str) -> None:
    for p in range(start, end):
        if out[p] != "\n":
            out[p] = fill


def _blank_literal(out: list[str], text: str, start: int, end: int, quote: str) -> None:
    """Replace the content of a literal (from start to its closing quote at end - 1) with x."""
    close = end - 1 if end - 1 >= start and text[end - 1] == quote else end
    _fill(out, start, close, "x")


def _mask(text: str) -> tuple[str, list[tuple[int, int]]]:
    """Code of the text: comments and preprocessor lines blanked, literal contents replaced by x,
    newlines kept. Also returns the (start, end) ranges of interpolated and verbatim literals."""
    out = list(text)
    literals: list[tuple[int, int]] = []
    n = len(text)
    i = 0
    at_line_start = True
    while i < n:
        c = text[i]
        if c == "\n":
            at_line_start = True
            i += 1
        elif c in " \t\r":
            i += 1
        elif c == "#" and at_line_start:
            end = _line_end(text, i)
            _fill(out, i, end, " ")
            i = end
        else:
            at_line_start = False
            if text.startswith("//", i):
                end = _line_end(text, i)
                _fill(out, i, end, " ")
                i = end
            elif text.startswith("/*", i):
                end = text.find("*/", i + 2)
                end = n if end < 0 else end + 2
                _fill(out, i, end, " ")
                i = end
            elif text.startswith(('$"', '$@"', '@$"'), i):
                end = _skip_interpolated(text, i)
                start = i + (3 if text[i : i + 3] in ('$@"', '@$"') else 2)
                _blank_literal(out, text, start, end, '"')
                literals.append((i, end))
                i = end
            elif text.startswith('@"', i):
                end = _skip_verbatim_body(text, i + 2)
                _blank_literal(out, text, i + 2, end, '"')
                literals.append((i, end))
                i = end
            elif c in "\"'":
                end = _skip_plain(text, i)
                _blank_literal(out, text, i + 1, end, c)
                i = end
            else:
                i += 1
    return "".join(out), literals


def _frame_kind(code: str, p: int) -> str:
    """Kind of the brace block opened at p: a switch body, an accessor list, or an ordinary block."""
    before = code[max(0, p - 200) : p]
    if SWITCH_BEFORE_BRACE.search(before):
        return "switch"
    if ACCESSOR_HEAD.search(before.rstrip()) or ACCESSOR_START.match(code, p + 1):
        return "accessors"
    return "block"


def _scan(code: str) -> tuple[list[int], list[tuple[int, int, str]]]:
    """Statement semicolons and brace pairs (open, close, kind) of masked code.

    A frame is a brace block ("block"), a switch body ("switch") or an accessor list ("accessors").
    A semicolon is a statement when its innermost frame is an ordinary block (or the file itself)
    and it sits outside the parentheses and brackets of that frame.
    """
    frames: list[list] = [["", 0]]
    opened: list[tuple[int, str]] = []
    statements: list[int] = []
    pairs: list[tuple[int, int, str]] = []
    for p, ch in enumerate(code):
        top = frames[-1]
        if ch == "{":
            kind = _frame_kind(code, p)
            opened.append((p, kind))
            frames.append([kind, 0])
        elif ch == "}":
            if len(frames) > 1:
                frames.pop()
            if opened:
                start, kind = opened.pop()
                pairs.append((start, p, kind))
        elif ch in "([":
            top[1] += 1
        elif ch in ")]":
            top[1] = max(0, top[1] - 1)
        elif ch == ";" and top[0] in ("", "block") and top[1] == 0:
            statements.append(p)
    return statements, pairs


def layout_issues(text: str) -> list[tuple[int, str]]:
    """(line number, message) for every layout violation in one C# source text, sorted by line."""
    code, literals = _mask(text)
    raw_lines = text.split("\n")
    line_starts = [0] + [m.end() for m in re.finditer("\n", text)]
    statements, pairs = _scan(code)

    def line_of(pos: int) -> int:
        return bisect.bisect_right(line_starts, pos)

    issues: set[tuple[int, str]] = set()
    exempt: set[int] = set()
    for start, end in literals:
        exempt.update(range(line_of(start), line_of(max(start, end - 1)) + 1))
    for number, raw in enumerate(raw_lines, start=1):
        if len(raw) > MAX_LINE and number not in exempt:
            issues.add((number, MSG_LONG))
    for start, end, kind in pairs:
        number = line_of(start)
        if line_of(end) != number:
            continue
        if kind == "switch":
            if CASE_LABEL.search(code[start + 1 : end]):
                issues.add((number, MSG_SWITCH))
            continue
        if kind == "accessors":
            continue
        head = code[line_starts[number - 1] : start].rstrip()
        body = code[start + 1 : end]
        if ACCESSOR_HEAD.search(head) or ACCESSOR_BODY.match(body.strip()) or head.endswith("="):
            continue
        index = bisect.bisect_right(statements, start)
        if index < len(statements) and statements[index] < end:
            issues.add((number, MSG_BLOCK))
    for position in statements:
        number = line_of(position)
        if code[position + 1 : _line_end(code, position)].strip():
            issues.add((number, MSG_SAME_LINE))
    return sorted(issues)
