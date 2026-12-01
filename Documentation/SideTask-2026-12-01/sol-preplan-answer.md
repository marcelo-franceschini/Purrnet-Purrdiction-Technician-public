# Sol pre-plan review (verbatim answer below)

- Request: owner, December 1, 2026: "ask Sol medium for help" with the pre-plan for testing the PurrNet lab on Linux and a 10 to 100 player ramp. Prompt: [sol-preplan-prompt.md](sol-preplan-prompt.md).
- Model: gpt-6.2-sol · effort: medium · CLI: codex-cli 0.172.0 · via `/home/kenzorx/Documents/MMORPG/tools/ask-codex.sh` (read-only).
- Reviewed SHAs: PurrNet lab 112490b401eca89f717d8773ab8e7a439de1747d; FishNet main game b196df4545beeab16cf1dcd4998711ed2d859e2c.
- Saved in this side folder, not in the MMORPG repository: the owner asked that the main project not be edited.
- Verification by Opus and the Dispositions table: [plan.md](plan.md#verification-by-opus).

---

**Step 07 is closed.** The previous step tested movement with and without player collision. This review defines Linux lab tests for Astra’s December 2 review. Linux smoke results, 100-player capacity, and the cause of the Windows losses are **UNVERIFIED**. (`planning/resume.md:5–14`, `Documentation/ValidationStatus.md:41–60`)

### Test order and pass criteria

1. **C1.** Require 11/11 Editor suites. Explain each difference from the historical 2,258 checks. That Windows gate also covered four builds, release inspection, and smoke. (`Assets/Game/Editor/ControllerBuild.cs:296–337`, `Documentation/ValidationStatus.md:18–20`)
2. **C2.** Build matching Linux Mono smoke binaries for the client and dedicated server. The owner entry point sets diagnostics only. Replace QPC with `CLOCK_MONOTONIC` in the smoke hooks. Pass when both roles connect and the runner brackets peer timestamps on the same clock in nanoseconds. (`ControllerBuild.cs:109–152,315–325`, `SmokeMonotonicClock.cs:7–24`, `Invoke-CombatLoad.ps1:49,97`, [Linux clock manual](https://man7.org/linux/man-pages/man3/clock_gettime.3.html))
3. **C3.** Port the runners and check two-client standalone and combat smoke. Require correct roles, ownership, completion, and retained failure reports. Match one job worker and 15 FPS for historical load comparisons. Verify explicit client startup in batchmode. Record OS, backend, trace state, and measured pacing. Linux timing and memory parity are **UNVERIFIED**. (`CapsuleSmokeAgent.cs:94–123`, `Invoke-CombatLoad.ps1:42–49,182–202`, `qualification-profile.json:3–6`)
4. **C4.** Repeat 2/8/16, then ramp 10/20/30 and upward in tens after C5 prerequisites. Screen for 120 seconds after settling. Require ≥58.5 Hz mean, forward p99 <16.67 ms, CPU ≤85%, and available RAM ≥768 MiB. Track per-process RSS/CPU. Require zero missing legal commands, duplicates, overflows, journal drops, or unclassified errors. Reuse 50/10 MiB/s send/receive and 200/350 ms acceptance p95 under matching impairments. Qualify the candidate ceiling with three 600-second repeats per mode/profile and a 7,200-second soak. Define Linux memory equivalents before applying growth budgets. (`qualification-profile.json:3–36`, `Invoke-CombatLoad.ps1:174–200`)
5. **C5.** First check the 30-connection and 64-actor limits. Use 100 protocol peers with representative input, ACKs, and receive processing. Validate lightweight peers against real clients at 10/20. Their client replay and rendering costs remain **UNVERIFIED**. Server bots exercise simulation and replication to connected observers. They omit independent connections and input delivery. Multiple clients per process require isolation of static local-pawn and smoke state. Use separate load hosts for full-client qualification. A saturated PC establishes a local limit. (`ControllerLab.unity:1175`, `CombatContract.cs:39–40`, `CapsulePawnView.cs:18`, `CapsuleSmokeAgent.cs:50–67`, `Documentation/ValidationStatus.md:41–60`)

### Scaling and diagnosis

The server packs each recipient’s frames. Input history scans entries per recipient, so all-visible crowds can approach quadratic work there. Eligible state sections share compression. Visibility keeps per-peer timelines. Client replay crosses ticks and scans systems for history saves. (`PredictionManager.cs:1875–1998,3365–3409`, `PredictionManager.Visibility.cs:129–149,1043–1066,1339–1366`)

Telemetry has pass timings, replay depth, and pending frames. `Sample` has payload, memory, ticks, ACK lag, and action audits. Export existing section-bit counters. Add packing/compression times, visible counts, history bytes, and send-queue depth. Trace the 87 losses through input stages before choosing a fix. Test visibility filtering if fan-out dominates. Keep FishNet as the working baseline pending Astra’s decision. (`PredictionPerformanceTelemetry.cs:364–388`, `CapsuleSmokeAgent.cs:26–48`, `PredictionManager.cs:2042–2053`, `Documentation/Investigation/InputLossInvestigationPlan.md:27–44`, `Documentation/ValidationStatus.md:51–60`, `planning/resume.md:5–14`)

### C6. Does it look more in sync?

Run after C3. Owner prediction can help responsiveness. Remote pawns use verified ServerRelay. The 60/30 Hz difference, buffering, and loopback could explain the impression. Their contributions are **UNVERIFIED**. Compare p95 milliseconds from scripted input to first correct remote rendered motion. Match movement, frame pacing, and netem seeds. Count missing responses. Compare native rates, then equal rates. Record owner correction separately. Astra should set the acceptable difference before testing. (`PlayerCapsule.prefab:170–194`, `PredictionPolicy.cs:49–76`, `ControllerLab.unity:1156`, `Bootstrap.unity:2547`, `ObserverView.cs:61–69`, `netem.sh:3–16`, `analyze.py:418–445,703–712`)

December 1, 2026, 12:46PM - Sol - Reviewed Linux pre-plan. Next, verify smoke roles and measure capacity with independent peers.

PurrNet lab `112490b401eca89f717d8773ab8e7a439de1747d`  
FishNet main game `b196df4545beeab16cf1dcd4998711ed2d859e2c`