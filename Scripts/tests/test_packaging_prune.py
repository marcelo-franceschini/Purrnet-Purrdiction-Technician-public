import io
import os
import subprocess
import tempfile
import time
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

from capsule import packaging
from capsule.common import VerificationError

STAGE = ".stage-client-0123456789ab"
APPDIR = ".AppDir-server-ba9876543210"
ARCHIVES = {  # name -> seconds before now: the newer the archive, the smaller the age
    "CapsuleLab-linux-x86_64-client-v1.0.0.tar.gz": 10,
    "CapsuleLab-win64-client-v1.0.0.zip": 10,
    "CapsuleLab-linux-x86_64-client-v0.9.0.tar.gz": 100,
    "CapsuleLab-win64-server-v0.9.0.zip": 120,
    "CapsuleLab-linux-x86_64-client-v0.8.0.tar.gz": 500,
}


def build_output(folder: Path) -> None:
    (folder / STAGE).mkdir()
    (folder / APPDIR).mkdir()
    (folder / "not-scratch").mkdir()
    (folder / "notes.txt").write_text("keep me", encoding="utf-8")
    now = time.time()
    for name, age in ARCHIVES.items():
        path = folder / name
        path.write_bytes(b"archive")
        os.utime(path, (now - age, now - age))


class PruneCandidateTests(unittest.TestCase):
    def names(self, found: list[Path]) -> set[str]:
        return {path.name for path in found}

    def test_without_retention_only_stale_scratch_folders_are_listed(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            found = packaging.prune_candidates(folder, "1.0.0", None)
        self.assertEqual([path.name for path in found], [APPDIR, STAGE])

    def test_keeping_one_earlier_release_lists_only_the_oldest_one(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            found = packaging.prune_candidates(folder, "1.0.0", 1)
        self.assertEqual(self.names(found), {APPDIR, STAGE, "CapsuleLab-linux-x86_64-client-v0.8.0.tar.gz"})

    def test_keeping_no_earlier_release_lists_every_earlier_archive(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            found = packaging.prune_candidates(folder, "1.0.0", 0)
        self.assertEqual(self.names(found), {
            APPDIR, STAGE,
            "CapsuleLab-linux-x86_64-client-v0.9.0.tar.gz",
            "CapsuleLab-win64-server-v0.9.0.zip",
            "CapsuleLab-linux-x86_64-client-v0.8.0.tar.gz",
        })

    def test_current_release_unrelated_files_and_other_folders_are_never_listed(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            found = packaging.prune_candidates(folder, "1.0.0", 0)
        names = self.names(found)
        self.assertNotIn("notes.txt", names)
        self.assertNotIn("not-scratch", names)
        self.assertFalse(any("-v1.0.0." in name for name in names))

    def test_a_missing_output_folder_has_nothing_to_list(self):
        with tempfile.TemporaryDirectory() as scratch:
            self.assertEqual(packaging.prune_candidates(Path(scratch) / "absent", "1.0.0", 0), [])


class TrashTests(unittest.TestCase):
    def test_trash_moves_one_path_with_gio_on_linux(self):
        done = subprocess.CompletedProcess([], 0)
        target = Path("/work/Dist/.stage-client-0123456789ab")
        with (
            mock.patch.object(packaging.sys, "platform", "linux"),
            mock.patch.object(packaging.shutil, "which", return_value="/usr/bin/gio"),
            mock.patch.object(packaging.subprocess, "run", return_value=done) as run,
        ):
            packaging.trash(target)
        run.assert_called_once_with(["gio", "trash", str(target)], check=False)

    def test_trash_refuses_outside_linux_and_runs_nothing(self):
        with (
            mock.patch.object(packaging.sys, "platform", "win32"),
            mock.patch.object(packaging.subprocess, "run") as run,
            self.assertRaises(VerificationError),
        ):
            packaging.trash(Path("C:/work/Dist/x"))
        run.assert_not_called()

    def test_a_failed_trash_stops_the_run_and_later_paths_are_not_touched(self):
        failed = subprocess.CompletedProcess([], 1)
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            with (
                mock.patch.object(packaging.sys, "platform", "linux"),
                mock.patch.object(packaging.shutil, "which", return_value="/usr/bin/gio"),
                mock.patch.object(packaging.subprocess, "run", return_value=failed) as run,
                mock.patch.object(packaging, "project_release", return_value="1.0.0"),
                redirect_stdout(io.StringIO()),
                self.assertRaises(VerificationError),
            ):
                packaging.prune(folder, folder, None, apply=True)
        self.assertEqual(run.call_count, 1)

    def test_a_dry_run_changes_nothing_and_calls_nothing(self):
        with tempfile.TemporaryDirectory() as scratch:
            folder = Path(scratch)
            build_output(folder)
            with (
                mock.patch.object(packaging.subprocess, "run") as run,
                mock.patch.object(packaging, "project_release", return_value="1.0.0"),
                redirect_stdout(io.StringIO()),
            ):
                found = packaging.prune(folder, folder, 0, apply=False)
            self.assertTrue((folder / STAGE).is_dir())
        run.assert_not_called()
        self.assertEqual(len(found), 5)


if __name__ == "__main__":
    unittest.main()
