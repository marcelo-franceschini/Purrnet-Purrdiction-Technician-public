"""Input-timing controls: analysis.analyze_input_timing (the port of Analyze-InputTiming.ps1)."""
from __future__ import annotations

from pathlib import Path

from capsule import analysis, common

from ._fixtures import (ACCEPTANCE_COLUMNS, INGRESS_COLUMNS, FixtureCase, edit_csv, edit_json, write_file,
                        write_timing_evidence)


class TimingControls(FixtureCase):
    def evidence(self, name: str) -> Path:
        return write_timing_evidence(self.fixture(name))

    def assertRejected(self, fixture: Path) -> None:
        with self.assertRaises(common.VerificationError):
            analysis.analyze_input_timing(fixture)

    def test_valid_timing_evidence(self):
        analysis.analyze_input_timing(self.evidence("valid-timing-evidence"))

    def test_missing_sanitizer_receipt(self):
        fixture = self.evidence("missing-sanitizer-receipt")
        write_file(fixture / "server.ingress.csv", ",".join(INGRESS_COLUMNS) + "\n")
        self.assertRejected(fixture)

    def test_expired_acceptance(self):
        fixture = self.evidence("expired-acceptance")
        edit_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, lambda rows: [dict(rows[0], serverTick="500")])
        self.assertRejected(fixture)

    def test_fixture_pause_was_not_executed(self):
        fixture = self.evidence("fixture-pause-was-not-executed")

        def pause_not_executed(probe):
            probe["trials"][0]["stallMs"] = 500

        edit_json(fixture / "client1.input-probe.json", pause_not_executed)
        self.assertRejected(fixture)

    def test_mismatched_accepted_ability(self):
        fixture = self.evidence("mismatched-accepted-ability")
        edit_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, lambda rows: [dict(rows[0], ability="Charge")])
        self.assertRejected(fixture)

    def test_mismatched_accepted_modifier(self):
        fixture = self.evidence("mismatched-accepted-modifier")
        edit_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, lambda rows: [dict(rows[0], modifier="Stun")])
        self.assertRejected(fixture)

    def test_negative_authoritative_age(self):
        fixture = self.evidence("negative-authoritative-age")
        edit_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, lambda rows: [dict(rows[0], serverTick="99")])
        self.assertRejected(fixture)

    def test_duplicate_acceptance(self):
        fixture = self.evidence("duplicate-acceptance")
        edit_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, lambda rows: rows + rows)
        self.assertRejected(fixture)

    def test_zero_clock_frequency(self):
        fixture = self.evidence("zero-clock-frequency")

        def zero_frequency(probe):
            probe["frequency"] = 0

        edit_json(fixture / "client1.input-probe.json", zero_frequency)
        self.assertRejected(fixture)

    def test_missing_clock_field(self):
        fixture = self.evidence("missing-clock-field")

        def drop_recovered_ticks(final):
            del final["clockRecoveredTicks"]

        edit_json(fixture / "server-final.json", drop_recovered_ticks)
        self.assertRejected(fixture)

    def test_incompatible_endpoint_configuration(self):
        fixture = self.evidence("incompatible-endpoint-configuration")

        def other_configuration(final):
            final["configuration"] = "c" * 64

        edit_json(fixture / "server-final.json", other_configuration)
        self.assertRejected(fixture)
