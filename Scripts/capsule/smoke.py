"""Standalone and combat smoke runs for Linux and Windows.

Replaces Scripts/CI/Invoke-StandaloneSmoke.ps1, Scripts/CI/Invoke-CombatSmoke.ps1 and the Linux ports under
Scripts/Linux/tests. One dedicated server plus clients run through capsule.peers.Peers. Every check reads the reports
the players write under TestResults/<Target>/<name>/<runId>, which also receives result.json. Latency, jitter and loss
are applied inside the player (CapsuleSmokeAgent passes -capsuleLatency/-capsuleJitter/-capsuleLoss to its
NetworkSimulation), so the impairment mechanism is identical on both platforms and needs no per-OS branch here.
"""
from __future__ import annotations

import json
import os
import re
import subprocess
import time
from collections.abc import Callable
from dataclasses import dataclass
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from . import common
from .common import VerificationError
from .peers import DEFAULT_MIN_FREE_MIB, Peers, distance

STANDALONE_TIMEOUT = 75
COMBAT_TIMEOUT = 100
# Six skills x six modifiers = 36 pairs, plus three overlapping-cast cases (Assets/Game/Runtime/Combat/ModifierSmokeScenario.cs,
# PairCount + 3). These are the values the Unity scenario and the upstream PowerShell gate both expect.
MODIFIER_MATRIX_PAIRS = 36
MODIFIER_MATRIX_OVERLAP_CASES = 3
MODIFIER_MATRIX_CASES = MODIFIER_MATRIX_PAIRS + MODIFIER_MATRIX_OVERLAP_CASES
# Each pair accepts one cast; each overlapping case accepts two (primary and secondary skill).
MODIFIER_MATRIX_CASTS = MODIFIER_MATRIX_PAIRS + 2 * MODIFIER_MATRIX_OVERLAP_CASES
MODIFIER_MATRIX_TIMEOUT = 420  # the 39-case matrix needs this long; a larger timeout still applies
MAX_CLIENTS = 30
STALE_SECONDS = 3
SKILLS = ("strike", "bolt", "ray", "ground", "channel", "charge")
DENIALS = (("reject-protocol", "Protocol"), ("reject-config", "Configuration"), ("reject-content", "Content"))
STANDALONE_STOP_SECONDS = 3.0  # PowerShell waited this long for each peer before killing it
COMBAT_STOP_MS = 8000
_FRACTION = re.compile(r"\.(\d+)")


class SmokeFailed(VerificationError):
    """Raised after result.json is written. ``result`` is that same dict (checks, failure, artifacts)."""

    def __init__(self, message: str, result: dict[str, Any]) -> None:
        super().__init__(message)
        self.result = result


class _Session(Peers):
    """Peers plus the PowerShell smokes' wait rules. The defaults are the standalone smoke's wording."""

    exit_text = "Unexpected peer exit {pid}, code {code}: {what}"
    runtime_text = "Player runtime error: {path}"
    timeout_text = "Timed out: {what}; reports: {reports}"
    poll_seconds = 0.2

    def __init__(self, name: str, *, project: str | os.PathLike[str] | None, target: str, release: str,
                 port: int, timeout: float) -> None:
        super().__init__(name, project=None if project is None else Path(project), target=target, port=port,
                         release=release)
        self.timeout = timeout
        self.allowed_exit: set[str] = set()  # roles that may end by themselves, but only with exit code 0
        self.what = ""  # the wait in progress, used in messages

    def guard(self) -> None:
        """Fail on an unexpected peer exit, a player runtime error, host memory pressure or a peer-reported failure."""
        for role, process in self.procs.items():
            code = process.poll()
            if code is not None and (role not in self.allowed_exit or code != 0):
                raise VerificationError(self.exit_text.format(role=role, pid=process.pid, code=code, what=self.what))
        error = self.runtime_error()
        if error:
            raise VerificationError(self.runtime_text.format(path=error))
        free_mib = common.machine_memory()[1] / 2**20
        if free_mib < DEFAULT_MIN_FREE_MIB:
            raise MemoryError(f"Host memory pressure: {free_mib:.0f} MiB available (< {DEFAULT_MIN_FREE_MIB})")
        self.peer_checks()

    def peer_checks(self) -> None:
        """Smoke-specific checks on the peers' own reports, run on every poll."""

    def wait(self, condition: Callable[[], bool], what: str, seconds: float | None = None) -> None:
        self.what = what
        deadline = time.monotonic() + (self.timeout if seconds is None else seconds)
        while time.monotonic() < deadline:
            self.guard()
            if condition():
                return
            time.sleep(self.poll_seconds)
        raise VerificationError(self.timeout_text.format(what=what, reports=self.reports))


