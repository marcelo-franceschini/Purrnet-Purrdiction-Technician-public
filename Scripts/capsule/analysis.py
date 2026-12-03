"""Input timing, input pipeline and load reliability analysis.

Port of Scripts/CI/Analyze-InputTiming.ps1, Analyze-InputPipeline.ps1 and
Measure-LoadReliability.ps1. Each analysis writes the same evidence files as its
PowerShell original and returns the same data as a JSON-compatible dict.

PowerShell behaviour that decides validation outcomes is reproduced on purpose:
  - -eq, -ne, -match and -in compare strings case-insensitively, and the evidence
    value on the left sets the comparison type ("0" -ne 0 is False, "0.0" -ne 0 is True);
  - [string] turns 5.0 into "5" and 1E15 into "1E+15"; [long] and [int] round half to
    even and map "" to 0; unsigned parsing follows [uint64]::TryParse;
  - elapsed times are System.Decimal arithmetic (about 29 significant digits);
  - Get-ChildItem -Recurse skips hidden items; Import-Csv trims column names, skips blank
    lines, leaves missing trailing fields null (reported as missing) and ignores surplus values.
Deliberate departures: NaN and infinite numbers in evidence are rejected while parsing
(PowerShell 7 accepts the NaN token and reads 1e400 as Infinity); new CSV files use an
invariant '.' decimal separator; the reliability --profile value is matched
case-insensitively and echoed as typed, as the PowerShell script does.
"""
from __future__ import annotations

import argparse
import csv
import fnmatch
import json
import math
import os
import re
import stat
from collections.abc import Iterable, Sequence
from dataclasses import dataclass, field
from datetime import UTC, datetime
from decimal import ROUND_HALF_EVEN, Context, Decimal
from pathlib import Path
from typing import Any

from .common import (
    UINT32_MAX,
    UINT64_MAX,
    VerificationError,
    assert_fields,
    is_linux,
    is_windows,
    percentile,
    project_release,
    project_root,
)

TIMING_OUTPUT = "pipeline-analysis.json"
TIMING_TRIALS = "pipeline-trials.csv"
PIPELINE_OUTPUT = "input-pipeline-analysis.json"
RELIABILITY_OUTPUT = "action-reliability.json"
LATENCY_CSV = "action-latency.csv"
UNACCEPTED_CSV = "unaccepted-requests.csv"
PROFILES = ("Qualification", "Diagnostic")

REQUEST_FIELDS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter")
INGRESS_FIELDS = ("actor", "life", "sequence", "trigger", "ability", "modifier", "requestTick", "simulationTick", "counter")
ACCEPTANCE_FIELDS = ("actor", "life", "sequence", "activation", "requestTick", "serverTick", "ability", "modifier", "acceptedCounter")
PIPELINE_HEADER = ("event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,"
                   "firstTick,tickCount,counter,ability,modifier,trigger,validAim,aimX,aimY,aimZ")
TRIAL_FIELDS = ("trial", "requestedStallMs", "actualPauseMs", "actor", "life", "sequence", "originalTick",
                "sanitizerReceipts", "accepted", "freshAvailabilityToCaptureMs", "captureToAcceptanceMs")
LATENCY_FIELDS = ("role", "actor", "life", "sequence", "ability", "modifier", "requestTick", "acceptedTick",
                  "schedulingTicks", "localEmissionToServerAcceptanceMs", "requestSource")
UNACCEPTED_FIELDS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter",
                     "observedAtServerSanitizer", "observedTrigger", "observedTick", "observedOriginalTick")

TIMING_METHOD = ("Exact emission/sanitizer/acceptance identity, payload, lifetime and monotonic chronology checks; "
                 "missing requests remain in cohort.")
PIPELINE_SCOPE = ("Complete emitted Press cohort retained. An observed old/pruned copy does not establish the fate of "
                  "every resend. Repeated window headers are not physical packet identities; unlocalized losses without "
                  "physical network observation are recorded as etapa desconhecida.")
