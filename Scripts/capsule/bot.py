"""Launch the owner practice bot against a local server."""
from __future__ import annotations

import argparse
import math
import os
import subprocess
import time
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from . import launch
from .common import VerificationError, project_root


def run(args: argparse.Namespace) -> int:
    root = project_root(args.project_path)
    candidates = list(root.glob('Build/Linux/V*/owner/client/CapsuleLab.x86_64'))
    if not candidates:
        raise VerificationError('Build an owner Linux client before starting the practice bot.')
    client = max(candidates, key=launch._version_key)
    if not os.access(client, os.X_OK):
        raise VerificationError(f'Owner client is not executable: {client}')
    if not math.isfinite(args.timeout) or args.timeout < 0:
        raise VerificationError('Timeout must be non-negative.')
    deadline = time.monotonic() + args.timeout
    while not launch._port_bound('5000'):
        if time.monotonic() >= deadline:
            raise VerificationError('No local server was found on UDP port 5000.')
        time.sleep(min(.5, max(0, deadline - time.monotonic())))
    log_dir = root / 'Logs' / 'owner'
    log_dir.mkdir(parents=True, exist_ok=True)
    log = log_dir / ('bot-' + datetime.now(UTC).strftime('%Y%m%dT%H%M%S%fZ') + '.log')
    command = [str(client), '-screen-fullscreen', '0', '-screen-width', '960', '-screen-height', '540']
    socket_name = os.environ.get('WAYLAND_DISPLAY', '')
    socket = Path(socket_name) if socket_name.startswith('/') else Path(os.environ.get('XDG_RUNTIME_DIR', '')) / socket_name
    if os.environ.get('XDG_SESSION_TYPE') == 'wayland' and socket_name and socket.is_socket():
        command.append('-force-wayland')
    result = subprocess.run([*command, '-labBot', '-logFile', str(log)], check=False)
    print(f'Bot exited with code {result.returncode}; log: {log}')
    return result.returncode if result.returncode >= 0 else 128 - result.returncode


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser('bot', help='Run one practice bot against a local server')
    parser.add_argument('--project-path', type=Path)
    parser.add_argument('--timeout', type=float, default=60)
    parser.set_defaults(func=run)
