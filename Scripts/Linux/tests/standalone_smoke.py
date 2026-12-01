"""Linux port of Scripts/CI/Invoke-StandaloneSmoke.ps1 (same checks and thresholds).

Dedicated server + two smoke clients: unique owners, shared spawn, one jump and one dash each,
walk/run/dash displacement 7.5-9.3 m on x, peer copies within 0.05 m; three admission denials;
disconnect cleanup and a fresh join.
"""
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from peers import Peers, distance  # noqa: E402


def main():
    t = Peers("Standalone")
    checks, failure = [], None
    try:
        t.start("server")
        t.wait_until(lambda: (s := t.sample("server")) and s["server"], "dedicated server ready")
        t.start("client1")
        t.start("client2")

        def complete():
            a, b, s = t.sample("client1"), t.sample("client2"), t.sample("server")
            return a and b and s and a["complete"] and b["complete"] and s["players"] == 2 and len(s["pawns"]) == 2
        t.wait_until(complete, "two clients complete ordinary input sequence")
        a, b, s = t.sample("client1"), t.sample("client2"), t.sample("server")
        if a["server"] or b["server"]:
            raise AssertionError("A test client became a server.")
        m1 = [p for p in a["pawns"] if p["mine"]]
        m2 = [p for p in b["pawns"] if p["mine"]]
        if len(m1) != 1 or len(m2) != 1 or m1[0]["owner"] == m2[0]["owner"]:
            raise AssertionError("Ownership is not unique.")
        if distance(m1[0]["spawn"], m2[0]["spawn"]) > .001:
            raise AssertionError("Players did not receive the shared spawn.")
        checks.append("PASS equal spawn positions retain distinct owned actors")
        for pawn in s["pawns"]:
            if pawn["jumps"] != 1 or pawn["dashes"] != 1 or not pawn["grounded"]:
                raise AssertionError(f"Authoritative action/landing failure for {pawn['owner']}")
            d = pawn["position"]["x"] - pawn["spawn"]["x"]
            if d < 7.5 or d > 9.3 or abs(pawn["position"]["z"] - pawn["spawn"]["z"]) > .05:
                raise AssertionError(f"Walk/run/dash displacement incorrect for {pawn['owner']}: {d}")
            for smp in (a, b):
                copy = [p for p in smp["pawns"] if p["owner"] == pawn["owner"]]
                if (len(copy) != 1 or copy[0]["jumps"] != 1 or copy[0]["dashes"] != 1
                        or distance(copy[0]["position"], pawn["position"]) > .05):
                    raise AssertionError(f"Peer state mismatch for {pawn['owner']}")
        checks.append("PASS dedicated server + two standalone clients: unique owners, movement, "
                      "one jump/dash each, grounding and peer positions")
        reasons = {"reject-protocol": "Protocol", "reject-config": "Configuration", "reject-content": "Content"}
        for role, reason in reasons.items():
            marker = os.path.join(t.reports, "expected-denial.txt")
            open(marker, "w").write(role)
            t.expected_exit.add(role)
            t.start(role)
            res = os.path.join(t.reports, role + ".result.txt")
            t.wait_until(lambda: os.path.exists(res), role)
            time.sleep(0.2)
            got = open(res).read().strip()
            if got != f"PASS {reason}":
                raise AssertionError(f"Wrong denial: {got}")
            checks.append(f"PASS {role} denied without player/pawn")
            if t.sample("server")["players"] != 2:
                raise AssertionError("Denied client changed admitted player count.")
            os.remove(marker)
        t.expected_exit.add("client2")
        t.quit("client2")
        t.wait_until(lambda: (s := t.sample("server"))["players"] == 1 and len(s["pawns"]) == 1,
                     "disconnected pawn removed")
        t.start("client3")
        t.wait_until(lambda: (c := t.sample("client3")) and c["complete"]
                     and (s := t.sample("server"))["players"] == 2 and len(s["pawns"]) == 2,
                     "fresh join after disconnect")
        checks.append("PASS disconnect cleanup and fresh owned pawn after rejoin")
    except Exception as e:  # noqa: BLE001 - every failure is recorded in result.json
        failure = f"{type(e).__name__}: {e}"
    finally:
        bad = t.stop_all()
        if bad and not failure:
            failure = "Peers failed during shutdown: " + ", ".join(bad)
        err = t.runtime_error()
        if err and not failure:
            failure = "Late runtime error: " + err
        result = {"release": t.manifest["client"]["release"], "utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
                  "port": t.port, "passed": failure is None, "sourceDigest": t.manifest["client"]["sourceDigest"],
                  "platform": "Linux x86_64 Mono", "checks": checks, "failure": failure, "artifacts": t.reports}
        json.dump(result, open(os.path.join(t.reports, "result.json"), "w"), indent=2)
    print("\n".join(checks))
    print("FAILED: " + failure if failure else "PASSED")
    print("Evidence: " + t.reports)
    return 1 if failure else 0


if __name__ == "__main__":
    sys.exit(main())
