"""Input timing analysis: analyze_input_timing grades the timing trials of an input-timing run."""

from __future__ import annotations

import os
from typing import Any

from ..common import VerificationError, assert_fields
from .constants import ACCEPTANCE_FIELDS, INGRESS_FIELDS, REQUEST_FIELDS, TIMING_METHOD, TIMING_OUTPUT, TIMING_TRIALS, TRIAL_FIELDS
from .evidence import _jsonable, _read_csv, _read_json, _root, _write_csv, _write_json
from .values import _command_key, _elapsed_ms, _number, _ps_match, _ps_ne, _Record, _uint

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
