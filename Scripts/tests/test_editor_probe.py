import argparse
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from capsule import editor_probe as probe


class ProbeTests(unittest.TestCase):
    def test_success_checks_terminal_receipts(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            run_id = 'a' * 32
            receipt = root / 'receipt.json'
            trace = root / 'trace.jsonl'
            receipt.write_text(json.dumps({'id': run_id, 'result': 'PASS test'}))
            trace.write_text(json.dumps({'terminal': True, 'runId': run_id, 'result': 'PASS test', 'drops': 0}))
            replies = [{'busy': False, 'scopeBusy': False}, {'id': run_id, 'receipt': str(receipt), 'inputTrace': str(trace)},
                       {'id': run_id, 'busy': False, 'scopeBusy': False, 'result': 'PASS test'}]
            args = argparse.Namespace(project_path=root, definition='Slash', hold=-1.0)
            with mock.patch.object(probe, 'project_root', return_value=root), mock.patch.object(probe, 'source_digest', return_value='digest'), \
                 mock.patch.object(probe, 'evaluate', side_effect=replies), mock.patch.object(probe.time, 'sleep'):
                self.assertEqual(probe.run(args), 0)
            result = next((root / 'TestResults' / 'EditorCombatProbe').glob('*/result.json'))
            self.assertEqual(json.loads(result.read_text())['status'], 'PASS')

if __name__ == '__main__':
    unittest.main()
