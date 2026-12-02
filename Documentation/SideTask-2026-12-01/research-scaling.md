# Research: PurrNet/PurrDiction vs FishNet at 10 to 100+ players

Web research by a Claude Opus 5.5 research subagent, December 1, 2026 (no files edited). The report below is verbatim, after the verification table.

## Verification by Opus (gh api, December 1, 2026)

| Claim | Check | Result |
| --- | --- | --- |
| PurrDiction v1.5.0 (Nov 30) and v1.6.0-beta.2 (Dec 1) exist | `gh api repos/PurrNet/PurrDiction/releases` | True |
| v1.4.1: shared state compressed once per tick, not per receiver | v1.4.1 release body, commit 70f6c12 | True |
| Benchmark run 2026-11-10 with 100-client sessions, PurrNet 1.26.0-beta.13 vs FishNet 4.7.3 | `unity-netcode-benchmark/docs/latest.md` | True |
| Remote players with PredictedIfOwned are ServerRelay (behind) | lab source `PredictionPolicy.cs:49-76` | True (also from source) |
| Every player receives every predicted object by default | docs page, not checked by Opus | UNVERIFIED by Opus; consistent with `PredictionManager.cs:1875-1998` per-recipient loop |

## Report (verbatim)

**Bottom line:** No primary source shows PurrDiction prediction running with 100 players. The authors' own prediction benchmarks use 4 clients, one runner and loopback. Base PurrNet replication has public figures at 100 clients. PurrDiction sends every predicted object to every player by default, so total traffic grows as about N².

### 1. CCU and benchmark claims
- PurrNet replication (author-run benchmark, 2026-11-10, PurrNet 1.26.0-beta.13 vs FishNet 4.7.3; sessions 10c@20 Hz, 100c@20 Hz, 100c@60 Hz, 100c@30 Hz×2000 objects; 100 objects per test; LiteNetLib UDP). https://github.com/PurrNet/unity-netcode-benchmark/blob/main/docs/latest.md
  - 100 clients, 20 Hz: PurrNet 1.49 MB/s, 4.8% server CPU, 28.9 KB/s GC. FishNet 2.53 MB/s, 6.4% CPU, 771 KB/s GC.
  - Per added connection: PurrNet 11.3 KB/s and 0.044 CPU points; FishNet 16.6 KB/s and 0.055.
  - Homepage stress (2,000 objects at 30 Hz): "52 fps average · held 60 fps in 4 of 6 tests". https://purrnet.dev/
- Prediction is not in that suite. https://github.com/PurrNet/unity-netcode-benchmark
- PurrDiction author baseline: 4 clients, 60 Hz, 128 or 512 objects, one runner, loopback. https://github.com/PurrNet/unity-netcode-benchmark/blob/main/prediction/results/README.md

| 512 objects | Client CPU | Server CPU |
|---|---|---|
| PurrDiction FullPrediction | 11.4% | 15.1% |
| PurrDiction PredictedIfOwned | 11.6% | 14.9% |
| FishNet | 14.4% | 15.4% |
| Fusion Server mode | 6.2% | 5.4% |

- PurrDiction's benchmark script defaults to 1, 2 and 4 clients. https://github.com/PurrNet/PurrDiction/blob/main/run-full-prediction-bench.ps1
- UNVERIFIED: any PurrDiction figure at 10 or more clients.

### 2. Known problems with many players
- "By default every player receives every predicted object." Without visibility rules, total bandwidth grows about N². https://purrnet.dev/docs/client-side-prediction/predicted-visibility.md
- Delta frames are normal; full frames for joins and resyncs; under heavy loss a client switches to reliable full frames, one per ack round trip; trigger: client "falls below half the tick rate over a detection window". https://purrnet.dev/docs/client-side-prediction/flow.md , https://purrnet.dev/docs/client-side-prediction/overview.md
- Lost frames cost replay work; no documented maximum ticks per frame. https://purrnet.dev/docs/client-side-prediction/flow.md
- Open "high-latency server-backlog/input-stall issue" ("open investigation"). https://github.com/PurrNet/unity-netcode-benchmark/blob/main/prediction/results/README.md
- 1.4.x fixes: v1.4.0 bandwidth regression and repeated reconcile when catching up; v1.4.1 shared state compressed once per tick, baselines reused, server input histories bounded. https://github.com/PurrNet/PurrDiction/releases
- 1.4.1 cut CPU about 38–45% (4 clients). Prediction results README above.
- Allocation fixes in PurrNet 1.23–1.26. https://github.com/PurrNet/PurrNet/releases
- PurrNet's GitHub issue tracker is disabled.
- UNVERIFIED: prediction head jumps under load (PurrNet v1.22.0 tick timing fix; PurrDiction 1.6.0-beta.2 relay cushion and input extrapolation).

