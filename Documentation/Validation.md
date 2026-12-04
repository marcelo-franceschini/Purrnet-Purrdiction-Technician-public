# Validation record

## V0.2.0.2: raw predicted combat — 2026-11-07

Fresh original and separate-workspace custom gates passed **103 movement + 101 combat checks**, with **14** additional geometry/trace checks. Four matching Windows x64 Mono smoke/release client/server artifacts were built. Final original digest matches their manifests; actual scene/prefab/catalogue validation passed and the original scene was clean.

Independent-process runs passed all seven skills through normal owner input, exact compatibility rejections, disconnect/rejoin, three 600-second diagnostics-off/on/impaired profiles, short 50/1 and 200/30/5 configured simulator probes, and an eight-client 120-second exercise. Capacity included actual player hits and death/respawn. Observed RTT differs from simulator flags; the configured100 profile measured about233ms mean RTT.

ParrelSync evidence includes seven skills, ≥2.4s channel outage cancellation, authoritative state/pose correction, native projectile/area deletion and restoration, moving target stun/slow, historical ray during unrelated fresh-actor churn, and distinct server/predicted records with client-only cover. A third independent client saw existing Bolt/Area instances through source death/respawn and cleanup. That isolated lifecycle fixture extended transient duration explicitly to span process startup; it does not replace ordinary timing tests.

Final release inspection found gameplay present and smoke/phase/combat diagnostic types plus runtime Unity.Pipeline.dll absent. D3D11 basic release input and mixed diagnostic-server/ordinary-client behavior were captured and reviewed. A preceding DX12 presentation/focus failure remains failed evidence. Incidental startup Shield input means the release screenshots do not prove controlled exactly-once behavior; independent-process skill assertions do. Unused URP postprocessing shader startup warnings remain.

Managed stabilized-window growth was below0.10MiB. Server prediction-work p99 was1.65–2.48ms, with shared-PC maximum samples101–154ms. No hitch-free deadline, whole-process/WAN SLO or public-service security approval is implied. Diagnostics deliberately evict/drop bounded samples under sustained load; gameplay query/effect overflow remained0.

The [full qualification record](Combat-QualificationV0.2.0.2.md) names runs, exact identities, measurement protocol, failed attempts, limitations and coverage. [Versioned evidence](Evidence/V0.2.0.2/README.md) retains raw reports, manifests, screenshots and artifact hashes even though Build/TestResults remain ignored. UVCS history is the source of truth for publication. Earlier records below describe earlier versions, not the latest qualification scope.

## V0.2.0.1: bounded input and Windows build qualification

Final project and isolated-workspace suites both passed **103/103** checks. The suite validates the actual prefab, proves invalid configuration is detected, tests real/default counter wrap, measures missing-input expiry at 30/60/120 Hz, checks airborne running, jump/coyote/buffer behavior, partial-tick dash, pose/state replay, and application compatibility. Temporary objects are contained in an additive scene sharing the authored collision world; cleanup leaves the original lab clean. This is a custom batch/JUnit regression gate, not an attributed Unity Test Runner suite.

`Scripts/CI/Invoke-ControllerVerification.ps1` completed successfully in a separate source-only workspace: fresh compilation/check reports, Windows x64 Mono client and actual dedicated-server smoke artifacts, a release client, then automated independent-process integration. The workspace's Library was initially generated from source and reused on corrective reruns; this does not claim an uncached final run or a hosted CI service.

The standalone run passed unique two-client ownership, ordinary walk/run/dash displacement, one jump/dash per client, grounding, and matching client/server positions within 0.05 m. Protocol/configuration/content mismatches were each denied with the exact expected typed reason, no player/pawn, and unchanged admitted population. Disconnect removed the old pawn and a fresh client joined correctly. Intentional negative-test authentication errors were classified only during their declared phase; other runtime errors/exceptions fail the run. All test processes were cleaned up.

Final artifact source digest: `3ea6200e1b6de870e15fb6f4bd5a0fedc66cbfcffe0aeb74d1432f3fb3d17c04`. Contract fingerprint: `ba30f2ac75477a9850ea3c0c17509fb8489c2f6f34f5a5e9bb9e8ef6067aa489`. Build manifests and `TestResults/VerificationV0.2.0.1/` hold the local evidence. Final standalone report: `FinalStandalone/result.json`, UTC `2026-11-06T22:54:41.9730232Z`, test port 52011. The isolated build workspace is `C:\Users\PC\Documents\agents\PurrnetVerification\V0.2.0.1-4b74a40a`.

