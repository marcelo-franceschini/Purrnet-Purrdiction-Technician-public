import json
import tempfile
import unittest
from pathlib import Path

from capsule import repo_checks


def problems_for(build) -> list[str]:
    with tempfile.TemporaryDirectory() as scratch:
        root = Path(scratch)
        build(root)
        problems: list[str] = []
        repo_checks._check_parrelsync_removed(root, problems)
        return problems


def write_manifest(root: Path, dependencies: dict) -> None:
    (root / "Packages").mkdir(exist_ok=True)
    (root / "Packages" / "manifest.json").write_text(json.dumps({"dependencies": dependencies}), encoding="utf-8")


class ParrelSyncGuardTests(unittest.TestCase):
    def test_a_project_without_parrelsync_has_no_problems(self):
        self.assertEqual(problems_for(lambda root: write_manifest(root, {"com.unity.multiplayer.playmode": "3.0.0"})), [])

    def test_a_vendored_copy_is_reported(self):
        def build(root: Path) -> None:
            (root / "Assets" / "ParrelSync").mkdir(parents=True)
            write_manifest(root, {})
        problems = problems_for(build)
        self.assertEqual(len(problems), 1)
        self.assertIn("Assets/ParrelSync", problems[0])

    def test_a_package_pin_is_reported(self):
        problems = problems_for(lambda root: write_manifest(root, {"com.parrelsync.clones": "1.0.0"}))
        self.assertEqual(len(problems), 1)
        self.assertIn("Packages/manifest.json", problems[0])


if __name__ == "__main__":
    unittest.main()
