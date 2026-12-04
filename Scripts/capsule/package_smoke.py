"""Release package smoke: unpack the shipped server/client packages and run a real loopback handshake.

Linux: the .tar.gz bundles and the .AppImage bundles (extracted with --appimage-extract).
Both are exercised through their launchers, with a separate windowed client startup on the active display.
Windows: the win64 .zip bundles, players started directly.

Each handshake: a temporary loopback server-config.json, a client with the right token (must reach the Ready banner
without a startup exception), a client with a wrong token (the server must log an InvalidToken denial), no token in the
server log, and a shutdown. Linux sends SIGTERM and requires the clean-shutdown marker. Windows terminates the server
(the PS script used Kill()) and has no marker to check.

Writes <reports>/package-smoke.json as {"passed", "target", "runs": [...]}; the default report directory is
TestResults/Release/<Target>. Archives are only read: they are extracted into fresh temp directories, never into Dist.
"""
from __future__ import annotations

import contextlib
import json
import os
import re
import shutil
import subprocess
import tarfile
import tempfile
import time
import zipfile
from collections.abc import Iterable
from pathlib import Path

from . import common
from .common import VerificationError

TOKEN = "release-smoke-secret-token"
WRONG_TOKEN = "wrong-smoke-token"
READY = re.compile(re.escape("[CapsuleServer] Ready"))
DENIED = re.compile(r"InvalidToken|Authentication failed")
CLEAN_SHUTDOWN = "[CapsuleServer] Shutdown cleanly completed."
CLIENT_FAULTS = ("NullReferenceException", "DllNotFoundException")
WINDOW_BACKEND = re.compile(r"^Selected window backend: (x11|wayland)\b", re.MULTILINE)
WINDOW_RUN_S = 5.0
READY_TIMEOUT_S = 25.0
CLIENT_RUN_S = 5.0
WRONG_CLIENT_RUN_S = 4.0
DENIAL_WAIT_S = 4.0
PEER_EXIT_S = 8.0
SERVER_EXIT_S = 12.0


# --------------------------------------------------------------------------- files

def _read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return ""


def _wait_for(path: Path, pattern: re.Pattern, seconds: float) -> str:
    """Poll a log until the pattern appears or the time runs out; returns the last text read."""
    deadline = time.monotonic() + seconds
    while True:
        text = _read_text(path)
        if pattern.search(text) or time.monotonic() >= deadline:
            return text
        time.sleep(0.25)


def _packages(dist: Path, pattern: str) -> list[Path]:
    return sorted(path for path in dist.glob(pattern) if path.is_file())


def _single(matches: Iterable[Path], what: str) -> Path:
    found = sorted(path for path in matches if path.is_file())
    if not found:
        raise VerificationError(f"Unpacked release package missing {what}")
    return found[0]


def _extract_tar(archive: Path, destination: Path) -> None:
    with tarfile.open(archive, "r:gz") as bundle:
        if hasattr(tarfile, "data_filter"):  # Python with the tarfile extraction filters (3.12+, and 3.10.12+/3.11.4+)
            bundle.extractall(destination, filter="data")
            return
        # Older interpreters: refuse members that escape the destination, and any link or device.
        root = destination.resolve()
        for member in bundle.getmembers():
            target = (destination / member.name).resolve()
            if target != root and root not in target.parents:
                raise VerificationError(f"Unsafe path in {archive.name}: {member.name}")
            if member.issym() or member.islnk() or member.isdev():
                raise VerificationError(f"Unexpected link or device in {archive.name}: {member.name}")
        bundle.extractall(destination)


def _extract_zip(archive: Path, destination: Path) -> None:
    with zipfile.ZipFile(archive) as bundle:
        bundle.extractall(destination)  # zipfile drops absolute and '..' name components


