# Handoff to Astra: PurrNet/PurrDiction lab on Linux, sync comparison and a 10 to 100 player ramp

Written by Claude Opus 5.5 on December 1, 2026, for Astra's review on December 2. Side task requested by the owner while Codex credits reset. **Nothing in the main FishNet game or its plans changed.** The owner said: "this is not to alter any of our plans or edit our current project, Astra will decide with you tomorrow."

## What the owner asked

1. "I feel like because of PurrDiction it looks to the user much more in sync. Am I right?"
2. "Can we make this PurrDiction run stable, progressively testing 10 to 100 players? Why does PurrNet have trouble with many players, how is it fixed, and if there is no fix, keep FishNet?"
3. Test the old lab on Linux and check that everything works as expected.

## Where everything is

- Lab clone: `/home/kenzorx/Documents/Old Projects/Purrnet-Purrdiction-Technician`, local branch `owner-linux-readiness` (base `origin/fix/readiness-hardening` ebc9a97, the newest code line: 26 abilities, dropdown UI). Not pushed. The checkpoint commit SHA is in the "Reviewed SHA" line at the end.
- This folder: plan and Sol dispositions [plan.md](plan.md); Sol prompt/answer [sol-preplan-prompt.md](sol-preplan-prompt.md), [sol-preplan-answer.md](sol-preplan-answer.md); web research [research-scaling.md](research-scaling.md); evidence copies under `evidence/`.
- Raw run folders: `TestResults/Linux/<runner>/<id>/` (git-ignored; copies of each `result.json`, `metrics.json`, `action-reliability.json` and `sync-delay.json` are in `evidence/`).
- FishNet main game (read only): `/home/kenzorx/Documents/MMORPG` at b196df4.

## What changed in the lab (side branch only)

| Change | Files | Why |
| --- | --- | --- |
| Linux builds: owner (diagnostics), smoke, capacity | `Assets/Game/Editor/ControllerBuild.cs` (`BuildLinuxOwnerBatch`, `BuildLinuxSmokeBatch`, `BuildLinuxCapacityBatch`) | The lab only built Windows. Windows paths unchanged. |
| Linux clock for smoke journals | `Assets/Game/Runtime/Combat/SmokeMonotonicClock.cs` | QPC is Windows-only; `CLOCK_MONOTONIC` is also system-wide, so cross-process timestamps stay valid. |
| Owner launcher, walking bot client | `Scripts/Linux/launch.sh`, `bot.sh`, `Assets/Game/Runtime/LabBotWalker.cs`, `CapsuleInputReader.cs` hook | Owner's menu entries "Purrdiction MMORPG" and "Purrdiction MMORPG BOT". |
| Windowed 1280x720 resizable | `ProjectSettings/ProjectSettings.asset` | Fullscreen-window on the portrait primary display flickered and lost focus (owner report). |
| Linux test runners | `Scripts/Linux/tests/{peers,standalone_smoke,combat_smoke,load,sync_delay}.py`, `ramp.sh` | Python ports of the `.ps1` runners, same checks and budgets (no PowerShell on this machine). |
| Capacity variant (define `LAB_CAPACITY_100`, smoke builds only) | `ControllerContract.cs` (MaxPlayers 100), `CombatContract.cs` (MaxActors 224), `LabSessionBootstrap.cs` (transport cap 100 at runtime) | Sol found the caps: 30 connections (`ControllerLab.unity:1175`), MaxPlayers 30 (`ControllerContract.cs:20`), MaxActors 64. Normal builds keep 30/64. |
| Server bots | `Assets/Game/Runtime/LabServerBots.cs`, `CapsuleMotor.GetFinalInput` hook | Unowned pawns created on the server, walking squares; to reach 100 on 15 GB RAM. |
| Sync probe | `LabServerBots.Observe`, `Assets/Game/Runtime/LabSyncProbe.cs`, `sync_delay.py` | Fitted display age of a remote pawn, server vs client, same clock. |

## Results

