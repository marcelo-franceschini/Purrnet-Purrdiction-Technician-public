"""Linux port of Scripts/CI/Invoke-CombatLoad.ps1 + Measure-LoadReliability.ps1 (side task, Dec 1, 2026).

Same peer arguments (one job worker, capped client FPS, trace off), stages 2/8/16/N with a ramp hold,
steady window, settle, per-client legal-combat checks, global damage agreement, server tick rate,
forward p99 (server.performance.json), payload rates, and the request/acceptance journal join.
Budgets come from Scripts/CI/qualification-profile.json. Adds per-process RSS/CPU from /proc.

usage: load.py --clients N [--seconds 120] [--mode mixed|burst] [--fps 15] [--ramp 30]
               [--latency MS --jitter MS --loss PCT] [--variant smoke] [--server-bots B]
"""
import argparse
import csv
import datetime
import glob
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from peers import ROOT, CpuSampler, Peers, distance, mem_available_mib, proc_stats  # noqa: E402

SKILLS = ("strike", "bolt", "ray", "ground", "channel", "charge")
PROFILE = json.load(open(os.path.join(ROOT, "Scripts", "CI", "qualification-profile.json")))
BUDGET = PROFILE["budgets"]


def parse_utc(s):
    t = datetime.datetime.fromisoformat(s.replace("Z", "+00:00"))
    return t if t.tzinfo else t.replace(tzinfo=datetime.timezone.utc)


def pct(values, f):
    v = sorted(x for x in values if x is not None)
    if not v:
        return None
    import math
    return v[max(0, math.ceil(f * len(v)) - 1)]


def mean(values):
    v = [x for x in values if x is not None]
    return sum(v) / len(v) if v else None


def read_csv(path):
    with open(path, newline="") as f:
        return list(csv.DictReader(f))


def key(row):
    return f"{int(row['actor'])}|{int(row['life'])}|{int(row['sequence'])}"


