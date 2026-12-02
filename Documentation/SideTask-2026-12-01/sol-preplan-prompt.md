You are Sol, a read-only reviewer. Do not edit files, run builds or commit. Answer in at most 700 words. Cite file:line or a primary URL for each claim; mark unchecked claims UNVERIFIED. End with the two reviewed SHAs.

## Goal

Side task for the owner while the main game waits for Astra (December 2). Help me build a PRE-PLAN (test plan, chunked) to check the owner's old PurrNet/PurrDiction lab on Linux and to load it progressively from 10 to 100 players. Nothing in the main FishNet game or its plans changes; Astra decides with me tomorrow.

Owner's questions:
A. "Because of PurrDiction it looks to the user much more in sync. Am I right?"
B. "Can PurrDiction run stable from 10 to 100 players? Why does PurrNet have trouble with many players, how is it fixed, and if there is no fix, do we keep FishNet?"

## Projects (read only what you need)

1. PurrNet lab: `/home/kenzorx/Documents/Old Projects/Purrnet-Purrdiction-Technician`, branch `owner-linux-readiness`, SHA 112490b (base `fix/readiness-hardening` ebc9a97). Unity 6000.6.8f1, PurrDiction 1.4.1 embedded with a local clock patch, 60 Hz.
   - Player prefab: `Assets/Game/Prefabs/PlayerCapsule.prefab:170-171,193-194` uses `_predictionPolicy: 3` (PredictedIfOwned; remote players = ServerRelay, see `Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionPolicy.cs:41-80`).
   - Reconcile/replay: `Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.cs:3040-3110, 3365-3420`.
   - Test hooks (smoke-only define CAPSULE_SMOKE_TESTS): `Assets/Game/Runtime/CapsuleSmokeAgent.cs`, `Assets/Game/Runtime/Combat/CombatLoadScenario.cs`, `Assets/Game/Runtime/Combat/SmokeMonotonicClock.cs` (kernel32 QPC: Windows-only, will break on Linux).
   - Editor gates: `Assets/Game/Editor/ControllerBuild.cs` (`RunChecksBatch`, 11 suites; my `BuildLinuxOwnerBatch` adds a Linux64 diagnostics build).
   - Windows-only runners: `Scripts/CI/*.ps1` (no PowerShell on this Linux machine), profile `Scripts/CI/qualification-profile.json`.
   - History (Windows, Nov 2026): `Documentation/ValidationStatus.md`: 2/8/16 clients PASS; 30 clients FAIL: machine CPU 98.8 %, 87 of 7,198 actions lost, forward p99 9.3 ms; every client was a separate Unity process on one PC.
2. FishNet main game (reference only): `/home/kenzorx/Documents/MMORPG`, SHA b196df4 (step 07, no player collision). 30 Hz. Observers drawn by `game/Assets/MMORPG/Runtime/Movement/ObserverView.cs` (1.5 ticks behind + 0.5 tick extrapolation). Its test tools: `tools/step05/` (netem profiles, analyze.py "misprediction" and observer metrics).

## Machine

Linux (Pop!_OS, COSMIC Wayland), 12 threads, 15 GB RAM, about 4 GB free with the owner's apps open, 31 GB disk free. No PowerShell. Unity can build Linux client and dedicated server (done, works). I can take screenshots and send virtual keys.

## What I plan so far (critique it)

- C1: Run the 11 Editor gates in batchmode on Linux; record the pass count against the Windows 2,258-check gate.
- C2: Linux smoke builds (client+server with CAPSULE_SMOKE_TESTS + diagnostics); add a Linux clock to SmokeMonotonicClock (side project only).
- C3: Port the standalone smoke and combat smoke to bash/python runners.
- C4: Load ramp 10, 20, 30, ... with real headless clients until RAM/CPU budget; measure server Hz, forward p99, payload per second, lost actions, per-client RSS/CPU.
- C5: Reach 100 with something other than 100 Unity processes (ideas: server-owned bot pawns; or several PurrNet clients per process). I do not know which is valid.
- C6: An objective "in sync" comparison with FishNet: remote display delay and owner correction on the same netem profiles.

## Questions

1. Is this chunk order right? What is missing or wrong, and what are the pass/fail budgets per chunk (reuse qualification-profile.json where valid)?
2. For C5: which method gives a valid 100-player signal on 15 GB, and what does each method fail to measure? Is a ramp on one PC even meaningful for question B, and what must Astra be told about its limits?
3. In the PurrDiction source, where does cost grow with player count (per-tick frame packing to every client, visibility, replay, history)? Cite file:line. Which counters already exist (PredictionPerformanceTelemetry, CapsuleSmokeAgent.Sample) and which must be added?
4. For question A: is the owner's impression explainable by 60 Hz vs 30 Hz, ServerRelay delay vs ObserverView delay, or loopback? Which single metric would settle it fairly across both projects?
5. Any risk that the Linux port itself (clock, batchmode-client role, job workers) invalidates comparisons with the Windows history?

Put the development-log line in your answer (one line, at most 25 words).