class _CombatSession(_Session):
    exit_text = "Unexpected exit: {role}, code {code}"
    runtime_text = "Runtime error: {path}"
    timeout_text = "Timeout: {what}"
    poll_seconds = 0.25

    def peer_checks(self) -> None:
        for role in self.procs:
            failure = _combat_of(self.sample(role)).get("failure")
            if failure:
                raise VerificationError(f"{role}: {failure}")


@dataclass(frozen=True)
class _CombatOptions:
    clients: int
    latency: int
    jitter: int
    loss: int
    soak_seconds: int
    modifier_matrix: bool
    trace_off: bool

    def player_args(self) -> list[str]:
        args = ["-capsuleCombat", "1", "-capsuleCapacityLoad", str(int(self.clients > 2)),
                "-capsuleLatency", str(self.latency), "-capsuleJitter", str(self.jitter),
                "-capsuleLoss", str(self.loss), "-capsuleSoakSeconds", str(self.soak_seconds),
                "-capsuleTrace", str(int(not self.trace_off))]
        if self.modifier_matrix:
            args += ["-capsuleModifierMatrix", "1"]
        return args


# --------------------------------------------------------------------------- sample helpers

def _combat_of(sample: dict[str, Any] | None) -> dict[str, Any]:
    return (sample or {}).get("combat") or {}


def _pawns_of(sample: dict[str, Any] | None) -> list[dict[str, Any]]:
    return (sample or {}).get("pawns") or []


def _report(session: _Session, role: str) -> dict[str, Any]:
    sample = session.sample(role)
    if sample is None:
        raise VerificationError(f"Missing report: {role}")
    return sample


def _is_server(sample: dict[str, Any] | None) -> bool:
    return bool(sample and sample.get("server"))


def _players_are(session: _Session, count: int) -> bool:
    server = session.sample("server")
    return bool(server and server.get("players") == count)


def _pair_complete(session: _Session) -> bool:
    a, b, server = session.sample("client1"), session.sample("client2"), session.sample("server")
    return bool(a and b and server and a.get("complete") and b.get("complete")
                and server.get("players") == 2 and len(_pawns_of(server)) == 2)


def _one_pawn_left(session: _Session) -> bool:
    server = session.sample("server")
    return bool(server and server.get("players") == 1 and len(_pawns_of(server)) == 1)


def _rejoined(session: _Session) -> bool:
    client, server = session.sample("client3"), session.sample("server")
    return bool(client and client.get("complete") and server and server.get("players") == 2
                and len(_pawns_of(server)) == 2)


def _all_complete(session: _Session, names: list[str], clients: int) -> bool:
    server = session.sample("server")
    if not server or server.get("players") != clients:
        return False
    return all(_combat_of(session.sample(name)).get("complete") for name in names)


def _settled(session: _Session, names: list[str]) -> bool:
    server = session.sample("server")
    if server is None:
        return False
    for name in names:
        mine = [p for p in _pawns_of(session.sample(name)) if p.get("mine")]
        if len(mine) != 1:
            return False
        authority = [p for p in _pawns_of(server) if p["owner"] == mine[0]["owner"]]
        if len(authority) != 1 or distance(mine[0]["position"], authority[0]["position"]) > .05:
            return False
    return True


def _age_seconds(sample: dict[str, Any]) -> float:
    """Seconds since the sample's utc stamp. Unity writes 7 fractional digits; fromisoformat (3.10) takes 6."""
    text = str(sample.get("utc") or "").replace("Z", "+00:00")
    text = _FRACTION.sub(lambda m: "." + m.group(1)[:6].ljust(6, "0"), text, count=1)
    try:
        stamp = datetime.fromisoformat(text)
    except ValueError:
        return float("inf")
    if stamp.tzinfo is None:
        stamp = stamp.replace(tzinfo=UTC)
    return (datetime.now(UTC) - stamp).total_seconds()


