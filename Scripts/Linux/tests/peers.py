"""Shared helpers for Linux Python verification runners."""
import json
import math
import os
import re
import socket
import subprocess
import time
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))


def project_release():
    contract = os.path.join(ROOT, "Assets", "Game", "Runtime", "ControllerContract.cs")
    with open(contract, encoding="utf-8") as f:
        m = re.search(r'public const string Release = "([^"]+)"', f.read())
    if not m:
        raise RuntimeError("Cannot parse ControllerContract.Release")
    return m.group(1)


RELEASE = project_release()


def build_root(variant="smoke"):
    return os.path.join(ROOT, "Build", "Linux", "V" + RELEASE, variant)


def manifests(variant="smoke"):
    out = {}
    for kind in ("client", "server"):
        with open(os.path.join(build_root(variant), kind, "build-manifest.json"), encoding="utf-8") as f:
            out[kind] = json.load(f)
    c, s = out["client"], out["server"]
    if not (c["smokeHooks"] and s["smokeHooks"] and c["sourceDigest"] == s["sourceDigest"]
            and c["configuration"] == s["configuration"] and c["status"] == s["status"] == "completed"):
        raise RuntimeError("Matching completed smoke artifacts required")
    return out


def free_udp_port():
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def mem_available_mib():
    with open("/proc/meminfo", encoding="utf-8") as f:
        for line in f:
            if line.startswith("MemAvailable:"):
                return int(line.split()[1]) / 1024
    raise RuntimeError("MemAvailable missing")


class CpuSampler:
    """Whole-machine CPU percent between calls, from /proc/stat."""

    def __init__(self):
        self.prev = self._read()

    @staticmethod
    def _read():
        with open("/proc/stat", encoding="utf-8") as f:
            v = [int(x) for x in f.readline().split()[1:]]
        idle = v[3] + v[4]
        return sum(v), idle

    def percent(self):
        total, idle = self._read()
        dt, di = total - self.prev[0], idle - self.prev[1]
        self.prev = (total, idle)
        return 100.0 * (dt - di) / dt if dt > 0 else 0.0


def proc_stats(pid):
    """(rss MiB, cpu seconds) of one process, or None."""
    try:
        with open(f"/proc/{pid}/stat", encoding="utf-8") as f:
            parts = f.read().rsplit(")", 1)[1].split()
        ticks = os.sysconf("SC_CLK_TCK")
        cpu = (int(parts[11]) + int(parts[12])) / ticks
        with open(f"/proc/{pid}/status", encoding="utf-8") as f:
            rss = next(int(line.split()[1]) for line in f if line.startswith("VmRSS:")) / 1024
        return rss, cpu
    except (OSError, StopIteration):
        return None


def _pin_cpus_for_role(role):
    count = os.cpu_count() or 1
    if count < 2:
        return None
    if role == "server":
        return "0"
    return f"1-{count - 1}"


class Peers:
    def __init__(self, name, variant="smoke", port=None, reports=None):
        self.variant = variant
        self.manifest = manifests(variant)
        self.port = port or free_udp_port()
        self.reports = reports or os.path.join(ROOT, "TestResults", "Linux", name, uuid.uuid4().hex)
        os.makedirs(self.reports, exist_ok=True)
        self.procs = {}
        self.expected_exit = set()

    def start(self, role, extra=()):
        kind = "server" if role == "server" else "client"
        exe = os.path.join(build_root(self.variant), kind, "CapsuleLab.x86_64")
        args = [exe, "-batchmode", "-nographics", "-capsuleSmoke", role, "-capsulePort", str(self.port),
                "-capsuleReports", self.reports, "-logFile", os.path.join(self.reports, role + ".log"), *extra]
        if os.environ.get("LAB_PIN") == "1":
            cpus = _pin_cpus_for_role(role)
            if cpus:
                args = ["taskset", "-c", cpus, *args]
        if os.environ.get("LAB_HIDE_INPUT") == "1" and role != "server":
            # Hide evdev/hidraw devices inside a private mount namespace for headless load runners.
            hide = ("mount -t tmpfs none /dev/input; mount -t tmpfs none /sys/class/input; "
                    "mount -t tmpfs none /sys/class/hidraw; exec \"$@\"")
            args = ["unshare", "-rm", "bash", "-c", hide, "bash", *args]
        env = dict(os.environ)
        env.pop("DISPLAY", None)
        env.pop("WAYLAND_DISPLAY", None)
        p = subprocess.Popen(args, cwd=ROOT, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                             stderr=subprocess.DEVNULL, env=env)
        self.procs[role] = p
        return p

    def sample(self, role):
        path = os.path.join(self.reports, role + ".json")
        for _ in range(4):
            try:
                with open(path, encoding="utf-8") as f:
                    data = json.load(f)
                if data and data.get("role") == role:
                    return data
            except (OSError, ValueError):
                pass
            time.sleep(0.02)
        return None

    def runtime_error(self):
        errs = sorted(f for f in os.listdir(self.reports) if f.endswith(".error.txt"))
        return os.path.join(self.reports, errs[0]) if errs else None

    def assert_running(self, min_free_mib=768):
        for role, p in self.procs.items():
            if p.poll() is not None and role not in self.expected_exit and p.returncode != 0:
                raise RuntimeError(f"Peer {role} exited {p.returncode}")
        err = self.runtime_error()
        if err:
            raise RuntimeError("Player runtime error: " + err)
        free = mem_available_mib()
        if free < min_free_mib:
            raise MemoryError(f"Host memory pressure: {free:.0f} MiB available (< {min_free_mib})")

    def wait_until(self, cond, what, seconds=75):
        end = time.time() + seconds
        while time.time() < end:
            self.assert_running()
            if cond():
                return
            time.sleep(0.2)
        raise TimeoutError(f"Timed out: {what}; reports: {self.reports}")

    def quit(self, role):
        with open(os.path.join(self.reports, role + ".quit"), "w", encoding="utf-8"):
            pass

    def stop_all(self, wait=5):
        for role in self.procs:
            self.quit(role)
        end = time.time() + wait
        for p in self.procs.values():
            try:
                p.wait(timeout=max(0.1, end - time.time()))
            except subprocess.TimeoutExpired:
                p.kill()
                p.wait()
        bad = [f"{r}={p.returncode}" for r, p in self.procs.items()
               if p.returncode not in (0, None) and r not in self.expected_exit]
        return bad


def distance(a, b):
    return math.sqrt((a["x"] - b["x"]) ** 2 + (a["y"] - b["y"]) ** 2 + (a["z"] - b["z"]) ** 2)
