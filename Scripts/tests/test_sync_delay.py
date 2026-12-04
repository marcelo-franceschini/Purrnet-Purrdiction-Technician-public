import tempfile
import unittest
from pathlib import Path

from capsule import sync_delay
from capsule.common import VerificationError


class SyncDelayTests(unittest.TestCase):
    def test_finds_known_delay(self):
        server = [(float(i * 10), i / 100, 0.0, 1) for i in range(1001)]
        client = [(float(i * 10 + 50), i / 100, 0.0, 1) for i in range(1001)]
        self.assertEqual(sync_delay.fit(server, client)["fittedDisplayAgeMs"], 50)
        with self.assertRaises(VerificationError):
            sync_delay.fit(server, client[:20])

    def test_rejects_nonmonotonic_trace(self):
        with tempfile.TemporaryDirectory() as directory:
            trace = Path(directory) / "trace.csv"
            trace.write_text("clockNs,x,z,actor\n2,0,0,1\n1,0,0,1\n", encoding="utf-8")
            with self.assertRaises(VerificationError):
                sync_delay.read_trace(trace)


if __name__ == "__main__":
    unittest.main()