Release assembly metadata inspection found `CapsuleGame.CapsuleMotor` and no `CapsuleGame.CapsuleSmokeAgent`. Standalone gameplay integration used Development Mono smoke artifacts. The ordinary release client was built and inspected; full release-mode playthroughs and IL2CPP/AOT qualification are not implied.

ParrelSync jump/dash blackout tests each admitted one action, and the movement-outage test confirmed authoritative missing-input expiry/stationarity. Each used an actual 2.4-second-or-longer total packet blackout and compared server/client counts and settled position. Named JSON reports with measured durations and server snapshots are in `TestResults/NetworkProbes/`.

Keyboard-driven movement off the map returned the same pawn to `(-1.500, 0.040, -6.000)`, incremented recovery to 1, preserved action counts, agreed with the server, and settled the camera. The final independent crest test reached `(0.000, 3.904, 8.416)` grounded; the probe releases movement before requiring authoritative agreement. Earlier focus-interrupted/mixed-ownership diagnostic runs failed and are not accepted as crest evidence. An unfocused application intentionally supplies neutral input.

The authoritative ownership handoff changed host Local root 3 to 4 and clone Local root 4 to 3; restoring ownership restored the host Local root to 3. A subsequent clone disconnect left one active host pawn and cleared clone Local. Same-process clone rejoin reused player 002, created a fresh pawn at `(1.500, 0.040, -6.000)`, reset action counters, and left exactly two active correctly owned pawns. See `TestResults/ownership-handoff.txt` and `network-recovery.txt`.

Both Editors are left connected for manual testing. The clone's pending external-scene-change and ParrelSync save-blocked dialogs were dismissed by reloading the saved original scene and restarting the clone; no clone asset save was used as an authoring path.

Qualification is Windows x64/Mono, the static ControllerLab, and the tested peer counts. No new whole-game performance/bandwidth result, eight-player capacity result, public-authentication proof, cross-platform result, or production rollout is claimed. See the [changelog](History/Releases/V0.2.0.1/changelog.md) and [remaining gates](History/Releases/V0.2.0.1/plan.md).

## v0.2.0: hardening pass

**75/75 behavioral checks passed.** The harness creates a temporary CharacterController using the prefab's geometry and calls the same typed `CapsuleSimulation.Step` used by PurrDiction. It uses the authored lab collision world, not an isolated physics scene. It refuses Play Mode, throws on failure, destroys the temporary controller, and writes `TestResults/motor-checks.txt` plus JUnit `motor-checks.xml`. The failure gate itself is checked.

Coverage includes the earlier controls/collision/camera cases, proximity versus actual contact, reused jump/dash requests, consumed ineligible dash requests, sequence wrap/stale/large advances, fall recovery preserving cooldown/history, and loopback admission predicates. Twenty-four measured slope-speed cases cover 25/40 degrees, uphill/downhill, walk/run, and 30/60/120 Hz. Surface speeds were 5.000 and 6.500 units/s. Crest tests target actual landing positions rather than a fixed number of ticks, because corrected slope speed changes arrival time.

Both Editors connected with two correctly owned players after the component/authentication migration. Clone keyboard input used the ordinary predicted owner-upload path. A single jump and a single dash each produced exactly one activation during separate 2.4-second, 100% transport packet blackouts. The server also reported one activation of each on the clone-owned pawn. The lost release did not retrigger after landing or after the two-second dash cooldown. The test restores transport settings. This is a focused action-replay integration check, not comprehensive loss/jitter or hostile-packet testing.

The clone then traversed the 40-degree ramp crest using real keyboard input, from (-1.500, 0.040, -4.500) to (0.000, 3.904, 8.416). Host and clone reported that same grounded final position, with matching action counters. Both Editors remain connected for manual testing.

The shader compiled with zero diagnostics after its screen-space shadow-coordinate correction. An idle Edit Mode kernel microbenchmark measured 10,000 ticks in 37.38 ms (3.74 microseconds/tick), with zero managed bytes on the measured thread after warm-up. That timing excludes packing/transport, prediction storage/replay, other threads, graphics, and player-build behavior. No whole-game CPU, memory, bandwidth, or capacity budget is established.

