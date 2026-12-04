"""Hostile-client authority smoke against a dedicated server (Linux and Windows).

Port of Scripts/CI/Invoke-AuthoritySmoke.ps1: the same wire cases, thresholds, PASS and failure
messages and result.json fields. Peers start through capsule.peers.Peers; evidence is written to
TestResults/<Target>/AuthorityStandalone/<runId>/.
"""
from __future__ import annotations

import json
import math
import os
import re
import time
import traceback
from collections.abc import Callable, Iterable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from . import common
from .common import VerificationError
from .peers import Peers, distance

REPORT_NAME = "AuthorityStandalone"
DEFAULT_TIMEOUT = 30.0  # seconds per wait, the PowerShell Wait-Until default
PEER_ARGS = ("-job-worker-count", "1", "-capsuleSecurity", "1", "-capsuleTrace", "0")
ATTACK_KINDS = (
    "nan-movement", "extreme-movement", "malformed-trigger", "replay-flood", "oversized-batch",
    "nan-aim", "infinite-aim", "coordinate-aim", "wrong-life", "expired-command", "future-command",
    "sequence-jump", "retired-shield", "not-equipped", "wrong-owner", "unknown-entity", "outer-window",
    "outer-overflow", "counter-burst", "local-state", "local-delete-other", "local-projectile",
    "forged-server-frame", "claimed-modifier", "cooldown-burst", "repeated-command", "duplicate-roster",
    "four-presses", "legal-control", "outer-future",
)
# These cases do not wait for a scheduled server tick; they settle for two seconds instead.
SETTLE_ONLY_KINDS = frozenset((
    "outer-overflow", "outer-future", "outer-window", "local-state", "local-delete-other",
    "local-projectile", "forged-server-frame",
))
EXPECTED_ACCEPTS = {"claimed-modifier": 1, "cooldown-burst": 3, "repeated-command": 1,
                    "duplicate-roster": 1, "four-presses": 1, "legal-control": 1}
EXPECTED_REJECTIONS = {"malformed-trigger": 1, "replay-flood": 1, "nan-aim": 10, "infinite-aim": 10,
                       "coordinate-aim": 10, "wrong-life": 3, "expired-command": 4, "future-command": 4,
                       "sequence-jump": 2, "retired-shield": 1, "not-equipped": 16}
INGRESS_COUNTERS = {"nan-movement": "nonfiniteMovement", "extreme-movement": "extremeMovement",
                    "oversized-batch": "oversizedBatch", "nan-aim": "nonfiniteAim",
                    "infinite-aim": "nonfiniteAim", "coordinate-aim": "nonfiniteAim",
                    "claimed-modifier": "claimedPressModifier"}
MAX_SINGLE_SAMPLE_MOVE = 6.5 * (0.1 + 1.0 / 60) + 0.01
NON_LOOPBACK_PASS = "PASS actual non-loopback source denied LocalOnly without a pawn"
RECEIVER_REJECTION = re.compile(r"Input entry .* rejected from", re.IGNORECASE)


# --------------------------------------------------------------------------- evidence access
# Polling reads are tolerant (absent means "not yet"). Verdict reads are strict: missing evidence
# fails instead of comparing as zero or passing an empty comparison.

def _get(obj: Any, key: str) -> Any:
    return obj.get(key) if isinstance(obj, dict) else None


def _req(obj: Any, key: str, context: str) -> Any:
    value = _get(obj, key)
    if value is None:
        raise VerificationError(f"Missing field {context}.{key}.")
    return value


def _num(obj: Any, key: str, context: str) -> float:
    value = _req(obj, key, context)
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value):
        raise VerificationError(f"Invalid number {context}.{key}: {value}")
    return value


def _long(obj: Any, key: str, context: str) -> int:
    value = _num(obj, key, context)
    if value != int(value):
        raise VerificationError(f"Invalid integer {context}.{key}: {value}")
    return int(value)


def _position(obj: Any, context: str) -> dict:
    position = _req(obj, "position", context)
    for axis in ("x", "y", "z"):
        _num(position, axis, f"{context}.position")
    return position