All runs: Linux x86_64 Mono, Unity 6000.6.8f1, one PC (12 threads, 15 GB, owner's apps open, about 20 % CPU and 11 GB used before any test), loopback, PurrNet's own latency/loss simulator where stated. Budgets from the lab's `Scripts/CI/qualification-profile.json`.

### C1 · Editor gates

| Result | Detail |
| --- | --- |
| **PASS 2,258 / 2,258** | 11/11 suites, 0 failures; same total as the Windows gate (`Documentation/ValidationStatus.md:18`). Evidence `evidence/c1-editor-gates/`. |

### C2–C3 · Linux builds and functional smoke

| Run | Result | Evidence id |
| --- | --- | --- |
| Smoke pair build (CAPSULE_SMOKE_TESTS + diagnostics) | completed; the source-drift guard rejected my first attempt because I wrote runner files during the build; rebuilt clean | digest ae207b83 |
| Standalone smoke (port of `Invoke-StandaloneSmoke.ps1`) | **PASS 6/6**: unique owners, walk/run/dash 7.5–9.3 m, one jump/dash, peer copies within 0.05 m, 3 admission denials, disconnect cleanup and rejoin | Standalone/39fdbd16 |
| Combat smoke | **PASS**: six skills accepted exactly once per client, damage, pulses, shield 30, settled pose, no overflow | CombatStandalone/9e087bdc |
| Combat smoke, 39-case modifier matrix | **PASS**: exact global damage/activation accounting | CombatStandalone/1ec746bb |
| Combat smoke, impaired 80 ms ± 20 ms, 2 % loss | **PASS** | CombatStandalone/987ff326 |

Batchmode clients start as clients (Sol's risk 5 did not occur). The Linux clock passes the journal chronology checks (no negative delays, sanitizer between emission and acceptance).

### C4 · Load with real clients only (mixed mode, 15 FPS, one job worker, 120 s steady)

| Real clients | Status | Accepted | Server Hz | Forward p99 | Machine CPU | Min free RAM | Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2 (30 s shakedown) | PASS | 19/19 | 59.98 | 2.0 ms | 22 % | 4.2 GB | Load-smoke/14ca3c89 |
| 8 | **PASS** | 311/311 | 59.99 | 3.4 ms | 62 % | 2.4 GB | Load-smoke/092ff6fa |
| 12 | **FAIL (budget)** | 455/455 | 60.00 | 6.2 ms | **94 %** > 85 % | 1.8 GB | Load-smoke/b02e0e9b |

Each headless test client costs about 275 MB and 65–85 % of one core even at 15 FPS. The 12-client failure is this PC saturating, the same pattern as the Windows 30-client run (98.8 % CPU). The game itself stayed lossless and at 60 Hz. 16 and 30 real clients were not attempted: RAM would cross the 768 MiB floor.

### C5 · 10 to 100 players: 8 real clients + server bots (capacity variant, 120 s steady each)

| Total | Status | Accepted | Server Hz (mean / p01) | Forward p50 / p99 | Server CPU (1 core) | Server sent | Per-client received | Client CPU (1 core) | Display age / p95 err | Machine CPU |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 10 | PASS | 317/317 | 60.00 / 59.56 | 0.86 / 3.67 ms | 10 % | 95 KB/s | 11.8 KB/s | 79 % | ~0 ms / 0.050 m | 61 % |
| 20 | PASS | 314/314 | 60.00 / 59.60 | 1.16 / 3.91 | 12 % | 154 | 19.3 | 81 % | 0 / 0.046 | 62 % |
| 30 | PASS | 305/305 | 59.99 / 59.54 | 1.48 / 4.36 | 14 % | 205 | 25.7 | 84 % | ~0 / 0.053 | 65 % |
| 40 | PASS | 300/300 | 60.00 / 59.57 | 1.76 / 4.65 | 16 % | 255 | 31.9 | 86 % | ~0 / 0.055 | 66 % |
| 50 | PASS | 310/310 | 60.00 / 59.56 | 2.13 / 5.54 | 18 % | 302 | 37.8 | 90 % | 5 / 0.053 | 69 % |
| 60 | PASS | 304/304 | 60.00 / 59.49 | 2.54 / 6.58 | 21 % | 341 | 42.6 | 93 % | 6 / 0.053 | 71 % |
| 70 | PASS | 314/314 | 60.00 / 59.60 | 2.95 / 8.18 | 23 % | 397 | 49.6 | 96 % | 8 / 0.060 | 75 % |
| 80 | PASS | 309/309 | 59.99 / 59.50 | 3.44 / 9.31 | 26 % | 448 | 56.0 | 99 % | 11 / 0.070 | 77 % |
| 90 | PASS | 294/294 | 59.99 / 59.55 | 4.18 / 11.31 | 29 % | 511 | 63.9 | 103 % | 14 / 0.082 | 80 % |
| 100 | **PASS** | 298/298 | 60.00 / 59.53 | 4.65 / 12.34 | 32 % | 595 | 74.4 | 106 % | 17 / 0.091 | 81 % |

Evidence `evidence/c5-ramp-161250/` (per step `total-N.json`, `total-N.sync.json`). Display age at 15 FPS is quantized by 67 ms frames; read it as a trend only.

**Receiver fan-out at 100 players** (`evidence/ramp-164918`, `ramp-165203`):

| Receiving real clients + bots | Status | Server CPU | Forward p50 / p99 | Machine CPU |
| --- | --- | --- | --- | --- |
| 2 + 98 | PASS (73/73) | 22.2 % | 2.83 / 4.36 ms | 21 % |
| 8 + 92 | PASS | 32.0 % | 4.65 / 12.34 ms | 81 % |
| 12 + 88 | INCOMPLETE: RAM 758 MiB < 768 floor | | | |

Reading: about +1.6 % of a core per added receiver at 100 players (two points, contention-inflated, UNVERIFIED as a slope). Straight-line extrapolation to 100 real receivers gives roughly 1.8 cores of server work per second, more than the one main thread can give at 60 Hz. Per-client download at 100 visible players is 74 KB/s (about 0.6 Mbit/s); 100 such clients would need about 7.4 MB/s (≈ 60 Mbit/s) server upload. Both point to the same fix: interest management (PurrDiction visibility, `HideFrom`/`ShowTo`, research §4) so each client receives only nearby players.

### C6 · "Does PurrDiction look more in sync?" (owner question 1)

Probe: the server logs the tracked bot's authoritative pose every tick; a client logs the bot's rendered `Graphics` position every frame; both on `CLOCK_MONOTONIC`. `sync_delay.py` fits the time shift. Server stamps are taken at the start of the next tick, so the fit is biased negative by up to one tick (≤ 17 ms).

| Measure (2 clients at 60 FPS + 2 bots) | Clean loopback | Impaired 80 ms ± 20 ms, 2 % loss |
| --- | --- | --- |
| Remote display age (fitted) | **−5 ms** (≈ 0–17 ms after the bias) | **92–93 ms** (one-way 80 ms + about one tick) |
| Remote position error at the fit, p95 / max | 0.04 / 0.12 m | 0.085 / 0.19 m |
| Input leg: key emission to server acceptance, p50 / p95 | 24 / 49 ms | 126 / 143 ms |
| Evidence | Load-capacity/af89cc22 | Load-capacity/9321ac72 |

FishNet main game, for comparison (its own measurements, not re-run): fitted observer display age **70–80 ms** median on clean loopback (`planning/engineering/step-05-controller-report.md:13`, `step-05-latency-tries.md:56`); "other player's key to my screen" **195 / 214 ms** median/p95 clean with all keepers, of which about 100 ms is the server input queue, StateInterpolation 3 at 30 Hz (`step-05-latency-tries.md:113-125`).

**Answer: yes, the owner is right, and it is measurable.** On clean loopback PurrDiction draws the other player about 60–80 ms closer to "now" than FishNet. Adding the input leg, other-player key to screen is roughly 24 + ~10 + one frame ≈ 40–55 ms for PurrDiction versus 195 ms for FishNet (estimate: PurrDiction's end-to-end was not measured as one chain). Causes, from source: 60 Hz vs 30 Hz ticks; remote pawns are ServerRelay drawn from the newest verified state with about one tick of interpolation (`PredictionPolicy.cs:49-76`), while FishNet's `ObserverView` plays 1.5 ticks behind the newest sample (`ObserverView.cs:61-69`); and FishNet's server holds owner inputs about 100 ms before running them. The price: PurrDiction has no jitter buffer, so under jitter remote motion relies on the network; at ±20 ms it stayed smooth (p95 0.085 m), heavier jitter is untested. Hits against remote players need lag compensation (the lab uses `lagCompensationTick`, `CapsuleMotor.cs` Simulate).

## Answers for the owner's question 2 (for Astra to confirm)

1. **Can PurrDiction run stable from 10 to 100 players?** On this PC, with 8 real clients and 92 server bots: **yes, every step to 100 passed** (lossless, 60 Hz, forward p99 12.3 ms < 16.67 ms, display smooth). With 100 *real* clients all seeing each other: **not shown, and the trend says it would not fit one server core at 60 Hz** without interest management.
2. **Why does PurrNet have trouble with many players?** Not from rollback of other players: they are ServerRelay and cost no replay. The costs that grow are (a) the server builds one frame per receiver with the visible input history and state (`PredictionManager.cs:1875-1998`), so total work and bandwidth grow about N × N when everyone sees everyone; (b) each client applies every visible player's state (client CPU 79 → 106 % of a core at 15 FPS from 10 to 100). The earlier Windows "30-client failure" was the test PC at 98.8 % CPU running 30 client processes, plus 87 lost actions whose cause was never traced (`Documentation/ValidationStatus.md:51-60`); here no action was lost in any run.
3. **How is it fixed?** Standard MMO answer: interest management. PurrDiction has per-player visibility (research §4: `HideFrom`/`ShowTo`, each change costs about a spawn). Then distributed test clients on other machines, and a newer PurrDiction (1.5.0 changed relay presentation and lag compensation; 1.6.0-beta adds server input extrapolation). Note: the authors' own prediction benchmarks stop at 4 clients (research §1); our 100-player ramp is the first evidence either of us has.
4. **If there is no fix, keep FishNet?** That is the decision for Astra and the owner. FishNet's prediction at 100 players is also unpublished, and our FishNet game has only been tested with 3 players. Same-machine data do not settle it either way.

## What these tests do not show

- 100 real connections, uploads and per-receiver packing for 100 receivers (machine limit: about 8–12 real clients fit).
- WAN conditions and other PCs; only PurrNet's built-in simulator (80 ± 20 ms, 2 %) was used, not netem profiles like FishNet's.
- Long runs: Windows qualification asks for 600 s × 3 per mode and a 7,200 s soak; here 120 s screening per step (NOT RUN: matrix, soak, burst mode, recovery/churn runs).
- Bots walk only; they do not cast, so combat load scaled with the 8 real clients only.
- PurrDiction's end-to-end "other player's key to my screen" as one measured chain (estimated from two legs).
- Client cost with rendering at full frame rate; headless clients ran at 15 FPS.

## Questions for Astra

1. Is the C6 comparison fair enough to tell the owner "yes, PurrDiction is visibly more in sync", given the different networks (PurrNet simulator vs netem) and the single-leg estimate?
2. Does the fan-out result change the networking choice for step 08 onward, or only add "interest management before 30+ players in one area" to the plan for either library?
3. Is a FishNet ramp with the same method (real clients + server bots, same budgets) needed before deciding?
4. Should the 60 Hz vs 30 Hz difference be tested inside FishNet first (`-tickRate`, `TickRate.cs`), since it explains part of the sync gap at no library cost?
5. Which follow-up runs, if any: distributed clients on a second PC, a longer soak at 100, burst mode, heavier jitter?

## Development log line (owner's MMORPG log not edited; for the supervising agent to append if Astra agrees)

December 1, 2026 - Opus 5.5 - Side task: PurrNet lab on Linux; gates 2,258/2,258; ramp to 100 (8 real + 92 bots) passed; PurrDiction remote view 60–80 ms fresher than FishNet.

## Reviewed SHA

Lab branch `owner-linux-readiness` at `5aed744333a5880edae13dfa844bbfaa4b199ad5` (local, not pushed). FishNet main game `b196df4545beeab16cf1dcd4998711ed2d859e2c` (read only). Start reading at [plan.md](plan.md), then this file.
