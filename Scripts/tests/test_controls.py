"""Runner-identity and atomic control-file controls (PS Assert-VerificationRunner and Write-VerificationControl)."""
from __future__ import annotations

import threading
import time
from pathlib import Path

from capsule import common

from ._fixtures import FixtureCase, make_repository

FIRST_CONTROL = '{"id":1,"kind":"legal-control"}'
SECOND_CONTROL = '{"id":2,"kind":"expired-command"}'


class ControlReader:
    """Re-reads a control file on a background thread, counting reads that are neither complete control text."""

    def __init__(self, path: Path, first: str, second: str) -> None:
        self.valid = 0
        self.invalid = 0
        self._path = path
        self._texts = (first, second)
        self._stop = threading.Event()
        self._thread = threading.Thread(target=self._run, name="control-reader", daemon=True)

    def _run(self) -> None:
        while not self._stop.is_set():
            try:
                text = self._path.read_text(encoding="utf-8")
            except OSError:
                text = None  # a replace in progress can deny access briefly on Windows; the PS reader skipped it too
            if text is not None:
                if text in self._texts:
                    self.valid += 1
                else:
                    self.invalid += 1
            time.sleep(0.001)

    def __enter__(self) -> ControlReader:
        self._thread.start()
        return self

    def __exit__(self, *exc_info: object) -> None:
        self._stop.set()
        self._thread.join(5)
        if self._thread.is_alive():
            raise RuntimeError("Control reader did not stop.")


class RunnerIdentityControls(FixtureCase):
    def test_verification_tools_match_their_candidate_checkout(self):
        common.assert_runner(common.project_root())

    def test_foreign_verification_tools_cannot_qualify_players(self):
        repository = make_repository(self.fixture("repository"))
        with self.assertRaises(common.VerificationError):
            common.assert_runner(repository)


class AtomicControlFileControls(FixtureCase):
    def test_atomic_control_creation_and_replacement(self):
        path = self.fixture("atomic") / "atomic-control.json"
        common.write_control(path, FIRST_CONTROL)
        common.write_control(path, SECOND_CONTROL)
        self.assertEqual(path.read_text(encoding="utf-8"), SECOND_CONTROL)

    def test_concurrent_reader_never_sees_a_partial_control(self):
        path = self.fixture("atomic") / "atomic-control.json"
        common.write_control(path, FIRST_CONTROL)
        with ControlReader(path, FIRST_CONTROL, SECOND_CONTROL) as reader:
            for index in range(100):
                common.write_control(path, FIRST_CONTROL if index % 2 else SECOND_CONTROL)
            time.sleep(0.02)
        self.assertGreaterEqual(reader.valid, 1)
        self.assertEqual(reader.invalid, 0)
