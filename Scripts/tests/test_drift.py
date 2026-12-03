import json
import os
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from capsule import drift
from capsule.common import VerificationError

PIN = "ac449b34c66371911d438db56f8b1bd2a1ecd169"


def write_manifest(root: Path, source: str) -> None:
    (root / "Packages").mkdir(parents=True, exist_ok=True)
    (root / "Packages" / "manifest.json").write_text(json.dumps({"dependencies": {drift.PACKAGE: source}}), encoding="utf-8")


def completed(code: int, out: str = "", err: str = "") -> subprocess.CompletedProcess:
    return subprocess.CompletedProcess(args=[], returncode=code, stdout=out, stderr=err)


def fake_gh(ahead_by: int):
    calls = []

    def run(args):
        calls.append(args)
        if args[-1] == ".default_branch":
            return completed(0, "main\n")
        return completed(0, json.dumps({"ahead_by": ahead_by}))

    return run, calls


class PinnedRevisionTests(unittest.TestCase):
    def test_full_sha_fragment_is_read(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            write_manifest(root, f"https://github.com/PurrNet/PurrNet.git?path=/Assets/PurrNet#{PIN}")
            self.assertEqual(drift.pinned_revision(root / "Packages" / "manifest.json"), PIN)

    def test_branch_pin_is_refused(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            write_manifest(root, "https://github.com/PurrNet/PurrNet.git#main")
            with self.assertRaises(VerificationError) as raised:
                drift.pinned_revision(root / "Packages" / "manifest.json")
            self.assertIn("not pinned to a full commit SHA", str(raised.exception))


class UpstreamDriftTests(unittest.TestCase):
    def test_commits_behind_are_counted_against_the_default_branch(self):
        run, calls = fake_gh(3)
        self.assertEqual(drift.upstream_drift(PIN, run), {"status": "behind", "branch": "main", "commitsBehind": 3})
        self.assertIn(f"repos/PurrNet/PurrNet/compare/{PIN}...main", calls[1])

    def test_identical_revision_is_current(self):
        run, _ = fake_gh(0)
        self.assertEqual(drift.upstream_drift(PIN, run)["status"], "current")

    def test_unreachable_upstream_is_a_warning_state_not_an_error(self):
        result = drift.upstream_drift(PIN, lambda args: completed(1, "", "HTTP 503"))
        self.assertEqual(result, {"status": "unavailable", "detail": "HTTP 503"})


class CheckTests(unittest.TestCase):
    def test_summary_row_is_appended_when_github_summary_is_set(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            write_manifest(root, f"https://github.com/PurrNet/PurrNet.git?path=/Assets/PurrNet#{PIN}")
            summary = root / "summary.md"
            run, _ = fake_gh(2)
            with mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}):
                result = drift.check(root, run)
            self.assertEqual(result["commitsBehind"], 2)
            self.assertIn(f"| `{PIN}` | main | 2 | behind |", summary.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
