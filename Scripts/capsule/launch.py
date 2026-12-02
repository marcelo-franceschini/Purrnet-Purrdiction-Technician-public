"""Linux launcher for the CapsuleLab lab (port of Scripts/Linux/launch.sh).

Starts the Linux dedicated server (Build/Linux/V*/release/server/CapsuleLab.x86_64) on a UDP port
(CAPSULE_PORT, default 5000), waits until the port is bound (TIMEOUT seconds, default 30), then runs
the client against it in a windowed CAPSULE_WIDTH x CAPSULE_HEIGHT (default 1280x720). Messages go
to the console and to Logs/linux/run-<UTC timestamp>/launcher.log. Linux only; stdlib only, Python 3.10+.
"""

from __future__ import annotations

import argparse
import os
import re
import shutil
import socket
import subprocess
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, TextIO

PROJECT_ROOT = Path(__file__).resolve().parents[2]
BINARY = "CapsuleLab.x86_64"
DEFAULT_PORT = "5000"
DEFAULT_TIMEOUT = "30"
DEFAULT_WIDTH = "1280"
DEFAULT_HEIGHT = "720"


class _Console:
    """stdout and, once opened, the append-only launcher.log (the shell's `exec > >(tee -a ...)`)."""

    def __init__(self) -> None:
        self._log: TextIO | None = None

    def open_log(self, path: Path) -> None:
        self._log = path.open("a", encoding="utf-8")

    def close(self) -> None:
        if self._log is not None:
            self._log.close()
            self._log = None

    def say(self, message: str) -> None:
        print(message, flush=True)
        if self._log is not None:
            self._log.write(message + "\n")
            self._log.flush()


def _notify(console: _Console, message: str) -> None:
    """Best-effort desktop notification through gdbus, then the message itself (notify() in launch.sh)."""
    if shutil.which("gdbus"):
        try:
            subprocess.run(
                ["gdbus", "call", "--session", "--dest", "org.freedesktop.Notifications",
                 "--object-path", "/org/freedesktop/Notifications",
                 "--method", "org.freedesktop.Notifications.Notify",
                 "CapsuleLab", "0", "", "CapsuleLab", message, "[]", "{}", "6000"],
                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False,
            )
        except OSError:
            pass
    console.say(message)


def _version_key(path: Path) -> list[Any]:
    """Orders build folders like `sort -V`: runs of digits compare as numbers."""
    return [int(part) if index % 2 else part for index, part in enumerate(re.split(r"([0-9]+)", str(path)))]


def _find_build_pair(root: Path) -> Path | None:
    """Newest Build/Linux/V*/release, else newest Build/Linux/V*/owner, as the shell script chose them."""
    for leaf in ("release", "owner"):
        candidates = list(root.glob(f"Build/Linux/V*/{leaf}"))
        if candidates:
            return max(candidates, key=_version_key)
    return None


def _port_bound(port: str) -> bool:
    """A UDP socket already listens on the port: `ss` when present, otherwise a bind probe."""
    if shutil.which("ss"):
        probe = subprocess.run(["ss", "-Hulpn", f"sport = :{port}"], stdout=subprocess.PIPE,
                               stderr=subprocess.DEVNULL, encoding="utf-8", errors="replace", check=False)
        return probe.returncode == 0 and bool(probe.stdout.strip())
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
            sock.bind(("0.0.0.0", int(port)))
    except OSError:
        return True
    return False


def _terminate(process: subprocess.Popen[bytes]) -> None:
    try:
        process.terminate()
    except OSError:
        pass


def _run_client(client_exe: Path, port: str, width: str, height: str, run_dir: Path) -> int:
    """Run the client to completion and return its shell-style status (128 + N when killed by signal N)."""
    command = [str(client_exe), "-screen-fullscreen", "0", "-screen-width", width, "-screen-height", height,
               "-connect", "127.0.0.1", "-port", port, "-logFile", str(run_dir / "client.log")]
    try:
        returncode = subprocess.run(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                    check=False).returncode
    except FileNotFoundError:
        return 127
    except OSError:
        return 126
    return 128 - returncode if returncode < 0 else returncode