def _write_json(path: Path, value: Any) -> None:
    path.write_text(json.dumps(value, indent=2), encoding="utf-8")


def _platform(session: _Session) -> str:
    return f"{session.target} x86_64 Mono"  # Unity scriptingBackend.Standalone = 0 (Mono) in ProjectSettings


# --------------------------------------------------------------------------- lifecycle

def _check_builds(session: _Session, message: str) -> None:
    """Both endpoints must be matching smoke builds; Peers has already checked them against the current source."""
    for role in ("client", "server"):
        session.executable(role)  # raises "Missing build: <path>"
    client, server = session.manifest["client"], session.manifest["server"]
    if not (client["smokeHooks"] and server["smokeHooks"] and client["sourceDigest"] == server["sourceDigest"]
            and client["configuration"] == server["configuration"]):
        raise VerificationError(message)


def _stop_standalone(session: _Session) -> str | None:
    """Quit every peer, give each 3 s to exit and kill stragglers; any nonzero exit code fails the run."""
    for role in session.procs:
        session.quit(role)
    for process in session.procs.values():
        if process.poll() is None:
            try:
                process.wait(timeout=STANDALONE_STOP_SECONDS)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
    for process in session.procs.values():
        code = process.poll()
        if code not in (0, None):
            return f"Peer {process.pid} failed during shutdown: {code}"
    return None


def _stop_combat(session: _Session) -> str | None:
    """Quit every peer, then stop each with an 8 s window; forced termination or a nonzero exit code fails the run."""
    for role in session.procs:
        session.quit(role)
    failure = None
    for role, process in session.procs.items():
        problem = common.stop_peer(process, session.reports / f"{role}.quit", COMBAT_STOP_MS)
        if problem and failure is None:
            failure = problem
    return failure


def _finish(session: _Session, checks: list[str], failure: str | None, stop: Callable[[_Session], str | None],
            extra: dict[str, Any]) -> dict[str, Any]:
    """Stop the peers, record late runtime evidence and write result.json (the PowerShell finally block)."""
    shutdown = stop(session)
    if failure is None:
        failure = shutdown
    if failure is None:
        failure = common.runtime_error(session.reports)
    return session.write_result(checks, failure, extra)


def _execute(session: _Session, checks: list[str], body: Callable[[], None], stop: Callable[[_Session], str | None],
             extra: dict[str, Any], label: str) -> dict[str, Any]:
    """Run one smoke body, then stop the peers and write result.json whatever happened; raise SmokeFailed on failure."""
    failure: str | None = None
    caught: Exception | None = None
    try:
        body()
    except Exception as exc:
        failure, caught = f"{type(exc).__name__}: {exc}", exc
    except BaseException:  # Ctrl-C: keep the evidence, then let the interrupt propagate
        _finish(session, checks, "Interrupted", stop, extra)
        raise
    result = _finish(session, checks, failure, stop, extra)
    if result["failure"] is not None:
        error = SmokeFailed(f"{label} failed: {result['failure']}\n{session.reports}", result)
        if caught is not None:
            raise error from caught
        raise error
    return result


# --------------------------------------------------------------------------- standalone smoke

