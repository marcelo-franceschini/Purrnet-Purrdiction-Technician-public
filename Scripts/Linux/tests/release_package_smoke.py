#!/usr/bin/env python3
"""Real release package executability smoke test for Linux (without CapsuleSmokeAgent).

Unpacks distributed server/client .tar.gz archives (and tests .AppImage with
--appimage-extract-and-run when present in Dist/), starts a Loopback server
with temporary server-config.json, performs a real client handshake + negative
token check, verifies no secret leakage, and validates clean SIGTERM shutdown.

Run with `python3 -B` so no __pycache__ is left inside Scripts/.
"""
from __future__ import annotations

import argparse
import glob
import json
import os
import re
import shutil
import signal
import socket
import subprocess
import sys
import tarfile
import tempfile
import time

sys.dont_write_bytecode = True


def free_udp_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        s.bind(("127.0.0.1", 0))
        return int(s.getsockname()[1])


def read_text_safe(path: str) -> str:
    if not os.path.isfile(path):
        return ""
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read()


def wait_for_pattern(path: str, pattern: str, timeout_s: float) -> str:
    deadline = time.monotonic() + timeout_s
    regex = re.compile(pattern)
    while time.monotonic() < deadline:
        content = read_text_safe(path)
        if regex.search(content):
            return content
        time.sleep(0.25)
    return read_text_safe(path)


