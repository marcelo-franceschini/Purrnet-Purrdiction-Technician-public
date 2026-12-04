import io
import json
import os
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

from capsule import verification
from capsule.common import VerificationError

COMMIT = "a" * 40


def write_unity_project(root: Path) -> None:
    """The few project files verify() reads for the receipt's build inputs."""
    (root / "ProjectSettings").mkdir(parents=True)
    (root / "Packages").mkdir()
    (root / "ProjectSettings" / "ProjectVersion.txt").write_text("m_EditorVersion: 6000.6.8f1\n", encoding="utf-8")
    (root / "ProjectSettings" / "ProjectSettings.asset").write_text("  scriptingBackend:\n    Standalone: 0\n", encoding="utf-8")
    (root / "Packages" / "manifest.json").write_text("{\"dependencies\": {}}", encoding="utf-8")
    (root / "Packages" / "packages-lock.json").write_text("{}", encoding="utf-8")


class FailedRunReceiptTests(unittest.TestCase):
    """verify() on a throwaway project whose first real phase fails: the receipt it leaves behind."""

    def failing_verify(self, scratch: str, address: str) -> dict:
        root = Path(scratch) / "project"
        root.mkdir()
        write_unity_project(root)
        git = subprocess.CompletedProcess(["git"], 0, stdout=COMMIT + "\n", stderr="")
        with (
            mock.patch.dict(os.environ, {"XDG_CACHE_HOME": scratch}),
            mock.patch.object(verification.common, "project_root", return_value=root),
            mock.patch.object(verification.common, "resolve_target", return_value="Linux"),
            mock.patch.object(verification.common, "project_release", return_value="0.0.0"),
            mock.patch.object(verification.common, "assert_runner", return_value=None),
            mock.patch.object(verification.common, "source_digest", return_value="digest"),
            mock.patch.object(verification.subprocess, "run", return_value=git),
            mock.patch("capsule.repo_checks.check", return_value={}),
            mock.patch("capsule.environment.check", return_value={"editorPath": "/opt/unity"}),
            mock.patch.object(verification, "run_tool_tests", side_effect=VerificationError("boom")),
            redirect_stdout(io.StringIO()),
            self.assertRaises(VerificationError),
        ):
            verification.verify(root, checks_only=True, non_loopback_address=address)
        receipts = sorted((root / "TestResults" / "Verification").glob("*.json"))
        self.assertEqual(len(receipts), 1)
        return json.loads(receipts[0].read_text(encoding="utf-8"))

    def test_receipt_names_the_failing_phase_and_times_the_phases_before_it(self):
        with tempfile.TemporaryDirectory() as scratch:
            receipt = self.failing_verify(scratch, address="")
        self.assertEqual(receipt["status"], "FAIL")
        self.assertEqual(receipt["phase"], "tool-tests")
        self.assertEqual(receipt["failure"], "VerificationError: boom")
        self.assertEqual(set(receipt["phaseSeconds"]), {"setup", "tool-tests"})
        self.assertGreaterEqual(receipt["totalSeconds"], 0.0)
        self.assertEqual(receipt["nonLoopbackAddress"], "")
        self.assertEqual(receipt["reproducibility"]["editor"], "6000.6.8f1")

    def test_non_loopback_address_is_written_only_as_a_digest(self):
        with tempfile.TemporaryDirectory() as scratch:
            receipt = self.failing_verify(scratch, address="192.168.1.20")
        self.assertTrue(receipt["nonLoopbackAddress"].startswith("hmac-sha256:"))
        self.assertNotIn("192.168.1.20", json.dumps(receipt))


class EditModeReportTests(unittest.TestCase):
    def test_requires_passing_nonempty_complete_report(self):
        with tempfile.TemporaryDirectory() as scratch:
            report = Path(scratch) / "editmode.xml"
            report.write_text('<test-run result="Passed" total="1" passed="1"><test-case result="Passed"/></test-run>')
            self.assertEqual(verification.assert_editmode_report(report, 0)["tests"], 1)
            for xml in ('<test-run result="Passed" total="0" passed="0"/>',
                        '<test-run result="Passed" total="1" passed="1"><test-case result="Failed"/></test-run>',
                        '<test-run result="Passed" total="2" passed="2"><test-case result="Passed"/></test-run>'):
                report.write_text(xml)
                with self.assertRaises(VerificationError):
                    verification.assert_editmode_report(report, 0)


if __name__ == "__main__":
    unittest.main()
