"""Linux port of Scripts/CI/Invoke-CombatSmoke.ps1 (same checks and 6-skill thresholds)."""
import argparse
import datetime
import json
import os
import sys
import time

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from peers import Peers, distance  # noqa: E402

SKILLS = ("strike", "bolt", "ray", "ground", "channel", "charge")


def utc_age(sample):
    t = datetime.datetime.fromisoformat(sample["utc"].replace("Z", "+00:00"))
    if t.tzinfo is None:
        t = t.replace(tzinfo=datetime.timezone.utc)
    return (datetime.datetime.now(datetime.timezone.utc) - t).total_seconds()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--clients", type=int, default=2)
    ap.add_argument("--latency", type=int, default=0)
    ap.add_argument("--jitter", type=int, default=0)
    ap.add_argument("--loss", type=int, default=0)
    ap.add_argument("--soak", type=int, default=0)
    ap.add_argument("--modifier-matrix", action="store_true")
    ap.add_argument("--trace-off", action="store_true")
    o = ap.parse_args()
    t = Peers("CombatStandalone")
    extra = ["-capsuleCombat", "1", "-capsuleCapacityLoad", str(int(o.clients > 2)),
             "-capsuleLatency", str(o.latency), "-capsuleJitter", str(o.jitter), "-capsuleLoss", str(o.loss),
             "-capsuleSoakSeconds", str(o.soak), "-capsuleTrace", str(int(not o.trace_off))]
    if o.modifier_matrix:
        extra += ["-capsuleModifierMatrix", "1"]
    checks, failure = [], None

    base_assert = t.assert_running

    def assert_running(min_free_mib=768):
        base_assert(min_free_mib)
        for role in t.procs:
            smp = t.sample(role)
            if smp and smp.get("combat") and smp["combat"].get("failure"):
                raise AssertionError(f"{role}: {smp['combat']['failure']}")
    t.assert_running = assert_running

    try:
        t.start("server", extra)
        t.wait_until(lambda: (s := t.sample("server")) and s["server"], "server starts")
        for i in range(1, o.clients + 1):
            t.start(f"client{i}", extra)
            if i <= 2:
                t.wait_until(lambda i=i: (s := t.sample("server")) and s["players"] == i, f"principal client{i} admitted")

        def all_complete():
            s = t.sample("server")
            if not s or s["players"] != o.clients:
                return False
            for i in range(1, o.clients + 1):
                c = t.sample(f"client{i}")
                if not c or not c["combat"]["complete"]:
                    return False
            return True
        t.wait_until(all_complete, "skills/modifiers complete through ordinary input", 420 if o.modifier_matrix else 100)

        def settled():
            s = t.sample("server")
            for i in range(1, o.clients + 1):
                c = t.sample(f"client{i}")
                mine = [p for p in c["pawns"] if p["mine"]]
                if len(mine) != 1:
                    return False
                auth = [p for p in s["pawns"] if p["owner"] == mine[0]["owner"]]
                if len(auth) != 1 or distance(mine[0]["position"], auth[0]["position"]) > .05:
                    return False
            return True
        t.wait_until(settled, "settled client/server poses agree", 100)
        s = t.sample("server")
        for i in range(1, o.clients + 1):
            c = t.sample(f"client{i}")
            if c["server"]:
                raise AssertionError(f"Client role failure: client{i}")
            mine = [p for p in c["pawns"] if p["mine"]][0]
            actor = [a for a in s["combat"]["actors"] if a["owner"] == mine["owner"]]
            if len(actor) != 1:
                raise AssertionError("Missing authoritative actor")
            actor = actor[0]
            if o.modifier_matrix:
                m = c["combat"]["matrix"]
                bad = [x for x in m["cases"] if not x["passed"] or x["damage"] != x["expected"]
                       or not x["selectionChanged"] or x["unexpectedStatus"]]
                if not m["complete"] or len(m["cases"]) != 33 or bad:
                    raise AssertionError(f"Modifier matrix failed: client{i}")
                total = sum(x["damage"] for x in m["cases"])
                accepted = sum(actor["accepted"][k] for k in SKILLS)
                if (actor["dealt"] != total + m["preparationDamage"] or actor["casts"] != 36 + m["preparationCasts"]
                        or accepted != actor["casts"]):
                    raise AssertionError(f"Extra/missing damage or activations in client{i} matrix")
                with open(os.path.join(t.reports, f"client{i}-verified.json"), "w", encoding="utf-8") as out:
                    json.dump(c, out, indent=1)
                checks.append(f"PASS client{i}:30 skill/modifier pairs +3 overlapping casts, frozen payloads, "
                              "exact global damage/activation accounting")
                continue
            if i > 2:
                checks.append(f"PASS capacity peer client{i}: unique owned actor and settled pose; "
                              "sustained legal Bolt input begins with soak")
                continue
            cb = c["combat"]
            if not cb["shieldObserved"]:
                raise AssertionError(f"Shield failure: client{i}")
            if not o.trace_off and (cb["serverRecords"] < 1 or cb["predictedRecords"] < 1
                                    or cb["historicalServerRecords"] < 1):
                raise AssertionError(f"Missing labelled diagnostic/history feed: client{i}")
            for k in SKILLS:
                if actor["accepted"][k] != 1:
                    raise AssertionError(f"Exactly-once acceptance failed: client{i} {k} = {actor['accepted'][k]}")
            if actor["dealt"] < 75 or actor["pulses"] < 1 or actor["pulses"] > 7:
                raise AssertionError(f"Insufficient combat effects/pulse count: client{i}")
            if actor["shield"] != 30:
                raise AssertionError(f"Passive shield missing: client{i}")
            checks.append(f"PASS client{i}: six exactly-once server accepts, damage, channel pulses, "
                          "passive shield30, settled pose")
        if s["combat"]["overflows"] != 0:
            raise AssertionError("Unexpected query/hit budget overflow")
        if s["combat"]["duplicateHits"] != 0:
            raise AssertionError("Legal scenario staged duplicate hits; investigate")
        with open(os.path.join(t.reports, "server-verified.json"), "w", encoding="utf-8") as out:
            json.dump(s, out, indent=1)
        checks.append("PASS no runtime errors or query/effect budget overflow")
        if o.soak > 0:
            with open(os.path.join(t.reports, "combat-soak.start"), "w", encoding="utf-8"):
                pass
            end, history = time.time() + o.soak, []
            while time.time() < end:
                t.assert_running()
                smp = t.sample("server")
                if not smp or utc_age(smp) > 3:
                    raise AssertionError("Missing/stale sustained server report")
                if (smp["players"] != o.clients or smp["combat"]["overflows"] > 0
                        or smp["combat"]["bolts"] > smp["maxBolts"] or smp["combat"]["areas"] > smp["maxAreas"]):
                    raise AssertionError("Sustained session exceeded its population/instance/query bounds")
                cs = []
                for i in range(1, o.clients + 1):
                    c = t.sample(f"client{i}")
                    if not c or c["players"] != o.clients or utc_age(c) > 3:
                        raise AssertionError(f"Missing/stale/disconnected sustained client{i}")
                    cs.append(c)
                history.append({"server": smp, "clients": cs})
                time.sleep(1)
            with open(os.path.join(t.reports, "soak-history.json"), "w", encoding="utf-8") as out:
                json.dump(history, out)
            checks.append(f"PASS {o.soak} seconds of legal sustained Bolt input; retained memory/timing are "
                          "measurements, not a leak-proof certification")
    except Exception as e:
        failure = f"{type(e).__name__}: {e}"
    finally:
        bad = t.stop_all(wait=8)
        if bad and not failure:
            failure = "Peers failed during shutdown: " + ", ".join(bad)
        err = t.runtime_error()
        if err and not failure:
            failure = "Late runtime error: " + err
        with open(os.path.join(t.reports, "result.json"), "w", encoding="utf-8") as out:
            json.dump({"release": t.manifest["client"]["release"], "utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
                       "passed": failure is None, "sourceDigest": t.manifest["client"]["sourceDigest"],
                       "platform": "Linux x86_64 Mono", "clients": o.clients, "latency": o.latency, "jitter": o.jitter,
                       "loss": o.loss, "soakSeconds": o.soak, "modifierMatrix": o.modifier_matrix, "traceOff": o.trace_off,
                       "checks": checks, "failure": failure, "artifacts": t.reports}, out, indent=2)
    print("\n".join(checks))
    print("FAILED: " + failure if failure else "PASSED")
    print("Evidence: " + t.reports)
    return 1 if failure else 0


if __name__ == "__main__":
    sys.exit(main())
