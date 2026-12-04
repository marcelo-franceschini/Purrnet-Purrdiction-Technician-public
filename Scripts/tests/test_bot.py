import argparse
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from capsule import bot


class BotTests(unittest.TestCase):
    def test_launches_owner_client_on_existing_port(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            client = root / 'Build/Linux/V0.2.7/owner/client/CapsuleLab.x86_64'
            client.parent.mkdir(parents=True)
            client.write_text('')
            client.chmod(0o755)
            args = argparse.Namespace(project_path=root, timeout=0)
            with mock.patch.object(bot.launch, '_port_bound', return_value=True), mock.patch.object(bot.subprocess, 'run') as run:
                run.return_value.returncode = 0
                self.assertEqual(bot.run(args), 0)
                self.assertIn('-labBot', run.call_args.args[0])

    def test_fails_if_server_is_not_running(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            client = root / 'Build/Linux/V0.2.7/owner/client/CapsuleLab.x86_64'
            client.parent.mkdir(parents=True)
            client.write_text('')
            client.chmod(0o755)
            args = argparse.Namespace(project_path=root, timeout=0)
            with mock.patch.object(bot.launch, '_port_bound', return_value=False), self.assertRaises(bot.VerificationError):
                bot.run(args)

if __name__ == '__main__':
    unittest.main()
