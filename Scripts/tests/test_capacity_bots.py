"""Capacity bots are diagnostic and cannot masquerade as real client qualification."""
import unittest
from types import SimpleNamespace
from typing import Any, cast
from unittest.mock import MagicMock

from capsule.common import VerificationError
from capsule.load.combat import _CombatLoad, combat_load


class CapacityBotTests(unittest.TestCase):
    def test_rejects_unsafe_combinations_before_launch(self):
        options_list: list[dict[str, Any]] = [
            {"server_bots": 1},
            {"server_bots": 1, "variant": "capacity"},
            {"server_bots": 98, "clients": 3, "variant": "capacity", "skip_full_admission": True},
            {"sync_probe": True},
        ]
        for options in options_list:
            with self.subTest(options=options), self.assertRaises(VerificationError):
                combat_load(**options)

    def test_server_only_receives_bot_count(self):
        load = cast(Any, object.__new__(_CombatLoad))
        load.peers = SimpleNamespace(start=MagicMock(return_value=SimpleNamespace(pid=123)))
        load._peer_args = lambda: ["-capsuleLoad", "1"]
        load.server_bots = 8
        load.sync_probe = True
        load.starts = {}
        load.previous = {}
        load.event = MagicMock()
        load.start("server")
        load.start("client1")
        server_args = load.peers.start.call_args_list[0].args[1]
        client_args = load.peers.start.call_args_list[1].args[1]
        self.assertIn("-labServerBots", server_args)
        self.assertNotIn("-labServerBots", client_args)
        self.assertIn("-labSyncProbe", server_args)
        self.assertIn("-labSyncProbe", client_args)


class CapacityRampTests(unittest.TestCase):
    def test_records_diagnostic_stages_without_qualification(self):
        import argparse
        import json
        import tempfile
        from pathlib import Path
        from unittest import mock

        from capsule import capacity_ramp

        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            args = argparse.Namespace(project_path=root, clients=2, totals="2,10", seconds=1)
            result = {"status": "DIAGNOSTIC", "artifacts": str(root)}
            with (mock.patch.object(capacity_ramp, "combat_load", return_value=result) as load,
                  mock.patch.object(capacity_ramp, "read_trace", return_value=[]),
                  mock.patch.object(capacity_ramp, "fit", return_value={"fittedDisplayAgeMs": 50})):
                self.assertEqual(capacity_ramp.run(args), 0)
            self.assertEqual([call.kwargs["server_bots"] for call in load.call_args_list], [0, 8])
            report_path = next((root / "TestResults/Linux/CapacityRamp").glob("*/result.json"))
            report = json.loads(report_path.read_text(encoding="utf-8"))
            self.assertFalse(report["qualification"])
            self.assertEqual(report["status"], "DIAGNOSTIC")
            self.assertEqual(report["stages"][1]["serverBots"], 8)


if __name__ == "__main__":
    unittest.main()
