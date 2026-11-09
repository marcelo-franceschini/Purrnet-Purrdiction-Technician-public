# Changelog V0.2.0.1

Date: 2026-11-06. Baseline: V0.2.0 (UVCS changeset 5). Scope: the N01-N08 local controller-hardening checkpoint from [the implementation plan](plan.md).

This checkpoint strengthens server-controlled movement and establishes repeatable Windows client/dedicated-server verification. Public authentication, hosting operations, broader platform qualification, capacity budgets, and production rollout remain open. This is not a public-service security sign-off.

## Player-visible behavior

- WASD remains camera-relative: 5 m/s walk, Shift 6.5 m/s (+30%), Ctrl 10 m/s dash for 0.15 s with a 2 s start-to-start cooldown, and Space jump.
- Shift now also selects 6.5 m/s while airborne. Air steering remains immediate and releasing direction removes commanded horizontal motion; no acceleration/momentum system was added.
- Jump still wins a simultaneous eligible jump/dash request and cancels an active dash. Ground-only dash, jump buffering, coyote time, ceilings, steep-slope handling, and bounded downward attachment remain.
- Ordinary movement now expires after a bounded missing-input grace period instead of potentially continuing until transport timeout. Already admitted dash movement, gravity, collision, and cooldown progression retain their own rules.
- Diagnostic status distinguishes connecting/disconnected/denied states, resets old denial information on a retry, and labels its speed readout as XZ speed. Surface-path speed and XZ speed differ on slopes.
- Stairs still use continuous ramp collision. CharacterController step assistance remains disabled.

## Input, simulation, and replay safety

### Shared contract

Added `Assets/Game/Runtime/ControllerContract.cs`:

- Central immutable values for movement, capsule geometry, tick rate, input expiry, contact/snap/probe limits, slide speed, kill plane, and action-advance bounds.
- Release `0.2.0.1`, application protocol `2`, and content revision `controller-lab-2`.
- SHA-256 compatibility fingerprint from an ordered, culture-independent representation of the movement/physics/schema contract. It does not use runtime `GetHashCode()` and is not an authentication secret.
- Validation of actual capsule geometry, unit scale through ancestors, upright orientation, Player layer, and static-world support mask.

`CapsuleMotor` remains the thin PurrDiction adapter; `CapsuleSimulation` remains the single typed movement implementation. Position/rotation history still belongs to the package's `PredictedTransform`.

### Explicit sample presence and bounded fallback

`MoveInput` now includes `hasSample`. Locally produced samples set it even when the keyboard is idle or the application is unfocused; an absent/default framework sample leaves it false.

`MoveState` now records the last continuous movement/run intent and missing-sample duration. That data participates in rollback rather than living in process-local fields or depending on wall-clock time.

On a real sample, simulation stores sanitized continuous intent and resets the missing-input age. On absent samples it can repeat continuous intent for at most 0.10 s, with tick quantization, then supplies neutral ordinary movement. The timer and fallback settle to bounded stable values. Focus loss supplies an actual neutral sample immediately.

Framework missing-input copying is disabled on the Prediction Manager and closest-input extrapolation is disabled on the motor. This matters because the installed framework can otherwise copy old input into exact-tick history, bypassing the later distance-based repeat limit. No package-cache source was patched and no changing-per-tick heartbeat field was introduced.

### Action requests and numerical validation

- Jump/dash request counters are consumed only on actual samples. Default zero after `uint.MaxValue` no longer masquerades as a real wrapped action.
- Genuine unsigned wrap remains supported once; repeated/stale/excessively advanced counters remain rejected. A large legal advance still admits at most one action.
- Finite movement is normalized without overflowing its squared magnitude, including very large finite float components. Nonfinite movement still becomes zero.
- Ground contact, ordered dash/ordinary partial-tick sweeps, preserved action history/cooldown on fall recovery, and verified presentation resets are retained.

## Admission and compatibility

`LocalLabAuthenticator` now carries `LabAdmission` instead of a shared byte. It checks application protocol, movement/configuration fingerprint, content revision, and the actual transport peer's loopback address before player promotion.

It uses typed, bounded denial reasons: protocol, configuration, content, or local-only admission. The request envelope and denial enum are explicitly registered with PurrNet's code generator. Standalone negative tests exercise the serialization of those denial reasons. Denial state is cleared when a new authentication attempt starts; built-in denial kinds can also be displayed.

The project's ServerStrict rules now deny PurrNet package-version mismatches. This complements the application checks: the installed `NetworkManager.version` describes PurrNet's package version, so it cannot identify our movement release by itself.

These checks establish local admission and compatible builds. A matching fingerprint does not prove client honesty. The UDP listener is not restricted to a loopback bind by this change, and no public ticket issuer, account service, encrypted credential channel, or infrastructure-abuse protection was introduced.

## Configuration, lifecycle, and authoring

