"""Input-pipeline controls: analysis.analyze_input_pipeline (the port of Analyze-InputPipeline.ps1)."""
from __future__ import annotations

import os
from pathlib import Path
from typing import Any

from capsule import analysis, common

from ._fixtures import FREQUENCY, PIPELINE_HEADER, FixtureCase, write_file, write_json, write_request_journal


def write_pipeline_journals(fixture: Path, *, skip_capture: bool = False, dropped: int = 0,
                            frozen_payload: bool = False) -> None:
    """The emitted request plus the generator (client1) and authority (server) pipeline journals for it.

    skip_capture omits the generator's stage-0 capture; dropped sets the collector drop count; frozen_payload changes
    the server's aimX at stage 5 so the payload differs from the generator's observations.
    """
    write_request_journal(fixture)
    for role in ("client1", "server"):
        stages = (5, 6, 7, 8, 9) if role == "server" else (0, 1, 2)
        lines = [PIPELINE_HEADER]
        events = 0
        for stage in stages:
            if skip_capture and stage == 0:
                continue
            events += 1
            aim_x = 1 if frozen_payload and stage == 5 else 0
            decision = 2 if stage == 6 else 1
            lines.append(f"{events},{stage},{decision},1,1,3,1,1,100,100,101,100,1,100100,2,0,0,1,{aim_x},0,0")
        write_file(fixture / f"{role}.input-pipeline.csv", "\n".join(lines) + "\n")
        write_json(fixture / f"{role}.input-pipeline.json", {
            "schemaVersion": 1, "role": role, "frequency": FREQUENCY,
            "report": {"enabled": True, "runId": fixture.name, "records": events, "capacity": 100,
                       "dropped": dropped, "faults": 0, "nativeCallbackFailures": 0, "processId": os.getpid()},
        })


class PipelineControls(FixtureCase):
    def journals(self, name: str, **options: Any) -> Path:
        fixture = self.fixture(name)
        write_pipeline_journals(fixture, **options)
        return fixture

    def assertRejected(self, fixture: Path) -> None:
        with self.assertRaises(common.VerificationError):
            analysis.analyze_input_pipeline(fixture)

    def test_valid_pipeline(self):
        analysis.analyze_input_pipeline(self.journals("valid-pipeline"))

    def test_pipeline_missing_capture(self):
        self.assertRejected(self.journals("pipeline-missing-capture", skip_capture=True))

    def test_pipeline_collector_drop(self):
        self.assertRejected(self.journals("pipeline-collector-drop", dropped=1))

    def test_pipeline_frozen_payload_changed(self):
        self.assertRejected(self.journals("pipeline-frozen-payload-changed", frozen_payload=True))
