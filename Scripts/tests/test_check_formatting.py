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


if __name__ == "__main__":
    unittest.main()