Added `Editor/ControllerContractValidator.cs` and a build preflight. They inspect the real prefab and scene for:

- Capsule dimensions, scale/orientation, skin/slope settings, zero step offset and move threshold, Player layer, and support mask.
- Required motor/input/view/pose components, collider-free assigned Graphics subtree, interpolation settings, and Character Controller Patch.
- Explicit compatible prediction policies on motor and pose, paired physics flags, late view ordering, and disabled framework input repetition.
- Predicted prefab registration with pooling disabled, configured spawner, disconnect cleanup, eight unobstructed authored spawn points, endpoint/capacity, authenticator assignment, and matching release label.
- Continuous ramp mesh collision and absence of colliders on visual stair treads.

Scene builder and upgrade tools now configure the new contract. Existing-scene migration refuses dirty or unrelated scene setups. Presentation repair preflights required fixtures/camera/material instead of silently skipping missing named fixtures. Scene/prefab/settings changes were made through Unity APIs with asset references preserved.

`CapsulePawnView.Release()` now resets recovery and camera bookkeeping as well as input/local ownership bindings. Ownership handoff, fall recovery, disconnect cleanup, and rejoin are checked against live peers. Pooling remains disabled and is not claimed qualified.

Dedicated-server startup disables camera objects and the diagnostic overlay, retains background ticking, and applies server frame policy. Missing required Player-layer configuration fails rather than silently accepting inconsistent collision policy.

## Regression and network tooling

`CapsuleMotorChecks` now validates the actual prefab before constructing a temporary controller, copies its actual settings, and uses guaranteed cleanup. Temporary objects live in a disposable additive scene sharing the authored collision world; this does not claim a separate isolated physics world. The original lab remains clean after verification.

The gate removes stale report files, emits setup/runtime exceptions as JUnit errors, throws on failures, and uses stable case names with expected/actual details. JUnit properties identify the release, contract fingerprint, and run time. The batch wrapper rejects missing, empty, stale, or failing results.

The suite expanded from 75 to **103 passing checks**, including mutation tests proving that invalid step offset, move threshold, scale, tilt, graphics, Character Controller Patch, and support mask are detected; missing-input expiry at 30/60/120 Hz; genuine/default counter wrap; air running; simultaneous requests; jump-buffer/coyote behavior; a partial dash tick; pose/state replay; compatibility; and very large finite intent.

Added `Editor/NetworkProbeScope.cs`. The original Editor records authoritative snapshots for a named request from the clone. Keyboard probes wait for a server baseline and compare authoritative action counts and final position rather than accepting predicted counters alone. Per-run JSON reports retain actual blackout duration and server evidence.

Probes reject overlapping runs within an Editor, abort if ownership switches to a different pawn, and restore transport settings, neutral input, window state where applicable, and subscriptions on completion or interruption. Jump/dash tests include a 2.4-second total packet blackout; the movement test checks authoritative expiry and stationarity while releases are lost. Existing camera-right/crest checks now require server agreement. The crest probe stops at its target before comparing authoritative and predicted positions, allowing the server to settle instead of comparing a moving predicted head with an older verified pose.

Added `AgentTools/NetworkRecoveryProbe.cs`, an Editor-evaluation snippet that walks/runs off the map using ordinary keyboard input and verifies recovery, retained action history, server agreement, and a settled camera. No runtime teleport or movement-test RPC was added.

## Builds and automation

Added `Editor/ControllerBuild.cs`:

- Explicit Windows x64 Mono client and dedicated-server build entry points.
- Contract/scene validation, saved-scene/prefab-stage guards, and a clear missing-server-module prerequisite.
- Per-build smoke-test defines rather than permanent project defines.
- Release/configuration/source digest, engine version, build kind, timestamps, result, and artifact metadata.
- Restoration of the previous Editor standalone subtarget after builds, so building a server does not leave the working Editor in server mode.
- A separate-workspace `RunBatch` entry for regression checks, both smoke builds, and a release client.

Added `Runtime/CapsuleSmokeAgent.cs`, compiled only with `CAPSULE_SMOKE_TESTS`. It supplies ordinary owner input through the normal input path and emits read-only peer snapshots for the process coordinator. It has no trusted-position bypass. Test clients explicitly select their client role because the installed PurrNet otherwise treats a batch-mode ordinary player as a server. Test sessions use isolated ports.

Added PowerShell runners:

- `Scripts/CI/Invoke-ControllerVerification.ps1`: batch compile/check/build, fresh JUnit validation, then standalone integration.
- `Scripts/CI/Invoke-StandaloneSmoke.ps1`: dedicated server plus two clients, unique owners, measured walk/run/dash displacement, one jump/dash each, grounding and peer-position agreement, three explicit compatibility rejections, disconnect cleanup, and a fresh join. It collects errors, enforces timeouts, and closes only the processes it started.