RTT_DISTINCTION = ("localEmissionToServerAcceptanceMs measures generator-to-authoritative acceptance, separate from "
                   "Transport RTT (ping) and visible UI prediction.")
RELIABILITY_SCOPE = ("Same-host monotonic counters validated against parent-process bounds during collection; generator "
                     "emission to server acceptance, including scheduling. Raw sanitizer receipts distinguish owned "
                     "inputs observed there from requests not observed there; absence is not proof of network packet "
                     "loss. This is not hardware-input latency, client-visible acknowledgment delay, arbitrary-WAN "
                     "one-way delay or a packet delivery ratio.")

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


# --------------------------------------------------------------------------- timing

def analyze_input_timing(report_root: str | os.PathLike[str]) -> dict[str, Any]:
    """Analyze-InputTiming.ps1: writes pipeline-analysis.json and pipeline-trials.csv."""
    root = _root(report_root)
    analysis_path = root / TIMING_OUTPUT
    _write_json(analysis_path, {"analysisCompleted": False, "qualification": False, "status": "INCOMPLETE"})

    result = _read_json(root / "result.json", ("completed", "sourceDigest", "configuration"))
    meta = _read_json(root / "client1.input-probe.json", ("faults", "frequency", "trialCount", "trials"))
    sample_fields = ("role", "configuration", "clockFrequency", "clockCounter", "clockRecoveredTicks", "clockSkippedTicks")
    client = _read_json(root / "client1-final.json", sample_fields)
    server = _read_json(root / "server-final.json", sample_fields)
    if (not isinstance(result["completed"], bool) or not result["completed"]
            or _uint(meta["faults"], "fixture faults") != 0
            or not _ps_match(r"^[0-9a-f]{64}$", result["sourceDigest"])
            or not _ps_match(r"^[0-9a-f]{64}$", result["configuration"])):
        raise VerificationError("Completed fault-free fixture and valid source/configuration identities required.")
    if (_ps_ne(client["role"], "client1") or _ps_ne(server["role"], "server")
            or _ps_ne(client["configuration"], result["configuration"])
            or _ps_ne(server["configuration"], result["configuration"])):
        raise VerificationError("Timing endpoint role/configuration mismatch.")
    frequency = _number(meta["frequency"], "probe frequency")
    if (frequency <= 0 or frequency != _number(client["clockFrequency"], "client frequency")
            or frequency != _number(server["clockFrequency"], "server frequency")):
        raise VerificationError("Timing evidence requires consistent positive monotonic clock frequencies.")
    count = _uint(meta["trialCount"], "trialCount")
    trial_list = meta["trials"] if isinstance(meta["trials"], list) else [meta["trials"]]
    if count < 1 or count > 32 or count > len(trial_list):
        raise VerificationError("Invalid/empty probe trial cohort.")
    trials = trial_list[:count]

    requests = _read_csv(root / "client1.requests.csv", REQUEST_FIELDS)
    ingress = _read_csv(root / "server.ingress.csv", INGRESS_FIELDS)
    acceptances = _read_csv(root / "server.acceptances.csv", ACCEPTANCE_FIELDS)
    if len(requests) != len(trials):
        raise VerificationError("Request/probe trial count mismatch.")

    request_by_key: dict[str, _Record] = {}
    for request in requests:
        key = _command_key(request)
        if key in request_by_key:
            raise VerificationError(f"Duplicate emitted request: {key}")
        request_by_key[key] = request
    ingress_by_key: dict[str, _Record] = {}
    for receipt in ingress:
        if _ps_ne(receipt["trigger"], "Press"):
            continue
        key = _command_key(receipt)
        if key in ingress_by_key:
            raise VerificationError(f"Duplicate unique sanitizer receipt: {key}")
        ingress_by_key[key] = receipt
    accepted_by_key: dict[str, _Record] = {}
    activations: set[str] = set()
    for entry in acceptances:
        key = _command_key(entry)
        activation = f"{entry['actor']}|{entry['life']}|{_uint(entry['activation'], 'activation')}"
        if key in accepted_by_key or activation.lower() in activations:
            raise VerificationError("Duplicate authoritative acceptance/activation.")
        if key not in request_by_key or key not in ingress_by_key:
            raise VerificationError(f"Acceptance lacks its exact emission and sanitizer receipt: {key}")
        request = request_by_key[key]
        receipt = ingress_by_key[key]
        if (_ps_ne(entry["ability"], request["ability"]) or _ps_ne(entry["modifier"], request["modifier"])
                or _ps_ne(entry["requestTick"], request["tick"]) or _ps_ne(receipt["ability"], request["ability"])
                or _ps_ne(receipt["requestTick"], request["tick"])):
            raise VerificationError(f"Frozen command payload mismatch: {key}")
        age = _uint(entry["serverTick"], "serverTick") - _uint(entry["requestTick"], "requestTick")
        if age < 0 or age > 6:
            raise VerificationError(f"Acceptance outside the original six-tick lifetime: {key}")
        emitted = _uint(request["emittedCounter"], "emittedCounter")
        received = _uint(receipt["counter"], "sanitizer counter")
        accepted_counter = _uint(entry["acceptedCounter"], "acceptedCounter")
        if (emitted == 0 or received < emitted or accepted_counter < received
                or accepted_counter > _uint(server["clockCounter"], "server clockCounter")):
            raise VerificationError(f"Inconsistent monotonic command chronology: {key}")
        accepted_by_key[key] = entry
        activations.add(activation.lower())

    seen_trials: set[str] = set()
    seen_ids: set[int] = set()
    rows: list[dict[str, Any]] = []
    for trial in trials:
        assert_fields(trial, ("id", "stallMs", "before", "after", "emitted", "originalTick"), "trial")
        key = _command_key(trial)
        trial_id = _uint(trial["id"], "trial id")
        if trial_id == 0 or trial_id in seen_ids or key in seen_trials or key not in request_by_key:
            raise VerificationError("Duplicate/unknown probe trial identity.")
        seen_ids.add(trial_id)
        seen_trials.add(key)
        request = request_by_key[key]
        before = _uint(trial["before"], "trial before")
        after = _uint(trial["after"], "trial after")
        emitted = _uint(trial["emitted"], "trial emitted")
        request_counter = _uint(request["emittedCounter"], "request emitted")
        stall = _uint(trial["stallMs"], "stallMs")
        if (stall > 1000 or before > after or after > request_counter or request_counter > emitted
                or emitted == 0 or emitted > _uint(client["clockCounter"], "client clockCounter")
                or _ps_ne(request["tick"], trial["originalTick"])):
            raise VerificationError("Invalid captured request identity or trial chronology.")
        actual_pause = _elapsed_ms(after - before, frequency)
        if actual_pause < max(0, stall - 2):
            raise VerificationError("Recorded client pause is shorter than the requested fixture pause.")
        accepted_entry = accepted_by_key.get(key)
        rows.append({
            "trial": trial_id,
            "requestedStallMs": stall,
            "actualPauseMs": actual_pause,
            "actor": trial["actor"],
            "life": trial["life"],
            "sequence": trial["sequence"],
            "originalTick": trial["originalTick"],
            "sanitizerReceipts": int(key in ingress_by_key),
            "accepted": accepted_entry is not None,
            "freshAvailabilityToCaptureMs": _elapsed_ms(emitted - after, frequency),
            "captureToAcceptanceMs": (
                None if accepted_entry is None
                else _elapsed_ms(_uint(accepted_entry["acceptedCounter"], "acceptedCounter") - emitted, frequency)),
        })
    if _uint(server["clockRecoveredTicks"], "server recovered") != 0 or _uint(server["clockSkippedTicks"], "server skipped") != 0:
        raise VerificationError("Client-only clock recovery appeared on server.")
    if any(row["requestedStallMs"] >= 150 for row in rows) and _uint(client["clockRecoveredTicks"], "client recovered") == 0:
        raise VerificationError("No measured skipped-client-clock recovery.")

    _write_csv(root / TIMING_TRIALS, TRIAL_FIELDS, rows)
    output = {
        "sourceDigest": result["sourceDigest"],
        "configuration": result["configuration"],
        "analysisCompleted": True,
        "qualification": False,
        "status": "ANALYZED",
        "method": TIMING_METHOD,
        "clockSkippedTicks": client["clockSkippedTicks"],
        "clockRecoveredTicks": client["clockRecoveredTicks"],
        "trials": rows,
    }
    _write_json(analysis_path, output)
    return _jsonable(output)


