"""Observer-comparison controls: qualification.compare_input_observation (the port of Compare-InputObservation.ps1)."""
from __future__ import annotations

from pathlib import Path

from capsule import common, qualification

from ._fixtures import FixtureCase, make_repository, qualification_documents, write_json


class ObserverControls(FixtureCase):
    def paired_runs(self, *, observed_mean: float = 1.02, observed_clients: int | None = None,
                    accepted: int = 20) -> tuple[Path, Path]:
        """A control run with the observer off and an observed run with input tracing on (PS $offRoot, $onRoot)."""
        repository = make_repository(self.fixture("repository"))
        result, _metrics, _reliability = qualification_documents(repository)
        base = self.fixture("observer")
        off, on = base / "off", base / "on"
        write_json(off / "result.json", result)
        observed = dict(result, inputTrace=True)
        if observed_clients is not None:
            observed["clients"] = observed_clients
        write_json(on / "result.json", observed)
        write_json(off / "server.performance.json", {"forward": {"totalMs": {"mean": 1, "count": 7200}}})
        write_json(on / "server.performance.json", {"forward": {"totalMs": {"mean": observed_mean, "count": 7200}}})
        write_json(on / "input-pipeline-analysis.json", {
            "analysisCompleted": True, "cohort": 20, "accepted": accepted,
            "journals": [{"role": "server"}, {"role": "client1"}, {"role": "client2"}],
        })
        return off, on

    def test_valid_observer_comparison(self):
        off, on = self.paired_runs()
        qualification.compare_input_observation(off, on)

    def test_observer_overhead_exceeded(self):
        off, on = self.paired_runs(observed_mean=1.1)
        with self.assertRaises(common.VerificationError):
            qualification.compare_input_observation(off, on)

    def test_observer_workload_mismatch(self):
        off, on = self.paired_runs(observed_clients=8)
        with self.assertRaises(common.VerificationError):
            qualification.compare_input_observation(off, on)

    def test_observer_missing_cohort(self):
        off, on = self.paired_runs(accepted=19)
        with self.assertRaises(common.VerificationError):
            qualification.compare_input_observation(off, on)