def _play(console: _Console, pair: Path, run_dir: Path, port: str, timeout: str, width: str, height: str) -> int:
    server_exe = pair / "server" / BINARY
    client_exe = pair / "client" / BINARY
    if not (os.access(server_exe, os.X_OK) and os.access(client_exe, os.X_OK)):
        _notify(console, f"Executable Linux client/server binaries missing under {pair}.")
        return 1
    console.say(f"Build pair: {pair}")

    server: subprocess.Popen[bytes] | None = None
    try:
        if _port_bound(port):
            console.say(f"UDP port {port} already bound; launching client only")
        else:
            server = subprocess.Popen(
                [str(server_exe), "-batchmode", "-nographics", "-port", port,
                 "-logFile", str(run_dir / "server.log")],
                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            )
            for _ in range(int(timeout) * 2):
                if _port_bound(port):
                    break
                if server.poll() is not None:
                    _notify(console, f"The server stopped before becoming ready (see {run_dir / 'server.log'}).")
                    return 1
                time.sleep(0.5)
            if not _port_bound(port):
                _notify(console, f"Server not ready on UDP {port} after {timeout}s.")
                _terminate(server)
                return 1
            console.say(f"Server ready (pid {server.pid})")

        console.say(f"Client window {width}x{height}, windowed")
        status = _run_client(client_exe, port, width, height, run_dir)
        console.say(f"Client exited with code {status}")
        if server is not None and server.poll() is None:
            _terminate(server)
            server.wait()
            console.say("Server stopped")
        console.say(f"Logs: {run_dir}")
        return 0
    finally:
        # Only reached early on an unexpected exception (e.g. Ctrl+C): do not leave the server behind.
        if server is not None and server.poll() is None:
            _terminate(server)


def run(args: argparse.Namespace) -> int:
    port = os.environ.get("CAPSULE_PORT") or DEFAULT_PORT
    timeout = os.environ.get("TIMEOUT") or DEFAULT_TIMEOUT
    width = os.environ.get("CAPSULE_WIDTH") or DEFAULT_WIDTH
    height = os.environ.get("CAPSULE_HEIGHT") or DEFAULT_HEIGHT
    console = _Console()
    if not (re.fullmatch(r"[0-9]+", port) and 1 <= int(port) <= 65535):
        _notify(console, f"CAPSULE_PORT must be a UDP port from 1 to 65535, not '{port}'.")
        return 1
    if not re.fullmatch(r"[0-9]+", timeout):
        _notify(console, f"TIMEOUT must be a whole number of seconds, not '{timeout}'.")
        return 1

    pair = _find_build_pair(PROJECT_ROOT)
    if pair is None:
        _notify(console, "No Linux release build found under Build/Linux.")
        return 1
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    run_dir = PROJECT_ROOT / "Logs" / "linux" / f"run-{stamp}"
    try:
        run_dir.mkdir(parents=True, exist_ok=True)
        console.open_log(run_dir / "launcher.log")
    except OSError as exc:
        _notify(console, f"Cannot create the run folder {run_dir}: {exc}")
        return 1
    try:
        return _play(console, pair, run_dir, port, timeout, width, height)
    finally:
        console.close()


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser(
        "launch",
        help="start the Linux dedicated server, then the client (Build/Linux)",
        description=(
            "Starts Build/Linux/V*/release/server on UDP CAPSULE_PORT (default 5000) and waits up to TIMEOUT "
            "seconds (default 30) for it to bind; then runs the client windowed at CAPSULE_WIDTH x "
            "CAPSULE_HEIGHT (default 1280x720). Logs go to Logs/linux/run-<UTC timestamp>/."
        ),
    )
    parser.set_defaults(func=run)