# --------------------------------------------------------------------------- pipeline

@dataclass
class _Cohort:
    """Per-request stage evidence gathered by analyze_input_pipeline (a PSCustomObject in the original)."""

    key: str
    request: _Record
    stage_counts: list[int] = field(default_factory=lambda: [0] * 10)
    last_stage: int = -1
    decisions: set[int] = field(default_factory=set)
    carriers: set[str] = field(default_factory=set)
    server_sanitizer: bool = False
    server_accepted: bool = False
    wire: str | None = None


def analyze_input_pipeline(report_root: str | os.PathLike[str]) -> dict[str, Any]:
    """Analyze-InputPipeline.ps1: writes input-pipeline-analysis.json."""
    root = _root(report_root)
    output_path = root / PIPELINE_OUTPUT
    _write_json(output_path, {"analysisCompleted": False, "status": "INCOMPLETE"})

    cohort: dict[str, _Cohort] = {}
    for path in _find_files(root, "*.requests.csv"):
        for request in _read_csv(path, REQUEST_FIELDS):
            key = _command_key(request)
            if key in cohort:
                raise VerificationError(f"Duplicate pipeline cohort identity: {key}")
            cohort[key] = _Cohort(key=key, request=request)
    if not cohort:
        raise VerificationError("Missing emitted request cohort for pipeline analysis.")
    lookup = {key.lower(): item for key, item in cohort.items()}  # PowerShell hashtables ignore case

    journals: list[dict[str, Any]] = []
    outside_cohort = 0
    windows = 0
    coverage: dict[str, int] = {}
    for path in _find_files(root, "*.input-pipeline.csv"):
        metadata_path = path.with_suffix(".json")
        metadata = _read_json(metadata_path, ("schemaVersion", "role", "report", "frequency"))
        report = metadata["report"]
        assert_fields(report, ("enabled", "runId", "records", "capacity", "dropped", "faults",
                               "nativeCallbackFailures", "processId"), "pipeline report")
        if (not _ps_eq(metadata["schemaVersion"], 1) or not _truthy(report["enabled"])
                or _ps_ne(report["runId"], root.name) or not _ps_eq(report["dropped"], 0)
                or not _ps_eq(report["faults"], 0) or not _ps_eq(report["nativeCallbackFailures"], 0)
                or _number(metadata["frequency"], "pipeline frequency") <= 0):
            raise VerificationError(f"Invalid/incomplete pipeline collection: {metadata_path}")
        records = 0
        with path.open(encoding="utf-8-sig") as handle:
            header = _strip_eol(handle.readline())
            if header.lower() != PIPELINE_HEADER.lower() or header == "":
                raise VerificationError(f"Pipeline CSV schema mismatch: {path.name}")
            for raw_line in handle:
                fields = _strip_eol(raw_line).split(",")
                if len(fields) != 21:
                    raise VerificationError("Truncated pipeline record.")
                records += 1
                if _ps_long(fields[0]) != records:
                    raise VerificationError("Missing/duplicate local pipeline event number.")
                stage = _ps_long(fields[1])
                decision = _ps_long(fields[2])
                if stage < 0 or stage > 9:
                    raise VerificationError("Unknown pipeline stage.")
                if _ps_eq(fields[3], "0"):
                    windows += 1
                    if stage == 3 or (stage == 4 and decision == 1):
                        tick_count = _ps_long(fields[12])
                        if tick_count <= 32:
                            for offset in range(tick_count):
                                covered = _ps_decimal(fields[11]) + offset
                                covered_key = f"{stage}|{fields[4]}|{covered}"
                                coverage[covered_key] = coverage.get(covered_key, 0) + 1
                    continue
                if _ps_ne(fields[16], "0"):
                    continue
                raw_key = f"{fields[5]}|{fields[6]}|{fields[7]}"
                item = lookup.get(raw_key.lower())
                if item is None:
                    outside_cohort += 1
                    continue
                if _ps_ne(fields[8], item.request["tick"]):
                    raise VerificationError(f"Changed original command tick in pipeline: {raw_key}")
                item.stage_counts[stage] += 1
                item.last_stage = max(item.last_stage, stage)
                if stage <= 8:
                    wire = "|".join((fields[8], fields[14], fields[15], fields[16], fields[17], fields[18], fields[19], fields[20]))
                    if item.wire is None:
                        item.wire = wire
                    elif _ps_ne(wire, item.wire):
                        raise VerificationError(f"Frozen command changed across pipeline observations: {raw_key}")
                if stage == 2:
                    item.carriers.add(f"{fields[4]}|{fields[9]}")
                if _ps_eq(metadata["role"], "server"):
                    if stage in (6, 7):
                        item.decisions.add(decision)
                    if stage == 8:
                        item.server_sanitizer = True
                    if stage == 9 and decision == 1:
                        item.server_accepted = True
        if records != _ps_long(report["records"]) or records > _ps_long(report["capacity"]):
            raise VerificationError("Pipeline record count/capacity mismatch.")
        journals.append({
            "file": str(path.relative_to(root)),
            "role": metadata["role"],
            "processId": report["processId"],
            "records": records,
        })

    if sum(1 for journal in journals if _ps_eq(journal["role"], "server")) != 1:
        raise VerificationError("Exactly one authoritative pipeline journal is required.")

    rows: list[dict[str, Any]] = []
    for item in cohort.values():
        if item.stage_counts[0] != 1 or item.stage_counts[1] < 1:
            raise VerificationError(f"Incomplete generator/capture observation: {item.key}")
        if item.server_accepted:
            for required in (2, 5, 6, 7, 8):
                if item.stage_counts[required] < 1:
                    raise VerificationError(f"Accepted command lacks stage {required} evidence: {item.key}")
        submissions = 0
        receptions = 0
        for carrier in item.carriers:
            submissions += coverage.get(f"3|{carrier}", 0)
            receptions += coverage.get(f"4|{carrier}", 0)
        if item.server_accepted:
            conclusion = "accepted"
        elif item.server_sanitizer:
            conclusion = "reached-gameplay-see-domain-rejection-events"
        elif 4 in item.decisions:
            conclusion = "original-external-tick-observed-old-or-pruned"
        elif 5 in item.decisions:
            conclusion = "external-tick-observed-too-far"
        else:
            conclusion = "etapa desconhecida"
        rows.append({
            "key": item.key,
            "originalTick": item.request["tick"],
            "lastObservedStage": item.last_stage,
            "stageCounts": list(item.stage_counts),
            "observedAtServerSanitizer": item.server_sanitizer,
            "accepted": item.server_accepted,
            "explicitQueueDecisions": sorted(item.decisions),
            "candidateWindowSubmissions": submissions,
            "candidateWindowReceptions": receptions,
            "conclusion": conclusion,
        })

    def count(conclusion: str) -> int:
        return sum(1 for row in rows if row["conclusion"] == conclusion)

    output = {
        "analysisCompleted": True,
        "qualification": False,
        "executionHeader": {"release": _release(), "utc": _utc_stamp(), "targetPlatform": _target_platform()},
        "cohort": len(rows),
        "accepted": sum(1 for row in rows if row["accepted"]),
        "rejectedAtGameplay": count("reached-gameplay-see-domain-rejection-events"),
        "lateOrPruned": count("original-external-tick-observed-old-or-pruned"),
        "tooFar": count("external-tick-observed-too-far"),
        "etapaDesconhecida": count("etapa desconhecida"),
        "duplicateQueueObservations": sum(1 for row in rows if 3 in row["explicitQueueDecisions"]),
        "windows": windows,
        "commandObservationsOutsidePressCohort": outside_cohort,
        "journals": journals,
        "requests": rows,
        "scope": PIPELINE_SCOPE,
    }
    _write_json(output_path, output)
    return _jsonable(output)