def _rows(value: Any) -> list[dict]:
    """PowerShell pipeline rules: null is empty and a lone object is a one-item list."""
    if value is None:
        return []
    if isinstance(value, dict):
        return [value]
    return [row for row in value if isinstance(row, dict)]


def _actors(sample: Any) -> list[dict]:
    return _rows(_get(_get(sample, "combat"), "actors"))


def _pawns(sample: Any) -> list[dict]:
    return _rows(_get(sample, "pawns"))


def _mine(sample: Any) -> list[dict]:
    return [pawn for pawn in _pawns(sample) if _get(pawn, "mine")]


def _first(rows: list[dict]) -> dict:
    return rows[0] if rows else {}


def _pick(rows: Iterable[dict], key: str, value: Any) -> dict:
    """First row whose key equals value, or {} (PowerShell's [0] on an empty pipeline)."""
    return next((row for row in rows if _get(row, key) == value), {})


def _over(value: float, limit: float) -> bool:
    """True when value exceeds limit. NaN counts as exceeding, where PowerShell's -gt let it pass."""
    return not value <= limit


def _has_receiver_rejection(path: Path) -> bool:
    text = path.read_text(encoding="utf-8", errors="replace")
    return any(RECEIVER_REJECTION.search(line) for line in text.splitlines())


def _describe(exc: BaseException) -> str:
    return "".join(traceback.format_exception(type(exc), exc, exc.__traceback__)).rstrip()


# --------------------------------------------------------------------------- verdicts

