"""The combat load run state machine (_CombatLoad) and its public entry point, combat_load."""

from __future__ import annotations

import csv
import json
import os
import platform
import re
import shutil
import time
from collections.abc import Callable, Iterable, Sequence
from pathlib import Path
from types import SimpleNamespace
from typing import Any

from .. import common
from ..common import VerificationError
from ..peers import Peers, distance
from .constants import CONCURRENCY, CSV_COLUMNS, DEFAULT_STAGES, MEASUREMENT_NOTE, MODES, PROFILES, RTT_ESTIMATOR, RTT_PHASES, SKILLS, STEADY_PHASES
from .helpers import _delta_rate, _failure_text, _load_profile, _mean, _mib, _num, _status, _utc_now, _utc_text, _window_growth, parse_utc
from .reliability import measure_reliability

# --------------------------------------------------------------------------- run state machine

class _CombatLoad:
    """One run: peers, sampling, phases and evidence. combat_load() is the public entry point."""

    def __init__(self, peers: Peers, opts: SimpleNamespace, budget: dict[str, float]) -> None:
        self.peers = peers
        self.reports: Path = peers.reports
        self.run_id = self.reports.name
        self.budget = budget
        self.clients: int = opts.clients
        self.seconds: float = opts.seconds
        self.fps: int = opts.fps
        self.latency: int = opts.latency
        self.jitter: int = opts.jitter
        self.loss: int = opts.loss
        self.mode: str = opts.mode
        self.sample_seconds: float = opts.sample
        self.ramp: int = opts.ramp
        self.recovery: bool = opts.recovery
        self.allow_unaccepted: bool = opts.allow_unaccepted
        # PowerShell: -AllowUnaccepted:$Recovery; the explicit flag widens it the same way.
        self.allow: bool = opts.recovery or opts.allow_unaccepted
        self.skip_full_admission: bool = opts.skip_full_admission
        self.profile: str = opts.profile
        self.input_trace: bool = opts.input_trace
        self.server_bots: int = getattr(opts, "server_bots", 0)
        self.sync_probe: bool = getattr(opts, "sync_probe", False)
        self.stages: list[int] = opts.stages
        self.cleanup_ms = 60000 if self.input_trace else 8000
        self.cpu = common.CpuSampler()
        self.cpu_count = os.cpu_count() or 1
        self.expected = 0
        self.sample_index = 0
        self.previous: dict[str, dict[str, Any]] = {}
        self.starts: dict[str, int] = {}
        self.frequencies: dict[str, int] = {}
        self.events: list[dict[str, Any]] = []
        self.rows: list[dict[str, Any]] = []
        self.metrics: dict[str, Any] | None = None
        self.reliability: dict[str, Any] | None = None
        self.budget_failures: list[str] = []
        self.csv_handle = (self.reports / "timeseries.csv").open("w", encoding="utf-8", newline="")
        self.csv_writer = csv.writer(self.csv_handle)
        self.csv_writer.writerow(CSV_COLUMNS)
        self.ndjson_handle = (self.reports / "timeseries.ndjson").open("w", encoding="utf-8")

    # ------------------------------------------------------------ evidence files
    def _json(self, name: str, value: Any) -> None:
        (self.reports / name).write_text(json.dumps(value, indent=2), encoding="utf-8")

    def _touch(self, name: str) -> None:
        (self.reports / name).write_text("", encoding="utf-8")

    def event(self, kind: str, detail: Any) -> None:
        self.events.append({"utc": _utc_text(), "kind": kind, "detail": detail})
        self._json("events.json", self.events)

    def begin(self) -> None:
        total, available = common.machine_memory()
        self._json("machine.json", {
            "utc": _utc_text(), "target": self.peers.target, "logicalProcessors": self.cpu_count,
            "physicalBytes": total, "availableBytes": available, "platform": platform.platform(),
            "clientFrameRate": self.fps, "sampleSeconds": self.sample_seconds, "jobWorkersPerProcess": 1,
            "concurrency": CONCURRENCY,
        })

    # ------------------------------------------------------------ peers and waits
    def _peer_args(self) -> list[str]:
        return ["-job-worker-count", "1", "-capsuleLoad", "1", "-capsuleLoadMode", self.mode,
                "-capsuleClientFps", str(self.fps), "-capsuleSoakSeconds", str(self.seconds),
                "-capsuleLatency", str(self.latency), "-capsuleJitter", str(self.jitter),
                "-capsuleLoss", str(self.loss), "-capsuleTrace", "0",
                "-capsuleInputTrace", "1" if self.input_trace else "0"]

    def start(self, role: str) -> None:
        began = time.perf_counter_ns()
        extra = self._peer_args()
        if self.sync_probe:
            extra += ["-labSyncProbe", "1"]
        if role == "server" and self.server_bots:
            extra += ["-labServerBots", str(self.server_bots)]
        process = self.peers.start(role, extra)
        self.starts[role] = began
        self.previous.pop(role, None)
        self.event("process-start", {"role": role, "pid": process.pid})

    def stop(self, role: str) -> None:
        process = self.peers.procs.get(role)
        if process is None:
            return
        quit_file = self.reports / f"{role}.quit"
        quit_file.write_text("", encoding="utf-8")
        problem = common.stop_peer(process, quit_file, self.cleanup_ms)
        if problem:
            raise VerificationError(problem)
        self.event("process-stop", {"role": role, "code": process.returncode})
        del self.peers.procs[role]

    def assert_running(self) -> None:
        for role, process in self.peers.procs.items():
            if process.poll() is not None:
                raise VerificationError(f"Unexpected exit {role}: {process.returncode}")
        if self.peers.runtime_error():
            raise VerificationError("Unexpected runtime error; inspect retained logs")
        _total, available = common.machine_memory()
        minimum = self.budget["minimumFreePhysicalMiB"]
        if available / 2**20 < minimum:
            raise VerificationError(f"Host memory pressure: less than {minimum:g} MiB physically available; "
                                    "stop owned load processes")

    def wait_until(self, condition: Callable[[], bool], description: str, seconds: float = 90) -> None:
        deadline = time.time() + seconds
        while time.time() < deadline:
            self.assert_running()
            if condition():
                return
            time.sleep(0.2)
        raise VerificationError(f"Timeout: {description}")

    def _running_clients(self) -> list[str]:
        return [role for role in self.peers.procs if role not in ("server", "client31")]

    def wait_population(self) -> None:
        def settled() -> bool:
            server = self.peers.sample("server")
            if not server or server.get("players") != self.expected or len(server.get("pawns") or []) != self.expected + self.server_bots:
                return False
            owners = {p.get("owner") for p in server.get("pawns") or []}
            for role in self._running_clients():
                client = self.peers.sample(role)
                mine = [p for p in (client or {}).get("pawns") or [] if p.get("mine")]
                if (not client or client.get("players") != self.expected or len(mine) != 1
                        or mine[0].get("owner") not in owners):
                    return False
            return True

        self.wait_until(settled, "all peers observe the admitted population and current owned pawn", 120)

    # ------------------------------------------------------------ observation
    def observe(self, phase: str, elapsed: float, strict: bool = True) -> None:
        self.assert_running()
        server = self.peers.sample("server")
        if not server:
            raise VerificationError("Missing server sample")
        common.assert_fields(server, ("players", "pawns", "combat", "maxBolts", "maxAreas", "maxActors",
                                      "acceptanceAudit", "utc"), "server sample")
        pawns = server["pawns"] or []
        owners = [p.get("owner") for p in pawns if p.get("owner")]
        if strict and (server["players"] != self.expected or len(pawns) != self.expected + self.server_bots
                       or len(set(owners)) != self.expected or len(pawns) - len(owners) != self.server_bots):
            raise VerificationError("Population/ownership invariant failed")
        combat = server["combat"] or {}
        if (_num(combat.get("duplicateHits")) > 0 or _num(combat.get("overflows")) > 0
                or _num(combat.get("bolts")) > server["maxBolts"] or _num(combat.get("areas")) > server["maxAreas"]
                or len(combat.get("actors") or []) > server["maxActors"]):
            raise VerificationError("Duplicate, overflow or instance bound violation")
        if _num(server["acceptanceAudit"].get("dropped")) > 0:
            raise VerificationError("Authoritative acceptance journal overflowed")
        _total, available = common.machine_memory()
        free_mib = available / 2**20
        machine_cpu = self.cpu.percent()
        now = _utc_now()
        observer_bytes = 0
        batch: list[dict[str, Any]] = []
        for role in ["server"] + [f"client{index}" for index in range(1, self.clients + 1)]:
            if role not in self.peers.procs:
                continue
            sample = server if role == "server" else self.peers.sample(role)
            if not sample:
                if strict:
                    raise VerificationError(f"Missing sample {role}")
                continue
            stamp = parse_utc(sample.get("utc"))
            age = (now - stamp).total_seconds()
            if strict and age > 6:
                raise VerificationError(f"Stale sample {role}: {age:.3f}s")
            if self.input_trace:
                pipe = common.assert_fields(sample.get("inputPipeline"), ("enabled", "runId", "residentBytes", "dropped",
                                           "faults", "nativeCallbackFailures"), "input pipeline")
                if (not pipe["enabled"] or pipe["runId"] != self.run_id or pipe["dropped"] != 0
                        or pipe["faults"] != 0 or pipe["nativeCallbackFailures"] != 0):
                    raise VerificationError(f"Incomplete/faulted input observation: {role}")
                observer_bytes += int(pipe["residentBytes"])
            mine = [p for p in sample.get("pawns") or [] if p.get("mine")]
            if strict and role != "server" and (len(mine) != 1 or sample.get("players") != self.expected):
                raise VerificationError(f"Client ownership/population mismatch {role}")
            stats = common.process_stats(self.peers.procs[role].pid)
            rss_mib, cpu_seconds = stats if stats is not None else (None, None)
            private_mib = common.process_private_mib(self.peers.procs[role].pid)
            counter = common.uint64(sample.get("clockCounter"), f"{role} clockCounter")
            frequency = common.uint64(sample.get("clockFrequency"), f"{role} clockFrequency")
            start_ticks = self.starts.get(role, 0) * frequency // 1_000_000_000
            now_ticks = time.perf_counter_ns() * frequency // 1_000_000_000
            known = self.frequencies.setdefault(role, frequency)
            if frequency <= 0 or known != frequency or not start_ticks <= counter <= now_ticks:
                raise VerificationError(f"Monotonic clock domain check failed {role}")

            tick = sample.get("simulationTick")
            prior = self.previous.get(role)
            hz = core = None
            if prior is not None:
                elapsed_wall = (now - prior["wall"]).total_seconds()
                if elapsed_wall > 0 and cpu_seconds is not None and prior["cpu"] is not None:
                    core = 100.0 * (cpu_seconds - prior["cpu"]) / elapsed_wall
                tick_dt = (stamp - prior["stamp"]).total_seconds()
                if tick_dt > 0 and tick is not None and prior["tick"] is not None:
                    hz = (tick - prior["tick"]) / tick_dt
            self.previous[role] = {"cpu": cpu_seconds, "wall": now, "stamp": stamp, "tick": tick}

            owner = mine[0]["owner"] if len(mine) == 1 else ""
            combat_block = sample.get("combat") or {}
            actors = combat_block.get("actors") or []
            if role == "server":
                players = [a for a in actors if a.get("owner", "") != ""]
                totals = {key: sum(_num(a.get(key)) for a in players) for key in ("casts", "rejections", "hits", "dealt")}
                totals_block: dict[str, Any] = totals
                attempted = None
            else:
                match = next((a for a in actors if a.get("owner") == owner), None)
                totals_block = match or {}
                attempted = (sample.get("load") or {}).get("attempted")
            batch.append({
                "sample": self.sample_index, "phase": phase, "elapsedSeconds": round(elapsed, 3), "role": role,
                "owner": owner, "utc": sample.get("utc"), "simulationTick": tick,
                "verifiedTick": sample.get("verifiedTick"), "ticksPerSecond": hz,
                "rttEstimateMs": sample.get("rttMilliseconds"), "inputSends": sample.get("inputSends"),
                "inputBytes": sample.get("inputBytes"), "inputTicks": sample.get("inputTicks"),
                "rollbackBatches": sample.get("rollbackBatches"), "starvationJumps": sample.get("starvationJumps"),
                "minLeadSnaps": sample.get("minLeadSnaps"), "leadPauses": sample.get("leadPauses"),
                "cpuCorePercent": core,
                "cpuMachinePercent": None if core is None else core / self.cpu_count,
                "privateMiB": private_mib, "workingMiB": rss_mib,
                "managedMiB": _mib(sample.get("managedBytes")), "nativeMiB": _mib(sample.get("nativeBytes")),
                "freePhysicalMiB": free_mib, "gc0": sample.get("gc0"), "gc1": sample.get("gc1"),
                "gc2": sample.get("gc2"), "attempted": attempted, "accepted": totals_block.get("casts"),
                "rejected": totals_block.get("rejections"), "hits": totals_block.get("hits"),
                "damage": totals_block.get("dealt"), "players": sample.get("players"),
                "bolts": combat_block.get("bolts"), "areas": combat_block.get("areas"),
                "queryWork": combat_block.get("queryWork"), "duplicateHits": combat_block.get("duplicateHits"),
                "overflows": combat_block.get("overflows"),
                "payloadSent": sample.get("transportPayloadSent"),
                "payloadReceived": sample.get("transportPayloadReceived"), "clockCounter": counter,
                "clockFrequency": frequency, "machineCpuPercent": machine_cpu,
                "maxAckLagTicks": sample.get("maxAckLagTicks"),
            })
        limit_mib = self.budget["maximumObserverResidentMiBAcrossPeers"]
        if observer_bytes > limit_mib * 2**20:
            raise VerificationError(f"Input observer memory budget exceeded {limit_mib:g} MiB across the observed peers.")
        self.rows.extend(batch)
        for row in batch:
            self.csv_writer.writerow([row.get(column) for column in CSV_COLUMNS])
        self.ndjson_handle.write(json.dumps(batch) + "\n")
        self.csv_handle.flush()
        self.ndjson_handle.flush()
        self.sample_index += 1

    def hold(self, seconds: float, phase: str, strict: bool = True) -> None:
        started = time.time()
        while time.time() - started < seconds:
            self.observe(phase, time.time() - started, strict)
            time.sleep(self.sample_seconds)

    # ------------------------------------------------------------ phases
    def _client_ready(self, index: int) -> bool:
        sample = self.peers.sample(f"client{index}")
        return bool(sample and (sample.get("load") or {}).get("ready"))

    def _capacity_denial(self) -> None:
        self.start("client31")
        self.hold(5, "capacity-denial")
        server = self.peers.sample("server") or {}
        extra = self.peers.sample("client31")
        if extra is None:
            raise VerificationError("Missing sample client31")
        mine = [p for p in extra.get("pawns") or [] if p.get("mine")]
        if server.get("players") != 30 or len(server.get("pawns") or []) != 30 or mine:
            raise VerificationError("31st client was not rejected at capacity")
        self.event("full-capacity-denial", {"players": server.get("players"),
                                            "extraConnection": extra.get("connection")})
        self.stop("client31")

    def _recovery_steady(self) -> None:
        self.hold(20, "recovery-before")
        outage = self.reports / "client1.outage"
        outage.write_text("", encoding="utf-8")
        self.event("outage-start", {"role": "client1", "packetLoss": 100, "requestedSeconds": 2})
        self.hold(2, "outage")
        outage.unlink(missing_ok=True)
        self.event("outage-end", {"role": "client1"})
        self.hold(12, "outage-recovery")
        before = self.peers.sample("server")
        self._json("before-churn.json", before)
        roles = [f"client{index}" for index in range(max(2, self.clients - 4), self.clients + 1)]
        for role in roles:
            self.stop(role)
        self.expected = self.clients - len(roles)
        self.wait_until(lambda: self._server_players_pawns(self.expected), "churn cleanup")
        self.hold(4, "churn-removed")
        for role in roles:
            folder = self.reports / "Churn" / role
            folder.mkdir(parents=True, exist_ok=True)
            for file in sorted(self.reports.glob(f"{role}.*")):
                if file.is_file():
                    shutil.copy2(file, folder / file.name)
            (self.reports / f"{role}.quit").unlink(missing_ok=True)
            self.start(role)
            self.expected += 1
            self.wait_until(lambda: (self.peers.sample("server") or {}).get("players") == self.expected,
                            f"rejoin {role}")
        self.wait_population()
        self.hold(max(30, self.seconds - 40), "recovery-after")

    def _server_players_pawns(self, expected: int) -> bool:
        server = self.peers.sample("server")
        return bool(server) and server.get("players") == expected and len(server.get("pawns") or []) == expected + self.server_bots

    def execute(self) -> None:
        """Body of the PowerShell try block: ramp, steady or recovery load, settle, then measurements."""
        self.start("server")
        self.wait_until(lambda: bool((self.peers.sample("server") or {}).get("server")), "server starts")
        joined = 0
        for count in self.stages:
            for index in range(joined + 1, count + 1):
                self.start(f"client{index}")
                self.expected = index
                self.wait_until(lambda index=index: (self.peers.sample("server") or {}).get("players") == index,
                                f"client{index} admitted")
            joined = count
            self.expected = count
            self.wait_population()
            self.event("capacity-stage", {"players": count})
            self.hold(self.ramp, f"ramp-{count}")
        self.wait_until(lambda: all(self._client_ready(i) for i in range(1, self.clients + 1)),
                        "all real clients ready")
        if self.clients == 30 and not self.skip_full_admission:
            self._capacity_denial()
        self._touch("measurement.start")
        self._touch("load-start")
        self.event("steady-start", {"clients": self.clients, "seconds": self.seconds, "mode": self.mode,
                                    "latency": self.latency, "jitter": self.jitter, "loss": self.loss,
                                    "clientFrameRate": self.fps})
        if self.recovery:
            self._recovery_steady()
        else:
            self.hold(self.seconds, "steady")
        self._touch("load-stop")
        self.hold(6, "settle")
        self._measure()

    def _measure(self) -> None:
        server = self.peers.sample("server")
        if not server:
            raise VerificationError("Missing server sample")
        self._json("server-final.json", server)
        actors = (server.get("combat") or {}).get("actors") or []
        per_client: list[dict[str, Any]] = []
        for index in range(1, self.clients + 1):
            client = self.peers.sample(f"client{index}")
            if not client:
                raise VerificationError(f"Missing sample client{index}")
            mine = [p for p in client.get("pawns") or [] if p.get("mine")]
            pawn = mine[0] if mine else None
            actor = next((a for a in actors if pawn and a.get("owner") == pawn.get("owner")), None)
            authority = next((p for p in server.get("pawns") or [] if pawn and p.get("owner") == pawn.get("owner")),
                             None)
            load = client.get("load") or {}
            if (pawn is None or actor is None or authority is None or _num(actor.get("casts")) < 2
                    or _num(load.get("attempted")) < _num(actor.get("casts")) or load.get("requestOverflow")
                    or distance(pawn["position"], authority["position"]) > 0.08):
                raise VerificationError(f"client{index} did not contribute legal combat or settle")
            if self.mode == "mixed" and not self.recovery and self.seconds >= 120:
                accepted_by_skill = actor.get("accepted") or {}
                for skill in SKILLS:
                    if _num(accepted_by_skill.get(skill)) < 1:
                        raise VerificationError(f"client{index} never used {skill}")
                if _num(actor.get("dealt")) < 1:
                    raise VerificationError(f"client{index} never dealt actual damage")
            self._json(f"client{index}-final.json", client)
            casts = _num(actor.get("casts"))
            attempted = _num(load.get("attempted"))
            rate = casts / attempted
            if not self.allow and self.profile == "Qualification" and casts != attempted:
                raise VerificationError(f"client{index} has missing legal actions; qualification requires lossless "
                                        "delivery.")
            if not self.allow and self.profile == "Diagnostic" and rate < 0.99:
                raise VerificationError(f"client{index} diagnostic acceptance below 99%: {rate}")
            rtt = [r["rttEstimateMs"] for r in self.rows
                   if r["role"] == f"client{index}" and r["phase"] in RTT_PHASES and _num(r["rttEstimateMs"]) > 0]
            per_client.append({
                "role": f"client{index}", "owner": pawn["owner"], "attempted": attempted, "accepted": casts,
                "acceptanceRate": rate, "rejected": actor.get("rejections"), "damage": actor.get("dealt"),
                "hits": actor.get("hits"), "acceptedBySkill": actor.get("accepted"),
                "rttP50": common.percentile(rtt, 0.5), "rttP95": common.percentile(rtt, 0.95),
                "rttP99": common.percentile(rtt, 0.99), "rttMax": max(rtt, default=None),
                "finalPoseError": distance(pawn["position"], authority["position"]),
                "starvationJumps": client.get("starvationJumps"), "leadPauses": client.get("leadPauses"),
                "rollbackBatches": client.get("rollbackBatches"), "minLeadSnaps": client.get("minLeadSnaps"),
            })
        if not self.recovery:
            dealt = sum(_num(a.get("dealt")) for a in actors if a.get("owner", "") != "")
            received = sum(_num(a.get("received")) for a in actors if a.get("owner", "") == "")
            if not self.server_bots and dealt != received:
                raise VerificationError("Global authoritative source damage and target received damage disagree")
        self._json("clients-summary.json", per_client)

        steady = self._steady_server_rows()
        mean_tick = _mean(r["ticksPerSecond"] for r in steady)
        if mean_tick is None or mean_tick < self.budget["minimumMeanServerHz"]:
            raise VerificationError(f"Sustained authoritative tick rate below target: {mean_tick}")
        server_rows = [r for r in self.rows if r["role"] == "server"]
        if self.mode == "burst" and max((_num(r["bolts"]) for r in server_rows), default=0) < min(90, self.clients * 3):
            raise VerificationError("Burst profile never reached intended projectile pressure")
        self.metrics = self._build_metrics(steady, server_rows, per_client)

    def _steady_server_rows(self) -> list[dict[str, Any]]:
        return [r for r in self.rows if r["role"] == "server" and r["phase"] in STEADY_PHASES
                and r["elapsedSeconds"] > 10]

    def _build_metrics(self, steady: list[dict[str, Any]], server_rows: list[dict[str, Any]],
                       per_client: list[dict[str, Any]]) -> dict[str, Any]:
        clients_steady = [r for r in self.rows if r["role"] != "server" and r["phase"] == "steady"]
        all_rtts = [r["rttEstimateMs"] for r in clients_steady if _num(r["rttEstimateMs"]) > 0]
        duration = ((parse_utc(steady[-1]["utc"]) - parse_utc(steady[0]["utc"])).total_seconds()
                    if len(steady) > 1 else 0.0)
        half = min(30, len(steady) // 2)
        head = steady[:half]
        tail = steady[len(steady) - half:] if half else []
        client_receive: list[float] = []
        for index in range(1, self.clients + 1):
            rows = [r for r in clients_steady if r["role"] == f"client{index}" and r["elapsedSeconds"] > 10]
            if len(rows) > 1:
                rate = _delta_rate(rows[0], rows[-1], "payloadReceived")
                if rate is not None:
                    client_receive.append(rate)
        sent = _delta_rate(steady[0], steady[-1], "payloadSent") if len(steady) > 1 else None
        received = _delta_rate(steady[0], steady[-1], "payloadReceived") if len(steady) > 1 else None
        minimum_free = min((r["freePhysicalMiB"] for r in server_rows), default=None)
        return {
            "serverTickRateMean": _mean(r["ticksPerSecond"] for r in steady),
            "serverTickRateP01": common.percentile([r["ticksPerSecond"] for r in steady
                                                    if r["ticksPerSecond"] is not None], 0.01),
            "machineCpuPercentMean": _mean(r["machineCpuPercent"] for r in steady),
            "steadySamples": len(steady),
            "sampledSteadySeconds": duration,
            "maximumBolts": max((_num(r["bolts"]) for r in server_rows), default=0),
            "maximumAreas": max((_num(r["areas"]) for r in server_rows), default=0),
            "minimumFreePhysicalMiB": minimum_free,
            "minimumFreeMiB": minimum_free,
            "clients": per_client,
            "clientCount": self.clients,
            "serverBots": self.server_bots,
            "perClient": per_client,
            "recovery": bool(self.recovery),
            "mode": self.mode,
            "seconds": self.seconds,
            "clientFps": self.fps,
            "latency": self.latency,
            "jitter": self.jitter,
            "loss": self.loss,
            "rttEstimator": RTT_ESTIMATOR,
            "rttP50": common.percentile(all_rtts, 0.5),
            "rttP95": common.percentile(all_rtts, 0.95),
            "rttP99": common.percentile(all_rtts, 0.99),
            "rttMax": max(all_rtts, default=None),
            "serverRssMiBMax": max((r["workingMiB"] for r in server_rows if r["workingMiB"] is not None), default=None),
            "serverCpuCorePercentMean": _mean(r["cpuCorePercent"] for r in steady),
            "clientRssMiBMean": _mean(r["workingMiB"] for r in clients_steady),
            "clientCpuCorePercentMean": _mean(r["cpuCorePercent"] for r in clients_steady),
            "serverManagedGrowthMiB": _window_growth(tail, head, "managedMiB"),
            "serverNativeGrowthMiB": _window_growth(tail, head, "nativeMiB"),
            "serverPrivateGrowthMiB": _window_growth(tail, head, "privateMiB"),
            "serverPayloadSentBytesPerSecond": sent,
            "serverPayloadReceivedBytesPerSecond": received,
            "clientPayloadReceivedBytesPerSecondMean": _mean(client_receive),
            "serverMaxAckLagTicks": max((r["maxAckLagTicks"] for r in steady if r["maxAckLagTicks"] is not None),
                                        default=None),
            "measurementNote": MEASUREMENT_NOTE,
        }

    # ------------------------------------------------------------ cleanup and evidence (PowerShell finally)
    def finalize(self, failure: str | None) -> dict[str, Any]:
        roles = [role for role in self.peers.procs if role != "server"]
        if "server" in self.peers.procs:
            roles.append("server")
        for role in roles:
            try:
                self.stop(role)
            except Exception as exc:  # every role gets its own cleanup attempt
                failure = failure or _failure_text(exc)
                self.event("cleanup-failure", str(exc))
        self.csv_handle.close()
        self.ndjson_handle.close()
        if failure is None and self.peers.runtime_error():
            failure = "Runtime error recorded during cleanup; inspect retained logs"

        forward_limit = self.budget["maximumForwardP99Ms"]
        try:
            perf = common.read_json(self.reports / "server.performance.json",
                                    ("forward", "frameWorkMs", "percentileMethod"))
            common.assert_fields(perf["forward"], ("totalMs",), "performance.forward")
            common.assert_fields(perf["forward"]["totalMs"], ("p99",), "performance.forward.totalMs")
            p99 = common.number(perf["forward"]["totalMs"]["p99"], "forward p99")
            if p99 <= 0:
                raise VerificationError("Missing positive forward performance samples.")
            if self.metrics is not None:
                self.metrics["serverForward"] = perf["forward"]["totalMs"]
                self.metrics["serverPredictionFrame"] = perf["frameWorkMs"]
                self.metrics["percentileMethod"] = perf["percentileMethod"]
            if not self.recovery and p99 >= forward_limit:
                failure = failure or "Steady forward simulation p99 exceeds 16.67 ms."
            if p99 >= forward_limit:
                self.budget_failures.append(f"forward p99 {p99:.2f} ms >= {forward_limit:.2f}")
        except Exception as exc:
            failure = failure or _failure_text(exc)

        if self.metrics is not None:
            cpu = self.metrics["machineCpuPercentMean"]
            cpu_limit = self.budget["maximumMeanMachineCpuPercent"]
            if cpu is not None and cpu > cpu_limit:
                self.budget_failures.append(f"machine CPU {cpu:.1f}% > {cpu_limit:g}%")
            sent_mib = _num(self.metrics["serverPayloadSentBytesPerSecond"]) / 2**20
            sent_limit = self.budget["maximumServerPayloadSentMiBPerSecond"]
            if sent_mib > sent_limit:
                self.budget_failures.append(f"server payload sent above {sent_limit:g} MiB/s")
            self._json("metrics.json", self.metrics)

        try:
            self.reliability = measure_reliability(self.reports, allow_unaccepted=self.allow, profile=self.profile,
                                                   release=self.peers.release, target=self.peers.target)
        except Exception as exc:
            failure = failure or _failure_text(exc)
            self.event("journal-validation-failure", str(exc))
        else:
            if self.reliability.get("problems"):
                message = "; ".join(self.reliability["problems"])
                failure = failure or message
                self.event("journal-validation-failure", message)
                self.budget_failures.append(
                    f"reliability: {self.reliability['acceptedUnique']}/{self.reliability['attemptedUnique']} "
                    f"accepted, {self.reliability['problemCount']} problems")

        if self.input_trace:
            try:
                from .. import analysis  # shared Analyze-InputPipeline.ps1 port
                analysis.analyze_input_pipeline(self.reports)
            except Exception as exc:
                failure = failure or _failure_text(exc)
                self.event("pipeline-validation-failure", str(exc))

        diagnostic = self.allow or self.profile == "Diagnostic" or self.server_bots > 0
        status = _status(failure, self.budget_failures, blocking=not self.recovery, diagnostic=diagnostic)
        passed = failure is None and not (self.budget_failures and not self.recovery)
        metrics_copy = None if self.metrics is None else {
            key: value for key, value in self.metrics.items() if key not in ("clients", "perClient")}
        result = {
            "release": self.peers.release, "target": self.peers.target, "utc": _utc_text(),
            "passed": passed, "status": status, "profile": self.profile, "qualification": status == "PASS",
            "sourceDigest": self.peers.manifest["client"]["sourceDigest"],
            "configuration": self.peers.manifest["client"]["configuration"],
            "clients": self.clients, "serverBots": self.server_bots, "syncProbe": self.sync_probe,
            "seconds": self.seconds, "latency": self.latency, "jitter": self.jitter,
            "loss": self.loss, "mode": self.mode, "recovery": bool(self.recovery),
            "inputTrace": bool(self.input_trace), "clientFrameRate": self.fps,
            "sampleSeconds": self.sample_seconds, "failure": failure, "artifacts": str(self.reports),
            "runId": self.run_id, "budgetFailures": self.budget_failures,
            "platform": f"{self.peers.target} {platform.machine()} Mono",
            "args": {
                "clients": self.clients, "seconds": self.seconds, "mode": self.mode, "fps": self.fps,
                "ramp": self.ramp, "sample": self.sample_seconds, "latency": self.latency, "jitter": self.jitter,
                "loss": self.loss, "variant": self.peers.variant, "input_trace": bool(self.input_trace),
                "stages": ",".join(str(stage) for stage in self.stages), "recovery": bool(self.recovery),
                "skip_full_admission": bool(self.skip_full_admission), "profile": self.profile,
                "allow_unaccepted": bool(self.allow_unaccepted),
                "server_bots": self.server_bots, "sync_probe": self.sync_probe,
            },
            "reliability": self.reliability,
            "metrics": metrics_copy,
        }
        self._json("result.json", result)
        return result


# --------------------------------------------------------------------------- public API

def _check_range(name: str, value: float, low: float, high: float) -> None:
    if not low <= value <= high:
        raise VerificationError(f"{name} must be between {low:g} and {high:g}: {value}")


def _choice(name: str, value: str, choices: Sequence[str]) -> str:
    for choice in choices:
        if str(value).lower() == choice.lower():
            return choice
    raise VerificationError(f"{name} must be one of {', '.join(choices)}: {value}")


def _parse_stages(stages: Any) -> list[int]:
    if stages is None or (isinstance(stages, str) and not stages.strip()):
        return list(DEFAULT_STAGES)
    values = [int(part) for part in stages.split(",") if part.strip()] if isinstance(stages, str) else [int(value) for value in stages]
    if any(value < 1 for value in values):
        raise VerificationError("Stage client counts must be positive integers.")
    return values


def combat_load(project: str | os.PathLike[str] | None = None, target: str = "", release: str = "",
                clients: int = 30, seconds: int = 120, fps: int | None = None, latency: int = 0, jitter: int = 0,
                loss: int = 0, mode: str = "mixed", sample: float = 2, ramp: int = 30, recovery: bool = False,
                skip_full_admission: bool = False, profile: str = "Qualification", variant: str = "smoke",
                stages: Iterable[int] | str | None = None, input_trace: bool = False,
                allow_unaccepted: bool = False, report_root: str | os.PathLike[str] | None = None,
                server_bots: int = 0, sync_probe: bool = False) -> dict[str, Any]:
    """Run one server plus `clients` headless clients and return the result dict (result.json).

    Evidence is written to TestResults/<Target>/Load-<variant>/<runId>; the result carries it under
    'artifacts'. Raises VerificationError after writing the evidence when the run is FAIL or INCOMPLETE;
    the exception carries the result as `.result`.
    """
    profile_document = _load_profile()
    budget = profile_document["budgets"]
    fps_value = profile_document["clientFrameRate"] if fps is None else fps
    mode = _choice("mode", mode, MODES)
    profile = _choice("profile", profile, PROFILES)
    _check_range("clients", clients, 2, 30)
    _check_range("seconds", seconds, 1, 7200)
    _check_range("fps", fps_value, 1, 1000)
    _check_range("latency", latency, 0, 100000)
    _check_range("jitter", jitter, 0, 100000)
    _check_range("loss", loss, 0, 100)
    _check_range("sample", sample, 1, 10)
    _check_range("ramp", ramp, 1, 60)
    _check_range("server_bots", server_bots, 0, 98)
    if server_bots and (variant != "capacity" or clients + server_bots > 100 or recovery or not skip_full_admission):
        raise VerificationError("Server bots require capacity builds, at most 100 total pawns, no recovery, and --skip-full-admission.")
    if sync_probe and not server_bots:
        raise VerificationError("The sync probe requires at least one server bot.")
    if not re.fullmatch(r"[A-Za-z0-9._-]+", str(variant)):
        raise VerificationError(f"variant must be a plain name: {variant}")
    stage_values = sorted({value for value in _parse_stages(stages) if value <= clients} | {clients})

    project_path = common.project_root(project)
    resolved_target = common.resolve_target(target)
    reports: Path | None = None
    if report_root:
        expected_parent = (project_path / "TestResults" / resolved_target / f"Load-{variant}").resolve()
        candidate = Path(report_root).resolve()
        if (candidate.parent != expected_parent or candidate.exists()
                or not re.fullmatch(r"[0-9a-f]{32}", candidate.name)):
            raise VerificationError("A load report directory must be a new <32-hex runId> directory under "
                                    f"{expected_parent}.")
        reports = candidate
    peers = Peers(f"Load-{variant}", project=project_path, variant=variant, target=resolved_target,
                  reports=reports, release=release)
    opts = SimpleNamespace(clients=clients, seconds=seconds, fps=fps_value, latency=latency, jitter=jitter,
                           loss=loss, mode=mode, sample=sample, ramp=ramp, recovery=recovery,
                           skip_full_admission=skip_full_admission, profile=profile,
                           input_trace=input_trace, allow_unaccepted=allow_unaccepted, stages=stage_values,
                           server_bots=server_bots, sync_probe=sync_probe)
    run = _CombatLoad(peers, opts, budget)
    run.begin()
    failure: str | None = None
    pending: BaseException | None = None
    try:
        run.execute()
    except Exception as exc:
        failure = _failure_text(exc)
        run.event("failure", failure)
    except BaseException as exc:  # Ctrl+C and friends: keep the evidence, then propagate
        failure = f"Interrupted: {type(exc).__name__}"
        run.event("failure", failure)
        pending = exc
    result = run.finalize(failure)
    if pending is not None:
        raise pending
    if result["status"] in ("FAIL", "INCOMPLETE"):
        detail = result["failure"] or "; ".join(result["budgetFailures"])
        error = VerificationError(f"Load run failed: {detail}\n{run.reports}")
        error.result = result  # type: ignore[attr-defined]
        raise error
    return result
