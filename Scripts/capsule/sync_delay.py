"""Fit display delay from same-host server and client monotonic-clock traces."""
from __future__ import annotations

import argparse
import bisect
import csv
import itertools
import json
import math
from pathlib import Path
from typing import Any

from capsule.common import VerificationError


def read_trace(path: Path) -> list[tuple[float, float, float, int]]:
    try:
        with path.open(newline="", encoding="utf-8") as source:
            rows = [(int(row["clockNs"]) / 1e6, float(row["x"]), float(row["z"]), int(row["actor"]))
                    for row in csv.DictReader(source)]
    except (OSError, KeyError, ValueError) as error:
        raise VerificationError(f"Invalid sync trace {path}: {error}") from error
    if not rows or any(not math.isfinite(x) or not math.isfinite(z) for _, x, z, _ in rows):
        raise VerificationError(f"Empty or non-finite sync trace: {path}")
    if any(b[0] <= a[0] for a, b in itertools.pairwise(rows)):
        raise VerificationError(f"Sync timestamps must increase: {path}")
    return rows


def fit(server: list[tuple[float, float, float, int]], client: list[tuple[float, float, float, int]],
        skip_ms: int = 3000) -> dict[str, Any]:
    actor = server[0][3]
    if any(row[3] != actor for row in server):
        raise VerificationError("Server trace contains multiple actors")
    client = [row for row in client if row[3] == actor]
    if len(client) < 100:
        raise VerificationError(f"Too few client samples for actor {actor}: {len(client)}")
    start = client[0][0] + skip_ms
    client = [row for row in client if start <= row[0] <= server[-1][0]]
    if len(client) < 2:
        raise VerificationError("Too few client frames after warmup")
    times = [row[0] for row in server]
    best: tuple[int, float, list[float]] | None = None
    for shift in range(-300, 401):
        errors: list[float] = []
        for t, x, z, _ in client:
            i = bisect.bisect_left(times, t - shift)
            if i <= 0 or i >= len(server):
                continue
            a, b = server[i - 1], server[i]
            weight = (t - shift - a[0]) / (b[0] - a[0])
            errors.append(math.hypot(x - (a[1] + weight * (b[1] - a[1])),
                                     z - (a[2] + weight * (b[2] - a[2]))))
        if len(errors) < .8 * len(client):
            continue
        mean = sum(errors) / len(errors)
        if best is None or mean < best[1]:
            best = (shift, mean, errors)
    if best is None:
        raise VerificationError("Insufficient overlapping samples for delay fit")
    shift, mean, errors = best
    gaps = sorted(b[0] - a[0] for a, b in itertools.pairwise(client))
    errors.sort()
    def pct(values: list[float], fraction: float) -> float:
        return values[max(0, math.ceil(fraction * len(values)) - 1)]
    return {"actor": actor, "fittedDisplayAgeMs": shift, "meanErrorAtFitM": round(mean, 4),
            "p95ErrorAtFitM": round(pct(errors, .95), 4), "maxErrorAtFitM": round(errors[-1], 4),
            "clientFrames": len(client), "clientFrameMsP50": round(pct(gaps, .5), 2),
            "clientFrameMsP95": round(pct(gaps, .95), 2), "serverTicks": len(server)}


def run(args: argparse.Namespace) -> int:
    directory = Path(args.directory)
    roles = args.roles or sorted(p.name.removesuffix(".sync-trace.csv") for p in directory.glob("*.sync-trace.csv")
                                 if p.name != "server.sync-trace.csv")
    if not roles or any(not role or Path(role).name != role or role in (".", "..", "server") for role in roles):
        raise VerificationError("Specify valid client roles with available traces")
    server = read_trace(directory / "server.sync-trace.csv")
    result = {role: fit(server, read_trace(directory / f"{role}.sync-trace.csv")) for role in roles}
    (directory / "sync-delay.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))
    return 0


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser("sync-delay", help="Fit display delay from sync probe CSV traces")
    parser.add_argument("directory")
    parser.add_argument("roles", nargs="*")
    parser.set_defaults(func=run)
