import json
import tempfile
import unittest
from pathlib import Path

from capsule import common, sync_version


def make_project(root: Path, manifest: str, bundle: str) -> None:
    (root / "ProjectSettings").mkdir()
    (root / ".release-please-manifest.json").write_text(json.dumps({".": manifest}), encoding="utf-8")
    (root / "ProjectSettings" / "ProjectSettings.asset").write_text(f"PlayerSettings:\n  bundleVersion: {bundle}\n  other: 1\n", encoding="utf-8")


class SyncVersionTests(unittest.TestCase):
    def test_rewrites_only_the_bundle_version_line(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            make_project(root, "0.3.0", "0.2.7")
            result = sync_version.sync(root)
            self.assertTrue(result["changed"])
            text = (root / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
            self.assertEqual(text, "PlayerSettings:\n  bundleVersion: 0.3.0\n  other: 1\n")

    def test_check_mode_fails_when_different_and_passes_when_equal(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            make_project(root, "0.3.0", "0.2.7")
            with self.assertRaises(common.VerificationError):
                sync_version.sync(root, check_only=True)
            make_project_same = Path(tmp) / "ProjectSettings" / "ProjectSettings.asset"
            make_project_same.write_text("PlayerSettings:\n  bundleVersion: 0.3.0\n", encoding="utf-8")
            self.assertFalse(sync_version.sync(root, check_only=True)["changed"])

    def test_rejects_invalid_semver(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            make_project(root, "0.3", "0.2.7")
            with self.assertRaises(common.VerificationError):
                sync_version.sync(root)


if __name__ == "__main__":
    unittest.main()
