"""Reliability summary of a combat load run.

Uses capsule.analysis.measure_load_reliability when that module exists; otherwise the inline implementation.
"""

from __future__ import annotations

import glob
import json
import os
from collections.abc import Callable
from pathlib import Path
from typing import Any

from .. import common
from ..common import VerificationError
from .constants import ACCEPTANCE_FIELDS, INGRESS_FIELDS, LATENCY_COLUMNS, RELIABILITY_SCOPE, REQUEST_FIELDS, RTT_DISTINCTION, UNACCEPTED_COLUMNS
from .helpers import _utc_text, _write_rows


def _analysis_hook() -> Callable[..., dict[str, Any]] | None:
    """capsule.analysis.measure_load_reliability when that module exists; otherwise the inline implementation."""
    try:
        from .. import analysis
    except ImportError:
        return None
    return getattr(analysis, "measure_load_reliability", None)


# --------------------------------------------------------------------------- journal analysis

def measure_reliability(reports: str | os.PathLike[str], *, allow_unaccepted: bool = False,
                        profile: str = "Qualification", release: str = "", target: str = "") -> dict[str, Any]:
    """Action reliability over the server and client journals (Measure-LoadReliability.ps1 semantics).

    Uses capsule.analysis.measure_load_reliability when that exists; the inline function below is the source
    of truth. Returns the result dict, writes action-reliability.json, unaccepted-requests.csv and
    action-latency.csv, and does not raise for ordinary problems (the caller decides); it raises
    VerificationError only for missing or malformed evidence.
    """
    output = Path(reports) / "action-reliability.json"
    hook = _analysis_hook()
    try:
        if hook is not None:
            result = hook(Path(reports), allow_unaccepted=allow_unaccepted, profile=profile)
        else:
            result = _measure_reliability_inline(Path(reports), allow_unaccepted=allow_unaccepted,
                                                 profile=profile, release=release, target=target)
    except VerificationError as exc:
        # The shared implementation writes its evidence and then raises "; ".join(problems). Only that exact
        # message is accepted as problems; any other error (missing or malformed evidence) is re-raised.
        written = json.loads(output.read_text(encoding="utf-8")) if output.is_file() else {}
        problems = written.get("problems") or []
        if not problems or "; ".join(problems) != str(exc):
            raise
        result = written
    result.setdefault("problemCount", len(result.get("problems") or []))
    latency = result.get("localEmissionToServerAcceptanceMs") or {}
    result.setdefault("emissionToAcceptanceMs", {"p50": latency.get("p50"), "p95": latency.get("p95"),
                                                 "p99": latency.get("p99"), "max": latency.get("maximum")})
    output.write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result


