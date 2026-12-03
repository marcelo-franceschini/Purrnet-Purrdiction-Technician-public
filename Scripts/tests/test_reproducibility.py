import io
import json
import tempfile
import unittest
from argparse import Namespace
from contextlib import redirect_stdout
from pathlib import Path

from capsule import verification

PIN = "https://github.com/PurrNet/PurrNet.git#" + "a" * 40

SETTINGS = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!129 &1
PlayerSettings:
  scriptingDefineSymbols:
    Standalone: SENTIS_ANALYTICS_ENABLED;APP_UI_EDITOR_ONLY
  additionalCompilerArguments: {}
  scriptingBackend:
    Android: 1
    Server: 1
    Standalone: 0
  il2cppCompilerConfiguration: {}
"""


def write_project(root: Path) -> None:
    (root / "ProjectSettings").mkdir(parents=True)
    (root / "Packages").mkdir()
    (root / "ProjectSettings" / "ProjectVersion.txt").write_text(
        "m_EditorVersion: 6000.6.8f1\nm_EditorVersionWithRevision: 6000.6.8f1 (237b6593792b)\n", encoding="utf-8")
    (root / "ProjectSettings" / "ProjectSettings.asset").write_text(SETTINGS, encoding="utf-8")
    (root / "Packages" / "manifest.json").write_text(json.dumps({"dependencies": {"dev.purrnet.purrnet": PIN}}), encoding="utf-8")
    (root / "Packages" / "packages-lock.json").write_text("{\"dependencies\": {}}", encoding="utf-8")


def receipt(run_id: str = "one", commit: str = "a" * 40, digest: str = "d1", **facts) -> dict:
    inputs = {"target": "Linux", "editor": "6000.6.8f1", "scriptingBackend": {"Standalone": "Mono"}}
    inputs.update(facts)
    return {"runId": run_id, "sourceCommit": commit, "sourceDigest": digest, "reproducibility": inputs}


class ReproducibilityTests(unittest.TestCase):
    def test_editor_backends_defines_and_pins_are_read_from_the_project(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            write_project(root)
            facts = verification.reproducibility(root, "Linux")
        self.assertEqual(facts["target"], "Linux")
        self.assertEqual(facts["editor"], "6000.6.8f1")
        self.assertEqual(facts["scriptingBackend"], {"Android": "IL2CPP", "Server": "IL2CPP", "Standalone": "Mono"})
        self.assertEqual(facts["scriptingDefines"], {"Standalone": ["APP_UI_EDITOR_ONLY", "SENTIS_ANALYTICS_ENABLED"]})
        self.assertEqual(facts["purrnetPin"], PIN)
        self.assertEqual(len(facts["packagesLockSha256"]), 16)


class CompareReceiptsTests(unittest.TestCase):
    def test_identical_source_and_inputs_have_no_differences(self):
        self.assertEqual(verification.compare_receipts(receipt("one"), receipt("two")), [])

    def test_a_different_commit_and_backend_are_both_reported(self):
        differences = verification.compare_receipts(
            receipt(commit="a" * 40), receipt(commit="b" * 40, scriptingBackend={"Standalone": "IL2CPP"}))
        self.assertTrue(any(line.startswith("sourceCommit:") for line in differences), differences)
        self.assertTrue(any(line.startswith("reproducibility.scriptingBackend:") for line in differences), differences)
        self.assertFalse(any(line.startswith("sourceDigest:") for line in differences), differences)

    def test_a_receipt_without_build_inputs_differs_from_one_with_them(self):
        old = {"runId": "old", "sourceCommit": "a" * 40, "sourceDigest": "d1"}
        differences = verification.compare_receipts(receipt(), old)
        self.assertIn("reproducibility.editor: 6000.6.8f1 != None", differences)

    def test_run_compare_exits_zero_for_the_same_inputs_and_one_otherwise(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            first, second, other = folder / "a.json", folder / "b.json", folder / "c.json"
            first.write_text(json.dumps(receipt("one")), encoding="utf-8")
            second.write_text(json.dumps(receipt("two")), encoding="utf-8")
            other.write_text(json.dumps(receipt("three", digest="d2")), encoding="utf-8")
            with redirect_stdout(io.StringIO()) as same_out:
                same = verification.run_compare(Namespace(first=str(first), second=str(second)))
            with redirect_stdout(io.StringIO()) as diff_out:
                different = verification.run_compare(Namespace(first=str(first), second=str(other)))
        self.assertEqual(same, 0)
        self.assertIn("Same source and build inputs.", same_out.getvalue())
        self.assertEqual(different, 1)
        self.assertIn("DIFF sourceDigest: d1 != d2", diff_out.getvalue())


if __name__ == "__main__":
    unittest.main()
