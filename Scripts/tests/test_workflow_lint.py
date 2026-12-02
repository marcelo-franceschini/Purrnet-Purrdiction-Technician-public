import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
import check_workflows  # noqa: E402


class DuplicateKeyTests(unittest.TestCase):
    def test_same_key_twice_in_one_job_is_reported(self):
        text = "jobs:\n  build:\n    env:\n      A: '1'\n    env:\n      B: '2'\n    steps:\n      - run: x\n"
        issues = check_workflows.find_duplicate_keys(text, "wf.yml")
        self.assertEqual(len(issues), 1)
        self.assertIn("duplicate key `env`", issues[0])

    def test_same_key_in_different_jobs_and_list_items_is_fine(self):
        text = (
            "jobs:\n  a:\n    env:\n      X: '1'\n    steps:\n      - name: one\n        run: x\n      - name: two\n        run: y\n"
            "  b:\n    env:\n      X: '2'\n"
        )
        self.assertEqual(check_workflows.find_duplicate_keys(text, "wf.yml"), [])

    def test_text_inside_a_block_scalar_is_ignored(self):
        text = "jobs:\n  a:\n    steps:\n      - run: |\n          env: one\n          env: two\n"
        self.assertEqual(check_workflows.find_duplicate_keys(text, "wf.yml"), [])

    def test_every_workflow_in_the_repository_is_clean(self):
        root = Path(__file__).resolve().parents[2]
        for workflow in sorted((root / ".github" / "workflows").glob("*.yml")):
            self.assertEqual(check_workflows.find_duplicate_keys(workflow.read_text(encoding="utf-8"), workflow.name), [], workflow.name)


if __name__ == "__main__":
    unittest.main()