def _standalone_checks(session: _Session, checks: list[str]) -> None:
    s = session
    s.start("server")
    s.wait(lambda: _is_server(s.sample("server")), "dedicated server ready")
    s.start("client1")
    s.start("client2")
    s.wait(lambda: _pair_complete(s), "two clients complete ordinary input sequence")
    a, b, server = _report(s, "client1"), _report(s, "client2"), _report(s, "server")
    if a.get("server") or b.get("server"):
        raise VerificationError("A test client became a server.")
    mine_a = [p for p in _pawns_of(a) if p.get("mine")]
    mine_b = [p for p in _pawns_of(b) if p.get("mine")]
    if len(mine_a) != 1 or len(mine_b) != 1 or mine_a[0]["owner"] == mine_b[0]["owner"]:
        raise VerificationError("Ownership is not unique.")
    if distance(mine_a[0]["spawn"], mine_b[0]["spawn"]) > .001:
        raise VerificationError("Players did not receive the shared spawn.")
    checks.append("PASS equal spawn positions retain distinct owned actors")
    for pawn in _pawns_of(server):
        if pawn["jumps"] != 1 or pawn["dashes"] != 1 or not pawn["grounded"]:
            raise VerificationError(f"Authoritative action/landing failure for {pawn['owner']}")
        displacement = pawn["position"]["x"] - pawn["spawn"]["x"]
        if displacement < 7.5 or displacement > 9.3 or abs(pawn["position"]["z"] - pawn["spawn"]["z"]) > .05:
            raise VerificationError(f"Walk/run/dash displacement incorrect for {pawn['owner']}: {displacement}")
        for sample in (a, b):
            copies = [p for p in _pawns_of(sample) if p["owner"] == pawn["owner"]]
            if (len(copies) != 1 or copies[0]["jumps"] != 1 or copies[0]["dashes"] != 1
                    or distance(copies[0]["position"], pawn["position"]) > .05):
                raise VerificationError(f"Peer state mismatch for {pawn['owner']}")
    checks.append("PASS dedicated server + two standalone clients: unique owners, movement, one jump/dash each, "
                  "grounding and peer positions")
    for role, reason in DENIALS:
        marker = s.reports / "expected-denial.txt"
        marker.write_text(role, encoding="utf-8")
        s.allowed_exit.add(role)
        s.start(role)
        verdict_path = s.reports / f"{role}.result.txt"
        s.wait(verdict_path.exists, role)
        time.sleep(0.2)  # the verdict may still be mid-write
        verdict = verdict_path.read_text(encoding="utf-8-sig")
        if verdict.strip() != f"PASS {reason}":
            raise VerificationError(f"Wrong denial: {verdict}")
        checks.append(f"PASS {role} denied without player/pawn")
        if _report(s, "server").get("players") != 2:
            raise VerificationError("Denied client changed admitted player count.")
        marker.unlink()
    s.allowed_exit.add("client2")
    s.quit("client2")
    s.wait(lambda: _one_pawn_left(s), "disconnected pawn removed")
    s.start("client3")
    s.wait(lambda: _rejoined(s), "fresh join after disconnect")
    checks.append("PASS disconnect cleanup and fresh owned pawn after rejoin")


def standalone_smoke(project: str | os.PathLike[str] | None = None, target: str = "", release: str = "",
                      port: int = 0, timeout: float = STANDALONE_TIMEOUT) -> dict[str, Any]:
    """Dedicated server plus two standalone clients: unique owners, movement, denials and a fresh rejoin.

    Returns the result.json dict. Raises SmokeFailed (a VerificationError) after the evidence is written.
    """
    session = _Session("Standalone", project=project, target=target, release=release, port=port, timeout=timeout)
    checks: list[str] = []

    def body() -> None:
        _check_builds(session, "Artifacts must be matching smoke builds.")
        _standalone_checks(session, checks)

    return _execute(session, checks, body, _stop_standalone, {"platform": _platform(session)}, "Standalone smoke")


# --------------------------------------------------------------------------- combat smoke

