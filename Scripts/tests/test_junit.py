"""Regression-report controls: common.assert_junit (the JUnit gate applied to Scripts/Tests suite reports)."""
from __future__ import annotations

from pathlib import Path

from capsule import common

from ._fixtures import NOT_BEFORE, FixtureCase, write_file


class JUnitControls(FixtureCase):
    def report(self, text: str) -> Path:
        path = self.fixture("junit") / "fixture.xml"
        write_file(path, text)
        return path

    def test_valid_junit_case(self):
        path = self.report('<testsuite name="RealNamedSuite" tests="1" failures="0">'
                           '<testcase name="valid" /></testsuite>')
        common.assert_junit(path, NOT_BEFORE)

    def test_junit_hidden_failure_node(self):
        path = self.report('<testsuite tests="1" failures="0"><testcase name="hidden failure">'
                           "<failure>failed</failure></testcase></testsuite>")
        with self.assertRaises(common.VerificationError):
            common.assert_junit(path, NOT_BEFORE)

    def test_junit_missing_case_nodes(self):
        path = self.report('<testsuite tests="2" failures="0"><testcase name="missing sibling" /></testsuite>')
        with self.assertRaises(common.VerificationError):
            common.assert_junit(path, NOT_BEFORE)