def run_handshake(server_cmd: list[str], client_cmd_base: list[str], label: str, reports_dir: str) -> dict:
    port = free_udp_port()
    token = "release-smoke-secret-token"
    run_dir = tempfile.mkdtemp(prefix=f"capsule-pkg-smoke-{label}-")
    cfg_path = os.path.join(run_dir, "server-config.json")
    server_log = os.path.join(run_dir, "server.log")
    client_ok_log = os.path.join(run_dir, "client-ok.log")
    client_bad_log = os.path.join(run_dir, "client-bad.log")

    with open(cfg_path, "w", encoding="utf-8") as f:
        json.dump(
            {
                "mode": "Loopback",
                "bindAddress": "127.0.0.1",
                "remoteAddress": "127.0.0.1",
                "port": port,
                "maxPlayers": 4,
                "sessionName": f"ReleaseSmoke-{label}",
                "token": token,
                "allowInternet": False,
                "timeoutSeconds": 6,
            },
            f,
            indent=2,
        )

    env = os.environ.copy()
    env.pop("DISPLAY", None)
    env.pop("WAYLAND_DISPLAY", None)

    server_proc = subprocess.Popen(
        server_cmd + ["-config", cfg_path, "-logFile", server_log],
        cwd=run_dir,
        env=env,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    try:
        log_text = wait_for_pattern(server_log, r"\[CapsuleServer\] Ready", 25.0)
        if "[CapsuleServer] Ready" not in log_text:
            raise RuntimeError(f"[{label}] Server did not emit Ready banner on UDP {port}. Log:\n{log_text[-1200:]}")
        if token in log_text:
            raise RuntimeError(f"[{label}] Secret token leaked into server log.")

        client_ok = subprocess.Popen(
            client_cmd_base
            + ["-batchmode", "-nographics", "-connect", "127.0.0.1", "-port", str(port), "-token", token, "-logFile", client_ok_log],
            cwd=run_dir,
            env=env,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        try:
            time.sleep(5.0)
            c_ok_text = read_text_safe(client_ok_log)
            if "NullReferenceException" in c_ok_text or "DllNotFoundException" in c_ok_text:
                raise RuntimeError(f"[{label}] Client runtime exception:\n{c_ok_text[-1200:]}")
        finally:
            if client_ok.poll() is None:
                client_ok.terminate()
                client_ok.wait(timeout=8)

        client_bad = subprocess.Popen(
            client_cmd_base
            + ["-batchmode", "-nographics", "-connect", "127.0.0.1", "-port", str(port), "-token", "wrong-smoke-token", "-logFile", client_bad_log],
            cwd=run_dir,
            env=env,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        try:
            time.sleep(4.0)
        finally:
            if client_bad.poll() is None:
                client_bad.terminate()
                client_bad.wait(timeout=8)

        srv_mid = wait_for_pattern(server_log, r"InvalidToken|Authentication failed", 4.0)
        if "InvalidToken" not in srv_mid and "Authentication failed" not in srv_mid:
            raise RuntimeError(f"[{label}] Expected token denial not observed in server log.")
        if server_proc.poll() is not None:
            raise RuntimeError(f"[{label}] Server exited unexpectedly during negative token test.")

        server_proc.send_signal(signal.SIGTERM)
        rc = server_proc.wait(timeout=12)
        srv_final = read_text_safe(server_log)
        if "[CapsuleServer] Shutdown cleanly completed." not in srv_final:
            raise RuntimeError(f"[{label}] Missing clean shutdown marker in server log (exit={rc}).")

        os.makedirs(reports_dir, exist_ok=True)
        shutil.copy2(server_log, os.path.join(reports_dir, f"{label}-server.log"))
        shutil.copy2(client_ok_log, os.path.join(reports_dir, f"{label}-client-ok.log"))
        return {"label": label, "passed": True, "port": port, "exitCode": rc, "secretLeak": False}
    finally:
        if server_proc.poll() is None:
            server_proc.kill()
            server_proc.wait(timeout=5)
        shutil.rmtree(run_dir, ignore_errors=True)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dist", default=os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))), "Dist"))
    parser.add_argument("--reports", default="")
    args = parser.parse_args()

    dist_dir = os.path.abspath(args.dist)
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
    reports_dir = args.reports or os.path.join(root, "TestResults", "Release", "Linux")
    os.makedirs(reports_dir, exist_ok=True)

    srv_tars = sorted(glob.glob(os.path.join(dist_dir, "CapsuleLab-linux-x86_64-server-v*.tar.gz")))
    cli_tars = sorted(glob.glob(os.path.join(dist_dir, "CapsuleLab-linux-x86_64-client-v*.tar.gz")))
    if not srv_tars or not cli_tars:
        raise RuntimeError(f"Missing Linux client/server release .tar.gz bundles in {dist_dir}")

    results = []
    unpack_dir = tempfile.mkdtemp(prefix="capsule-tar-unpack-")
    try:
        with tarfile.open(srv_tars[-1], "r:gz") as tf:
            tf.extractall(unpack_dir)
        with tarfile.open(cli_tars[-1], "r:gz") as tf:
            tf.extractall(unpack_dir)

        srv_sh = glob.glob(os.path.join(unpack_dir, "CapsuleLab-linux-x86_64-server-v*", "start-server.sh"))[0]
        cli_exe = glob.glob(os.path.join(unpack_dir, "CapsuleLab-linux-x86_64-client-v*", "CapsuleLab.x86_64"))[0]
        os.chmod(srv_sh, 0o755)
        os.chmod(cli_exe, 0o755)
        results.append(run_handshake(["bash", srv_sh], [cli_exe], "targz", reports_dir))
    finally:
        shutil.rmtree(unpack_dir, ignore_errors=True)

    srv_apps = sorted(glob.glob(os.path.join(dist_dir, "CapsuleLab-linux-x86_64-server-v*.AppImage")))
    cli_apps = sorted(glob.glob(os.path.join(dist_dir, "CapsuleLab-linux-x86_64-client-v*.AppImage")))
    if srv_apps and cli_apps:
        os.chmod(srv_apps[-1], 0o755)
        os.chmod(cli_apps[-1], 0o755)
        # The AppImage runtime in --appimage-extract-and-run mode does not forward SIGTERM to the
        # player, so extract once and run AppRun (which execs the player) to test a real shutdown.
        app_dir = tempfile.mkdtemp(prefix="capsule-appimage-unpack-")
        try:
            apprun = {}
            for kind, path in (("server", srv_apps[-1]), ("client", cli_apps[-1])):
                work = os.path.join(app_dir, kind)
                os.makedirs(work)
                subprocess.run([path, "--appimage-extract"], cwd=work, check=True,
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
                apprun[kind] = os.path.join(work, "squashfs-root", "AppRun")
            results.append(run_handshake([apprun["server"]], [apprun["client"]], "appimage", reports_dir))
        finally:
            shutil.rmtree(app_dir, ignore_errors=True)

    summary = {"passed": all(r["passed"] for r in results), "target": "Linux", "runs": results}
    with open(os.path.join(reports_dir, "package-smoke.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)
    print(json.dumps(summary, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