def reliability(reports):
    """Port of Measure-LoadReliability.ps1 (Qualification profile)."""
    problems = []
    server = json.load(open(os.path.join(reports, "server-final.json")))
    freq = server["clockFrequency"]
    if freq <= 0 or freq != server["acceptanceAudit"]["frequency"]:
        raise RuntimeError("Missing or inconsistent positive monotonic clock frequency.")
    ingress = {}
    rows = read_csv(os.path.join(reports, "server.ingress.csv"))
    for r in rows:
        k = key(r)
        if k in ingress:
            raise RuntimeError("Duplicate unique server ingress identity")
        ingress[k] = r
    if len(rows) != server["ingress"]["commandsUnique"] or server["acceptanceAudit"]["dropped"] != 0:
        raise RuntimeError("Incomplete/overflowed authoritative journals.")
    if server["ingress"]["commandOverflow"] > 0 or server["ingress"]["conflictingCommands"] > 0:
        problems.append("Server ingress journal overflow or conflicting command identity")
    requests = {}
    for path in glob.glob(os.path.join(reports, "**", "*.requests.csv"), recursive=True):
        for r in read_csv(path):
            k = key(r)
            if k in requests:
                problems.append("Duplicate emitted identity " + k)
                continue
            requests[k] = (r, os.path.basename(path).replace(".requests.csv", ""))
    acc_rows = read_csv(os.path.join(reports, "server.acceptances.csv"))
    if len(acc_rows) != server["acceptanceAudit"]["records"]:
        raise RuntimeError("Acceptance journal count mismatch.")
    accepted, activations, delays = {}, {}, []
    for e in acc_rows:
        k = key(e)
        ak = f"{e['actor']}|{e['life']}|{int(e['activation'])}"
        if k in accepted:
            problems.append("Duplicate authoritative command acceptance " + k)
            continue
        if ak in activations:
            problems.append("Duplicate authoritative activation " + ak)
            continue
        accepted[k] = activations[ak] = True
        if k not in requests:
            problems.append("Authoritative acceptance without an emitted request " + k)
            continue
        r = requests[k][0]
        i = ingress.get(k)
        if not i or i["trigger"] != "Press" or i["ability"] != r["ability"] or i["requestTick"] != r["tick"]:
            problems.append("Accepted action lacks matching raw owned-input sanitizer receipt " + k)
        if e["ability"] != r["ability"] or e["modifier"] != r["modifier"] or e["requestTick"] != r["tick"]:
            problems.append("Frozen request payload mismatch " + k)
        age = int(e["serverTick"]) - int(e["requestTick"])
        if age < 0 or age > 6:
            problems.append("Authoritative acceptance outside original request lifetime " + k)
        emitted, acc = int(r["emittedCounter"]), int(e["acceptedCounter"])
        if i and not (emitted <= int(i["counter"]) <= acc):
            problems.append("Inconsistent sanitizer chronology " + k)
        if acc > server["clockCounter"]:
            problems.append("Acceptance exceeds final clock " + k)
        d = (acc - emitted) * 1000.0 / freq
        if d < 0:
            problems.append("Negative delay: clock/correlation mismatch " + k)
        else:
            delays.append(d)
    if not requests or not accepted:
        problems.append("Missing request/acceptance evidence")
    missing = [k for k in requests if k not in accepted]
    if missing:
        problems.append("Qualification requires every legal emitted request to have one valid authoritative acceptance.")
    with open(os.path.join(reports, "unaccepted-requests.csv"), "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["key", "role", "tick", "ability", "observedAtServerSanitizer"])
        for k in missing:
            r, role = requests[k]
            w.writerow([k, role, r["tick"], r["ability"], k in ingress])
    res = {"passed": not problems, "attemptedUnique": len(requests), "acceptedUnique": len(accepted),
           "unacceptedUnique": len(missing), "unacceptedObservedAtSanitizer": sum(1 for k in missing if k in ingress),
           "unacceptedNotObservedAtSanitizer": sum(1 for k in missing if k not in ingress),
           "serverRejectionsByReason": server["ingress"].get("rejectionsByReason"),
           "emissionToAcceptanceMs": {"p50": pct(delays, .5), "p95": pct(delays, .95), "p99": pct(delays, .99),
                                      "max": max(delays) if delays else None},
           "problems": problems[:50], "problemCount": len(problems)}
    json.dump(res, open(os.path.join(reports, "action-reliability.json"), "w"), indent=2)
    return res


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--clients", type=int, required=True)
    ap.add_argument("--seconds", type=int, default=120)
    ap.add_argument("--mode", default="mixed", choices=("mixed", "burst"))
    ap.add_argument("--fps", type=int, default=PROFILE["clientFrameRate"])
    ap.add_argument("--ramp", type=int, default=30)
    ap.add_argument("--sample", type=float, default=2)
    ap.add_argument("--latency", type=int, default=0)
    ap.add_argument("--jitter", type=int, default=0)
    ap.add_argument("--loss", type=int, default=0)
    ap.add_argument("--variant", default="smoke")
    ap.add_argument("--server-bots", type=int, default=0)
    ap.add_argument("--stages", default="2,8,16")
    ap.add_argument("--sync-probe", action="store_true", help="capacity variant: trace the tracked bot (sync_delay.py)")
    o = ap.parse_args()

    t = Peers(f"Load-{o.variant}", variant=o.variant)
    common = ["-job-worker-count", "1", "-capsuleLoad", "1", "-capsuleLoadMode", o.mode, "-capsuleClientFps", str(o.fps),
              "-capsuleSoakSeconds", str(o.seconds), "-capsuleLatency", str(o.latency), "-capsuleJitter", str(o.jitter),
              "-capsuleLoss", str(o.loss), "-capsuleTrace", "0"] + (["-labSyncProbe", "1"] if o.sync_probe else [])
    server_extra = common + (["-labServerBots", str(o.server_bots)] if o.server_bots else [])
    events, rows, failure, metrics, rel = [], [], None, None, None
    expected = {"n": 0}
    prev, cpu = {}, CpuSampler()
    out = open(os.path.join(t.reports, "timeseries.ndjson"), "w")
    total_expected = lambda: expected["n"] + o.server_bots  # noqa: E731

    def event(kind, detail=None):
        events.append({"utc": datetime.datetime.now(datetime.timezone.utc).isoformat(), "kind": kind, "detail": detail})
        json.dump(events, open(os.path.join(t.reports, "events.json"), "w"), indent=1)

    def observe(phase, elapsed, strict=True):
        t.assert_running(BUDGET["minimumFreePhysicalMiB"])
        s = t.sample("server")
        if not s:
            raise RuntimeError("Missing server sample")
        owned = [p["owner"] for p in s["pawns"] if p["owner"]]
        unowned = len(s["pawns"]) - len(owned)
        if strict and (s["players"] != expected["n"] or len(s["pawns"]) != total_expected()
                       or len(set(owned)) != expected["n"] or unowned != o.server_bots):
            raise AssertionError(f"Population/ownership invariant failed: players {s['players']} pawns {len(s['pawns'])}")
        c = s["combat"]
        if c["duplicateHits"] > 0 or c["overflows"] > 0 or c["bolts"] > s["maxBolts"] or c["areas"] > s["maxAreas"] \
                or len(c["actors"]) > s["maxActors"]:
            raise AssertionError("Duplicate, overflow or instance bound violation")
        if s["acceptanceAudit"]["dropped"] > 0:
            raise AssertionError("Authoritative acceptance journal overflowed")
        machine = cpu.percent()
        free = mem_available_mib()
        now = time.time()
        batch = []
        for role in ["server"] + [f"client{i}" for i in range(1, o.clients + 1)]:
            if role not in t.procs:
                continue
            smp = s if role == "server" else t.sample(role)
            if not smp:
                if strict:
                    raise RuntimeError("Missing sample " + role)
                continue
            stamp = parse_utc(smp["utc"]).timestamp()
            if strict and now - stamp > 6:
                raise RuntimeError(f"Stale sample {role}: {now - stamp:.1f}s")
            if strict and role != "server" and (sum(1 for p in smp["pawns"] if p["mine"]) != 1
                                                or smp["players"] != expected["n"]):
                raise AssertionError(f"Client ownership/population mismatch {role}")
            st = proc_stats(t.procs[role].pid) or (None, None)
            hz = core = None
            if role in prev:
                p = prev[role]
                if stamp > p["stamp"]:
                    hz = (smp["simulationTick"] - p["tick"]) / (stamp - p["stamp"])
                if st[1] is not None and p["cpu"] is not None and now > p["wall"]:
                    core = 100 * (st[1] - p["cpu"]) / (now - p["wall"])
            prev[role] = {"stamp": stamp, "tick": smp["simulationTick"], "cpu": st[1], "wall": now}
            row = {"phase": phase, "elapsed": round(elapsed, 2), "role": role, "utc": smp["utc"],
                   "simulationTick": smp["simulationTick"], "verifiedTick": smp["verifiedTick"], "hz": hz,
                   "rttMs": smp["rttMilliseconds"], "rssMiB": st[0], "cpuCorePercent": core, "machineCpu": machine,
                   "freeMiB": free, "managedMiB": smp["managedBytes"] / 2**20, "nativeMiB": smp["nativeBytes"] / 2**20,
                   "payloadSent": smp["transportPayloadSent"], "payloadReceived": smp["transportPayloadReceived"],
                   "rollbackBatches": smp["rollbackBatches"], "starvationJumps": smp["starvationJumps"],
                   "minLeadSnaps": smp["minLeadSnaps"], "leadPauses": smp["leadPauses"],
                   "maxAckLagTicks": smp["maxAckLagTicks"], "gc0": smp["gc0"], "gc2": smp["gc2"],
                   "players": smp["players"], "bolts": c["bolts"] if role == "server" else None}
            rows.append(row)
            batch.append(row)
        out.write(json.dumps(batch) + "\n")
        out.flush()

    def hold(seconds, phase, strict=True):
        start = time.time()
        while time.time() - start < seconds:
            observe(phase, time.time() - start, strict)
            time.sleep(o.sample)

    def wait_population():
        def ok():
            s = t.sample("server")
            if not s or s["players"] != expected["n"] or len(s["pawns"]) != total_expected():
                return False
            owners = {p["owner"] for p in s["pawns"]}
            for i in range(1, expected["n"] + 1):
                c = t.sample(f"client{i}")
                mine = [p for p in c["pawns"] if p["mine"]] if c else []
                if not c or c["players"] != expected["n"] or len(mine) != 1 or mine[0]["owner"] not in owners:
                    return False
            return True
        t.wait_until(ok, "all peers observe the admitted population and current owned pawn", 120)

    try:
        t.start("server", server_extra)
        t.wait_until(lambda: (s := t.sample("server")) and s["server"], "server starts")
        stages = sorted({int(x) for x in o.stages.split(",") if int(x) < o.clients} | {o.clients})
        joined = 0
        for count in stages:
            for i in range(joined + 1, count + 1):
                t.start(f"client{i}", common)
                expected["n"] = i
                t.wait_until(lambda: (s := t.sample("server")) and s["players"] == expected["n"], f"client{i} admitted", 90)
            joined = count
            wait_population()
            event("capacity-stage", {"players": count})
            hold(o.ramp, f"ramp-{count}")
        t.wait_until(lambda: all((c := t.sample(f"client{i}")) and c["load"]["ready"]
                                 for i in range(1, o.clients + 1)), "all real clients ready", 90)
        for f in ("measurement.start", "load-start"):
            open(os.path.join(t.reports, f), "w").close()
        event("steady-start", vars(o))
        hold(o.seconds, "steady")
        open(os.path.join(t.reports, "load-stop"), "w").close()
        hold(6, "settle")
        server = t.sample("server")
        json.dump(server, open(os.path.join(t.reports, "server-final.json"), "w"), indent=1)
        per_client = []
        for i in range(1, o.clients + 1):
            c = t.sample(f"client{i}")
            pawn = next(p for p in c["pawns"] if p["mine"])
            actor = next((a for a in server["combat"]["actors"] if a["owner"] == pawn["owner"]), None)
            auth = next((p for p in server["pawns"] if p["owner"] == pawn["owner"]), None)
            if (not actor or not auth or actor["casts"] < 2 or c["load"]["attempted"] < actor["casts"]
                    or c["load"]["requestOverflow"] or distance(pawn["position"], auth["position"]) > .08):
                raise AssertionError(f"client{i} did not contribute legal combat or settle")
            if o.mode == "mixed" and o.seconds >= 120:
                for k in SKILLS:
                    if actor["accepted"][k] < 1:
                        raise AssertionError(f"client{i} never used {k}")
                if actor["dealt"] < 1:
                    raise AssertionError(f"client{i} never dealt actual damage")
            json.dump(c, open(os.path.join(t.reports, f"client{i}-final.json"), "w"))
            rtt = [r["rttMs"] for r in rows if r["role"] == f"client{i}" and r["phase"] == "steady" and r["rttMs"] > 0]
            per_client.append({"role": f"client{i}", "attempted": c["load"]["attempted"], "accepted": actor["casts"],
                               "acceptanceRate": actor["casts"] / c["load"]["attempted"], "damage": actor["dealt"],
                               "rttP50": pct(rtt, .5), "rttP95": pct(rtt, .95),
                               "finalPoseError": distance(pawn["position"], auth["position"]),
                               "starvationJumps": c["starvationJumps"], "leadPauses": c["leadPauses"],
                               "minLeadSnaps": c["minLeadSnaps"]})
        dealt = sum(a["dealt"] for a in server["combat"]["actors"] if a["owner"] != "")
        received = sum(a["received"] for a in server["combat"]["actors"] if a["owner"] == "")
        if o.server_bots == 0 and dealt != received:
            raise AssertionError("Global authoritative source damage and target received damage disagree")
        steady = [r for r in rows if r["role"] == "server" and r["phase"] == "steady" and r["elapsed"] > 10]
        clients_rows = [r for r in rows if r["role"] != "server" and r["phase"] == "steady"]
        dur = parse_utc(steady[-1]["utc"]).timestamp() - parse_utc(steady[0]["utc"]).timestamp() if len(steady) > 1 else 0
        metrics = {
            "clients": o.clients, "serverBots": o.server_bots, "mode": o.mode, "seconds": o.seconds,
            "clientFps": o.fps, "latency": o.latency, "jitter": o.jitter, "loss": o.loss,
            "serverTickRateMean": mean(r["hz"] for r in steady),
            "serverTickRateP01": pct([r["hz"] for r in steady], .01),
            "machineCpuPercentMean": mean(r["machineCpu"] for r in steady),
            "minimumFreeMiB": min(r["freeMiB"] for r in rows if r["role"] == "server"),
            "serverRssMiBMax": max((r["rssMiB"] or 0) for r in rows if r["role"] == "server"),
            "serverCpuCorePercentMean": mean(r["cpuCorePercent"] for r in steady),
            "clientRssMiBMean": mean(r["rssMiB"] for r in clients_rows),
            "clientCpuCorePercentMean": mean(r["cpuCorePercent"] for r in clients_rows),
            "serverPayloadSentBytesPerSecond": (steady[-1]["payloadSent"] - steady[0]["payloadSent"]) / dur if dur else None,
            "serverPayloadReceivedBytesPerSecond": (steady[-1]["payloadReceived"] - steady[0]["payloadReceived"]) / dur if dur else None,
            "clientPayloadReceivedBytesPerSecondMean": None,
            "rttP50": pct([r["rttMs"] for r in clients_rows if r["rttMs"] > 0], .5),
            "rttP95": pct([r["rttMs"] for r in clients_rows if r["rttMs"] > 0], .95),
            "serverMaxAckLagTicks": max(r["maxAckLagTicks"] for r in steady) if steady else None,
            "maximumBolts": max((r["bolts"] or 0) for r in rows if r["role"] == "server"),
            "perClient": per_client,
        }
        recv = []
        for i in range(1, o.clients + 1):
            cr = [r for r in clients_rows if r["role"] == f"client{i}" and r["elapsed"] > 10]
            if len(cr) > 1:
                d = parse_utc(cr[-1]["utc"]).timestamp() - parse_utc(cr[0]["utc"]).timestamp()
                if d > 0:
                    recv.append((cr[-1]["payloadReceived"] - cr[0]["payloadReceived"]) / d)
        metrics["clientPayloadReceivedBytesPerSecondMean"] = mean(recv)
        if metrics["serverTickRateMean"] is None or metrics["serverTickRateMean"] < BUDGET["minimumMeanServerHz"]:
            raise AssertionError(f"Sustained authoritative tick rate below target: {metrics['serverTickRateMean']}")
        if o.mode == "burst" and metrics["maximumBolts"] < min(90, o.clients * 3):
            raise AssertionError("Burst profile never reached intended projectile pressure")
    except MemoryError as e:
        failure = "memory pressure: " + str(e)
    except Exception as e:  # noqa: BLE001
        failure = f"{type(e).__name__}: {e}"
    finally:
        event("stopping")
        bad = t.stop_all(wait=10)
        out.close()
        if bad and not failure:
            failure = "Peers failed during shutdown: " + ", ".join(bad)
        if not failure and t.runtime_error():
            failure = "Runtime error recorded during cleanup: " + t.runtime_error()
        budget_fail = []
        try:
            perf = json.load(open(os.path.join(t.reports, "server.performance.json")))
            p99 = perf["forward"]["totalMs"]["p99"]
            if metrics is not None:
                metrics["serverForward"] = perf["forward"]["totalMs"]
                metrics["serverPredictionFrame"] = perf.get("frameWorkMs")
            if p99 <= 0:
                raise RuntimeError("Missing positive forward performance samples.")
            if p99 >= BUDGET["maximumForwardP99Ms"]:
                budget_fail.append(f"forward p99 {p99:.2f} ms >= {BUDGET['maximumForwardP99Ms']:.2f}")
        except Exception as e:  # noqa: BLE001
            if not failure:
                failure = "Missing positive forward performance: " + str(e)
        if metrics:
            if metrics["machineCpuPercentMean"] > BUDGET["maximumMeanMachineCpuPercent"]:
                budget_fail.append(f"machine CPU {metrics['machineCpuPercentMean']:.1f}% > 85%")
            sent = metrics["serverPayloadSentBytesPerSecond"] or 0
            if sent / 2**20 > BUDGET["maximumServerPayloadSentMiBPerSecond"]:
                budget_fail.append("server payload sent above 50 MiB/s")
            json.dump(metrics, open(os.path.join(t.reports, "metrics.json"), "w"), indent=2)
        if not failure:
            try:
                rel = reliability(t.reports)
                if not rel["passed"]:
                    budget_fail.append(f"reliability: {rel['acceptedUnique']}/{rel['attemptedUnique']} accepted, "
                                       f"{rel['problemCount']} problems")
            except Exception as e:  # noqa: BLE001
                failure = "Missing journal: " + str(e)
        if failure and any(x in failure for x in ("memory pressure", "Missing", "Timed out", "forced")):
            status = "INCOMPLETE"
        elif failure or budget_fail:
            status = "FAIL"
        else:
            status = "PASS"
        result = {"status": status, "failure": failure, "budgetFailures": budget_fail, "platform": "Linux x86_64 Mono",
                  "sourceDigest": t.manifest["client"]["sourceDigest"], "args": vars(o), "artifacts": t.reports,
                  "reliability": rel, "metrics": {k: v for k, v in (metrics or {}).items() if k != "perClient"}}
        json.dump(result, open(os.path.join(t.reports, "result.json"), "w"), indent=2)
    print(json.dumps(result, indent=1))
    return 0 if status == "PASS" else 1


if __name__ == "__main__":
    sys.exit(main())