def _measure_reliability_inline(reports: Path, *, allow_unaccepted: bool, profile: str, release: str,
                                target: str) -> dict[str, Any]:
    output = reports / "action-reliability.json"
    output.write_text(json.dumps({"passed": False, "status": "INCOMPLETE", "qualification": False}, indent=2),
                      encoding="utf-8")
    server = common.read_json(reports / "server-final.json",
                              ("clockFrequency", "clockCounter", "ingress", "acceptanceAudit"))
    common.assert_fields(server["ingress"], ("commandsUnique", "commandOverflow", "conflictingCommands",
                                             "rejectionsByReason"), "server.ingress")
    common.assert_fields(server["acceptanceAudit"], ("records", "dropped", "frequency"), "server.acceptanceAudit")
    frequency = common.number(server["clockFrequency"], "server clock frequency")
    if frequency <= 0 or frequency != common.number(server["acceptanceAudit"]["frequency"],
                                                    "acceptance clock frequency"):
        raise VerificationError("Missing or inconsistent positive monotonic clock frequency.")

    problems: list[str] = []
    ingress_rows = common.read_csv(reports / "server.ingress.csv", INGRESS_FIELDS)
    ingress: dict[str, dict[str, str]] = {}
    for entry in ingress_rows:
        key = common.command_key(entry)
        if key in ingress:
            raise VerificationError("Duplicate unique server ingress identity")
        ingress[key] = entry
    if (len(ingress_rows) != common.uint64(server["ingress"]["commandsUnique"], "ingress commandsUnique")
            or common.uint64(server["acceptanceAudit"]["dropped"], "acceptance dropped") != 0):
        raise VerificationError("Incomplete/overflowed authoritative journals.")
    if (common.uint64(server["ingress"]["commandOverflow"], "commandOverflow") > 0
            or common.uint64(server["ingress"]["conflictingCommands"], "conflictingCommands") > 0):
        problems.append("Server ingress journal overflow or conflicting command identity")

    requests: dict[str, dict[str, Any]] = {}
    for path in sorted(glob.glob(str(reports / "**" / "*.requests.csv"), recursive=True)):
        source = Path(path)
        role = source.name.replace(".requests.csv", "")
        for entry in common.read_csv(source, REQUEST_FIELDS):
            if not entry["actor"] or not entry["emittedCounter"]:
                raise VerificationError("Request journal schema mismatch")
            key = common.command_key(entry)
            if key in requests:
                problems.append("Duplicate emitted identity " + key)
                continue
            requests[key] = {"data": entry, "role": role, "source": source.relative_to(reports).as_posix()}

    acceptances = common.read_csv(reports / "server.acceptances.csv", ACCEPTANCE_FIELDS)
    if len(acceptances) != common.uint64(server["acceptanceAudit"]["records"], "acceptance records"):
        raise VerificationError("Acceptance journal count mismatch.")
    accepted: dict[str, bool] = {}
    activations: dict[str, bool] = {}
    latencies: list[float] = []
    joined: list[dict[str, Any]] = []
    for entry in acceptances:
        key = common.command_key(entry)
        activation = f"{entry['actor']}|{entry['life']}|{common.uint64(entry['activation'], 'activation')}"
        if key in accepted:
            problems.append("Duplicate authoritative command acceptance " + key)
            continue
        if activation in activations:
            problems.append("Duplicate authoritative activation " + activation)
            continue
        accepted[key] = activations[activation] = True
        if key not in requests:
            problems.append("Authoritative acceptance without an emitted request " + key)
            continue
        request = requests[key]
        data = request["data"]
        receipt = ingress.get(key)
        if (receipt is None or receipt["trigger"] != "Press" or receipt["ability"] != data["ability"]
                or receipt["requestTick"] != data["tick"]):
            problems.append("Accepted action lacks matching raw owned-input sanitizer receipt " + key)
        if entry["ability"] != data["ability"] or entry["modifier"] != data["modifier"] or entry["requestTick"] != data["tick"]:
            problems.append("Frozen request payload mismatch " + key)
        age = common.uint64(entry["serverTick"], "serverTick") - common.uint64(entry["requestTick"], "requestTick")
        if age < 0 or age > 6:
            problems.append("Authoritative acceptance outside original request lifetime " + key)
        emitted = common.uint64(data["emittedCounter"], "emittedCounter")
        accepted_counter = common.uint64(entry["acceptedCounter"], "acceptedCounter")
        if receipt is not None:
            received = common.uint64(receipt["counter"], "sanitizer counter")
            if received < emitted or received > accepted_counter:
                problems.append("Inconsistent sanitizer chronology " + key)
        if accepted_counter > common.uint64(server["clockCounter"], "server clockCounter"):
            problems.append("Acceptance exceeds final clock " + key)
        delay = (accepted_counter - emitted) * 1000.0 / frequency
        if delay < 0:
            problems.append("Negative delay: clock/correlation mismatch " + key)
        else:
            latencies.append(delay)
        joined.append({"role": request["role"], "actor": entry["actor"], "life": entry["life"],
                       "sequence": entry["sequence"], "ability": entry["ability"], "modifier": entry["modifier"],
                       "requestTick": entry["requestTick"], "acceptedTick": entry["serverTick"],
                       "schedulingTicks": age, "localEmissionToServerAcceptanceMs": delay,
                       "requestSource": request["source"]})
    if not requests or not accepted:
        problems.append("Missing request/acceptance evidence")
    rate = len(accepted) / len(requests) if requests else 0.0
    if not allow_unaccepted:
        if profile == "Qualification" and len(accepted) != len(requests):
            problems.append("Qualification requires every legal emitted request to have one valid authoritative "
                            "acceptance.")
        elif profile == "Diagnostic" and rate < 0.99:
            problems.append("Diagnostic unique legal action acceptance below 99%.")

    unaccepted_rows: list[dict[str, Any]] = []
    for key in (k for k in requests if k not in accepted):
        item = requests[key]
        data = item["data"]
        receipt = ingress.get(key)
        unaccepted_rows.append({
            "key": key, "role": item["role"], "actor": data["actor"], "life": data["life"],
            "sequence": data["sequence"], "tick": data["tick"], "ability": data["ability"],
            "modifier": data["modifier"], "emittedCounter": data["emittedCounter"],
            "observedAtServerSanitizer": receipt is not None,
            "observedTrigger": receipt["trigger"] if receipt else "",
            "observedTick": receipt["simulationTick"] if receipt else "",
            "observedOriginalTick": receipt["requestTick"] if receipt else "",
        })
    _write_rows(reports / "unaccepted-requests.csv", UNACCEPTED_COLUMNS, unaccepted_rows)
    _write_rows(reports / "action-latency.csv", LATENCY_COLUMNS, joined)

    observed = sum(1 for row in unaccepted_rows if row["observedAtServerSanitizer"])
    result = {
        "passed": not problems,
        "executionHeader": {"release": release, "utc": _utc_text(), "targetPlatform": target, "profile": profile,
                            "rttVsActionDistinction": RTT_DISTINCTION},
        "attemptedUnique": len(requests),
        "acceptedUnique": len(accepted),
        "unacceptedUnique": len(unaccepted_rows),
        "unacceptedObservedAtSanitizer": observed,
        "unacceptedNotObservedAtSanitizer": len(unaccepted_rows) - observed,
        "serverRejectionsByReason": server["ingress"]["rejectionsByReason"],
        "acceptanceRate": rate,
        "localEmissionToServerAcceptanceMs": {
            "p50": common.percentile(latencies, 0.5), "p95": common.percentile(latencies, 0.95),
            "p99": common.percentile(latencies, 0.99), "maximum": max(latencies, default=None),
            "minimum": min(latencies, default=None)},
        "emissionToAcceptanceMs": {
            "p50": common.percentile(latencies, 0.5), "p95": common.percentile(latencies, 0.95),
            "p99": common.percentile(latencies, 0.99), "max": max(latencies, default=None)},
        "counterFrequency": frequency,
        "scope": RELIABILITY_SCOPE,
        "profile": profile,
        "qualification": profile == "Qualification" and not allow_unaccepted and not problems,
        "status": "FAIL" if problems else ("DIAGNOSTIC" if allow_unaccepted or profile == "Diagnostic" else "PASS"),
        "problems": problems,
        "problemCount": len(problems),
    }
    output.write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result
