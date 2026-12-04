"""Run and monitor the existing combat probe in an interactive Unity Editor."""
from __future__ import annotations

import argparse
import json
import math
import re
import subprocess
import time
import uuid
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from .common import VerificationError, project_root, source_digest

DEFINITIONS = ('Slash', 'ChargedSlash', 'Thrust', 'LungeThrust', 'WeaponSpin', 'ConeBreath', 'Grenade', 'SustainedBlizzard')
POLL = ('return new { id=NetworkCombatProbe.RunId, busy=NetworkCombatProbe.Busy, '
        'scopeBusy=NetworkProbeScope.Busy, result=NetworkCombatProbe.Result, receipt=NetworkCombatProbe.ReceiptPath, '
        'inputTrace=NetworkCombatProbe.InputTracePath };')


def evaluate(endpoint: Path, path: Path, code: str) -> dict[str, Any]:
    path.write_text(code, encoding='utf-8')
    result = subprocess.run(['unity', 'command', '--project-path', str(endpoint), '--format', 'json', 'script', 'eval',
                             '--file', str(path), '--timeout', '15'], capture_output=True, text=True, timeout=20, check=False)
    try:
        data = json.loads(result.stdout)
        if result.returncode or not data.get('success') or not isinstance(data.get('result'), dict):
            raise VerificationError('Editor eval failed: ' + result.stdout)
        return data['result']
    except (json.JSONDecodeError, AttributeError) as error:
        raise VerificationError('Editor returned invalid JSON: ' + result.stdout) from error


def run(args: argparse.Namespace) -> int:
    root = project_root(None)
    endpoint = Path(args.project_path).resolve()
    if not endpoint.is_dir():
        raise VerificationError(f'Editor project does not exist: {endpoint}')
    if not math.isfinite(args.hold) or not -1 <= args.hold <= 2:
        raise VerificationError('Hold must be finite and between -1 and 2 seconds.')
    directory = root / 'TestResults' / 'EditorCombatProbe' / uuid.uuid4().hex
    directory.mkdir(parents=True)
    eval_path = directory / 'eval.cs'
    digest = source_digest(root)
    summary: dict[str, Any] = {'startedUtc': datetime.now(UTC).isoformat(), 'endpoint': str(endpoint),
                               'definition': args.definition, 'holdSeconds': args.hold, 'sourceDigest': digest,
                               'runId': None, 'authoritativeReceipt': None, 'inputTrace': None,
                               'status': 'INCOMPLETE', 'result': None, 'error': None}
    try:
        initial = evaluate(endpoint, eval_path, POLL)
        if initial.get('busy') or initial.get('scopeBusy'):
            raise VerificationError('Another probe is active.')
        code = (f'NetworkCombatProbe.BeginDefinition(CapsuleGame.Combat.AbilityDefinitionId.{args.definition},'
                f'{args.hold:.9g}f); return new {{ id=NetworkCombatProbe.RunId, receipt=NetworkCombatProbe.ReceiptPath, '
                'inputTrace=NetworkCombatProbe.InputTracePath };')
        started = evaluate(endpoint, eval_path, code)
        run_id = started.get('id')
        if not isinstance(run_id, str) or not re.fullmatch(r'[0-9a-fA-F]{32}', run_id):
            raise VerificationError('Probe did not return a valid RunId.')
        summary['runId'] = run_id
        summary['authoritativeReceipt'] = started.get('receipt')
        summary['inputTrace'] = started.get('inputTrace')
        deadline = time.monotonic() + 45
        while True:
            time.sleep(.75)
            state = evaluate(endpoint, eval_path, POLL)
            if state.get('id') != run_id:
                raise VerificationError('Probe identity changed during monitoring.')
            summary['result'] = state.get('result')
            if not state.get('busy') and not state.get('scopeBusy') and re.match(r'^(PASS|FAIL|INCOMPLETE)', str(state.get('result'))):
                break
            if time.monotonic() >= deadline:
                evaluate(endpoint, eval_path, f'if(NetworkCombatProbe.RunId == "{run_id}") NetworkCombatProbe.Abort(); '
                         'return new { result=NetworkCombatProbe.Result };')
                raise VerificationError('Monitoring deadline reached; probe aborted.')
        receipt_path = started.get('receipt')
        trace_path = started.get('inputTrace')
        if not isinstance(receipt_path, str) or not isinstance(trace_path, str):
            raise VerificationError('Probe paths missing.')
        receipt = json.loads(Path(receipt_path).read_text(encoding='utf-8'))
        lines = Path(trace_path).read_text(encoding='utf-8').splitlines()
        trace = json.loads(lines[-1]) if lines else {}
        if receipt.get('id') != run_id or receipt.get('result') != summary['result']:
            raise VerificationError('Receipt identity or result mismatch.')
        if not trace.get('terminal') or trace.get('runId') != run_id or trace.get('result') != summary['result'] or trace.get('drops') != 0:
            raise VerificationError('Input trace is incomplete or mismatched.')
        if source_digest(root) != digest:
            raise VerificationError('Source changed during probe.')
        if not str(summary['result']).startswith('PASS '):
            raise VerificationError(f'Probe did not pass: {summary["result"]}')
        summary['status'] = 'PASS'
        return 0
    except Exception as error:
        summary['error'] = str(error)
        raise
    finally:
        summary['completedUtc'] = datetime.now(UTC).isoformat()
        (directory / 'result.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
        print(f'Probe report: {directory}')


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser('editor-combat-probe', help='Run a combat probe in an interactive Unity Editor')
    parser.add_argument('--project-path', required=True)
    parser.add_argument('--definition', choices=DEFINITIONS, required=True)
    parser.add_argument('--hold', type=float, default=-1)
    parser.set_defaults(func=run)