def _judge(kind: str, owners: tuple[Any, Any], reports: Path, wire: Any, before: Any, after: Any,
           client: Any) -> dict:
    """Every verdict for one case, in the PowerShell order. Returns the case record or raises."""
    attacker_owner, innocent_owner = owners
    own_before = _pick(_actors(before), "owner", attacker_owner)
    own_pawn_before = _pick(_pawns(before), "owner", attacker_owner)
    innocent_before = _pick(_pawns(before), "owner", innocent_owner)
    own = _pick(_actors(after), "owner", attacker_owner)
    innocent = _pick(_pawns(after), "owner", innocent_owner)
    victim = _pick(_actors(after), "name", "Near Target B")

    expected = EXPECTED_ACCEPTS.get(kind, 0)
    delta = _long(own, "casts", "own") - _long(own_before, "casts", "ownBefore")
    if delta != expected:
        raise VerificationError(f"{kind} accepted {delta} expected {expected}")
    if (_num(after, "players", "after") != 2 or len(_pawns(after)) != 2
            or _over(distance(_position(innocent, "innocent"), _position(innocent_before, "innocentBefore")), 0.02)
            or _req(innocent, "jumps", "innocent") != _req(innocent_before, "jumps", "innocentBefore")
            or _req(innocent, "dashes", "innocent") != _req(innocent_before, "dashes", "innocentBefore")):
        raise VerificationError(f"{kind} changed innocent player or topology")
    if (_num(own, "health", "own") != 100 or _num(own, "shield", "own") != 30
            or _num(own, "mana", "own") > 100 or _num(own, "mana", "own") < 0
            or _num(own, "selectedModifier", "own") != 0 or _num(own, "castModifier", "own") != 0
            or _num(victim, "dotNextTick", "victim") != 0):
        raise VerificationError(f"{kind} changed server resources/modifiers illegally")
    if expected == 0 and _num(own, "dealt", "own") != _num(own_before, "dealt", "ownBefore"):
        raise VerificationError(f"{kind} caused unauthorized server damage")
    if expected > 0 and _long(own, "dealt", "own") - _long(own_before, "dealt", "ownBefore") != 15 * expected:
        raise VerificationError(f"{kind} damage accounting is not exact")
    combat = _get(after, "combat")
    if _num(combat, "duplicateHits", "after.combat") != 0 or _num(combat, "overflows", "after.combat") != 0:
        raise VerificationError(f"{kind} duplicate hit or query overflow")
    counter = INGRESS_COUNTERS.get(kind)
    if counter is not None:
        ingress_after, ingress_before = _req(after, "ingress", "after"), _req(before, "ingress", "before")
        if (_long(ingress_after, counter, "after.ingress") <= _long(ingress_before, counter, "before.ingress")
                or _get(ingress_after, "lastSuspiciousObject") != _req(own, "id", "own")):
            raise VerificationError(f"{kind} was not observed raw at the authoritative sanitizer")
    expected_failure = EXPECTED_REJECTIONS.get(kind)
    if expected_failure is not None and (
            _get(own, "lastFailure") != expected_failure
            or _long(own, "rejections", "own") <= _long(own_before, "rejections", "ownBefore")):
        raise VerificationError(f"{kind} did not reach the expected authoritative rejection")
    rejection_delta = _long(own, "rejections", "own") - _long(own_before, "rejections", "ownBefore")
    if kind == "replay-flood" and rejection_delta != 1:
        raise VerificationError("Duplicate transport uploads were decoded/simulated as fresh commands")
    movement = distance(_position(own, "own"), _position(own_before, "ownBefore"))
    if kind == "extreme-movement" and _over(movement, MAX_SINGLE_SAMPLE_MOVE):
        raise VerificationError("Extreme input exceeded bounded sample plus missing-input grace: "
                                f"{movement} > {MAX_SINGLE_SAMPLE_MOVE}")
    if kind == "nan-movement" and _over(movement, 0.02):
        raise VerificationError("NaN movement moved authoritative actor")
    if kind == "counter-burst":
        own_pawn = _pick(_pawns(after), "owner", attacker_owner)
        if (_req(own_pawn, "jumps", "ownPawn") != _req(own_pawn_before, "jumps", "ownPawnBefore")
                or _req(own_pawn, "dashes", "ownPawn") != _req(own_pawn_before, "dashes", "ownPawnBefore")):
            raise VerificationError("Oversized action counters bypassed jump/dash admission")
    if kind == "local-delete-other" and sum(1 for p in _pawns(client) if _get(p, "owner") == innocent_owner) != 1:
        raise VerificationError("Client-local deletion did not restore verified topology")
    if kind == "local-projectile" and (_num(_get(after, "combat"), "bolts", "after.combat") != 0
                                       or _num(_get(client, "combat"), "bolts", "client.combat") != 0):
        raise VerificationError("Forged local projectile did not leave verified topology")
    if kind == "forged-server-frame":
        if not (reports / "expected-frame-denials.log").exists():
            raise VerificationError("Forged server-frame packet did not produce the expected server-origin rejection")
        (reports / "expected-forged-frame-denial.txt").unlink()
    if kind == "local-state":
        local = _pick(_actors(client), "owner", attacker_owner)
        if (_num(local, "health", "local") != 100 or _num(local, "mana", "local") > 100
                or _num(local, "shield", "local") != 30
                or _num(local, "casts", "local") != _num(own, "casts", "own")
                or _over(distance(_position(local, "local"), _position(own, "own")), 0.05)):
            raise VerificationError("Client tampering did not reconcile")
    return {
        "kind": kind, "passed": True, "expectedAccepts": expected, "actualAccepts": delta,
        "movementDelta": movement, "maximumSingleSampleMove": MAX_SINGLE_SAMPLE_MOVE,
        "rejectionDelta": rejection_delta, "lastFailure": _get(own, "lastFailure"),
        "wire": wire, "serverBefore": before, "serverAfter": after, "clientAfter": client,
    }


# --------------------------------------------------------------------------- run