For an automated gate in a separate clean CI workspace, run `unity run <project-path> -- -executeMethod CapsuleMotorChecks.RunBatch`. The entry opens the lab and throws on regression failure; publish `TestResults/motor-checks.xml` as JUnit. This is a custom batch regression entry, not an attributed Unity Test Runner suite. A hosted CI pipeline is not configured.

## v0.1.2: camera-relative movement

The diagonal camera previously changed presentation while keys stayed aligned to world XZ. Map keys into the camera's planar basis during input collection; the existing authoritative simulation still consumes bounded world-space intent. The expanded suite passes **37/37** checks, including each cardinal key at headings 0/45/90/180 degrees and diagonal normalization.

Real ParrelSync keyboard input along camera-right moved 3.999 units, with 0.000 measured sideways error. The client moved from (-1.500, 0.040, -6.000) to (1.328, 0.040, -8.828). Server and client both reported that grounded final position. No camera is read during replay/server simulation, and the network input payload size is unchanged.

## v0.1.1: crest, grid, and camera correction

Added tests that continue across the crest into the landing. Before the correction, all three crest tests failed despite the original 17 checks passing: the 25-degree ramp stopped at z=5.48, the 40-degree ramp at z=7.13, and the stair ramp at z=2.37. The original checks had ended before the problematic joins.

The ramp and landing were separate overlapping boxes with an internal vertical collision face at the join. Replacing each with one closed continuous ramp/landing mesh, with no internal riser, corrected all three failures without changing motor speeds, slope limits, or stepOffset. **20/20 behavioral checks now pass**: the respective crest checks reach z=7.64, z=8.26, and z=4.53 while grounded.

Removed 38 grid-strip cubes. Their coplanar intersections and subpixel-width geometry were susceptible to depth conflict, shadow artifacts, and aliasing. The grid is now a single floor material with derivative-based antialiasing, with no extra grid renderers/colliders. The final shader compiles without diagnostics and its appearance was inspected in a 1280×720 camera capture.

Changed the camera to a 45-degree heading, 45-degree elevation, 35-degree field of view, and a 24-unit follow distance. Follow runs after the predicted visual update; camera state does not affect simulation. Screenshots are local TestResults artifacts.

Real keyboard input in the ParrelSync clone traversed the 40-degree crest from (-1.500, 0.040, -6.000) to (0.000, 3.862, 8.480). Both server and clone then reported the same grounded final position. Two-player ownership and host/client roles remained correct.

## Motor behavior: 17/17 passed

Executed in the authored world through the actual motor's simulation method using an Editor-only harness at 60 Hz. These tests validate mechanics, not network transport or cross-platform determinism.

| Check | Observed result |
| --- | --- |
| NaN/infinity input | Replaced with zero |
| Excess input magnitude | Clamped to 1 |
| Walk for one second | 5.000 units |
| Run for one second | 6.500 units |
| Diagonal walk | 5.000 units, no diagonal boost |
| Unobstructed dash | 1.500 units |
| Dash spam before two seconds | Rejected while cooldown active |
| Jump apex | 1.199 units above start |
| Landing | Grounded at capsule clearance |
| Dash into thin wall | Stopped before wall |
| 25-degree ramp | Climbed |
| 40-degree ramp | Climbed |
| Ramp descent | Returned grounded to floor |
| 60-degree slope | Uphill movement blocked |
| Ramp-backed visual stairs | Climbed |
| Ceiling | Upward motion stopped; landed |
| Stair assistance | CharacterController stepOffset is zero |

Output: `TestResults/motor-checks.txt`. Screenshots and later network output are in TestResults as local artifacts.

## Initial multiplayer observations

The original Editor started a host; the ParrelSync clone connected as a client. Both reported two players and the same two capsule positions. Host local owner was 001; clone local owner was 002. Remote copies were not locally owned. Both capsules settled at the floor.

Final live keyboard probes used the actual Input System keyboard device and ordinary owner input upload, not direct position changes. The clone moved player 002 by 3.917 units. Server and clone both settled at (5.417, 0.040, -6.000). Host keyboard movement then moved player 001 by 4.000 units; the clone saw (-0.500, 0.040, -6.000). The other pawn was unaffected in each test. Both probes passed.

The clone was disconnected and rejoined while the host stayed running. The server removed its old pawn and created one fresh owned pawn on rejoin. No duplicate active pawn remained. Both Editors are left in Play Mode for manual testing; stop clone then host before changing scripts.

