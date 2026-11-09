# Planned changes for V0.2.0.1

Research date: 2026-11-06. Execution status: N01-N08 implemented and verified for the Windows x64/Mono local-controller checkpoint. Public production work P01-P06 remains open. See section 13 and [the changelog](changelog.md).

This is the working plan for hardening our minimal, server-authoritative, predicted capsule controller. It also records the remaining work needed before a public production release. Completing a source-control checkpoint does not by itself satisfy those release gates.

## 1. Version, scope, and how to maintain this file

- Verified baseline: Unity Version Control changeset **5**, branch `/main`, release **v0.2.0**.
- Four-part naming convention requested for this plan: interpret that baseline as `0.2.0.0`; the next revision is **V0.2.0.1**. The fourth component is our project revision convention, not a PurrNet version or a claim of strict Semantic Versioning.
- File location: project root, inside the existing UVCS workspace, rather than only in the parent study folder.
- **Next-checkpoint scope:** tasks N01-N08 below. These establish trustworthy configuration/tests, explicit movement behavior, bounded missing-input handling, application compatibility, and a reproducible local standalone/server smoke test.
- **Public-production scope:** additionally complete P01-P06 and the final release gates. Those tasks remain visible here until assigned to later checkpoint versions. No later version numbers are reserved yet.
- Status values: `planned`, `in progress`, `blocked by decision`, `verified`, `deferred with reason`. Only mark `verified` with an evidence path, tested configuration, and changeset/build reference.
- Preserve task IDs when editing. Add an implementation note and evidence under the existing task instead of replacing the research with an unsupported completion claim.
- The act of writing this plan does not upgrade packages, change gameplay, create a public service, or publish a new executable release.

Suggested task record:

```text
ID: N04
Status: planned
Depends on: N01, N02, N03
Changed files: ...
Decision / deviation: ...
Verification command or procedure: ...
Evidence artifact and build/configuration: ...
UVCS changeset: ...
Remaining limitations: ...
```

## 2. Research boundaries and strength of evidence

**Online research used only pages below `https://purrnet.dev/docs`.** External tutorials, linked repositories, hosting-provider sites, and third-party security material were not used. Installed project/package source was inspected locally to verify the APIs and behavior actually available here.

Evidence labels used throughout:

| Label | Meaning |
| --- | --- |
| Documented | Supported by a linked PurrNet documentation page in section 12. |
| Observed | Read from the current project, installed package source, live Editor settings, or an explicitly described local check. |
| Proposed | Our engineering choice, acceptance target, or suggested implementation. It is not a package guarantee. |
| Decision required | A game/product/deployment choice not established by the available evidence. |

The site's default/latest documentation was used. Some pages contain package-version branches and warn that release lists can be incomplete. Prefer the installed source when a snippet and the installed implementation differ. The docs do not establish a complete account-provider, cryptography, infrastructure-abuse, or hosted-CI implementation; those subjects remain separate verification work. An unavailable page or an unsuccessful guessed URL was not treated as evidence.

## 3. Baseline inventory and newly confirmed gaps

### Installed baseline

| Item | Observed value |
| --- | --- |
| Unity | `6000.6.8f1` |
| PurrNet | `1.25.0`; lockfile revision `ac449b34c66371911d438db56f8b1bd2a1ecd169` |
| PurrDiction | `1.4.1`; lockfile revision `6b12714dc71beb2a87e7b752f17e728019b3610c` |
| ParrelSync | Previously recorded installed baseline `1.5.3`; clone remains a development tool |
| Input System / URP | `1.20.1` / `17.6.0` |
| Main scene / prefab | `Assets/Game/Scenes/ControllerLab.unity` / `Assets/Game/Prefabs/PlayerCapsule.prefab` |
| Network simulation rate | 60 Hz |
| Capsule contract today | Height 2 m, radius 0.4 m, center `(0,1,0)`, skin width 0.04 m, slope limit 45 degrees, `stepOffset = 0`, `minMoveDistance = 0`, unit root scale |
| Presentation | Perspective ARPG camera, 45-degree elevation/heading, 35-degree FOV; collider-free Graphics subtree |
| Session | Host plus one ParrelSync client tested; local UDP admission, eight connection slots |
| Unity application version | Still `0.1.0`, although the latest project checkpoint is v0.2.0 |

The manifest currently uses Git `#release` coordinates, and `packages-lock.json` records exact resolved revisions. Do not describe a clean import without the lockfile as reproducible, or describe the manifest alone as immutable.

### Existing evidence and its limits

- Latest recorded behavioral result: **75/75 checks**. Several cases are parameter variations, and the harness has configuration-test weaknesses below. This count is not proof of comprehensive production coverage.
- Previous live tests: correct two-player ownership, matching final positions, 40-degree crest traversal, and one jump/dash activation each across separate 2.4-second packet blackouts.
- Previous kernel measurement: 10,000 idle Edit Mode steps, 37.38 ms total, 3.74 microseconds/step, zero managed bytes on the measured thread. It excludes transport, packing, history, replay, rendering, other threads, moving workloads, and player builds.
- This research pass did not rerun the complete suite or build executables. It performed read-only inspection and the isolated action-admission check described next.

### Confirmed findings that affect the plan

| ID | Finding | Evidence | Consequence |
| --- | --- | --- | --- |
| F01 | The harness forces `stepOffset` and `minMoveDistance` to zero before checking behavior. | `CapsuleMotorChecks.Run`, setup and no-stair assertion | An incorrect actual prefab can escape detection. |
| F02 | Temporary-object creation/setup starts before the harness's cleanup `try/finally`; the harness also assumes the authored world is present. | `CapsuleMotorChecks.Run` | Setup exceptions can leave objects; wrong-scene failures can be misleading. |
| F03 | Run intent affects speed only while grounded; airborne horizontal intent immediately uses walk speed. | `CapsuleSimulation.Step`, ordinary movement calculation | Running jumps have a speed discontinuity; expected air behavior must be specified. |
| F04 | The support geometry assumes an upright capsule with unit effective scale; only the center is transformed fully. | `CapsuleSimulation.Probe` | Scaling/tilting a prefab or ancestor can invalidate support calculations. |
| F05 | Missing uploads can be copied into exact-tick history as the last input. | Installed `PredictedIdentityWithInput.PrepareInput`, especially lines 196-205 | Changing only the identity's repeat factor or `ModifyExtrapolatedInput` does not establish a server input-expiry bound. |
| F06 | A default sequence of zero is accepted after consumed sequence `uint.MaxValue`. | Isolated call to `ConsumeAction(default(MoveInput).jumpSequence, ref consumed)` returned `true` and changed consumed to zero | A missing/default sample must be distinguishable from a genuine wrapped request. This check did not demonstrate an ordinary-session exploit. |
| F07 | `NetworkManager.version` is the PurrNet package version, not our game version; the current mismatch policy is `Warning`. | Live values: `v1.25.0`, `Warning`; installed `NetworkManager`, `PurrMetadata`, `BakePurrVersion` | Two incompatible game builds sharing PurrNet can pass the built-in check. Updating `PlayerSettings.bundleVersion` alone does not fix this. |
| F08 | Local admission checks peer loopback IP and byte `1`; it provides no public identity proof. | `LocalLabAuthenticator`; installed UDP listener starts by port without a loopback bind argument | Loopback player admission is not socket binding, account authentication, or pre-authentication traffic protection. |
| F09 | Release builds, dedicated-server operation, actual AOT/stripping behavior, CI, capacity, and sustained adverse networking have no completed sign-off. | Current validation record and project layout | These require new evidence, not extrapolation from Editor tests. |