PurrNet logs an intentional authentication denial as Error. The smoke harness recognizes only that exact message during a coordinator-declared negative test, records it separately, and verifies the expected denial code and unchanged admitted population. Other errors/exceptions remain failures.

Windows Dedicated Server Build Support was installed for Unity 6000.6.8f1. No Unity/PurrNet/PurrDiction package version was upgraded. Unity's application label is now `0.2.0.1`; explicit Mono backend settings are retained for the verified Windows targets.

The first player builds also serialized Unity/Input System/URP settings that had not previously been materialized: the preloaded `Assets/InputSystem_Actions.inputactions` project-actions reference, populated URP runtime settings lists, updated shader-variant prefilter data in `PC_RPAsset`, graphics-state/warm-up serialization defaults in `GraphicsSettings`, and Unity-generated `ApplicationConstants.json` project identity metadata. These build-generated settings are retained with the validated project. They are not a new manually tuned rendering feature or a credential. An unrelated automatic Editor cloud-enable toggle was restored to its baseline disabled value before publication.

## Validation evidence

The final validation record is [Documentation/Validation.md](../../../Validation.md). Generated reports, logs, and executables remain excluded from source control; summarized evidence and these instructions are versioned.

| Evidence | Result |
| --- | --- |
| Actual-project regression suite | 103/103 passed; original lab stayed clean |
| Separate source-workspace pipeline | Passed compile/check/build/standalone stages; generated import/build caches were reused on corrective reruns |
| Windows dedicated server + two standalone clients | Passed ownership, displacement, jump/dash, landing and final peer-state checks |
| Same-package incompatible application builds | Protocol/configuration/content denial cases all passed with no player/pawn promotion |
| Disconnect and fresh standalone join | Passed cleanup and fresh owned-pawn checks |
| Ordinary release client | Built successfully; assembly inspection found `CapsuleMotor` and no `CapsuleSmokeAgent` |
| ParrelSync packet blackouts | Jump, dash, and bounded movement passed with authoritative evidence |
| Keyboard-driven fall recovery | Passed retained action history, restored position, server agreement and camera settling |
| Ownership binding | Server handoff changed host/clone local pawn bindings; original ownership restored afterward |
| Independent 40-degree crest traversal | Passed at `(0.000, 3.904, 8.416)` with stopped authoritative pose agreement |
| ParrelSync same-process rejoin | Local binding cleared while stopped; rejoin produced one fresh owned pawn with reset action counters and no duplicate active pawn |

Final verified executable source digest: `3ea6200e1b6de870e15fb6f4bd5a0fedc66cbfcffe0aeb74d1432f3fb3d17c04`.

`ControllerBuild.SourceDigest()` covers `Assets/Game` including metadata, package manifest/lockfile, and the selected project/tag/editor-version settings listed in that function. It is a controller-source provenance check, not a hash of every renderer dependency or a signed executable attestation.

Application contract fingerprint: `ba30f2ac75477a9850ea3c0c17509fb8489c2f6f34f5a5e9bb9e8ef6067aa489`.

Primary local artifacts: `TestResults/motor-checks.*`, `TestResults/NetworkProbes/`, `TestResults/network-recovery.txt`, and `TestResults/VerificationV0.2.0.1/`. Build manifests identify their original artifact locations. Do not substitute the earlier V0.2.0 idle-kernel microbenchmark for a new whole-game performance result.

Validated binaries are also copied into this project's ignored `Build/V0.2.0.1/{smoke/client,smoke/server,release/client}` directories. Copied game-assembly hashes match the tested originals. Earlier generated binaries were moved to a superseded directory under `Build` so they are not mistaken for the final checkpoint.

## Reproduce the checks

In a separate source workspace with this Editor and Windows server module installed:

```powershell
.\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath 'C:\path\to\verification-workspace'
```

To rerun integration on matching smoke artifacts already built in a workspace:

```powershell
.\Scripts\CI\Invoke-StandaloneSmoke.ps1 -ProjectPath 'C:\path\to\workspace'
```

For ParrelSync, open ControllerLab in both Editors, start the original host before the clone, and run the Editor-only `NetworkActionProbe` / `NetworkInputProbe` methods through CLI evaluation. Do not change ownership or focus another Editor during an active keyboard probe. If Unity shows an external-scene-change dialog after an authoring migration, reload the saved scene before continuing; do not save shared assets from the clone.

## Remaining production work

P01-P06 in the plan remain open: trusted deployment/operations, public identity and admission proof, transport/credential protection and abuse testing, sustained network/load/soak budgets, shipped-map/input polish, hosted release automation/telemetry and rollout. Linux, IL2CPP/AOT, other platforms, pool reuse, moving platforms, prop pushing, combat, and player blocking are not qualified by these Windows/Mono results.

Review the final pending files and UVCS changeset comment for the publication record. This document describes implemented behavior; the versioned plan tracks later production work.
