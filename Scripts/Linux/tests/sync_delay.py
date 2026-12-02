"""Fit the remote display delay from the sync probe traces (side task, December 1, 2026).

server.sync-trace.csv: authoritative pose of the tracked bot at the start of each server tick.
<client>.sync-trace.csv: the same bot's rendered Graphics position on that client, every frame.
Both on CLOCK_MONOTONIC (same machine). For each shift s (-300 to 400 ms, 1 ms steps; negative = drawn ahead of the server) compare the rendered
pose at time t with the server pose at t - s (linear interpolation). The best s is the fitted display
age: how far in the past this client draws the other player. Same idea as the FishNet "fitted display
age" (planning/engineering/step-05-brief.md:137), not the same code.

usage: sync_delay.py <report dir> [client role ...]
"""
import bisect
import csv
import json
import math
import os
import sys


def load(path, has_tick):
    rows = []
    with open(path) as f:
        for r in csv.DictReader(f):
            rows.append((int(r["clockNs"]) / 1e6, float(r["x"]), float(r["z"]), int(r["actor"])))
    return rows


def interp(ts, xs, zs, t):
    i = bisect.bisect_left(ts, t)
    if i <= 0 or i >= len(ts):
        return None
    a = (t - ts[i - 1]) / (ts[i] - ts[i - 1]) if ts[i] > ts[i - 1] else 0
    return xs[i - 1] + a * (xs[i] - xs[i - 1]), zs[i - 1] + a * (zs[i] - zs[i - 1])


def pct(v, f):
    v = sorted(v)
    return v[max(0, math.ceil(f * len(v)) - 1)] if v else None


def fit(server, client, skip_ms=3000):
    actor = server[0][3]
    client = [c for c in client if c[3] == actor]
    if len(client) < 100:
        return {"error": f"too few client samples for actor {actor}: {len(client)}"}
    ts, xs, zs = [s[0] for s in server], [s[1] for s in server], [s[2] for s in server]
    start = client[0][0] + skip_ms
    client = [c for c in client if c[0] >= start and c[0] <= ts[-1]]
    best = None
    for s in range(-300, 401):
        errs = []
        for t, x, z, _ in client:
            p = interp(ts, xs, zs, t - s)
            if p:
                errs.append(math.hypot(x - p[0], z - p[1]))
        if len(errs) < 0.8 * len(client):
            continue
        m = sum(errs) / len(errs)
        if best is None or m < best[1]:
            best = (s, m, errs)
    s, m, errs = best
    gaps = [b[0] - a[0] for a, b in zip(client, client[1:])]
    return {"actor": actor, "fittedDisplayAgeMs": s, "meanErrorAtFitM": round(m, 4),
            "p95ErrorAtFitM": round(pct(errs, .95), 4), "maxErrorAtFitM": round(max(errs), 4),
            "clientFrames": len(client), "clientFrameMsP50": round(pct(gaps, .5), 2),
            "clientFrameMsP95": round(pct(gaps, .95), 2), "serverTicks": len(server)}


def main():
    d = sys.argv[1]
    roles = sys.argv[2:] or sorted(f[:-len(".sync-trace.csv")] for f in os.listdir(d)
                                   if f.endswith(".sync-trace.csv") and not f.startswith("server"))
    server = load(os.path.join(d, "server.sync-trace.csv"), True)
    out = {r: fit(server, load(os.path.join(d, r + ".sync-trace.csv"), False)) for r in roles}
    json.dump(out, open(os.path.join(d, "sync-delay.json"), "w"), indent=2)
    print(json.dumps(out, indent=1))


if __name__ == "__main__":
    main()
