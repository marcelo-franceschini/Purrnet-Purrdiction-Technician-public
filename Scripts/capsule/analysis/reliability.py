"""Load reliability analysis: measure_load_reliability and the profile check it applies."""

from __future__ import annotations

import os
from typing import Any

from ..common import VerificationError, assert_fields, percentile
from .constants import (
    ACCEPTANCE_FIELDS,
    INGRESS_FIELDS,
    LATENCY_CSV,
    LATENCY_FIELDS,
    PROFILES,
    RELIABILITY_OUTPUT,
    RELIABILITY_SCOPE,
    REQUEST_FIELDS,
    RTT_DISTINCTION,
    UNACCEPTED_CSV,
    UNACCEPTED_FIELDS,
)
from .evidence import _find_files, _jsonable, _read_csv, _read_json, _release, _root, _target_platform, _utc_stamp, _write_csv, _write_json
from .values import _command_key, _elapsed_ms, _number, _ps_ne, _Record, _uint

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