## 4. Architecture to retain

Keep the existing small design unless a measured defect requires a change:

| Responsibility | Existing owner | Production rule |
| --- | --- | --- |
| Connections, admission, ownership, ordinary networking | PurrNet `NetworkManager`, transport, authenticator, rules | Authenticate and enforce connection/ownership boundaries. |
| Tick history, prediction, verified state, rollback/replay | PurrDiction `PredictionManager` | Let the manager own the simulation timeline and physics advancement. |
| Input/state integration | `CapsuleMotor` | Remain a thin predicted identity with authoritative validation. |
| Local hardware and camera-relative intent | `CapsuleInputReader` | Collect intent only; never supply trusted speed, position, time, or support. |
| Movement rules and collision | `CapsuleSimulation` | One typed implementation used by prediction, the server, and behavioral tests. |
| Position/rotation rollback | Package `PredictedTransform` | Retain Character Controller Patch and the separate Graphics reference. |
| Ownership visuals, local binding, recovery view | `CapsulePawnView` | Keep effects out of replayable simulation. |
| Camera / diagnostics / session policy | `IsometricCamera`, `SessionOverlay`, `LabSessionBootstrap` | No gameplay dependency on graphics, focus, HUD, or a local player existing on the server. |
| Player lifetime | Package `PredictedPlayerSpawner` and predicted roster | Keep one spawn path; test admission/readiness/disconnect behavior. |

Use **PurrNet plus PurrDiction** for this controller. `PredictedIfOwned` remains appropriate for our locally responsive pawn and remote verified copies. It changes the client's timeline; the server still simulates all pawns. See [prediction policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies).

