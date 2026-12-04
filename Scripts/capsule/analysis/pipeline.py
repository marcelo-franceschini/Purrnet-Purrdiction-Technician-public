"""Input pipeline analysis: analyze_input_pipeline groups the evidence of a run into cohorts and grades them."""

from __future__ import annotations

import os
from dataclasses import dataclass, field
from typing import Any

from ..common import VerificationError, assert_fields
from .constants import PIPELINE_HEADER, PIPELINE_OUTPUT, PIPELINE_SCOPE, REQUEST_FIELDS
from .evidence import _find_files, _jsonable, _read_csv, _read_json, _release, _root, _strip_eol, _target_platform, _utc_stamp, _write_json
from .values import _command_key, _number, _ps_decimal, _ps_eq, _ps_long, _ps_ne, _Record, _truthy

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