The clone's first import raised an exception from UnityEditor.Search.SearchDatabase during startup, outside controller code. Its details were inspected before clearing the Console for a fresh runtime pass. Prediction also logged input-starvation corrections during Editor stalls. Those corrections are recorded as an observation, not represented as a completed latency/loss performance test.

## Remaining production validation

V0.2.0.1 completed Windows Mono dedicated-server/two-client integration, selected jump-buffer/coyote cases, and a partial-tick dash regression as recorded above. Broader sustained latency/jitter/loss and malicious packet tests, reconnect under loss, pooled reuse if enabled, other platforms/backends, full release-mode gameplay qualification, long-duration slope/seam stress, larger player counts, and whole-system CPU/bandwidth/correction budgets remain future work. Complete timer-boundary matrices and dash transitions at multiple rates still need coverage before production sign-off. Historical version sections describe their respective checkpoints, not the current input format. The [user manual](History/Releases/V0.2.0.1/UserManual.md) explains how to interpret and rerun the evidence.

## V0.2.0.3 equipment/HUD/shared-spawn qualification

See [current qualification](Training-QualificationV0.2.0.3.md) for final identities, run directories and measured scope. Current gates add43 equipment/order/cancellation/gesture/contact checks to103 movement/101 combat and14 geometry/trace. Old101 fixtures explicitly arrange equipment to isolate mechanics; new43 exercise equipment validation. Real UI events and independent server observations cover selection without fire, drag/help/focus/hold capture and all seven skills. Shared-spawn integration retains distinct owners and compatibility/lifecycle checks.

Rendered layouts were inspected at1280x720,1920x1080 and800x450. HUD observation scopes manual Refresh costs separately from layout/draw and calibrates the allocation counter; unsupported counters are not reported as zero allocation. Long runs and release review are described only by their actual qualification outcomes. Earlier V0.2.0.2 results above remain historical; its PvP/death load does not describe the new no-PvP training policy.
## V0.2.0.4 passive shield and dummy numbers

103 movement +101 combat +41 equipment/gesture +31 shield cases pass in original/isolated workspaces. Connected actual player damage demonstrates absorption,health overflow,delay restart and6/s refill,with clone/HUD observations. Full input probe passes inertRMB. Verified dark-red15 and24 pooled labels captured above a damaged dummy. Four matching final Mono artifacts pass independent admission/lifecycle/six attacks at baseline and configured100/20/3,plus ordinary/mixed D3D11 presentation/assembly review. No new600s/capacity or production certification implied. Exact scope,failed attempts,archive and source identity are in Shield-QualificationV0.2.0.4.md.
## Linux backend measurement: Mono and IL2CPP (4 December 2026)

Host: Unity 6000.6.8f1 with the Linux IL2CPP module (`linux-il2cpp`, installed through Unity Hub). The bundled LLVM 15.0.6 toolchain needs `libncurses.so.6` and `libxml2.so.2`, which this host does not provide. They were supplied to the Unity process only, through `LD_LIBRARY_PATH` pointing at a scratch directory with symlinks to `libncursesw.so.6` and `libxml2.so.16`. Nothing was installed system-wide.

`BackendMeasurement.RunBatch` with its default plan, output in `TestResults/backend-measure/20261204185652/summary.txt`:

| Build | Stripping | Result | Wall time | Output bytes | Files |
| --- | --- | --- | --- | --- | --- |
| client, Mono2x | Disabled | Succeeded, 0 errors | 25.6 s | 114,186,756 | 212 |
| client, IL2CPP | Minimal | Succeeded, 0 errors | 265.7 s | 2,357,076,151 | 1059 |
| server, Mono2x | Disabled | Succeeded, 0 errors | 29.8 s | 104,884,775 | 209 |
| server, IL2CPP | Minimal | Succeeded, 0 errors | 167.3 s | 2,343,523,629 | 1055 |

The restore check printed `restored: ... matches original: True` (Mono2x, Disabled, subtarget Player).

Caveats:

- The IL2CPP builds ran at Minimal stripping and the Mono builds at Disabled, as the tool printed. The times and sizes are therefore not a like-for-like comparison of backends.
- The sizes are whole output folders. They include the IL2CPP backup folder, so the shipped player size is not separated here.
- The run rewrote `ProjectSettings/ProjectSettings.asset` and `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`. Both were reverted to the committed version after the run.
- A minimal IL2CPP probe in a scratch project built `GameAssembly.so` (15.5 MB), and its player and libraries resolved on the host.