def _combat_checks(session: _CombatSession, checks: list[str], options: _CombatOptions) -> None:
    s, o = session, options
    names = [f"client{i}" for i in range(1, o.clients + 1)]
    s.start("server", o.player_args())
    s.wait(lambda: _is_server(s.sample("server")), "server starts")
    for index, name in enumerate(names, start=1):
        s.start(name, o.player_args())
        if index <= 2:
            s.wait(lambda count=index: _players_are(s, count), f"principal client{index} admitted")
    complete_timeout = max(s.timeout, MODIFIER_MATRIX_TIMEOUT) if o.modifier_matrix else s.timeout
    s.wait(lambda: _all_complete(s, names, o.clients), "skills/modifiers complete through ordinary input",
           complete_timeout)
    s.wait(lambda: _settled(s, names), "settled client/server poses agree")

    server = _report(s, "server")
    server_combat = _combat_of(server)
    for index, name in enumerate(names, start=1):
        client = _report(s, name)
        if client.get("server"):
            raise VerificationError(f"Client role failure: {name}")
        mine = [p for p in _pawns_of(client) if p.get("mine")]
        actors = [a for a in server_combat.get("actors") or [] if mine and a["owner"] == mine[0]["owner"]]
        if len(actors) != 1:
            raise VerificationError("Missing authoritative actor")
        actor = actors[0]
        combat = _combat_of(client)
        if o.modifier_matrix:
            matrix = combat.get("matrix") or {}
            cases = matrix.get("cases") or []
            bad = [case for case in cases if not case.get("passed") or case.get("damage") != case.get("expected")
                   or not case.get("selectionChanged") or case.get("unexpectedStatus")]
            if not matrix.get("complete") or len(cases) != MODIFIER_MATRIX_CASES or bad:
                raise VerificationError(f"Modifier matrix failed: {name}")
            total = sum(case["damage"] for case in cases)
            accepted = sum(actor["accepted"][skill] for skill in SKILLS)
            if (actor["dealt"] != total + matrix["preparationDamage"]
                    or actor["casts"] != MODIFIER_MATRIX_CASTS + matrix["preparationCasts"] or accepted != actor["casts"]):
                raise VerificationError(f"Extra/missing damage or activations in {name} matrix")
            _write_json(s.reports / f"{name}-verified.json", client)
            checks.append(f"PASS {name}:{MODIFIER_MATRIX_PAIRS} skill/modifier pairs +3 overlapping casts, frozen payloads, "
                          "exact global damage/activation accounting")
            continue
        if index > 2:
            checks.append(f"PASS capacity peer {name}: unique owned actor and settled pose; "
                          "sustained legal Bolt input begins with soak")
            continue
        if not combat.get("shieldObserved"):
            raise VerificationError(f"Shield failure: {name}")
        if not o.trace_off and ((combat.get("serverRecords") or 0) < 1 or (combat.get("predictedRecords") or 0) < 1
                                or (combat.get("historicalServerRecords") or 0) < 1):
            raise VerificationError(f"Missing labelled diagnostic/history feed: {name}")
        for skill in SKILLS:
            if actor["accepted"][skill] != 1:
                raise VerificationError(f"Exactly-once acceptance failed: {name} {skill} = {actor['accepted'][skill]}")
        if actor["dealt"] < 75 or actor["pulses"] < 1 or actor["pulses"] > 7:
            raise VerificationError(f"Insufficient combat effects/pulse count: {name}")
        if actor["shield"] != 30:
            raise VerificationError(f"Passive shield missing: {name}")
        checks.append(f"PASS {name}: six exactly-once server accepts, damage, channel pulses, passive shield30, "
                      "settled pose")
    if server_combat.get("overflows") != 0:
        raise VerificationError("Unexpected query/hit budget overflow")
    if server_combat.get("duplicateHits") != 0:
        raise VerificationError("Legal scenario staged duplicate hits; investigate")
    _write_json(s.reports / "server-verified.json", server)
    checks.append("PASS no runtime errors or query/effect budget overflow")

    if o.soak_seconds > 0:
        (s.reports / "combat-soak.start").write_text("", encoding="utf-8")
        deadline = time.monotonic() + o.soak_seconds
        history: list[dict[str, Any]] = []
        while time.monotonic() < deadline:
            s.guard()
            sample = s.sample("server")
            if not sample or _age_seconds(sample) > STALE_SECONDS:
                raise VerificationError("Missing/stale sustained server report")
            sample_combat = _combat_of(sample)
            if (sample.get("players") != o.clients or (sample_combat.get("overflows") or 0) > 0
                    or (sample_combat.get("bolts") or 0) > (sample.get("maxBolts") or 0)
                    or (sample_combat.get("areas") or 0) > (sample.get("maxAreas") or 0)):
                raise VerificationError("Sustained session exceeded its population/instance/query bounds")
            clients_now = []
            for name in names:
                client = s.sample(name)
                if not client or client.get("players") != o.clients or _age_seconds(client) > STALE_SECONDS:
                    raise VerificationError(f"Missing/stale/disconnected sustained {name}")
                clients_now.append(client)
            history.append({"server": sample, "clients": clients_now})
            time.sleep(1)
        _write_json(s.reports / "soak-history.json", history)
        checks.append(f"PASS {o.soak_seconds} seconds of legal sustained Bolt input; retained memory/timing are "
                      "measurements, not a leak-proof certification")


