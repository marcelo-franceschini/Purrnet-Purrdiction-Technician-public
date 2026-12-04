"""PowerShell value semantics that the Windows analysis tools relied on.

Exact decimal and integer parsing, equality, matching and truthiness of evidence values.
"""

from __future__ import annotations

import json
import math
import re
from collections.abc import Iterable
from decimal import ROUND_HALF_EVEN, Context, Decimal
from typing import Any

from ..common import UINT32_MAX, UINT64_MAX, VerificationError, assert_fields

# System.Decimal keeps 28-29 significant digits; quotients are rounded half to even here.
_DECIMAL = Context(prec=29, rounding=ROUND_HALF_EVEN)
_FLOAT_TEXT = re.compile(r"\s*[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\s*\Z")
_INT_TEXT = re.compile(r"\s*[+-]?[0-9]+\s*\Z")


# --------------------------------------------------------------------------- PowerShell value semantics

class _Record(dict):
    """A parsed JSON object or CSV row whose member names match case-insensitively (PSCustomObject)."""

    def __init__(self, pairs: Iterable[tuple[str, Any]] = ()) -> None:
        super().__init__(pairs)
        self._names: dict[str, str] = {}
        for name in dict.keys(self):
            self._names.setdefault(name.lower(), name)

    def _member(self, key: Any) -> Any:
        if isinstance(key, str) and not dict.__contains__(self, key):
            return self._names.get(key.lower(), key)
        return key

    def __contains__(self, key: Any) -> bool:
        return dict.__contains__(self, self._member(key))

    def __getitem__(self, key: Any) -> Any:
        return dict.__getitem__(self, self._member(key))

    def get(self, key: Any, default: Any = None) -> Any:
        return dict.get(self, self._member(key), default)


def _double_text(value: float) -> str:
    """Double.ToString() as PowerShell prints it: integers below 1E15 without a point, exponent form otherwise."""
    if not math.isfinite(value):
        return str(value)
    if value.is_integer() and abs(value) < 1e15:
        return str(int(value))
    if 1e-4 <= abs(value) < 1e15:
        return repr(value)
    sign, digits, exponent = Decimal(repr(value)).normalize().as_tuple()
    if not isinstance(exponent, int):  # only NaN and infinity have a non-integer exponent, and they returned above
        return str(value)
    text = "".join(str(digit) for digit in digits)
    scientific = text[0] + ("." + text[1:] if len(text) > 1 else "")
    power = len(text) - 1 + exponent
    return ("-" if sign else "") + f"{scientific}E{'+' if power >= 0 else '-'}{abs(power):02d}"


def _ps_string(value: Any) -> str:
    """PowerShell [string] conversion of an evidence value."""
    if value is None:
        return ""
    if isinstance(value, bool):
        return "True" if value else "False"
    if isinstance(value, int):
        return str(value)
    if isinstance(value, float):
        return _double_text(value)
    if isinstance(value, str):
        return value
    return json.dumps(value, ensure_ascii=False)


def _ps_eq(left: Any, right: Any) -> bool:
    """PowerShell -eq with the evidence value on the left: the left operand sets the comparison type."""
    if left is None:
        return right is None
    if isinstance(left, bool):
        if isinstance(right, bool):
            return left == right
        if isinstance(right, (int, float)):
            return left == (right != 0)
        text = _ps_string(right).lower()
        if text not in ("true", "false"):
            raise VerificationError(f"Cannot convert value to Boolean: {_ps_string(right)}")
        return left == (text == "true")
    if isinstance(left, (int, float)):
        return left == _number(right, "comparison operand")
    return _ps_string(left).lower() == _ps_string(right).lower()


def _ps_ne(left: Any, right: Any) -> bool:
    return not _ps_eq(left, right)


def _ps_match(pattern: str, value: Any) -> bool:
    """PowerShell -match: case-insensitive, and '$' also matches before a final newline."""
    return re.search(pattern, _ps_string(value), re.IGNORECASE) is not None


def _truthy(value: Any) -> bool:
    """PowerShell truth value of an evidence value."""
    if value is None:
        return False
    if isinstance(value, bool):
        return value
    if isinstance(value, (int, float)):
        return value != 0
    if isinstance(value, str):
        return value != ""
    if isinstance(value, list):
        return len(value) > 0
    return True


def _number(value: Any, context: str) -> float:
    """Get-VerificationNumber: a finite number from a JSON number or numeric text."""
    parsed: float | None = None
    if isinstance(value, bool):
        parsed = None
    elif isinstance(value, (int, float)):
        try:
            parsed = float(value)
        except OverflowError:
            parsed = None
    else:
        text = _ps_string(value)
        if _FLOAT_TEXT.match(text):
            parsed = float(text)
    if parsed is None or not math.isfinite(parsed):
        raise VerificationError(f"Invalid finite number {context}: {_ps_string(value)}")
    return parsed


def _uint(value: Any, context: str) -> int:
    """Get-VerificationUInt64: digits only (via [string]), within the uint64 range."""
    text = _ps_string(value)
    if not re.match(r"[0-9]+$", text) or int(text) > UINT64_MAX:
        raise VerificationError(f"Invalid unsigned integer {context}: {_ps_string(value)}")
    return int(text)


def _ps_long(value: Any) -> int:
    """[long] conversion: integers exact, other numbers rounded half to even, empty text is 0."""
    if isinstance(value, bool):
        return int(value)
    if isinstance(value, int):
        return value
    if isinstance(value, float):
        if not math.isfinite(value):
            raise VerificationError(f"Invalid integer: {_ps_string(value)}")
        return round(value)
    text = _ps_string(value)
    if text.strip() == "":
        return 0
    if _INT_TEXT.match(text):
        return int(text)
    return round(_number(text, "integer"))


def _ps_decimal(value: Any) -> Decimal:
    """[decimal] conversion of journal text: exact, empty text is 0."""
    text = _ps_string(value)
    if text.strip() == "":
        return Decimal(0)
    if _FLOAT_TEXT.match(text):
        return Decimal(text.strip())
    raise VerificationError(f"Invalid decimal: {text}")


def _command_key(value: Any) -> str:
    """Get-VerificationCommandKey: the canonical actor|life|sequence identity."""
    assert_fields(value, ("actor", "life", "sequence"), "command identity")
    actor, life, sequence = (_uint(value[name], name) for name in ("actor", "life", "sequence"))
    if max(actor, life, sequence) > UINT32_MAX:
        raise VerificationError("Command identity exceeds its uint wire representation.")
    return f"{actor}|{life}|{sequence}"


def _elapsed_ms(ticks: int, frequency: float) -> Decimal:
    """PowerShell ([decimal]a - [decimal]b) * 1000.0 / $frequency, evaluated as System.Decimal."""
    return _DECIMAL.divide(_DECIMAL.multiply(Decimal(ticks), Decimal(1000)), _DECIMAL.plus(Decimal(frequency)))
