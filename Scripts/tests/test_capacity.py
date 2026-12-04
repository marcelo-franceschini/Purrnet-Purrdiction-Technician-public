"""Capacity-budget controls: qualification.test_load_qualification (the port of Test-LoadQualification.ps1).

Budgets come from the real Scripts/CI/qualification-profile.json, the same file the PowerShell gate read.
"""
from __future__ import annotations

from collections.abc import Callable
from typing import Any

from capsule import common, qualification

from ._fixtures import FixtureCase, make_repository, qualification_documents, write_qualification_run


class CapacityControls(FixtureCase):
    def run_gate(self, mutate: Callable[[dict[str, Any], dict[str, Any], dict[str, Any]], None] | None = None) -> None:
        repository = make_repository(self.fixture("repository"))
        documents = qualification_documents(repository)
        if mutate is not None:
            mutate(*documents)
        report = write_qualification_run(self.fixture("run"), *documents)
        qualification.test_load_qualification(report, repository)

    def assertRejected(self, mutate: Callable[[dict[str, Any], dict[str, Any], dict[str, Any]], None]) -> None:
        with self.assertRaises(common.VerificationError):
            self.run_gate(mutate)

    def test_valid_capacity_budgets(self):
        self.run_gate()

    def test_capacity_cpu_budget_exceeded(self):
        def mutate(result, metrics, reliability):
            metrics["machineCpuPercentMean"] = 86

        self.assertRejected(mutate)

    def test_capacity_memory_floor_violated(self):
        def mutate(result, metrics, reliability):
            metrics["minimumFreePhysicalMiB"] = 767

        self.assertRejected(mutate)

    def test_capacity_latency_budget_exceeded(self):
        def mutate(result, metrics, reliability):
            reliability["localEmissionToServerAcceptanceMs"]["p95"] = 201

        self.assertRejected(mutate)

    def test_capacity_missing_cpu_measurement(self):
        def mutate(result, metrics, reliability):
            del metrics["machineCpuPercentMean"]

        self.assertRejected(mutate)

    def test_capacity_missing_forward_samples(self):
        def mutate(result, metrics, reliability):
            metrics["serverForward"]["count"] = 0

        self.assertRejected(mutate)

    def test_capacity_partial_duration(self):
        def mutate(result, metrics, reliability):
            metrics["sampledSteadySeconds"] = 30

        self.assertRejected(mutate)

    def test_capacity_traced_run(self):
        def mutate(result, metrics, reliability):
            result["inputTrace"] = True

        self.assertRejected(mutate)

    def test_capacity_missing_legal_command(self):
        def mutate(result, metrics, reliability):
            reliability["acceptedUnique"] = 19
            reliability["unacceptedUnique"] = 1

        self.assertRejected(mutate)

    def test_capacity_other_source(self):
        def mutate(result, metrics, reliability):
            result["sourceDigest"] = "f" * 64

        self.assertRejected(mutate)

    def test_capacity_journal_cohort_omitted(self):
        def mutate(result, metrics, reliability):
            reliability["attemptedUnique"] = 10
            reliability["acceptedUnique"] = 10

        self.assertRejected(mutate)
