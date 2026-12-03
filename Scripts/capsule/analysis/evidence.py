"""Evidence files: strict JSON and CSV reading and writing, file discovery, and release and platform metadata."""

from __future__ import annotations

import csv
import fnmatch
import json
import math
import os
import stat
from collections.abc import Sequence
from datetime import UTC, datetime
from decimal import Decimal
from pathlib import Path
from typing import Any

from ..common import VerificationError, assert_fields, is_linux, is_windows, project_release, project_root
from .values import _ps_string, _Record

# --------------------------------------------------------------------------- evidence files

def _reject_constant(token: str) -> None:
    raise VerificationError(f"Non-finite number {token} is not valid evidence.")


def _finite_float(text: str) -> float:
    value = float(text)
    if not math.isfinite(value):
        raise VerificationError(f"Non-finite number {text} is not valid evidence.")
    return value


def _read_json(path: str | os.PathLike[str], fields: Sequence[str] = ()) -> Any:
    """Read evidence like common.read_json, additionally rejecting NaN and infinite numbers."""
    path = Path(path)
    if not path.is_file():
        raise VerificationError(f"Missing evidence: {path}")
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=_Record,
                           parse_constant=_reject_constant, parse_float=_finite_float)
    except json.JSONDecodeError as exc:
        raise VerificationError(f"Invalid JSON evidence: {path}: {exc.msg} (line {exc.lineno})") from None
    assert_fields(value, fields, str(path))
    return value


def _read_csv(path: str | os.PathLike[str], fields: Sequence[str]) -> list[_Record]:
    """Read a journal like Read-VerificationCsv: trimmed unique columns, required columns, non-empty values."""
    path = Path(path)
    if not path.is_file():
        raise VerificationError(f"Missing journal: {path}")
    with path.open(encoding="utf-8-sig", newline="") as handle:
        reader = csv.reader(handle)
        header = next(reader, None)
        if not header:
            raise VerificationError(f"Missing CSV header: {path}")
        columns = [name.strip().strip('"') for name in header]
        if len(set(columns)) != len(columns):
            raise VerificationError(f"Duplicate CSV columns: {path}")
        lowered = {name.lower() for name in columns}
        if len(lowered) != len(columns):
            raise VerificationError(f"Duplicate CSV columns (case-insensitive): {path}")
        for field_name in fields:
            if field_name.lower() not in lowered:
                raise VerificationError(f"Missing CSV column {field_name}: {path}")
        rows: list[_Record] = []
        for raw in reader:
            if not raw:
                continue  # Import-Csv skips blank lines
            values = raw + [None] * (len(columns) - len(raw))  # Import-Csv leaves missing trailing fields null
            row = _Record(zip(columns, values, strict=False))  # surplus values are ignored
            assert_fields(row, fields, str(path))
            for field_name in fields:
                if not row[field_name].strip():
                    raise VerificationError(f"Empty CSV field {field_name}: {path}")
            rows.append(row)
    return rows


def _is_hidden(path: Path) -> bool:
    if is_windows():
        attributes = getattr(os.stat(path, follow_symlinks=False), "st_file_attributes", 0)
        return bool(attributes & stat.FILE_ATTRIBUTE_HIDDEN)
    return path.name.startswith(".")


def _find_files(root: Path, pattern: str) -> list[Path]:
    """Get-ChildItem -Recurse -File -Filter: matching files below root, hidden items skipped."""
    found: list[Path] = []
    for current, directories, files in os.walk(root):
        base = Path(current)
        directories[:] = [name for name in directories if not _is_hidden(base / name)]
        for name in files:
            path = base / name
            if fnmatch.fnmatch(name, pattern) and path.is_file() and not _is_hidden(path):
                found.append(path)
    return sorted(found)


def _root(report_root: str | os.PathLike[str]) -> Path:
    """Resolve-Path: an absolute, normalised path that keeps its own name (symlinks are not followed)."""
    root = Path(os.path.abspath(os.fspath(report_root)))
    if not root.exists():
        raise VerificationError(f"Missing report root: {report_root}")
    return root


def _jsonable(value: Any) -> Any:
    if isinstance(value, Decimal):
        return float(value)
    if isinstance(value, dict):
        return {key: _jsonable(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [_jsonable(item) for item in value]
    if isinstance(value, float) and not math.isfinite(value):
        raise VerificationError("Non-finite number cannot be written as JSON.")
    return value


def _write_json(path: Path, value: Any) -> None:
    """ConvertTo-Json | Set-Content -Encoding UTF8 (UTF-8 without a byte order mark)."""
    path.write_text(json.dumps(_jsonable(value), indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def _csv_text(value: Any) -> str:
    if value is None:
        return ""
    if isinstance(value, Decimal):
        return format(value, "f")  # fixed point with an invariant '.' separator
    return _ps_string(value)


def _write_csv(path: Path, fields: Sequence[str], rows: Sequence[dict[str, Any]]) -> None:
    """Export-Csv -NoTypeInformation; an empty collection produces an empty file, as PowerShell does."""
    if not rows:
        path.write_bytes(b"")
        return
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.writer(handle, lineterminator=os.linesep)
        writer.writerow(fields)
        for row in rows:
            writer.writerow([_csv_text(row[name]) for name in fields])


def _utc_stamp() -> str:
    """DateTime.UtcNow.ToString('O'): ISO 8601 with seven fractional digits and a Z suffix."""
    now = datetime.now(UTC)
    return now.strftime("%Y-%m-%dT%H:%M:%S") + f".{now.microsecond:06d}0Z"


def _target_platform() -> str:
    return "Linux" if is_linux() else "Windows"


def _release() -> str:
    return project_release(project_root())


def _strip_eol(text: str) -> str:
    return text[:-1] if text.endswith("\n") else text
