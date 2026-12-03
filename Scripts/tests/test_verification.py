import os
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from capsule import verification
from capsule.common import VerificationError


class PhaseClockTests(unittest.TestCase):
    def test_each_second_is_charged_to_the_phase_that_was_running(self):
        ticks = iter([0.0, 1.5, 4.0, 5.0])
        clock = verification._PhaseClock("setup", clock=lambda: next(ticks))
        clock.enter("tool-tests")
        clock.finish()
        self.assertEqual(clock.current, "tool-tests")
        self.assertEqual(clock.seconds, {"setup": 1.5, "tool-tests": 2.5})
        self.assertEqual(clock.total(), 5.0)

    def test_a_phase_entered_again_accumulates_its_time(self):
        ticks = iter([0.0, 1.0, 2.0, 3.0])
        clock = verification._PhaseClock("a", clock=lambda: next(ticks))
        clock.enter("b")
        clock.enter("a")
        clock.finish()
        self.assertEqual(clock.seconds, {"a": 2.0, "b": 1.0})


class AddressDigestTests(unittest.TestCase):
    key = bytes(range(32))

    def test_no_address_means_no_digest(self):
        self.assertEqual(verification.address_digest("", self.key), "")

    def test_digest_hides_the_address_and_is_stable_for_one_key(self):
        digest = verification.address_digest("192.168.1.20", self.key)
        self.assertTrue(digest.startswith("hmac-sha256:"))
        self.assertNotIn("192.168", digest)
        self.assertEqual(digest, verification.address_digest("192.168.1.20", self.key))
        self.assertNotEqual(digest, verification.address_digest("192.168.1.20", bytes(32)))
        self.assertNotEqual(digest, verification.address_digest("192.168.1.21", self.key))


class ReceiptKeyTests(unittest.TestCase):
    def test_key_is_created_once_and_then_reused(self):
        with tempfile.TemporaryDirectory() as scratch, mock.patch.dict(os.environ, {"XDG_CACHE_HOME": scratch}):
            first = verification.receipt_key()
            second = verification.receipt_key()
            stored = Path(scratch) / "capsule-tools" / verification.RECEIPT_KEY
            self.assertEqual(len(first), 32)
            self.assertEqual(first, second)
            self.assertEqual(stored.read_bytes(), first)

    def test_a_key_of_the_wrong_length_is_refused(self):
        with tempfile.TemporaryDirectory() as scratch, mock.patch.dict(os.environ, {"XDG_CACHE_HOME": scratch}):
            stored = Path(scratch) / "capsule-tools" / verification.RECEIPT_KEY
            stored.parent.mkdir(parents=True)
            stored.write_bytes(b"short")
            with self.assertRaises(VerificationError):
                verification.receipt_key()


if __name__ == "__main__":
    unittest.main()
