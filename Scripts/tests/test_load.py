"""Load-reliability controls: analysis.measure_load_reliability (the port of Measure-LoadReliability.ps1).

capsule.load.measure_reliability is deliberately not used: it returns a result with problems instead of raising, so it
cannot express "rejected". The analysis function raises VerificationError exactly as the PowerShell script threw.
"""
from __future__ import annotations

from pathlib import Path

from capsule import analysis, common

from ._fixtures import (ACCEPTANCE_COLUMNS, INGRESS_COLUMNS, REQUEST_COLUMNS, FixtureCase, edit_json, write_csv,
                        write_timing_evidence)


def write_run_with_one_missing_command(fixture: Path) -> None:
    """100 emitted commands; the server accepts 99 of them and the final telemetry says so."""
    emissions = [{"actor": 3, "life": 1, "sequence": sequence, "tick": 100 + 20 * sequence, "ability": "Bolt",
                  "modifier": "None", "emittedCounter": 100000 + 1000 * sequence} for sequence in range(1, 101)]
    write_csv(fixture / "client1.requests.csv", REQUEST_COLUMNS, emissions)
    write_csv(fixture / "server.ingress.csv", INGRESS_COLUMNS, [{
        "actor": e["actor"], "life": e["life"], "sequence": e["sequence"], "trigger": "Press", "ability": e["ability"],
        "modifier": e["modifier"], "requestTick": e["tick"], "simulationTick": e["tick"] + 1,
        "counter": e["emittedCounter"] + 50,
    } for e in emissions])
    write_csv(fixture / "server.acceptances.csv", ACCEPTANCE_COLUMNS, [{
        "actor": e["actor"], "life": e["life"], "sequence": e["sequence"], "activation": e["sequence"],
        "ability": e["ability"], "modifier": e["modifier"], "requestTick": e["tick"], "serverTick": e["tick"] + 1,
        "acceptedCounter": e["emittedCounter"] + 100,
    } for e in emissions[:99]])

    def close_out(final):
        final["ingress"]["commandsUnique"] = 100
        final["acceptanceAudit"]["records"] = 99
        final["clockCounter"] = 300000

    edit_json(fixture / "server-final.json", close_out)


class LoadControls(FixtureCase):
    def evidence(self, name: str) -> Path:
        return write_timing_evidence(self.fixture(name))

    def assertRejected(self, fixture: Path) -> None:
        with self.assertRaises(common.VerificationError):
            analysis.measure_load_reliability(fixture)

    def test_valid_load(self):
        analysis.measure_load_reliability(self.evidence("valid-load"))

    def test_one_missing_command(self):
        fixture = self.evidence("one-missing-command")
        write_run_with_one_missing_command(fixture)
        self.assertRejected(fixture)

    def test_missing_ingress_journal(self):
        fixture = self.evidence("missing-ingress-journal")
        (fixture / "server.ingress.csv").rename(fixture / "missing-ingress.csv")
        self.assertRejected(fixture)

    def test_acceptance_overflow(self):
        fixture = self.evidence("acceptance-overflow")

        def overflow(final):
            final["acceptanceAudit"]["dropped"] = 1

        edit_json(fixture / "server-final.json", overflow)
        self.assertRejected(fixture)
