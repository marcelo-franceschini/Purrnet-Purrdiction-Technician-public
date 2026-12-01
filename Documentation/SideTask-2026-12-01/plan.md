# Side task, December 1, 2026: PurrNet/PurrDiction lab on Linux, tests and 10 to 100 players

Owner request (December 1, 2026): look at both projects; answer "does PurrDiction look more in sync?"; plan with Sol (medium) and run tests on the old lab; ramp 10 to 100 players; research why PurrNet struggles with many players; hand off a report to Astra. Nothing in the main FishNet project (`/home/kenzorx/Documents/MMORPG`) or its plans changes. All work stays in this clone on local branches.

- Lab: branch `owner-linux-readiness` (base `fix/readiness-hardening` ebc9a97), Unity 6000.6.8f1, PurrDiction 1.4.1 embedded, 60 Hz.
- FishNet main game (reference only): b196df4, 30 Hz.
- Machine: Linux, 12 threads, 15 GB RAM (about 4 GB free with the owner's apps), no PowerShell.

## Sol pre-plan (gpt-6.2-sol, medium, codex-cli 0.172.0)

Prompt [sol-preplan-prompt.md](sol-preplan-prompt.md), answer verbatim [sol-preplan-answer.md](sol-preplan-answer.md). Reviewed SHAs: lab 112490b, FishNet b196df4.

### Verification by Opus

| Sol claim | Checked | Result |
| --- | --- | --- |
| Transport caps connections at 30 | `ControllerLab.unity:1175` `_maxConnections: 30` | True |
| Contract caps players at 30, actors at 64 | `ControllerContract.cs:20` `MaxPlayers = 30`; `CombatContract.cs:39` `MaxActors=64` | True; MaxPlayers is part of the compatibility fingerprint |
| Server packs a frame per recipient and writes visible input history per recipient | `PredictionManager.cs:1875-1998` (`WriteInitialFrameToOthers`, `WriteVisibilityInputHistory` inside the per-client loop) | True: input-history work grows about N x N in an all-visible crowd; state sections can be shared |
| Remote pawns are ServerRelay | `PlayerCapsule.prefab:170-171,193-194` policy 3 = PredictedIfOwned; `PredictionPolicy.cs:49-76` | True: remote players play verified state, behind the owner |
| QPC clock is Windows-only | `SmokeMonotonicClock.cs:12-24` | True |

### Dispositions

| # | Sol point | Disposition | Reason |
| --- | --- | --- | --- |
| 1 | C1 must explain differences from 2,258 | Accepted, done | Linux run: 2,258/2,258, 11/11 suites, 0 failures |
| 2 | C2 Linux smoke pair with CLOCK_MONOTONIC | Accepted | Needed by every load journal |
| 3 | C3 port standalone + combat smoke; 1 job worker, 15 FPS for load | Accepted | Matches the Windows profile |
| 4 | C4 ramp with the Windows budgets | Accepted, screening runs of 120 s | 600 s x 3 repeats and the 2 h soak do not fit this side task; marked NOT RUN |
| 5 | C5 caps first; 100 protocol peers best; server bots miss connections and input | Partly accepted | Writing a lightweight protocol peer is out of scope for one session. Plan: raise caps in a separate test variant; real clients as far as RAM allows; server-driven bot pawns for the rest; report exactly what bots do not measure |
| 6 | Export section-bit counters, add packing timings | Accepted where cheap | Use existing telemetry first; add only what the ramp needs |
| 7 | C6 metric: input-to-remote-motion p95 | Accepted as the target metric | Implement only if time remains after C4/C5; otherwise give the analytic comparison and mark UNVERIFIED |
| 8 | Keep FishNet as baseline pending Astra | Accepted | Owner said the same |

## Chunks

| Chunk | What | Pass | Status |
| --- | --- | --- | --- |
| C0 | Look at both projects; research (agent) | Facts with file:line | done ([research-scaling.md](research-scaling.md)) |
| C1 | 11 Editor suites on Linux | 11/11, explain count | PASS 2,258/2,258 |
| C2 | Linux smoke pair; Linux clock | Both roles connect; clock same epoch | PASS |
| C3 | Standalone smoke (2 clients) + combat smoke, Linux runner | Same checks as the .ps1 | PASS (standalone 6/6, combat, matrix, impaired) |
| C4 | Load ramp, real clients: 2, 8, 16, then 10, 20, 30 | Budgets of qualification-profile.json | 2 and 8 PASS; 12 FAIL on machine CPU 94 % (game lossless, 60 Hz); 16+ not possible on this PC (RAM) |
| C5 | Past 30: caps raised (test variant), real clients + server bots to 100 | Server Hz >= 58.5, forward p99 < 16.67 ms, payload budgets; list what is not measured | PASS 10..100 (8 real + bots); fan-out 12 receivers INCOMPLETE (RAM) |
| C6 | "More in sync" | Remote display delay, both projects | done: PurrDiction about 0-17 ms vs FishNet 70-80 ms clean |
| C7 | Report to Astra + owner summary | Handoff file | [astra-handoff.md](astra-handoff.md) |