Do not add a second `NetworkTransform` to synchronize the same collision root. Do not move predicted physics into `FixedUpdate`, trust client transforms, or put replay-sensitive timers in ordinary private fields. These constraints follow the documented [setup](https://purrnet.dev/docs/client-side-prediction/installation), [state model](https://purrnet.dev/docs/client-side-prediction/state-handling), and [transform role](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-transform).

## 5. Movement decisions to record before implementation

These are proposed defaults for review, not changes already applied. Keep confirmed controls and numbers unless the user changes them.

| Decision | Proposed specification | Status |
| --- | --- | --- |
| D01: core controls | WASD camera-relative movement; 5 m/s walk; Shift 6.5 m/s; Ctrl dash 10 m/s for 0.15 s; 2 s cooldown from accepted start; Space jump. Dash means twice walk speed, not twice running speed. | Preserve existing contract |
| D02: air control | Keep immediate arcade directional steering; honor held Shift in the air at 6.5 m/s. Releasing movement stops commanded horizontal motion. No new acceleration/momentum subsystem. This removes the earlier run-jump speed drop. | Implemented V0.2.0.1 |
| D03: jump/dash priority | Jump wins on simultaneous eligible requests and cancels a dash. Dash requires actual walkable contact, has locked direction, ends on loss of ground, and is not buffered through its cooldown. | Preserve and test |
| D04: forgiveness | Jump buffer 0.10 s; coyote time 0.10 s; jump detachment 0.12 s. Specify timer boundary behavior to within one tick. | Preserve and test |
| D05: slopes | Constant surface-path speed on walkable slopes; do not confuse this with constant horizontal map speed. Above the configured limit, block uphill intent and use bounded, tested sliding. | Preserve and test |
| D06: stairs | No stair solver; `stepOffset = 0`; authored stairs have continuous ramp collision. Validate geometry rather than adding step heuristics. | Required |
| D07: missing input | Permit at most 0.10 s of repeated continuous movement, then neutral movement/run. Continue gravity, collision, cooldowns, and an already admitted dash according to their normal rules. Never invent a new action from fallback input. | Implemented, with documented tick quantization |
| D08: recovery | Preserve action/cooldown history; select a valid server-approved recovery location. Keep a fixed map kill plane initially, but validate it against the supported map. | Preserve and strengthen |
| D09: supported interactions | Static map collision; no player blocking, moving platforms, dynamic prop pushing, crouching, or combat. | Initial scope boundary |
| D10: reference deployment | Windows client and a headless local server first; eight concurrent players as the initial measured target. Select Linux/server hardware and other platforms explicitly before claiming support. | Proposed validation scope |

Global movement configuration must be identical for peers. Keep a small immutable compiled profile initially, consolidate scattered simulation literals, and include that profile in compatibility checks. A configurable asset is only needed if multiple profiles are actually required; runtime changes would need an authoritative/predicted transition. Avoid adding a general state machine or timer framework solely for appearances.

## 6. Next checkpoint: V0.2.0.1 work packages

### N01 — Freeze the movement and compatibility contract

Status: verified for this checkpoint; see section 13. Dependencies: D01-D10 recorded.

**Files:** `CapsuleMotor.cs`, `CapsuleSimulation.cs`, README, `Documentation/Security.md`; optionally one small new `Runtime/ControllerContract.cs` containing shared immutable values and protocol identity.

**Changes:** centralize gravity, speeds, timer windows, snap limits, slide intent, kill plane, and action-advance bound. Apply D02 only as an explicit recorded behavior change. Define which fields belong to INPUT, movement STATE, `PredictedTransform`, and presentation. Keep mutable simulation data restorable. A configuration fingerprint must use canonical ordered values and an explicit schema revision, not runtime `GetHashCode()`.

**Acceptance:** ordinary movement, air movement, jump/dash conflicts, and timer boundaries have precise tests; no camera, wall clock, or process-local reference changes replay outcomes. Record allowed numerical tolerances and tick-rate scope. [Best practices](https://purrnet.dev/docs/client-side-prediction/best-practices)

### N02 — Make the existing regression gate trustworthy

Status: verified for this checkpoint; see section 13. Dependencies: N01 for changed behavior expectations.

**Files:** `Editor/CapsuleMotorChecks.cs`; new focused test fixtures under `Assets/Game/Tests/` only when useful; corresponding assembly definitions if adopting Unity Test Runner.

**Changes:**

1. Validate the real prefab before constructing a test capsule: required components, collision geometry, `stepOffset`, `minMoveDistance`, world mask, graphics/colliders, and prediction settings.
2. Copy actual controller settings into the test object; never force a value and then use it as evidence about the prefab.
3. Move creation and all fallible setup inside guaranteed cleanup. Detect missing prefab/controller/scene fixtures with clear errors.
4. Separate configuration checks, isolated simulation fixtures, and authored-map acceptance tests. Use an additive/local physics fixture only with queries explicitly routed to the intended physics world; the current static `Physics.SphereCast` cannot silently be assumed to query an isolated scene.
5. Use stable test names/IDs, structured expected/actual data, and a fresh report per run. Emit setup exceptions as failed/error results and make missing/empty/stale reports fail the external gate.
6. Keep the batch entry point, or migrate to attributed tests once assemblies are set up. The current Test Framework presence through dependencies is not evidence that our own tests are discoverable.

**Acceptance:** deliberately invalidating a temporary prefab copy's step offset/mask/graphics reference causes the intended test to fail; the original asset is untouched; failed setup leaves no temporary objects; batch failure returns a nonzero result; the report identifies the tested source/configuration. A successful isolated kernel suite cannot substitute for map or multiplayer tests.

### N03 — Enforce prefab, scene, and collision-content assumptions

Status: verified for this checkpoint; see section 13. Dependencies: N01, N02.

**Files:** player prefab, ControllerLab scene, configuration assets, `CapsuleSimulation.cs`, builders/upgrades; proposed `Editor/ControllerContractValidator.cs`.

**Changes:** validate unit effective scale through ancestors, upright root, allowed yaw, capsule dimensions, skin/probe/snap relationships, Player layer exclusion from support queries, trigger exclusion, no colliders in Graphics, assigned predicted graphics, Character Controller Patch, compatible prediction policies on motor/pose, paired Physics3D flags, and registered predicted prefab. Validate all shipped scenes before building.

Validate continuous ramp/landing meshes, boundary seams, spawn clearance, and recovery locations. Do not automatically change slope limits or add step assistance to make invalid content pass. Harden authoring tools so they preflight dependencies before mutation, do not save unrelated dirty work, and report missing named fixtures instead of silently skipping a repair.

**Acceptance:** unsupported scale/tilt or inconsistent masks fail authoring/build validation; valid prefab passes; walk/run/dash/jump traverse required slope/seam cases; malformed visual stairs with physical risers are rejected. Scene/prefab changes are authored via Unity APIs with GUIDs preserved, not hand-edited YAML.

### N04 — Bound missing input and distinguish it from a real action

Status: verified for this checkpoint; see section 13. Dependencies: N01-N03. This changes the input/state wire schema and therefore depends on N05 before incompatible builds can connect.

**Files:** `CapsuleMotor.MoveInput`, `MoveState`, `CapsuleInputReader`, `CapsuleSimulation`, prediction-world configuration, behavioral and network fixtures.

**Recommended implementation to prototype:**

1. Add an explicit input-sample presence flag (for example `hasSample`). Genuine locally collected samples set it even when idle or unfocused; framework/default input leaves it false. This flag is not proof of human input and is not an authorization token.
2. Disable framework-level unbounded missing-input copying on the lab Prediction Manager. Disable the motor identity's closest-input extrapolation as well so the missing marker reaches our code consistently. Preserve other identities' required semantics; the manager setting is world-wide and must be re-audited if other input systems are introduced.
3. In predicted movement state, store only the continuous fallback intent and elapsed missing-sample duration needed to implement D07. On a valid sample reset the age and remember sanitized movement/run. On missing input advance age using tick `dt`, repeat locomotion only within the configured bound, and then supply neutral locomotion. A received focus-loss neutral sample takes effect immediately.
4. Consume jump/dash sequences only for an actual sample. Missing samples do not advance action history, populate jump buffering, or become a wrapped sequence of zero. Genuine `uint.MaxValue -> 0` still works exactly once.
5. Keep fallback age/intent in rollback state; do not rely on `Time.time`, per-frame timestamps, or a new heartbeat counter that changes every tick. Verify that the server's echoed input/state reproduces the same missing-sample decision during client catch-up.
6. Verify actual queue/history paths in the installed version. If the required missing marker cannot be preserved without altering package internals, stop this approach, document the evidence, and choose a supported adapter or a separately versioned package change. Do not patch `Library/PackageCache`.

**Why this needs care:** the documented repeat-factor control concerns extrapolation, but the installed server can write a previous sample into the exact requested tick. Its age then appears zero to the later lookup. See [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling) and local evidence L01 in section 12.

**Acceptance:** new action plus lost release activates once; no new action after the cooldown/landing solely from fallback; missing/default input after `uint.MaxValue` is inert; real wrap is accepted once; normal held movement uploads remain stable/compressible; commanded ordinary motion is neutral by 0.10 s plus one tick without a new sample. On a flat floor the extra ordinary run distance is bounded by run speed times that interval, with an explicit collision tolerance. An already admitted dash and falling are measured separately. Recovering uploads resume legal movement without accumulated action bursts.

### N05 — Add application-level compatibility and explicit admission modes

Status: verified for this checkpoint; see section 13. Dependencies: N01; before N04 network rollout.

**Files:** `LocalLabAuthenticator.cs`; proposed small compatibility payload/contract; `ControllerSceneBuilder`, migration/validation tooling, ServerStrict rules, build metadata.

**Changes:**

- Include an application protocol revision, immutable movement/configuration fingerprint, and relevant content/registry revision in admission. Cover input/state schema, tick rate, capsule geometry, collision settings, and movement rules in the compatibility contract. Distinguish these from a human-readable release label and from PurrNet's own package version.
- Keep PurrNet package mismatch denial enabled as another check, but do not treat it as application compatibility. Account for the installed `v?` wildcard behavior; a production build with unknown required compatibility metadata fails its own preflight/admission.
- Reject incompatible application/schema/configuration before player promotion. A matching fingerprint proves compatibility, not client honesty.
- Keep LocalLab mode explicit and loopback-only. A public build must not silently fall back to this authenticator or a shared byte/password when public authentication is missing.
- Update Unity application/build labels through the Editor build process. Preserve the distinction between release version, protocol revision, and source changeset.
- Inspect generic serializer registration/AOT requirements for the actual chosen payload. The authentication docs request registration of a closed `AuthenticationRequest<T>`; the installed simple authenticator packs `T` through `AuthenticationRequestData`. Resolve this against installed codegen and player-build tests rather than mechanically copying a snippet or assuming the current byte example proves a complex payload is safe.

**Acceptance:** matching builds join; same-PurrNet builds with different application protocol or movement configuration are denied; denial creates no player/pawn; bounded failure reasons reach the client; unknown metadata is denied in production mode. No signing secret enters the client build. [Authentication](https://purrnet.dev/docs/systems-and-modules/network-manager/authentication)

### N06 — Verify lifecycle, recovery, and presentation boundaries

Status: verified for the supported single-map, non-pooled lifecycle; see section 13. Dependencies: N02-N05.

**Files:** `CapsulePawnView`, `CapsuleInputReader`, `CapsuleMotor`, `IsometricCamera`, `SessionOverlay`, lifecycle integration tests; spawner configuration.

**Changes:** test/repair ownership gain/loss, despawn, disconnect, same-cookie rejoin, new-cookie join, scene reload, and repeated play sessions. Keep one locally bound pawn and release camera/input bindings promptly. Reset lifecycle-local recovery bookkeeping deliberately if reuse is ever supported. Keep prefab pooling disabled until its own reuse tests pass.

Test fall recovery on host and remote owner, including replay and large corrections: cooldowns/consumed requests survive, pose resets occur in presentation after verified transitions, and camera does not travel through the map. A fixed recovery spawn must be validated clear; if runtime obstructions are later allowed, use a bounded server-chosen fallback policy. Exhaustion fails safely instead of teleporting into geometry indefinitely.

Make diagnostic connection status truthful during connecting/disconnected/denied states; avoid lab auto-start text being a production connection flow. Keep diagnostic speed labeled as horizontal or surface speed so slope behavior is not misreported.

**Acceptance:** repeated disconnect/rejoin leaves one pawn per admitted ready player, no stale Local/camera reference, no duplicate event subscriptions, and no old action bound to a new pawn. A server without a camera/keyboard runs. Missing UI or graphics cannot decide gameplay. [Connection events](https://purrnet.dev/docs/systems-and-modules/network-manager/connection-and-player-events), [views](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation)

### N07 — Make network checks objective and repeatable

Status: verified for this checkpoint; see section 13. Dependencies: N02, N04-N06.

**Files:** `NetworkActionProbe`, `NetworkInputProbe`, `AgentTools/NetworkSnapshot.cs`, new test-only process coordinator/reports as needed.

**Changes:** automate authoritative and client observations instead of treating predicted counters alone as a verdict. Reject overlapping probes; restore input, transport settings, focus/window state where practical, and subscriptions on success, timeout, exception, reload, and session end. Write separate named results for jump, dash, locomotion outage, and crest cases rather than overwriting one text file. Record the actual blackout interval/observed traffic rather than only the requested wall-clock schedule.

Cover sample rates/render frame rates as well as network rates. Keep keyboard probes for end-to-end input checks; allow development-only scripted clients for repeatable multi-process load without exposing runtime test movement RPCs. Do not add a client position-setting bypass.

**Acceptance:** a failing server assertion fails the run even if the client predicts success; aborted probes restore simulation; consecutive runs produce independent artifacts with source/build IDs; packet loss really occurs. The documented simulation is not automatically enabled in ordinary release builds. [Simulation restrictions](https://purrnet.dev/docs/systems-and-modules/transports/simulating-latency)

### N08 — Produce reproducible local client/server artifacts and checkpoint evidence

Status: verified on Windows x64/Mono; see section 13. Dependencies: N01-N07. Local server smoke test stays restricted to controlled/local admission.

**Files:** proposed `Editor/ControllerBuild.cs`, build profiles/configuration, test assembly setup if needed, README, Security/Validation/Releases docs, a small CI entry script.

**Changes:** create explicit client/server build entry points using installed build modules; make missing modules a reported prerequisite. Read scene/profile/configuration from one validated source. Strip or disable cameras, audio listeners, input polling, and diagnostic HUD where appropriate for dedicated server builds; retain shared movement code required for client prediction. Separate diagnostic/development builds from release candidates. Verify serialization and chosen stripping/backend in actual executables.

Create a clean-workspace automation entry that compiles, validates, runs the regression gate, builds, starts a local dedicated server, connects two standalone clients, checks ownership/movement/recovery, and shuts down every process on failure. Host/ParrelSync remains a fast development smoke test. Pin package resolutions and include editor/package/configuration/source identity in artifacts. Use a separate workspace for batch Unity; do not fight the user's open Editor project lock.

**Acceptance:** one documented command/process produces fresh test reports and both local executables; at least two standalone clients pass the authoritative smoke tests. CI infrastructure can initially be a local runner, but manual-only verification must not be mislabeled automatic CI. Publish only after reviewing the exact pending changes and updating evidence. [Dedicated servers](https://purrnet.dev/docs/game-server-hosting)

## 7. Work still required before a public production release

These are required release work packages, not permission to install a provider or provision paid infrastructure during this planning task.

### P01 — Trusted server deployment and operational configuration

Depends on: N08. Status: planned; hosting OS/hardware/provider decision required.

Use a dedicated authoritative server under controlled administration for the stated cheating threat model. Supply validated endpoint/port/session configuration, bound capacity, readiness/health reporting, graceful shutdown/draining, restart behavior, and a restricted administrative surface. A player's modified host remains able to control its own process. Test the selected deployment OS and build backend rather than assuming Windows Editor results cover Linux.

Keep development and public admission/configuration separate. If a relay is selected later, verify production eligibility and operational ownership; the default Purr Transport relay is documented for development use only. No relay provider is selected by this plan. [Hosting](https://purrnet.dev/docs/game-server-hosting), [relay limitation](https://purrnet.dev/docs/systems-and-modules/transports/purr-transport)

**Gate:** repeatable deployment/rollback of an identified build; public-mode preflight fails closed on missing admission/configuration; clean startup/shutdown and capacity behavior demonstrated.

### P02 — Public authentication, identity, and abuse boundaries

Depends on: N05, P01. Status: blocked by provider/identity/threat-model decisions for actual implementation.

Proposed requirements: short-lived server-validated session admission tied to the intended game/session and verified player identity; explicit expiry/replay/concurrent-login/reconnect policy; bounded payload sizes, pending handshakes, provider timeouts, retry/backoff, and validation work. Never ship a private signing key, privileged server credential, or global password as the client's proof of trust. Redact credentials from logs and crash reports.

Decide confidentiality and token-replay protection for the chosen transport/connection path. The PurrNet pages reviewed do not establish a complete secure credential channel or ticket backend. Obtain provider/transport-specific primary evidence before implementation; do not claim raw UDP or the admission callback supplies encryption. That additional research needs an explicit expansion of the current docs-only source boundary when the provider is selected.

Cookie continuity and player identity are separate concerns. In the inspected base authenticator, a null response cookie can inherit a client-supplied cookie. Bind reconnect continuity to validated identity/session policy instead of accepting that cookie as account proof. Test stolen/replayed cookies, simultaneous sessions, denied reconnects, disconnect cleanup, and backend outages. A transport connection is not an admitted player. [Authentication](https://purrnet.dev/docs/systems-and-modules/network-manager/authentication), [connection lifecycle](https://purrnet.dev/docs/systems-and-modules/network-manager/connection-and-player-events)

Audit connection-level and pre-authentication traffic, not just promoted players. Test finite-but-excessive movement, forged identity targets, out-of-window ticks, malformed/oversized payloads, replayed actions, action spam, and request floods in a controlled harness. Package ownership/input-window checks already exist; verify them before adding duplicate machinery. Do not classify every correction or packet loss incident as cheating. Macros/bots require a separate product policy; valid input cannot prove a human generated it.

**Gate:** invalid/expired/replayed/wrong-session proof and incompatible builds are denied before pawn creation; cross-owner commands do not affect victims; repeated abuse has measured CPU/memory limits and safe failure behavior; security logs contain no credentials.

### P03 — Network resilience and lifecycle under sustained load

Depends on: N07-N08; P02 before tests on a public endpoint. Status: planned.

Run section 9's network matrix with independent processes and selected platforms. Include late join while others dash/jump, scene transitions, timeout/reconnect, packet burst recovery, server/client frame stalls, repeated joins/leaves, and schema/config mismatch. Test replication/history catch-up cost as well as whether final positions eventually match. Package behavior under heavy loss can switch frame delivery strategy, so a single short outage does not establish steady-state cost. [Networking overview](https://purrnet.dev/docs/client-side-prediction/overview)

**Gate:** no duplicate pawns/actions, stuck movement, unrecoverable session, unbounded history, or persistent divergence; correction and recovery measurements meet agreed budgets. Conditions outside the supported envelope degrade or disconnect predictably.

### P04 — Whole-system performance, bandwidth, and memory

Depends on: N08, P03. Status: planned; reference hardware and numeric traffic budgets still required.

Profile idle, full movement, slopes, jump/dash bursts, joins/leaves, and induced replay with 1/2/4/8 clients. Capture CPU time percentiles for server ticks, history/packing/replay and physics queries, client CPU/GPU frame time, bytes/second in each direction, fragmentation/drops, allocations, object counts, and memory after repeated churn. Include packet overhead/retries when establishing infrastructure budgets; packed input size is not total network traffic.

Use the existing PurrDiction profiler menu observed in the installed package (`Tools/PurrDiction/Analysis/Profiler`) and the documented [Bandwidth Profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler). Correlate those with runtime timing/allocation captures; a profiler menu alone is not telemetry in a deployed server.

Keep fixed-size state. Measure before removing diagnostic action counters, quantizing inputs/pose, pooling, reducing tick rate, or changing prediction policy. Every such change must preserve admission and gameplay tests and bump compatibility when required. Keep 60 Hz initially; correctness checks at 30/120 Hz do not establish network scalability at those rates. Avoid adding an ECS/custom physics rewrite without evidence.

**Gate:** approved performance budgets on named hardware with reserve, no unexplained sustained memory/object growth after warm-up/churn, and no controller-owned recurring hot-path allocations after warm-up with diagnostics disabled. Record framework/transport allocations separately instead of asserting the entire engine allocates zero.

### P05 — Shipped-map presentation and user input

Depends on: N03, N06, P03. Status: planned; required polish depends on actual map/platform scope.

Check camera occlusion/clipping and recovery snaps on every shipped map, supported resolutions/aspect ratios, frame rates, focus changes, and display scaling. Use obstruction fade/avoidance only where the content needs it. Test ground-grid shimmer/shadows in the selected renderer/build; the current grid is a small lab shader, not a complete URP Lit replacement. Production maps may not need that grid at all.

Define input remapping/accessibility requirements for the supported release. If rebinding is required, introduce an Input Actions asset at the input-reader boundary while preserving recorded intent and server rules. Gamepad/touch support is not implied by the current WASD request. Ensure connecting/denied/disconnected states are understandable and control cannot remain latched after focus loss.

**Gate:** all supported maps remain readable, the camera never hides required control feedback, and supported input/focus/display combinations pass their manual/automated acceptance cases.

### P06 — Release engineering, observability, and staged rollout

Depends on: P01-P05. Status: planned.

Run clean-workspace checks/builds automatically for release candidates; retain symbols, logs, test reports, dependency revisions, compatibility fingerprint, source changeset, and artifact digests. Keep development tools/test input hooks out of the production runtime. Inspect the actual package/assembly dependency graph before removing packages; no broad package purge is part of this plan.

Collect structured metrics for admissions/denials, connection counts, tick overruns, bandwidth, disconnect reasons, input starvation, corrections, replay cost, and recovery events with bounded sampling/storage. Establish alerts and a crash/error triage process. Health/readiness must reflect useful server state, not merely a live process. Check secrets/redaction and access controls.

Perform a four-hour reference soak and a repeated join/leave run as initial proposed gates; extend duration from measured failure modes. Run an external limited playtest using the intended infrastructure and representative machines/networks. Rehearse rollback to the prior compatible release. Define what happens to in-flight sessions during incompatible updates; never mix incompatible clients into an active match.

**Gate:** all release evidence is tied to the exact artifact, operators can diagnose and roll back an incident, and a limited rollout meets the agreed service/gameplay targets before expansion.

## 8. File/function map for future edits

Paths in this table are relative to the project root. Names marked proposed do not exist yet.

| File / asset | Important entry points | Planned responsibility |
| --- | --- | --- |
| `Assets/Game/Runtime/CapsuleMotor.cs` | `MoveInput`, `MoveState`, `GetInitialState`, `UpdateInput`, `GetFinalInput`, `SanitizeInput`, `ModifyExtrapolatedInput`, `Simulate`, `LateUpdateView` | Add explicit sample presence/restorable fallback state; retain a thin PurrDiction adapter. |
| `Assets/Game/Runtime/CapsuleSimulation.cs` | `ConsumeAction`, `Probe`, `Surface`, `Step` | Define action admission, contact/slope motion, timer rules, bounded missing-input fallback, and recovery. No network service calls or presentation side effects. |
| `Assets/Game/Runtime/CapsuleInputReader.cs` | `Seed`, `Capture`, `Read`, `ResetBinding` | Valid local samples, frame-edge capture, focus-neutral input, camera-relative conversion, correct ownership reseeding. |
| `Assets/Game/Runtime/CapsulePawnView.cs` | `Awake`, `Render`, `Release`, `OnDisable` | Local binding, verified recovery view, owner lifecycle. Add no movement authority here. |
| `Assets/Game/Runtime/ControllerContract.cs` (proposed) | Immutable profile, application protocol/config identity | One source of compiled configuration and compatibility metadata if this warrants a separate file. |
| `Assets/Game/Runtime/LocalLabAuthenticator.cs` | `Permits`, `GetClientPayload`, `ValidateClientPayload` | Keep explicit local development admission and add application compatibility. Public proof needs a separate reviewed implementation/configuration. |
| `Assets/Game/Runtime/LabSessionBootstrap.cs` | `Awake` | Separate client/server startup policy and collision configuration; fail validation on missing required layers. |
| `Assets/Game/Runtime/IsometricCamera.cs` | `Render`, `Preview`, `OnValidate` | Presentation only; recovery/ownership/resolution/occlusion checks. |
| `Assets/Game/Runtime/SessionOverlay.cs` | `Update`, `OnGUI` | Truthful development diagnostics; removable from measurement/release paths. |
| `Assets/Game/Editor/CapsuleMotorChecks.cs` | `Run`, `RequireSuccess`, `RunBatch` | Actual-prefab validation, reliable setup/cleanup, stable test IDs, fresh structured reports and process failure. |
| `Assets/Game/Editor/ControllerContractValidator.cs` (proposed) | Preflight/build validation | Scene, prefab, layers, prediction, geometry, compatibility and admission-mode checks. |
| `Assets/Game/Editor/NetworkActionProbe.cs` / `NetworkInputProbe.cs` | `Begin`, `Tick`/`Feed`, `Finish` | Reliable, recoverable end-to-end probes; server-verified assertions and non-overwritten reports. |
| `Assets/Game/Editor/KernelProfile.cs` | `Run` | Retain only as a clearly bounded microbenchmark; do not turn its number into a capacity claim. |
| `Assets/Game/Editor/ControllerBuild.cs` (proposed) | Explicit client/server build and smoke entry points | Reproducible profile validation, build metadata, clean process lifecycle, artifact/report output. |
| `Assets/Game/Editor/ControllerSceneBuilder.cs`, `ControllerHardeningUpgrade.cs`, `LabPresentationUpgrade.cs` | `Build`, `Apply`, `ConfigureRamp` | Guarded authoring with preflight, scoped changes, preserved GUIDs, no unrelated scene saves. |
| `Assets/Game/Tests/` and assembly definitions (proposed) | Configuration/kernel/lifecycle/integration fixtures | Discoverable, maintainable tests if migrating beyond the current batch harness. Keep test code out of release assemblies. |
| `Assets/Game/Prefabs/PlayerCapsule.prefab`, scene, `Assets/Game/Config/` | Editor-authored serialized settings | Apply contract, disable framework input repetition as selected, explicit admission and policy assets. |
| `Packages/manifest.json`, `packages-lock.json` | Dependency inputs | Retain exact known revisions; deliberate upgrades with compatibility/regression evidence. |
| `README.md`, `Documentation/{Security,Validation,Releases}.md` | User instructions, boundaries, results, release notes | Update to actual final behavior and evidence; no unearned production claims. |
| `Scripts/CI/` (proposed) | Clean compile/test/build/integration wrapper | Exit codes, freshness checks, process cleanup, report collection, selected CI runner integration. |

Package internals are reference points, not project edit targets. Use supported APIs first. Any necessary dependency fix must be an explicit maintained dependency revision with review/tests, never an untracked cache modification.

## 9. Acceptance-test matrix

### Required behavioral and integration cases

| Test ID | Coverage | Required outcome |
| --- | --- | --- |
| T01 | Actual prefab/config invalidation | Changed step offset, mask, scale, patch, graphics, or missing component is detected without modifying the real asset. |
| T02 | Finite/nonfinite/oversized/diagonal movement | Sanitized finite bounded intent; authoritative speed constraints hold. Include very large finite components. |
| T03 | Walk/run/air control | D01-D02 matched at supported rates; run-jump behavior and focus-neutral input are explicit. |
| T04 | Jump boundaries | Before/at/after buffer and coyote windows; ceiling, landing, edge, repeated/missing requests; no unintended extra jump. |
| T05 | Dash boundaries | Start-to-start cooldown, held/repeated/fresh/stale sequence, partial tick, diagonal direction, jump conflict, wall, ledge, slope; no extra dash. |
| T06 | Sequence wrap and missing samples | True wrap admitted once; default/missing zero after max consumed is inert; large advances rejected without loops/bursts. |
| T07 | Slopes and collision | 25/40-degree up/down/cross-slope walk/run/dash, limit-adjacent angles, 60-degree rejection/slide, crest/valley/seams, ledges, thin wall, ceiling; no stair solver. |
| T08 | Missing movement | Server neutralizes ordinary locomotion within D07 bound; active dash/gravity separately bounded; catch-up/replay agrees after recovery. |
| T09 | Restore/replay | Snapshot both movement state and pose, replay recorded samples, compare state/pose within documented tolerance; timers/action history remain correct. |
| T10 | Ownership/lifecycle | Host/remote, transfer if supported, disconnect/rejoin, scene load/unload, pawn removal, local binding, no duplicate actions/subscriptions. |
| T11 | Recovery/spawn | Safe location, valid support, retained cooldown/history, verified view/camera handling; blocked/invalid location fails safely. |
| T12 | Compatibility/admission | Same-package/different-game protocol/config denied; missing authenticator/unknown metadata denied in public mode; rejection has no pawn. |
| T13 | Headless/standalone | Dedicated server and two standalone clients; no dependence on Editor, Game view, camera, keyboard, or overlay on server. |
| T14 | Abuse | Cross-owner input, malformed/timing/window/spam/flood attempts; no unauthorized result or unbounded validation work. Controlled environment only. |
| T15 | Build/CI/report failure | Compile failure, setup exception, assertion, missing executable/report, timeout, and disconnected test peer all fail automation and clean up. |
| T16 | Capacity/soak/presentation | Named reference platform/load/network case; budget compliance, no unexplained growth, readable camera/input/display behavior. |

Use kernel steps at 30/60/120 Hz where useful, and render caps such as 30/60/120/uncapped independently. The supported network tick rate remains 60 Hz until another rate has complete integration evidence. Timer assertions allow one tick plus a specified numerical epsilon, not arbitrary broad thresholds.

### Proposed network profiles

These are test inputs, not a promised supported envelope. Instrument actual RTT/loss and avoid unintentionally applying the same artificial delay twice at both peers.

| Profile | Configured delay per direction | Random loss | Purpose |
| --- | --- | --- | --- |
| A: baseline | 0 ms | 0% | Establish authoritative agreement and baseline cost. |
| B: ordinary latency | 50 ms | 0% | Approximately 100 ms RTT when introduced once in each direction. |
| C: jitter/loss | 25-75 ms | 1% | Movement, actions, crests, corrections, and catch-up. |
| D: stressed | 50-150 ms | 5% | Replay/bandwidth spikes, no repeated actions or stuck input. |
| E: burst outage | 100% loss for 0.1, 0.5, and 2.4 s | Burst | Expiry bound, lost release, admitted-action continuity, recovery. |
| F: timeout | Blackout longer than the configured transport timeout | Burst | Disconnect, pawn cleanup, reconnect proof and fresh ownership. |
| G: scheduling stalls | Selected client/server frame stalls with baseline and C | As specified | Catch-up capacity and correct tick/action behavior. |

Run B-D for a proposed minimum 10 minutes each with moving clients, not only a one-second input sample. Repeat E/F across actions and locomotion. Test 1/2/4/8 clients, including a slow client alongside healthy ones. Run both standalone Development builds with verified simulation enabled and actual release candidates on a controlled impaired network. The [network simulation documentation](https://purrnet.dev/docs/systems-and-modules/transports/simulating-latency) warns that release builds can silently omit built-in simulation.

## 10. Release gates, budgets, and unresolved decisions

### Gate definitions

| Gate | Required evidence | Current status |
| --- | --- | --- |
| G1: controller correctness | N01-N07, T01-T12 passing with actual-prefab and replay coverage | Passed for the supported static-lab checkpoint; broader adversarial/interaction cases remain in P tasks |
| G2: executable validation | N08, two standalone clients plus dedicated server, chosen backend/stripping tested | Passed Windows x64/Mono smoke builds; release client built and inspected; other backends/platforms unqualified |
| G3: public admission/security | P01-P02 and controlled T14 results; no development fallback | Open |
| G4: networking/performance | P03-P04 and matrix/soak reports on named hardware | Open |
| G5: release operation and UX | P05-P06, CI artifacts, limited playtest, incident/rollback rehearsal | Open |

V0.2.0.1 can be a verified local hardening checkpoint after N01-N08. It must still state which G3-G5 items remain open. Only call the defined controller/deployment production-ready when every applicable gate is satisfied and scope exclusions are explicit.

### Proposed initial budgets and decisions that must be resolved

| Item | Initial planning target / required decision |
| --- | --- |
| Players / tick rate | Eight players at 60 Hz, with measured load before any increase. |
| Tick-time headroom | Proposed p99 total server simulation/serialization work below 8 ms on named reference hardware; 60 Hz gives 16.67 ms between ticks. Record sustained overruns and scheduling stalls separately. This is a project target, not an industry guarantee or measured current result. |
| Client performance | Agree named minimum hardware, resolution, and frame-rate target; measure CPU and GPU separately. Current Editor timing cannot settle this. |
| Memory | Warm-up/churn/soak baselines and bounded configured histories; investigate sustained retained-object growth instead of hiding it with forced collections. |
| Traffic | Measure total per-client and server traffic under A-D before fixing numeric upload/download/server budgets. Record the agreed numbers before public release. |
| Corrections | Record frequency, distance distribution, hard snaps, and replay percentiles per profile; choose numerical limits from the reference build and playtests, then enforce regressions. Do not substitute eventual position agreement for acceptable responsiveness. |
| Supported network envelope | Select RTT/jitter/loss bounds from measured profiles and product goals; test predictable behavior beyond them. |
| Identity/reconnect | Choose account/platform identity or session-only tickets, issuer, expiry, concurrent-login policy, and retained-data policy. |
| Transport protection / hosting | Select actual production path, credential protection, infrastructure boundaries, target OS/hardware, and operating owner. No provider is selected here. |
| Input/presentation scope | Confirm D02 and required rebinding, camera obstruction, aspect ratios, and target platforms. |

No unfilled hardware, identity, traffic, or service-support decision may silently become a claimed production guarantee.

## 11. Implementation order and change discipline

1. Re-check UVCS status and changeset; preserve user changes. Record D01-D10.
2. Start N02's configuration/failure checks that are independent of gameplay choices so later edits have trustworthy feedback. Complete N01 before finalizing changed behavior expectations, then complete N02/N03 with their contract tests.
3. Implement N05 compatibility scaffolding before connecting incompatible N04 input schemas. Keep matched host/clone/build sets.
4. Implement N04 missing-sample semantics and action-wrap regressions. Validate kernel restore/replay, then real remote uploads.
5. Complete N06 lifecycle and N07 repeatable network checks. Test the selected behavior change separately from networking changes.
6. Complete N08 standalone/headless smoke automation and final source/configuration review. Update README, security boundaries, measured validation, and release notes around the final implementation.
7. Verify pending assets/metas, no package-cache/generated/clone/credential files, and publish the reviewed V0.2.0.1 checkpoint only through the authorized version-control workflow. The repository assigns the actual changeset number; do not promise it in advance.
8. Schedule P01-P06 against explicit future checkpoints. Update this file's statuses/evidence rather than treating the roadmap as completed by publication.

Use Unity Editor APIs for scene/prefab/settings mutations and preserve GUIDs. Keep production changes small enough to review and revert. A wire/configuration change requires compatibility review, client/server rebuild, and a coordinated session policy. Dependency upgrades need a separate regression pass. Do not combine speculative package removal, a controller rewrite, hosting purchases, or unrelated art changes into a hardening task.

## 12. Source ledger and local evidence map

### PurrNet documentation reviewed

All URLs were reviewed on 2026-11-06 in the default/latest documentation view. Short factual summaries below identify what each source supports; work-package designs and numeric targets remain project proposals.

| Source | Documentation | Supports |
| --- | --- | --- |
| S01 | [Security Model](https://purrnet.dev/docs/client-side-prediction/security) | Server validates proposed intent and legal actions; prediction policies do not confer authority; replayed side effects need care. |
| S02 | [Input Handling](https://purrnet.dev/docs/client-side-prediction/input-handling) | Frame/tick collection, sanitization, repetition controls, stable compact input, and available traffic counters. |
| S03 | [Execution Flow](https://purrnet.dev/docs/client-side-prediction/flow) | Input/simulation/reconciliation phases; view pass ordering; verified catch-up can replay side effects. |
| S04 | [Best Practices](https://purrnet.dev/docs/client-side-prediction/best-practices) | Restorable mutable state, predicted time, replay-safe work, failure-mode testing, and profiling. |
| S05 | [State Handling](https://purrnet.dev/docs/client-side-prediction/state-handling) | State ownership, rollback and external Unity state bridges. |
| S06 | [Predicted Transform](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-transform) | Root/graphics separation, Character Controller Patch, correction settings, and pose history. |
| S07 | [Prediction Policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies) | Local-owner prediction versus remote verified simulation; all server identities remain authoritative. |
| S08 | [Predicted Hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy) | Registered predicted creation/deletion, server authority, counter requests, and pooling considerations. |
| S09 | [Authentication](https://purrnet.dev/docs/systems-and-modules/network-manager/authentication) | Admission before player promotion, generic authenticator API, payload registration guidance, timeouts and denial kinds. |
| S10 | [Connection & Player Events](https://purrnet.dev/docs/systems-and-modules/network-manager/connection-and-player-events) | Connection/admission/readiness distinction, host event copies, cookie-based reconnect continuity. |
| S11 | [Network Manager](https://purrnet.dev/docs/systems-and-modules/network-manager) | Startup flags, cookie scope, transport/rules/registry configuration. |
| S12 | [Network Rules](https://purrnet.dev/docs/systems-and-modules/network-manager/network-rules) | Ordinary-network permissions and stable scene-identity setup. |
| S13 | [Simulating latency](https://purrnet.dev/docs/systems-and-modules/transports/simulating-latency) | Per-direction delay, packet loss, build restrictions and scope of built-in simulation. |
| S14 | [UDP Transport](https://purrnet.dev/docs/systems-and-modules/transports/udp-transport) | Port/address/connection parameters; no complete production security guarantee. |
| S15 | [Game Server Hosting](https://purrnet.dev/docs/game-server-hosting) | Independent headless server operation and server-build startup. |
| S16 | [Bandwidth Profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler) | Traffic breakdown, fragmented-message diagnostics, saved sessions. |
| S17 | [Code stripping](https://purrnet.dev/docs/systems-and-modules/code-stripping) | Server-only stripping mechanisms; do not strip shared prediction simulation just because the server is authoritative. |
| S18 | [Installation](https://purrnet.dev/docs/client-side-prediction/installation) | Separate package setup, matching physics flags, manager-controlled physics, registry and remote verification. |
| S19 | [Overview](https://purrnet.dev/docs/client-side-prediction/overview) | Networking/catch-up model and Unity physics determinism limits. |
| S20 | [Views and Interpolation](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation) | Presentation hooks and correction/reset behavior. |
| S21 | [Predicted Visibility](https://purrnet.dev/docs/client-side-prediction/predicted-visibility) | Optional server-controlled information/traffic restriction, separate from ordinary visibility. Not needed for the present all-visible lab; revisit if fog/hidden actors or capacity requires it. |
| S22 | [Predicted Identities](https://purrnet.dev/docs/client-side-prediction/predicted-identities) | Lifecycle, ownership/control and view-hook responsibilities. |
| S23 | [Built-in Components](https://purrnet.dev/docs/client-side-prediction/built-in-components) | Available components and sample scope; samples are not a complete universal controller. |
| S24 | [Predicted Physics Callbacks](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-physics-callbacks) | Replay-aware CharacterController hit events if later interactions require them. No need to add unused callbacks now. |
| S25 | [Purr Transport](https://purrnet.dev/docs/systems-and-modules/transports/purr-transport) | Default relay is development-only; current UDP project is not using it. |

### Installed source and project evidence

These links point to the current local cache snapshot for study. Cache directory names can change on import; rediscover package roots rather than coding those paths into runtime/build logic.

| Evidence | Location | Observed detail |
| --- | --- | --- |
| L01 | [PredictedIdentityWithInput.cs](../../../../Packages/dev.purrnet.purrdiction/Runtime/Core/PredictedIdentityWithInput.cs) | `PrepareInput` exact-tick last-input copy and `GetInputForTick` repetition branch; underpins N04. |
| L02 | [PredictionManager.cs](../../../../Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.cs) | Missing-input setting, input windows/future bounds, sender ownership check before queueing; do not assume safeguards absent. |
| L03 | [PredictedTransform.cs](../../../../Packages/dev.purrnet.purrdiction/Runtime/Transform/PredictedTransform.cs) | CharacterController state bridge, interpolation reset and graphics pass. |
| L04 | [PredictedPlayerSpawner.cs](../../../../Packages/dev.purrnet.purrdiction/Runtime/Core/PredictedPlayerSpawner.cs) | Roster-based creation, duplicate-entry guard, spawn-point cycling, ownership and disconnect removal. |
| L05 | [NetworkManager.cs](../../../../Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/Managers/NetworkManager.cs), [PurrMetadata.cs](../../../../Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/Utils/PurrMetadata.cs), [BakePurrVersion.cs](../../../../Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Codegen/BakePurrVersion.cs) | Built-in network version comes from PurrNet package metadata; unknown `v?` verifies permissively. |
| L06 | [IAuthentication.cs](../../../../Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/Authentication/IAuthentication.cs) | Current request packing, mismatch behavior, generic APIs and response-cookie fallback. |
| L07 | [UDPTransport.cs](../../../../Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/Transports/UDPTransport.cs) | Listener starts by port; transport timeout is five seconds in the inspected configuration. |
| L08 | [CapsuleMotorChecks.cs](../../../../Assets/Game/Editor/CapsuleMotorChecks.cs) | Test settings forced before checks, setup outside cleanup, authored-world assumptions and JUnit/failure gate. |
| L09 | [CapsuleSimulation.cs](../../../../Assets/Game/Runtime/CapsuleSimulation.cs), [CapsuleMotor.cs](../../../../Assets/Game/Runtime/CapsuleMotor.cs) | Current air-speed selection, contact geometry, action sequences, timers and recovery state. |
| L10 | [NetworkActionProbe.cs](../../../../Assets/Game/Editor/NetworkActionProbe.cs) | Client-side verdict, restore behavior, shared result filename and scheduling assumptions. |
| L11 | [manifest](../../../../Packages/manifest.json), [lockfile](../../../../Packages/packages-lock.json), [Editor version](../../../../ProjectSettings/ProjectVersion.txt) | Installed dependency/editor provenance. |
| L12 | [Validation](../../../Validation.md), [Security](../../../Security.md), [Releases](../../../Releases.md) | Earlier measured evidence, boundaries and published version history. |

Research-session observations: UVCS latest changeset 5; live PurrNet version `v1.25.0`; package mismatch `Warning`; Unity bundle version `0.1.0`; extrapolate missing input enabled; actual capsule configuration valid for the current unit-scale contract. The isolated uint-wrap/default-input check changed only local variables. No controller, scene, package, or release configuration was changed while producing this plan.

## 13. V0.2.0.1 implementation record

The research observations above describe the baseline before implementation. The user subsequently authorized N01-N08. [The changelog](changelog.md) details the final changes; [Validation](../../../Validation.md) identifies measured results and limits.

| Task | Final result | Evidence / deliberate scope |
| --- | --- | --- |
| N01 | Verified | Immutable `ControllerContract`, airborne Shift behavior, actual/default input separation, timer/conflict/replay cases in 103-check suite. |
| N02 | Verified | Actual-prefab mutation tests, additive temporary scene cleanup, fresh JUnit/failure reporting; separate-workspace batch passed. Custom batch gate retained instead of adding an attributed test assembly. |
| N03 | Verified for shipped lab | Prefab/scene/build validator, unit upright contract, clear authored spawns, continuous ramp collision, guarded authoring. No general moving-obstacle spawn reservation system. |
| N04 | Verified | Framework repetition disabled; explicit sample presence and restorable bounded fallback; wrap/expiry checks and authoritative blackout evidence. No dependency cache patch. |
| N05 | Verified local admission | Application protocol/configuration/content matching, package mismatch denial, typed registered denials tested in actual standalone players. Public identity proof remains P02. |
| N06 | Verified supported lifecycle | Ownership binding handoff/restoration, disconnect cleanup, null Local while stopped, same-process rejoin with fresh pawn, network fall recovery and camera settling. Single-map scope and pooling disabled; no multi-map/pool qualification claimed. |
| N07 | Verified focused regression cases | Server-backed named probe reports; measured blackouts; jump/dash once; ordinary movement expires; crest compares stopped poses; ownership changes abort a probe. Actual Windows/Game-view focus is required for keyboard injection, preserving production focus-loss behavior. |
| N08 | Verified local automation | Windows server module installed, Mono client/dedicated-server/release-client builds, standalone integration and negative admissions passed; actual release assembly excludes smoke agent. Source workspace first imported from scratch, then generated caches reused for corrective reruns. No hosted CI provisioned. |

Final code/configuration digest: `3ea6200e1b6de870e15fb6f4bd5a0fedc66cbfcffe0aeb74d1432f3fb3d17c04`. Contract fingerprint: `ba30f2ac75477a9850ea3c0c17509fb8489c2f6f34f5a5e9bb9e8ef6067aa489`.

Local evidence is consolidated under `TestResults/VerificationV0.2.0.1/`, `TestResults/NetworkProbes/`, `TestResults/network-recovery.txt`, `TestResults/ownership-handoff.txt`, and `TestResults/release-boundary.txt`. Generated evidence and builds are intentionally ignored by UVCS; versioned validation/changelog summaries identify what was checked. Some earlier exploratory probe runs failed or were interrupted; only the final successful cases are accepted as evidence.

P01-P06 and public-release gates G3-G5 remain open. Eight connections are configured, but capacity/soak performance at eight moving players has not been measured. The old idle microbenchmark is historical, not a V0.2.0.1 performance certification. Use the actual UVCS publication history for the new changeset number.