# --------------------------------------------------------------------------- reliability

def _canonical_profile(profile: str) -> str:
    """PowerShell ValidateSet: matched case-insensitively; the caller keeps the value as typed."""
    for name in PROFILES:
        if name.lower() == str(profile).lower():
            return name
    raise VerificationError(f"Unsupported profile: {profile}")


def measure_load_reliability(report_root: str | os.PathLike[str], *, allow_unaccepted: bool = False,
                             profile: str = "Qualification") -> dict[str, Any]:
    """Measure-LoadReliability.ps1: writes action-reliability.json, action-latency.csv and unaccepted-requests.csv."""
    mode = _canonical_profile(profile)
    root = _root(report_root)
    result_path = root / RELIABILITY_OUTPUT
    _write_json(result_path, {"passed": False, "status": "INCOMPLETE", "qualification": False})

    server = _read_json(root / "server-final.json", ("clockFrequency", "clockCounter", "ingress", "acceptanceAudit"))
    assert_fields(server["ingress"], ("commandsUnique", "commandOverflow", "conflictingCommands", "rejectionsByReason"),
                  "server.ingress")
    assert_fields(server["acceptanceAudit"], ("records", "dropped", "frequency"), "server.acceptanceAudit")
    frequency = _number(server["clockFrequency"], "server clock frequency")
    if frequency <= 0 or frequency != _number(server["acceptanceAudit"]["frequency"], "acceptance clock frequency"):
        raise VerificationError("Missing or inconsistent positive monotonic clock frequency.")

    problems: list[str] = []
    ingress_rows = _read_csv(root / "server.ingress.csv", INGRESS_FIELDS)
    ingress: dict[str, _Record] = {}
    for entry in ingress_rows:
        key = _command_key(entry)
        if key in ingress:
            raise VerificationError("Duplicate unique server ingress identity")
        ingress[key] = entry
    if (len(ingress_rows) != _uint(server["ingress"]["commandsUnique"], "ingress commandsUnique")
            or _uint(server["acceptanceAudit"]["dropped"], "acceptance dropped") != 0):
        raise VerificationError("Incomplete/overflowed authoritative journals.")
    if (_uint(server["ingress"]["commandOverflow"], "commandOverflow") > 0
            or _uint(server["ingress"]["conflictingCommands"], "conflictingCommands") > 0):
        problems.append("Server ingress journal overflow or conflicting command identity")

    requests: dict[str, dict[str, Any]] = {}
    for path in _find_files(root, "*.requests.csv"):
        for request in _read_csv(path, REQUEST_FIELDS):
            if not request["actor"].strip() or not request["emittedCounter"].strip():
                raise VerificationError("Request journal schema mismatch")
            key = _command_key(request)
            if key in requests:
                problems.append("Duplicate emitted identity " + key)
                continue
            requests[key] = {"data": request, "role": path.stem.replace(".requests", ""),
                             "source": str(path.relative_to(root))}

    acceptance_rows = _read_csv(root / "server.acceptances.csv", ACCEPTANCE_FIELDS)
    if len(acceptance_rows) != _uint(server["acceptanceAudit"]["records"], "acceptance records"):
        raise VerificationError("Acceptance journal count mismatch.")
    accepted: set[str] = set()
    activations: set[str] = set()
    latencies: list[float] = []
    joined: list[dict[str, Any]] = []
    for entry in acceptance_rows:
        key = _command_key(entry)
        activation = f"{entry['actor']}|{entry['life']}|{_uint(entry['activation'], 'activation')}"
        if key in accepted:
            problems.append("Duplicate authoritative command acceptance " + key)
            continue
        if activation.lower() in activations:
            problems.append("Duplicate authoritative activation " + activation)
            continue
        accepted.add(key)
        activations.add(activation.lower())
        if key not in requests:
            problems.append("Authoritative acceptance without an emitted request " + key)
            continue
        request = requests[key]
        data = request["data"]
        receipt = ingress.get(key)
        if (receipt is None or _ps_ne(receipt["trigger"], "Press") or _ps_ne(receipt["ability"], data["ability"])
                or _ps_ne(receipt["requestTick"], data["tick"])):
            problems.append("Accepted action lacks matching raw owned-input sanitizer receipt " + key)
        if (_ps_ne(entry["ability"], data["ability"]) or _ps_ne(entry["modifier"], data["modifier"])
                or _ps_ne(entry["requestTick"], data["tick"])):
            problems.append("Frozen request payload mismatch " + key)
        age = _uint(entry["serverTick"], "serverTick") - _uint(entry["requestTick"], "requestTick")
        if age < 0 or age > 6:
            problems.append("Authoritative acceptance outside original request lifetime " + key)
        emitted_counter = _uint(data["emittedCounter"], "emittedCounter")
        accepted_counter = _uint(entry["acceptedCounter"], "acceptedCounter")
        if receipt is not None:
            received = _uint(receipt["counter"], "sanitizer counter")
            if received < emitted_counter or received > accepted_counter:
                problems.append("Inconsistent sanitizer chronology " + key)
        if accepted_counter > _uint(server["clockCounter"], "server clockCounter"):
            problems.append("Acceptance exceeds final clock " + key)
        delay = _elapsed_ms(accepted_counter - emitted_counter, frequency)
        if delay < 0:
            problems.append("Negative delay: clock/correlation mismatch " + key)
        else:
            latencies.append(float(delay))
        joined.append({
            "role": request["role"], "actor": entry["actor"], "life": entry["life"], "sequence": entry["sequence"],
            "ability": entry["ability"], "modifier": entry["modifier"], "requestTick": entry["requestTick"],
            "acceptedTick": entry["serverTick"], "schedulingTicks": age,
            "localEmissionToServerAcceptanceMs": delay, "requestSource": request["source"],
        })

    if not requests or not accepted:
        problems.append("Missing request/acceptance evidence")
    rate = len(accepted) / float(len(requests)) if requests else 0
    if not allow_unaccepted:
        if mode == "Qualification" and len(accepted) != len(requests):
            problems.append("Qualification requires every legal emitted request to have one valid authoritative acceptance.")
        elif mode == "Diagnostic" and rate < 0.99:
            problems.append("Diagnostic unique legal action acceptance below 99%.")

    unaccepted: list[dict[str, Any]] = []
    for key, request in requests.items():
        if key in accepted:
            continue
        data = request["data"]
        receipt = ingress.get(key)
        unaccepted.append({
            "actor": data["actor"], "life": data["life"], "sequence": data["sequence"], "tick": data["tick"],
            "ability": data["ability"], "modifier": data["modifier"], "emittedCounter": data["emittedCounter"],
            "observedAtServerSanitizer": receipt is not None,
            "observedTrigger": None if receipt is None else receipt["trigger"],
            "observedTick": None if receipt is None else receipt["simulationTick"],
            "observedOriginalTick": None if receipt is None else receipt["requestTick"],
        })
    observed = sum(1 for item in unaccepted if item["observedAtServerSanitizer"])

    result: dict[str, Any] = {
        "passed": not problems,
        "executionHeader": {
            "release": _release(),
            "utc": _utc_stamp(),
            "targetPlatform": _target_platform(),
            "profile": profile,
            "rttVsActionDistinction": RTT_DISTINCTION,
        },
        "attemptedUnique": len(requests),
        "acceptedUnique": len(accepted),
        "unacceptedUnique": len(requests) - len(accepted),
        "unacceptedObservedAtSanitizer": observed,
        "unacceptedNotObservedAtSanitizer": len(unaccepted) - observed,
        "serverRejectionsByReason": server["ingress"]["rejectionsByReason"],
        "acceptanceRate": rate,
        "localEmissionToServerAcceptanceMs": {
            "p50": percentile(latencies, 0.5),
            "p95": percentile(latencies, 0.95),
            "p99": percentile(latencies, 0.99),
            "maximum": max(latencies) if latencies else None,
            "minimum": min(latencies) if latencies else None,
        },
        "counterFrequency": frequency,
        "scope": RELIABILITY_SCOPE,
        "problems": list(problems),
    }
    result["profile"] = profile
    result["qualification"] = mode == "Qualification" and not allow_unaccepted and not problems
    result["status"] = ("FAIL" if problems
                        else "DIAGNOSTIC" if allow_unaccepted or mode == "Diagnostic" else "PASS")

    _write_csv(root / LATENCY_CSV, LATENCY_FIELDS, joined)
    _write_csv(root / UNACCEPTED_CSV, UNACCEPTED_FIELDS, unaccepted)
    _write_json(result_path, result)
    if problems:
        raise VerificationError("; ".join(problems))
    return _jsonable(result)