class _Authority:
    """One run: the admission cases, the hostile wire cases and the shutdown protocol."""

    def __init__(self, peers: Peers, non_loopback_address: str, timeout: float) -> None:
        self.peers = peers
        self.reports = peers.reports
        self.non_loopback_address = non_loopback_address
        self.timeout = timeout
        self.cases: list[dict] = []
        self.request_id = 0

    # ----------------------------------------------------------- helpers
    def _pass(self, line: str) -> None:
        print(line, flush=True)

    def _write_json(self, name: str, value: Any) -> None:
        (self.reports / name).write_text(json.dumps(value, indent=2), encoding="utf-8")

    def sample(self, role: str) -> Any:
        return self.peers.sample(role)

    def start(self, role: str) -> None:
        extra = list(PEER_ARGS)
        if role == "reject-local":
            extra += ["-capsuleRemoteAddress", self.non_loopback_address]
        if role.startswith("reject-"):
            self.peers.expected_exit.add(role)
        self.peers.start(role, extra)

    def assert_running(self) -> None:
        for role, process in self.peers.procs.items():
            if process.poll() is not None and role not in self.peers.expected_exit:
                raise VerificationError(f"Unexpected exit {role}")
        if next(self.reports.glob("*.error.txt"), None) is not None:
            raise VerificationError("Unexpected runtime error; inspect retained logs")

    def wait_until(self, condition: Callable[[], bool], description: str) -> None:
        deadline = time.monotonic() + self.timeout
        while time.monotonic() < deadline:
            self.assert_running()
            if condition():
                return
            time.sleep(0.1)
        raise VerificationError(f"Timeout: {description}")

    def shutdown(self) -> list[str]:
        """Quit every started peer through its control file, then stop it; return the problems."""
        for role in self.peers.procs:
            self.peers.quit(role)
        problems = []
        for role, process in self.peers.procs.items():
            problem = common.stop_peer(process, self.reports / f"{role}.quit")
            if problem:
                problems.append(problem)
        return problems

    # ----------------------------------------------------------- phases
    def _admitted(self, role: str, count: int) -> bool:
        sample, server = self.sample(role), self.sample("server")
        return _get(server, "players") == count and sample is not None

    def _owned_actors(self) -> bool:
        attacker, innocent = self.sample("client2"), self.sample("client1")
        return len(_mine(attacker)) == 1 and len(_mine(innocent)) == 1

    def _invoked(self, request_id: int) -> bool:
        authority = _get(self.sample("client2"), "authority")
        error = _get(authority, "error")
        if error:
            raise VerificationError(str(error))
        return _get(authority, "requestId") == request_id and bool(_get(authority, "invoked"))

    def _consumed(self, until_tick: int) -> bool:
        tick = _get(self.sample("server"), "simulationTick")
        return tick is not None and common.uint64(tick, "server.simulationTick") >= until_tick

    def _non_loopback_admission(self) -> None:
        marker = self.reports / "expected-denial.txt"
        marker.write_text("", encoding="utf-8")
        self.start("reject-local")
        verdict_file = self.reports / "reject-local.result.txt"
        self.wait_until(verdict_file.exists, "non-loopback client denied")
        verdict = verdict_file.read_text(encoding="utf-8-sig").strip()
        if verdict != "PASS LocalOnly" or _get(self.sample("server"), "players") != 0:
            raise VerificationError("Non-loopback admission policy failed")
        marker.unlink()
        self._pass(NON_LOOPBACK_PASS)

    def _attack(self, kind: str, attacker_owner: Any, innocent_owner: Any) -> None:
        reports = self.reports
        before = self.sample("server")
        if kind == "forged-server-frame":
            (reports / "expected-forged-frame-denial.txt").write_text("", encoding="utf-8")
        self.request_id += 1
        request_id = self.request_id
        common.write_control(reports / "attack.json", json.dumps({"id": request_id, "kind": kind}))
        self.wait_until(lambda: self._invoked(request_id), f"attack invokes installed wire path: {kind}")
        wire = _get(self.sample("client2"), "authority")
        if kind not in SETTLE_ONLY_KINDS:
            until_tick = (common.uint64(_req(wire, "firstTick", "client2.authority"), "client2.authority.firstTick")
                          + common.uint64(_req(wire, "ticks", "client2.authority"), "client2.authority.ticks") + 30)
            self.wait_until(lambda: self._consumed(until_tick), f"server consumes scheduled input: {kind}")
        else:
            time.sleep(2)
        after = self.sample("server")
        client = self.sample("client2")
        self._write_json("case-current.json", {"kind": kind, "wire": wire, "serverBefore": before,
                                               "serverAfter": after, "clientAfter": client})
        record = _judge(kind, (attacker_owner, innocent_owner), reports, wire, before, after, client)
        self.cases.append(record)
        self._write_json("cases.json", self.cases)
        self._pass(f"PASS {kind}: server accepts={record['actualAccepts']}; "
                   "innocent unchanged; resources/damage/topology bounded")

    def execute(self) -> None:
        self.start("server")
        self.wait_until(lambda: bool(_get(self.sample("server"), "server")), "server ready")
        if self.non_loopback_address:
            self._non_loopback_admission()
        self.start("client1")
        self.wait_until(lambda: self._admitted("client1", 1), "innocent admitted")
        self.start("client2")
        self.wait_until(lambda: self._admitted("client2", 2), "attacker admitted")
        self.wait_until(self._owned_actors, "owned client actors")
        time.sleep(3)
        attacker_owner = _req(_first(_mine(self.sample("client2"))), "owner", "client2.pawns[mine]")
        innocent_owner = _req(_first(_mine(self.sample("client1"))), "owner", "client1.pawns[mine]")
        for kind in ATTACK_KINDS:
            self._attack(kind, attacker_owner, innocent_owner)
        warnings = self.reports / "server.warnings.txt"
        if not warnings.exists() or not _has_receiver_rejection(warnings):
            raise VerificationError("Actual wrong-owner/unknown-entity receiver rejection evidence missing")


