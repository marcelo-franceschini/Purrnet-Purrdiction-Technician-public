import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "CI" / "check_formatting.py"
IMPORTED_JSON = "Documentation/SideTask-2026-12-01/evidence/CombatStandalone/1ec746bb768a4bd2a460aa2eb6a2bd05/result.json"
IMPORTED_TXT = "Documentation/SideTask-2026-12-01/evidence/c1-editor-gates/combat-checks.txt"
IMPORTED_MD = "Documentation/TestRun-AbilityCorrections-2026-11-10.md"
ORDINARY_MD = "Documentation/Notes/ordinary.md"
ORDINARY_TXT = "Documentation/Notes/ordinary.txt"


def run_gate(root: Path, *files: str) -> subprocess.CompletedProcess:
    return subprocess.run(
        [sys.executable, "-B", str(SCRIPT), "--project-path", str(root), "--files", *files],
        capture_output=True, text=True, encoding="utf-8",
    )


class VerbatimEvidenceTests(unittest.TestCase):
    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.root = Path(self._dir.name)

    def tearDown(self):
        self._dir.cleanup()

    def write(self, rel: str, data: bytes) -> str:
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return rel

    def test_imported_json_without_final_newline_passes(self):
        rel = self.write(IMPORTED_JSON, b'{"status": "PASS"}')
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("PASS formatting checks on 1 file(s).", result.stdout)

    def test_imported_text_with_trailing_space_passes(self):
        rel = self.write(IMPORTED_TXT, b"ok \nDONE\n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_imported_report_without_final_newline_passes(self):
        rel = self.write(IMPORTED_MD, b"# Report")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_ordinary_file_without_final_newline_still_fails(self):
        rel = self.write(ORDINARY_MD, b"# Notes")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 1)
        self.assertIn("missing final newline", result.stderr)

    def test_ordinary_text_with_trailing_space_still_fails(self):
        rel = self.write(ORDINARY_TXT, b"ok \n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 1)
        self.assertIn("trailing whitespace", result.stderr)

    def test_imported_file_still_rejects_crlf(self):
        rel = self.write(IMPORTED_JSON, b'{"a": 1}\r\n')
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 1)
        self.assertIn("CRLF line endings found", result.stderr)

    def test_imported_file_still_rejects_invalid_utf8(self):
        rel = self.write(IMPORTED_JSON, b"\xff\xfe{}\n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 1)
        self.assertIn("not valid UTF-8", result.stderr)


class ExemptionRuleTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(SCRIPT.parent))
        import check_formatting

        cls.gate = check_formatting

    def test_unity_written_json_is_exempt_and_nothing_else_is(self):
        rules = self.gate.UNITY_WRITTEN
        self.assertTrue(self.gate.is_exempt("ProjectSettings/VirtualProjectsConfig.json", rules))
        self.assertFalse(self.gate.is_exempt("ProjectSettings/ProjectVersion.txt", rules))
        self.assertFalse(self.gate.is_exempt("Assets/Game/Config/data.json", rules))

    def test_full_tree_exempts_documentation_and_vendored_package_only(self):
        rules = self.gate.FULL_TREE_ONLY
        self.assertTrue(self.gate.is_exempt("Documentation/Notes/ordinary.md", rules))
        self.assertTrue(self.gate.is_exempt("Packages/dev.purrnet.purrdiction/Runtime/Core/UpdateViewMode.cs", rules))
        self.assertFalse(self.gate.is_exempt("Assets/Game/Runtime/CapsuleMotor.cs", rules))
        self.assertFalse(self.gate.is_exempt("Packages/manifest.json", rules))

    def test_unity_written_json_without_final_newline_passes_the_gate(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            target = root / "ProjectSettings" / "VirtualProjectsConfig.json"
            target.parent.mkdir(parents=True)
            target.write_bytes(b'{"PlayerTags": [], "version": "6000.6.8f1"}')
            result = run_gate(root, "ProjectSettings/VirtualProjectsConfig.json")
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn("PASS formatting checks on 0 file(s).", result.stdout)


class CSharpLayoutGateTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(SCRIPT.parent))
        import check_formatting

        cls.gate = check_formatting

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.root = Path(self._dir.name)

    def tearDown(self):
        self._dir.cleanup()

    def write(self, rel: str, text: str) -> str:
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")
        return rel

    def test_one_line_block_fails_the_gate_with_its_line_number(self):
        rel = self.write("Assets/Game/Runtime/Probe.cs", "class A\n{\n    void F() { a(); }\n}\n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 1)
        self.assertIn(f"FORMAT ERROR: {rel}:3: brace block with statements on one line", result.stderr)

    def test_laid_out_file_passes_the_gate(self):
        rel = self.write("Assets/Game/Runtime/Probe.cs", "class A\n{\n    void F()\n    {\n        a();\n    }\n}\n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_layout_rules_apply_to_csharp_files_only(self):
        rel = self.write("Assets/Game/Runtime/notes.txt", "void F() { a(); }\n")
        result = run_gate(self.root, rel)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_only_added_lines_are_checked_when_the_diff_is_known(self):
        rel = self.write("Assets/Game/Runtime/Probe.cs", "void F() { a(); }\nvoid G()\n{\n}\n")
        self.assertEqual(self.gate.check_file(str(self.root), rel, {2, 3, 4}), [])
        issues = self.gate.check_file(str(self.root), rel, {1})
        self.assertEqual(len(issues), 2, issues)
        self.assertTrue(all(item.startswith(f"{rel}:1: ") for item in issues), issues)
        self.assertEqual(self.gate.check_file(str(self.root), rel, set()), [])


if __name__ == "__main__":
    unittest.main()