# --------------------------------------------------------------------------- command line

def run(args: argparse.Namespace) -> int:
    if args.analysis == "timing":
        result = analyze_input_timing(args.report_root)
        _print_trials(result["trials"])
    elif args.analysis == "pipeline":
        result = analyze_input_pipeline(args.report_root)
        output = _root(args.report_root) / PIPELINE_OUTPUT
        print(f"Analyzed pipeline cohort: {result['cohort']} requests; retained per-identity stage coverage: {output}")
    else:
        result = measure_load_reliability(args.report_root, allow_unaccepted=args.allow_unaccepted, profile=args.profile)
        print(f"{result['status']} unique request/acceptance identities: {result['acceptedUnique']}/{result['attemptedUnique']}")
    return 0


def _print_trials(rows: Sequence[dict[str, Any]]) -> None:
    """The console table Analyze-InputTiming.ps1 prints after writing its files."""
    columns = ("trial", "requestedStallMs", "sanitizerReceipts", "accepted", "captureToAcceptanceMs")
    table = [[_csv_text(row[name]) for name in columns] for row in rows]
    widths = [max([len(name)] + [len(line[index]) for line in table]) for index, name in enumerate(columns)]
    print("  ".join(name.ljust(width) for name, width in zip(columns, widths, strict=True)).rstrip())
    for line in table:
        print("  ".join(text.ljust(width) for text, width in zip(line, widths, strict=True)).rstrip())