### 3. Prediction policies (https://purrnet.dev/docs/client-side-prediction/prediction-policies.md)
- FullPrediction: predicts everything, restores and replays.
- ServerRelay: verified ticks only; "intentionally lives behind the local predicted timeline by roughly network latency plus buffering."
- SoftCorrection: local simulation, converges; "a poor choice for gameplay-critical collision or hit validation."
- PredictedIfOwned: owner FullPrediction, others ServerRelay.
- PredictedIfOwnedWithSoftFallback: SoftCorrection for non-owners.
- v1.5.0: "present relayed objects on the server timeline and lag-compensate hits against them where they were shown". https://github.com/PurrNet/PurrDiction/releases/tag/v1.5.0

### 4. Interest management in PurrDiction
- Per-player visibility on PredictionManager: HideFrom, ShowTo, ResetVisibility, AcquireVisibility. Hide+show costs "about as much as a spawn". HideFrom is "a request, not a hard cut". Hidden objects keep simulating on the server. No MMO guidance. https://purrnet.dev/docs/client-side-prediction/predicted-visibility.md
- Culling first in v1.3.0. https://github.com/PurrNet/PurrDiction/releases
- UNVERIFIED: whether PurrNet's DistanceCondition (30 units, 5 dead zone, "not re-checked on its own") drives predicted identities. https://purrnet.dev/docs/systems-and-modules/network-manager/network-visibility/distance-condition.md

### 5. Author recommendations
- Profilers for "history size, correction frequency, and per-tick state cost"; disposable collections; DeterministicIdentity / sfloat / fixed point; isVerifiedView or PredictedEvent for one-shot effects. https://purrnet.dev/docs/client-side-prediction/best-practices.md
- PredictedIfOwned for player pawns. Policies page.
- UNVERIFIED: no recommended tick rate, max ticks per frame or player-count guidance found.

### 6. FishNet
- Official benchmark (FishNet 1.4.3 vs Mirror 66, "very old"): 100 CCU server loss 1.5%, 200 CCU 7.4% (Mirror 83.2%). https://fish-networking.gitbook.io/docs/overview/readme/features/performance/fish-networking-vs-mirror
- Prediction v2: "State forwarding is more CPU intensive…". https://fish-networking.gitbook.io/docs/guides/features/prediction/configuring-networkobject
- Observers: Distance and Grid conditions. https://fish-networking.gitbook.io/docs/fishnet-building-blocks/scriptableobjects/observerconditions/gridcondition ; Pro LOD observer bug #1114 https://github.com/FirstGearGames/FishNet/issues/1114
- Anecdote: Arcadius about 40 to 300+ CCU. https://discussions.unity.com/t/fish-networking-unity-networking-evolved-free/885382
- UNVERIFIED: FishNet prediction benchmark above 4 clients.

### 7. Recent versions
- PurrNet v1.26.0 (2026-11-27): NetworkTransform and spawn fan-out scale to 2000 objects at 100 clients. https://github.com/PurrNet/PurrNet/releases/tag/v1.26.0
- PurrNet v1.25.0 delta baseline hardening; v1.23.0 observer batching. https://github.com/PurrNet/PurrNet/releases
- PurrDiction v1.4.1 (2026-10-26), v1.5.0 (2026-11-30), 1.6.0-beta.2 (2026-12-01). https://github.com/PurrNet/PurrDiction/releases

### Implications for a 10→100 player test
1. PurrDiction at 100 players is untested by its authors; our test would be first evidence.
2. PredictedIfOwned: remote players on the verified timeline; expect little CPU saving alone.
3. Add PredictionManager visibility early; change visibility only when the rule result changes.
4. Measure server tick rate and frame time, bytes per client, replay depth, full-frame promotions, GC, input ack lag.
5. Pin PurrDiction ≥1.5.0 with PurrNet ≥1.26.0; note 1.6.0-beta input extrapolation.
6. Separate machines with delay and loss for real qualification; one-machine loopback numbers do not carry over.
7. FishNet is a fallback with mature observer conditions; its prediction cost at scale is also unpublished.