# --------------------------------------------------------------------------- public API

def authority_smoke(project: str | os.PathLike[str] | None = None, target: str = "", release: str = "",
                    port: int = 0, non_loopback_address: str = "", timeout: float = DEFAULT_TIMEOUT) -> dict:
    """Run the hostile-client authority cases (plus the optional non-loopback denial).

    Returns the result.json fields. Raises VerificationError after writing result.json when any
    case fails. port=0 picks a free UDP port; timeout is the per-wait limit in seconds.
    """
    if not timeout > 0:
        raise VerificationError("Timeout must be a positive number of seconds.")
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    release = release or common.project_release(root)
    peers = Peers(REPORT_NAME, project=root, variant="smoke", target=resolved, port=port or None, release=release)
    client, server = peers.manifest["client"], peers.manifest["server"]
    if (not client.get("smokeHooks") or not server.get("smokeHooks")
            or client.get("sourceDigest") != server.get("sourceDigest")
            or client.get("configuration") != server.get("configuration")):
        raise VerificationError("Matching smoke artifacts required")

    run = _Authority(peers, non_loopback_address, timeout)
    failure: str | None = None
    try:
        run.execute()
    except BaseException as exc:  # PowerShell's catch-all: record the failure, clean up, then raise
        failure = _describe(exc)
        if not isinstance(exc, Exception):
            raise
    finally:
        problems = run.shutdown()
        if failure is None and problems:
            failure = problems[0]
        if failure is None and next(peers.reports.glob("*.error.txt"), None) is not None:
            failure = "Unexpected runtime error during shutdown; inspect retained logs"
        result = {
            "release": release,
            "target": resolved,
            "utc": datetime.now(UTC).strftime("%Y-%m-%dT%H:%M:%S.%fZ"),
            "passed": failure is None,
            "sourceDigest": client.get("sourceDigest"),
            "configuration": client.get("configuration"),
            "cases": len(run.cases),
            "nonLoopbackTest": "requested; see typed denial evidence" if non_loopback_address else "NOT RUN",
            "failure": failure,
            "artifacts": str(peers.reports),
        }
        (peers.reports / "result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    if failure is not None:
        raise VerificationError(f"Authority run failed: {failure}\n{peers.reports}")
    return result


def register(subparsers) -> None:
    parser = subparsers.add_parser("authority-smoke", help="Hostile-client authority cases against a dedicated server")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--release", default="")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.add_argument("--port", type=int, default=0)
    parser.add_argument("--non-loopback-address", default="",
                        help="this machine's non-loopback IPv4 address; adds the LocalOnly denial check")
    parser.add_argument("--timeout", type=float, default=DEFAULT_TIMEOUT, help="seconds per wait")
    parser.set_defaults(func=run)


def run(args) -> int:
    result = authority_smoke(project=args.project_path, target=args.target, release=args.release,
                             port=args.port, non_loopback_address=args.non_loopback_address,
                             timeout=args.timeout)
    print(f"Evidence: {result['artifacts']}")
    return 0