def _extract_appimage(image: Path, work: Path) -> Path:
    """Extract an AppImage with --appimage-extract (no FUSE needed) and return the path of its AppRun."""
    runnable = image
    if not os.access(image, os.X_OK):
        # Never chmod the shipped file in Dist; run an executable copy instead.
        runnable = work.parent / f"{work.name}.AppImage"
        shutil.copy2(image, runnable)
        runnable.chmod(0o755)
    work.mkdir(parents=True, exist_ok=True)
    subprocess.run([str(runnable), "--appimage-extract"], cwd=work, check=True,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    apprun = work / "squashfs-root" / "AppRun"
    if not apprun.exists():
        raise VerificationError(f"AppImage extraction produced no AppRun: {image.name}")
    return apprun


# --------------------------------------------------------------------------- one loopback session

def _client_args(port: int, token: str, log: Path) -> list[str]:
    return ["-batchmode", "-nographics", "-connect", "127.0.0.1", "-port", str(port), "-token", token,
            "-logFile", str(log)]


def _terminate(process: subprocess.Popen, seconds: float) -> tuple[int, bool]:
    """Ask a peer to stop (SIGTERM; TerminateProcess on Windows) and wait; returns (exit code, exited in time)."""
    if process.poll() is None:
        process.terminate()
    try:
        return process.wait(timeout=seconds), True
    except subprocess.TimeoutExpired:
        process.kill()
        return process.wait(timeout=10), False


def _handshake(label: str, session: str, server_cmd: list[str], client_cmd: list[str], reports: Path,
               server_cwd: Path | None = None, client_cwd: Path | None = None) -> dict:
    """Run one server/client session against the shipped players and return its run record."""
    port = common.free_udp_port()
    run_dir = Path(tempfile.mkdtemp(prefix=f"capsule-pkg-smoke-{label}-"))
    config = run_dir / "server-config.json"
    server_log = run_dir / "server.log"
    client_ok_log = run_dir / "client-ok.log"
    client_bad_log = run_dir / "client-bad.log"
    processes: list[subprocess.Popen] = []
    try:
        config.write_text(json.dumps({
            "mode": "Loopback", "bindAddress": "127.0.0.1", "remoteAddress": "127.0.0.1", "port": port,
            "maxPlayers": 4, "sessionName": session, "token": TOKEN, "allowInternet": False, "timeoutSeconds": 6,
        }, indent=2), encoding="utf-8")

        server = common.start_peer(server_cmd[0],
                                   [*server_cmd[1:], "-config", str(config), "-logFile", str(server_log)],
                                   server_cwd or run_dir, headless=True)
        processes.append(server)
        ready = _wait_for(server_log, READY, READY_TIMEOUT_S)
        if not READY.search(ready):
            raise VerificationError(f"[{label}] Server did not emit the Ready banner on UDP {port}. "
                                    f"Log tail:\n{ready[-1200:]}")
        if TOKEN in ready:
            raise VerificationError(f"[{label}] Secret token leaked into the server log.")

        good = common.start_peer(client_cmd[0], [*client_cmd[1:], *_client_args(port, TOKEN, client_ok_log)],
                                 client_cwd or run_dir, headless=True)
        processes.append(good)
        time.sleep(CLIENT_RUN_S)
        good_text = _read_text(client_ok_log)
        if any(fault in good_text for fault in CLIENT_FAULTS):
            raise VerificationError(f"[{label}] Client threw a startup exception:\n{good_text[-1200:]}")
        _terminate(good, PEER_EXIT_S)

        bad = common.start_peer(client_cmd[0], [*client_cmd[1:], *_client_args(port, WRONG_TOKEN, client_bad_log)],
                                client_cwd or run_dir, headless=True)
        processes.append(bad)
        time.sleep(WRONG_CLIENT_RUN_S)
        _terminate(bad, PEER_EXIT_S)

        denial = _wait_for(server_log, DENIED, DENIAL_WAIT_S)
        if not DENIED.search(denial):
            raise VerificationError(f"[{label}] Expected InvalidToken denial not observed in the server log.")
        if server.poll() is not None:
            raise VerificationError(f"[{label}] Server exited unexpectedly during the negative token test.")

        exit_code, in_time = _terminate(server, SERVER_EXIT_S)
        final = _read_text(server_log)
        if TOKEN in final:
            raise VerificationError(f"[{label}] Secret token leaked into the server log.")
        posix = not common.is_windows()
        if posix and (not in_time or CLEAN_SHUTDOWN not in final):
            raise VerificationError(f"[{label}] Server did not shut down cleanly after SIGTERM "
                                    f"(exit={exit_code}, exited in time={in_time}).")
        return {"label": label, "passed": True, "port": port, "exitCode": exit_code, "secretLeak": False,
                "shutdown": "sigterm" if posix else "terminated"}
    finally:
        for process in processes:
            if process.poll() is None:
                process.kill()
                with contextlib.suppress(subprocess.TimeoutExpired):
                    process.wait(timeout=10)
        # The token lives only in server-config.json inside run_dir, which is removed below; the logs are kept.
        for source, name in ((server_log, f"{label}-server.log"), (client_ok_log, f"{label}-client-ok.log")):
            if source.is_file():
                shutil.copy2(source, reports / name)
        shutil.rmtree(run_dir, ignore_errors=True)


# --------------------------------------------------------------------------- platforms

def _windowed_client(label: str, client_cmd: list[str], reports: Path) -> dict:
    """Run the packaged client with graphics and keep both Unity and launcher logs."""
    if not (os.environ.get("DISPLAY") or os.environ.get("WAYLAND_DISPLAY")):
        raise VerificationError(f"[{label}] A windowed Linux smoke needs a display. Use xvfb-run on headless X11 hosts.")
    with tempfile.TemporaryDirectory(prefix="capsule-window-smoke-") as work:
        player_log = Path(work) / "Player.log"
        saved_log = reports / f"{label}-window-Player.log"
        console_log = reports / f"{label}-window-console.log"
        args = [*client_cmd, "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                "-logFile", str(player_log)]
        try:
            with console_log.open("wb") as console:
                client = subprocess.Popen(args, cwd=work, stdout=console, stderr=subprocess.STDOUT)
                try:
                    early_exit = client.wait(timeout=WINDOW_RUN_S)
                except subprocess.TimeoutExpired:
                    early_exit = None
                finally:
                    _terminate(client, PEER_EXIT_S)
        finally:
            if player_log.is_file():
                shutil.copy2(player_log, saved_log)
        log = _read_text(player_log)
        console_text = _read_text(console_log)
        if any(fault in log or fault in console_text for fault in ("X Error", *CLIENT_FAULTS)):
            raise VerificationError(f"[{label}] Windowed client logged a startup error. See {saved_log.name} and "
                                    f"{console_log.name} in {reports}.")
        if early_exit is not None:
            raise VerificationError(f"[{label}] Windowed client exited early (exit={early_exit}). See logs in {reports}.")
        backend = WINDOW_BACKEND.search(log)
        if backend is None or "GfxDevice: creating device client" not in log:
            raise VerificationError(f"[{label}] Windowed client did not initialize graphics. See logs in {reports}.")
        return {"backend": backend[1], "secondsAlive": WINDOW_RUN_S}


def _linux_runs(dist: Path, reports: Path, runs: list[dict]) -> None:
    if common.is_windows():
        raise VerificationError("Linux release package smoke must execute on a Linux host.")
    servers = _packages(dist, "CapsuleLab-linux-x86_64-server-v*.tar.gz")
    clients = _packages(dist, "CapsuleLab-linux-x86_64-client-v*.tar.gz")
    if not servers or not clients:
        raise VerificationError(f"Missing Linux client/server release .tar.gz bundles in {dist}")
    unpack = Path(tempfile.mkdtemp(prefix="capsule-tar-unpack-"))
    try:
        _extract_tar(servers[-1], unpack)
        _extract_tar(clients[-1], unpack)
        server_script = _single(unpack.glob("CapsuleLab-linux-x86_64-server-v*/start-server.sh"), "start-server.sh")
        client_script = _single(unpack.glob("CapsuleLab-linux-x86_64-client-v*/start-client.sh"), "start-client.sh")
        client_cmd = ["bash", str(client_script)]
        windowed = _windowed_client("targz", client_cmd, reports)
        run = _handshake("targz", "ReleaseSmoke-targz", ["bash", str(server_script)], client_cmd, reports)
        runs.append({**run, "windowedClient": windowed})
    finally:
        shutil.rmtree(unpack, ignore_errors=True)

    servers = _packages(dist, "CapsuleLab-linux-x86_64-server-v*.AppImage")
    clients = _packages(dist, "CapsuleLab-linux-x86_64-client-v*.AppImage")
    if servers and clients:
        app_root = Path(tempfile.mkdtemp(prefix="capsule-appimage-unpack-"))
        try:
            server_apprun = _extract_appimage(servers[-1], app_root / "server")
            client_apprun = _extract_appimage(clients[-1], app_root / "client")
            client_cmd = [str(client_apprun)]
            windowed = _windowed_client("appimage", client_cmd, reports)
            run = _handshake("appimage", "ReleaseSmoke-appimage", [str(server_apprun)], client_cmd, reports)
            runs.append({**run, "windowedClient": windowed})
        finally:
            shutil.rmtree(app_root, ignore_errors=True)


def _windows_runs(dist: Path, reports: Path, runs: list[dict]) -> None:
    if not common.is_windows():
        raise VerificationError("Windows release package smoke must execute on a Windows host.")
    servers = _packages(dist, "CapsuleLab-win64-server-v*.zip")
    clients = _packages(dist, "CapsuleLab-win64-client-v*.zip")
    if not servers or not clients:
        raise VerificationError(f"Missing Windows client/server release .zip packages in {dist}")
    temp = Path(tempfile.mkdtemp(prefix="capsule-win-pkg-smoke-"))
    try:
        server_dir, client_dir = temp / "server", temp / "client"
        _extract_zip(servers[-1], server_dir)
        _extract_zip(clients[-1], client_dir)
        server_exe = _single(server_dir.rglob("CapsuleLab.exe"), "CapsuleLab.exe")
        client_exe = _single(client_dir.rglob("CapsuleLab.exe"), "CapsuleLab.exe")
        run = _handshake("win64", "ReleaseSmoke-Win64",
                         [str(server_exe), "-batchmode", "-nographics", "-server"], [str(client_exe)], reports,
                         server_cwd=server_exe.parent, client_cwd=client_exe.parent)
        run["packages"] = [servers[-1].name, clients[-1].name]
        runs.append(run)
    finally:
        shutil.rmtree(temp, ignore_errors=True)


# --------------------------------------------------------------------------- public API

def package_smoke(dist_directory: str | os.PathLike[str], target: str = "", reports: str | os.PathLike[str] | None = None,
                  project: str | os.PathLike[str] | None = None) -> dict:
    """Smoke-test the newest release packages in dist_directory for one target.

    Returns {"passed", "target", "runs"} and writes it to <reports>/package-smoke.json. Raises VerificationError
    (after writing passed=false with the error) when any package cannot be unpacked, started, or shut down cleanly.
    """
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    dist = Path(dist_directory).resolve()
    report_dir = Path(reports).resolve() if reports else root / "TestResults" / "Release" / resolved
    report_dir.mkdir(parents=True, exist_ok=True)
    runs: list[dict] = []
    output = report_dir / "package-smoke.json"
    try:
        if resolved == "Linux":
            _linux_runs(dist, report_dir, runs)
        else:
            _windows_runs(dist, report_dir, runs)
    except Exception as exc:
        # A failure must not leave an older passed=true file behind in the report directory.
        failed = {"passed": False, "target": resolved, "runs": runs, "error": f"{type(exc).__name__}: {exc}"}
        output.write_text(json.dumps(failed, indent=2), encoding="utf-8")
        raise
    summary = {"passed": all(run["passed"] for run in runs), "target": resolved, "runs": runs}
    output.write_text(json.dumps(summary, indent=2), encoding="utf-8")
    return summary


def register(subparsers) -> None:
    parser = subparsers.add_parser("package-smoke", help="Test release package connections and Linux window startup")
    parser.add_argument("--dist", default="", help="Directory with the release packages (default: <project>/Dist)")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.add_argument("--reports", default="", help="Report directory (default: <project>/TestResults/Release/<Target>)")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run)


def run(args) -> int:
    dist = args.dist or str(common.project_root(args.project_path) / "Dist")
    summary = package_smoke(dist, args.target, args.reports or None, args.project_path)
    print(json.dumps(summary, indent=2))
    return 0