def _profile_argument(text: str) -> str:
    try:
        _canonical_profile(text)
    except VerificationError:
        raise argparse.ArgumentTypeError(f"invalid choice: {text!r} (choose from {', '.join(PROFILES)})") from None
    return text


def register(subparsers: Any) -> None:
    timing = subparsers.add_parser("analyze-timing", help="Analyze input timing probe evidence.")
    timing.add_argument("--report-root", required=True, help="Directory holding the timing probe evidence.")
    timing.set_defaults(func=run, analysis="timing")

    pipeline = subparsers.add_parser("analyze-pipeline", help="Analyze the input pipeline journals of a load run.")
    pipeline.add_argument("--report-root", required=True, help="Directory holding the load run evidence.")
    pipeline.set_defaults(func=run, analysis="pipeline")

    reliability = subparsers.add_parser("measure-reliability", help="Measure action acceptance reliability and latency.")
    reliability.add_argument("--report-root", required=True, help="Directory holding the load run evidence.")
    reliability.add_argument("--allow-unaccepted", action="store_true",
                             help="Report unaccepted requests without failing the qualification rule.")
    reliability.add_argument("--profile", type=_profile_argument, default="Qualification",
                             help="Qualification (default) or Diagnostic.")
    reliability.set_defaults(func=run, analysis="reliability")
