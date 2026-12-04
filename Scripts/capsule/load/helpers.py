"""Helpers of the combat load run: UTC time stamps, numeric summaries, CSV rows and profile loading."""

from __future__ import annotations

import csv
import datetime as dt
from collections.abc import Iterable, Sequence
from pathlib import Path
from typing import Any

from .. import common
from ..common import VerificationError
from .constants import _STAMP, BUDGET_FIELDS, INCOMPLETE_PATTERN

# --------------------------------------------------------------------------- small helpers

def _utc_now() -> dt.datetime:
    return dt.datetime.now(dt.UTC)


def _utc_text(moment: dt.datetime | None = None) -> str:
    moment = moment or _utc_now()
    return moment.strftime("%Y-%m-%dT%H:%M:%S.%fZ")


def parse_utc(text: Any) -> dt.datetime:
    """Parse peer UTC stamps: .NET 'O' format (up to 7 fractional digits, 'Z' suffix) or plain ISO 8601."""
    value = str(text or "").strip()
    if value[-1:] in ("Z", "z"):
        value = value[:-1] + "+00:00"
    match = _STAMP.match(value)
    if match is None:
        raise VerificationError(f"Invalid UTC timestamp: {text}")
    fraction = (match.group(2) or "")[1:7].ljust(6, "0")
    parsed = dt.datetime.fromisoformat(f"{match.group(1)}.{fraction}{match.group(3)}")
    return parsed if parsed.tzinfo else parsed.replace(tzinfo=dt.UTC)


def _num(value: Any) -> float:
    return 0 if value is None else value


def _mean(values: Iterable[Any]) -> float | None:
    items = [float(v) for v in values if v is not None]
    return sum(items) / len(items) if items else None


def _mib(value: Any) -> float | None:
    return None if value is None else float(value) / 2**20


def _window_growth(tail: list[dict[str, Any]], head: list[dict[str, Any]], key: str) -> float | None:
    before = _mean(r.get(key) for r in head)
    after = _mean(r.get(key) for r in tail)
    return None if before is None or after is None else after - before


def _delta_rate(first: dict[str, Any], last: dict[str, Any], key: str) -> float | None:
    seconds = (parse_utc(last["utc"]) - parse_utc(first["utc"])).total_seconds()
    if seconds <= 0 or first.get(key) is None or last.get(key) is None:
        return None
    return (last[key] - first[key]) / seconds


def _failure_text(exc: BaseException) -> str:
    if isinstance(exc, VerificationError):
        return str(exc)
    return f"{type(exc).__name__}: {exc}"


def _status(failure: str | None, budget_failures: list[str], blocking: bool, diagnostic: bool) -> str:
    if failure and INCOMPLETE_PATTERN.search(failure):
        return "INCOMPLETE"
    if failure or (budget_failures and blocking):
        return "FAIL"
    if diagnostic:
        return "DIAGNOSTIC"
    return "PASS"


def _write_rows(path: Path, columns: Sequence[str], rows: Iterable[dict[str, Any]]) -> None:
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(columns))
        writer.writeheader()
        writer.writerows(rows)


def _load_profile() -> dict[str, Any]:
    """Fixed qualification profile: budgets and the client frame rate that load.py always used as its default."""
    document = common.read_json(common.TOOLS_ROOT / "CI" / "qualification-profile.json",
                                ("budgets", "clientFrameRate"))
    common.assert_fields(document["budgets"], BUDGET_FIELDS, "qualification budgets")
    return document