def combat_smoke(project: str | os.PathLike[str] | None = None, target: str = "", release: str = "", port: int = 0,
                 timeout: float = COMBAT_TIMEOUT, latency: int = 0, jitter: int = 0, loss: int = 0,
                 modifier_matrix: bool = False, clients: int = 2, soak_seconds: int = 0,
                 trace_off: bool = False) -> dict[str, Any]:
    """Combat smoke: skills, modifiers and shield through ordinary input, optionally impaired, matrixed or soaked.

    Returns the result.json dict. Raises SmokeFailed (a VerificationError) after the evidence is written.
    """
    if not 1 <= clients <= MAX_CLIENTS:
        raise VerificationError(f"Clients must be between 1 and {MAX_CLIENTS}.")
    options = _CombatOptions(clients=clients, latency=int(latency), jitter=int(jitter), loss=int(loss),
                             soak_seconds=int(soak_seconds), modifier_matrix=bool(modifier_matrix),
                             trace_off=bool(trace_off))
    session = _CombatSession("CombatStandalone", project=project, target=target, release=release, port=port,
                             timeout=timeout)
    checks: list[str] = []
    extra = {"clients": options.clients, "latency": options.latency, "jitter": options.jitter,
             "loss": options.loss, "soakSeconds": options.soak_seconds, "modifierMatrix": options.modifier_matrix,
             "traceEnabled": not options.trace_off, "traceOff": options.trace_off, "platform": _platform(session)}

    def body() -> None:
        _check_builds(session, "Matching smoke artifacts required.")
        _combat_checks(session, checks, options)

    return _execute(session, checks, body, _stop_combat, extra, "Combat standalone")


# --------------------------------------------------------------------------- command line

def _add_common(parser: Any) -> None:
    parser.add_argument("--project-path", default=None, help="Unity project root (default: this checkout)")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"],
                        help="Player platform (default: host)")
    parser.add_argument("--release", default="", help="Release version (default: ControllerContract.Release)")
    parser.add_argument("--port", type=int, default=0, help="UDP port for the peers (default: a free port)")


def register(subparsers: Any) -> None:
    standalone = subparsers.add_parser("standalone-smoke", help="Dedicated server plus two standalone clients")
    _add_common(standalone)
    standalone.add_argument("--timeout", type=int, default=STANDALONE_TIMEOUT, help="Seconds per wait (default 75)")
    standalone.set_defaults(func=run, kind="standalone")

    combat = subparsers.add_parser("combat-smoke", help="Combat smoke with optional latency, jitter and loss")
    _add_common(combat)
    combat.add_argument("--timeout", type=int, default=COMBAT_TIMEOUT,
                        help="Seconds per wait (default 100; the modifier matrix waits at least 420)")
    combat.add_argument("--latency", type=int, default=0, help="Simulated latency in ms")
    combat.add_argument("--jitter", type=int, default=0, help="Simulated latency jitter in ms")
    combat.add_argument("--loss", type=int, default=0, help="Simulated packet loss in percent")
    combat.add_argument("--clients", type=int, default=2, help=f"Client count, 1-{MAX_CLIENTS} (default 2)")
    combat.add_argument("--soak-seconds", "--soak", dest="soak_seconds", type=int, default=0,
                        help="Seconds of sustained Bolt input after the checks (default 0)")
    combat.add_argument("--trace-off", action="store_true", help="Do not require the diagnostic trace feed")
    combat.add_argument("--modifier-matrix", action="store_true", help="Run the 39-case skill/modifier matrix")
    combat.set_defaults(func=run, kind="combat")


def _print_outcome(result: dict[str, Any], failed: bool) -> None:
    for check in result["checks"]:
        print(check)
    print(f"FAILED: {result['failure']}" if failed else "PASSED")
    print(f"Evidence: {result['artifacts']}")


def run(args: Any) -> int:
    try:
        if args.kind == "combat":
            result = combat_smoke(project=args.project_path, target=args.target, release=args.release, port=args.port,
                                  timeout=args.timeout, latency=args.latency, jitter=args.jitter, loss=args.loss,
                                  modifier_matrix=args.modifier_matrix, clients=args.clients,
                                  soak_seconds=args.soak_seconds, trace_off=args.trace_off)
        else:
            result = standalone_smoke(project=args.project_path, target=args.target, release=args.release,
                                      port=args.port, timeout=args.timeout)
    except SmokeFailed as exc:
        _print_outcome(exc.result, failed=True)
        return 1
    except VerificationError as exc:  # rejected before any evidence directory existed
        print(f"FAILED: {exc}")
        return 1
    _print_outcome(result, failed=False)
    return 0
