# User manual — V0.2.0.6

This is a development checkpoint with known load limits; full thirty-client qualification has not passed. Unity Version Control history is the publication record; a saved file or build is not a new changeset. Baseline before this checkpoint: V0.2.0.5/cs10. See the [plan](plan.md), [changes](changelog.md) and [qualification record](../../../Authority-QualificationV0.2.0.6.md).

## What you can test

The thirty-player setting is a capacity bound, not a measured guarantee. Current thirty-client pressure runs lost legitimate commands before the server sanitizer, and later capacity attempts hit this PC's memory floor. Full qualification is blocked. Smaller-client functional results and any development checkpoint must be read with that limitation; see the qualification record for exact counts.

Open the original project, then its existing ParrelSync clone. Make changes in the original. Enter Play, start Host in the original and Client in the clone. Everyone spawns at the same authored point with distinct ownership, the same six-skill/modifier UI, 100 health, 100 mana and 30 passive shield. World collision stays active; player body blocking/PvP are disabled for this training facility.

WASD moves relative to the camera; Shift runs30% faster; Ctrl dashes at 200% walking speed with a2s cooldown; Space jumps. Slopes and falling use the capsule kernel; stairs are authored as ramps. Keys1–6 or the skill buttons select the equipped attack; LMB requests it. The modifier row selects None, 50% Slow3s, Stun1s, Silence2s or DoT3s. RMB has no active shield skill. Shield starts regenerating6/s after 5s without taking damage. Damage numbers come from verified dummy damage; UI/predicted previews do not award damage.

The existing skill mechanics remain Strike, Bolt, Ray, Ground, Channel and Charge. Modifier selection is server-validated intent. Once an attack commits, its modifier is frozen in its server state/projectile/area. Changing selection later cannot rewrite a committed attack. Stun/silence/cooldowns/resources apply through the same simulation rules. A repeated network input is not a second paid cast. Existing pulse/tick mechanics remain intentional repeated damage, not duplicate-hit exceptions.

After a connection interruption, an equipment request may expire before the server sees it. Prediction can briefly show that selection, then reconcile to the server's equipment. Reselect if needed. The recovery test observed a subsequent Bolt rejected because the server still had Strike; this correctly preserved equipment permission. It is a documented interrupted-input limitation, not a successful attack or a duplicate-damage workaround.

This version raises the lab connection cap from 8 to 30 and shared bounded combat storage to 64 actors, 256 bolts and 128 areas. Per-source limits remain8 bolts/4 areas. A31st connection must not receive a pawn. These capacities are explicit bounds, not unlimited server capacity. Thirty independent headless clients test simulation/network load; a few rendered clients separately test the UI and controls.

## Who decides what

The server can retain a near-cooldown request for the four already-bufferable abilities for up to the existing six-tick window. It waits for the actual server cooldown deadline and rechecks eligibility before paying once. The request keeps its original expiry, aim and modifier. This handles small prediction/server timing differences; it does not shorten cooldowns or extend historical ray rewind. Weapon changes, death, stun, silence or expired intent can cancel the pending request.

| Component | Responsibility |
| --- | --- |
| Local input/UI | Collect direction, action sequences and bounded command intent. Camera conversion happens here. Can be modified by a hostile client; never grants authority. |
| PurrNet | Transport, connections, admission, actual sender identity, strict RPC permissions, replicated membership/ownership. LocalLabAuthenticator permits loopback sessions with compatible game protocol/content/configuration. |
| PurrDiction | Tick input upload, prediction, verified server state, rollback/replay, predicted entity lifecycle and input history. Client prediction gives immediate feedback; verified state can correct it. |
| CapsuleMotor | Finite/clamped input, walking/running/dash/jump/gravity/support/slope/world collision, action counters and rollback movement state. The server runs these same rules. |
| Combat state/input/simulation | Sequence/life/original-tick/enum/aim/equipment permission, costs, cast phase/cooldowns, held state and frozen modifiers. None of those outcomes comes from trusted client values. |
| Queries/hits/effects | Server-owned shapes and hurtboxes, visibility/history limits, bounded query/hit work, completed hit identity ledger, shield/health damage and status timers. |
| Presentation | Camera, UI, traces and damage numbers. Presentation reads state and queues intent; it is outside the authority boundary. |

PurrNet and PurrDiction are complementary. Use PurrNet for session/control-plane features and ordinary validated messages where appropriate; use the existing PurrDiction input/state simulation for responsive gameplay that must roll back and reconcile. Do not add a second damage/attack RPC path that can execute alongside this simulation. Avoid irreversible effects or network sends inside replayed gameplay steps.

## Main files and calls

| File / area | Read it to understand |
| --- | --- |
| Assets/Game/Runtime/ControllerContract.cs | Release0.2.0.6, protocol 8, content controller-authority-load-8, 30 players and configuration fingerprint. Older game versions must be denied rather than silently sharing incompatible sessions. |
| Assets/Game/Runtime/CapsuleMotor.cs | MoveInput/MoveState, owner input collection, server sanitization, missing-input behavior and the shared movement/combat simulation path. |
| Assets/Game/Runtime/Combat/CombatState.cs | Bounded command batch and rollback state. Commands carry intent; authoritative state owns resources, phase, identity, timers and selection. |
| Assets/Game/Runtime/Combat/AbilitySimulation.cs | Command permission, phase transitions and accepted activation. This is the place to follow costs/cooldowns rather than UI click handlers. |
| Assets/Game/Runtime/Combat/CombatQueries.cs | Bounded contact collection/visibility. Supported colliders use ClosestPoint; concave world contacts use a descriptive bounds point while actual mesh collision still decides occlusion. |
| Assets/Game/Runtime/Combat/CombatContract.cs | Capacity, skill/status numbers and fingerprint semantics. Change gameplay contracts deliberately and rebuild both endpoints. |
| Assets/Game/Editor/ControllerContractValidator.cs | Required scene/configuration and strict authority rules. A missing or permissive rule asset fails validation. |
| Assets/Game/Editor/AuthorityAuthoring.cs | Applies authored UDP capacity and version through Unity APIs. |
| Assets/Game/Editor/AuthorityChecks.cs |913 malformed/boundary/random/replay/concave/rule checks, complementing580 earlier checks. |
| Assets/Game/Editor/ControllerBuild.cs | Opens/checks the lab, builds four explicit artifact kinds, hashes complete source/settings, and fails if a build changes qualified source. |
| Scripts/CI/Invoke-AuthoritySmoke.ps1 | Real hostile-client wire scenarios and exact authoritative outcome assertions. |
| Scripts/CI/Invoke-CombatLoad.ps1 | Real process ramp, capacity denial, combat/impairment/recovery/churn, resource sampling and acceptance gates. |
| Scripts/CI/Measure-LoadReliability.ps1 | Joins unique client requests to server acceptances and writes action latency/reliability evidence. |
| AgentTools/Invoke-AuthorityQualification.ps1 | Runs named sequential qualification stages on four matching completed artifacts. |
| AgentTools/ArchiveAuthorityQualification.ps1 | Requires matching final gates, redacts credentials, archives evidence/hashes and produces the qualification receipt. |
| AgentTools/Invoke-AuthorityCoverage.ps1 | Continues independent profiles after a failure while preserving every failed result. |
| AgentTools/Review-InputTiming.ps1 | Offline estimate of emitted command lead using common-QPC server snapshot brackets; not packet-arrival measurement. |
| AgentTools/ArchiveAuthorityDevelopmentCheckpoint.ps1 | Retains a development milestone with qualified=false and explicit unresolved load failures; does not weaken full qualification. |

Test-only classes AuthorityAttackScenario, AuthorityIngressAudit, AuthorityAcceptanceAudit, CombatLoadScenario, SmokeMonotonicClock and CapsuleSmokeAgent are compiled only with CAPSULE_SMOKE_TESTS. Test requests enter ordinary owner input or the installed real network wrapper; the server validation pipeline stays active. Accepted-action journals are bounded memory records, written when the test stops. Their diagnostic clock never authorizes actions. Ordinary release excludes these hooks and the runtime Unity Pipeline endpoint.

Follow one attack through the actual callbacks:

1. CapsuleInputReader captures local UI/keyboard/pointer intent. CapsuleMotor.UpdateInput and GetFinalInput expose the recorded input to PurrDiction. The ordinary delivery cache can repeat a frozen command; it preserves the original identity, tick and aim.
2. The server's installed input receiver checks the actual sender against identity ownership. QueueInput invokes CapsuleMotor.SanitizeInput, which calls Validate. Client prediction also validates its copy, but that does not replace server validation.
3. CapsuleMotor.Simulate calls AbilitySimulation.Begin for permission and phase handling, then CapsuleSimulation.Step for movement under the resulting status rules. Respawn/recovery use explicit state transitions. SpawnPending creates committed transients inside the actor's native predicted creator scope.
4. CombatWorld.Step runs its late pass after actors move. It gathers actors and transients in stable identity order, stages bounded queries/hits, checks completed hit identities, then applies CombatEffects and ModifierEffects. Its rollback tick guard prevents reapplying the same world step.
5. PurrDiction delivers verified state. Clients correct/replay their predicted copy; CapsuleMotor.LateUpdateView calls CapsulePawnView.Render for presentation. UI and damage-number readers consume state; they do not choose damage or authoritative victims.

```mermaid
flowchart LR
  A[Local controls] --> B[Recorded owner input]
  B --> C[Server sender and ownership checks]
  C --> D[Sanitize and validate intent]
  D --> E[Movement and ability simulation]
  E --> F[World queries and completed hits]
  F --> G[Server state and verified snapshots]
  G --> H[Client correction and presentation]
```

## Reproduce the verification

Use a separate source copy for batch builds, leaving the original as the editable UVCS workspace. Do not copy Library/Temp/Build from another Unity project. Keep the installed Unity/package revisions pinned. Run the project's ControllerBuild.RunBatch through Unity CLI; it executes all 1493 custom checks and builds smoke/release client/server. Inspect all four build-manifest.json files: sourceDigest/configuration must match and status must be completed. A build that changes settings must be investigated and rerun from stable source; do not remove the digest guard.

From PowerShell, invoke the script below with your actual isolated project path:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\AgentTools\Invoke-AuthorityQualification.ps1 -ProjectPath 'C:\path\to\verification' -Stage capacity-baseline
```

Stages are capacity-baseline, impaired, burst, recovery, functional. Run them sequentially. The first two run 600s combat at 30 real clients after 2/8/16/30 ramps. Burst/recovery run at least 120s. The authority wire test is a separate Scripts/CI/Invoke-AuthoritySmoke.ps1 invocation; its optional NonLoopbackAddress must refer to your own machine and only exercises this local test server. Never aim hostile-input tooling at someone else's service.

The runner owns its child processes and stops them at completion/failure. It stops for physical-memory pressure below768MiB. GUI Editors are closed during load to leave room on this16GiB machine. Clients render no graphics and target30frames/s; server simulation is60Hz. Trace/feed are off for primary load; sampling and test journaling overhead remain included in measurements.

## Read the data correctly

Each run has a unique TestResults folder. result.json is the pass/fail conclusion with source identity and parameters. events.json records joins, stages, outage/churn and failure timing. timeseries.csv/ndjson retain per-role resource/network/tick samples; metrics.json summarizes them. clients-summary.json contains per-client contributions/RTT/acceptance/pose convergence. server.performance.json describes instrumented forward/prediction work; its histogram percentiles are estimates and maximums remain relevant.

Client requests.csv and server.acceptances.csv retain exact identities. action-latency.csv joins them; action-reliability.json gives unique attempted/accepted counts and emission-to-acceptance latency. Intentional outage losses are allowed only in the recovery profile and are still listed. A high acceptance percentage does not excuse duplicate or unauthorized damage. Recorded RTT is the framework estimator, not a per-packet capture.100ms/20ms/3% flags describe simulator configuration, not measured WAN conditions.

Client emission journals count attack Press requests and the acceptance journal counts committed activations. The raw server.ingress.csv journal also records equip, modifier selection and release commands observed at the owned-input sanitizer; action-latency.csv measures Press-to-activation only. Functional suites check the other command types. A transient lastFailure can reset on the next accepted action, so rejection-reason counters and retained snapshots matter. The qualification explicitly records any remaining unknowns.

Failed runs may stop before metrics.json or clients-summary.json is produced. Read result.json, events.json, the raw time series, server-final.json if available, and the journals; missing summaries never imply a pass. A memory-floor stop before the steady combat window is incomplete coverage. The supplementary input-timing.csv/json estimates command lead from common-QPC server-sample brackets; it does not measure packet arrival or establish the transport's drop mechanism.

Failures remain in the evidence with their own source identities. A later pass does not erase an earlier engine warning, harness bug or test failure. Batch logs can contain Unity authentication arguments: raw logs stay ignored locally; the archival tool removes both the credential flag and its following value. Build/TestResults/Library remain outside source control; retained evidence and binary hashes make a published checkpoint reviewable.

## Decide what comes next

Read the final qualification results before interpreting this as a public-ready game. The lab demonstrates named local Windows Mono behaviors; public authentication/session policy, transport hardening, operational rate limits, metrics/alerts, WAN/cloud tests, long soaks, target hardware and supported deployment backends remain separate work. A player-hosted server owner can alter their process; use a dedicated server for independent authority.

If a regression appears, preserve the failing run and its source/configuration first. Fix in the original, rebuild matching endpoints, repeat the failed condition and affected regressions, then publish a new reviewed changeset. To compare backwards, use UVCS history and the previous retained evidence; do not overwrite an older qualification archive or update the clone independently. Avoid accepting uncommitted changed scenes/settings as a release identity.

For the open load issue, the next useful experiment separates the dedicated server and load generators onto different machines and samples the pinned prediction manager's input slack, pacing and lead alongside profiler traces. Compare a shared-machine and distributed run at identical action rates. This would distinguish generator scheduling limits from server/package behavior more reliably. Keep original command expiry, authority checks and duplicate protection intact. Native prefab pooling is a separate optimization requiring reuse, ownership, state-reset and rollback qualification; its guard remains enabled.

A fast Editor session restart once logged UDP5000 already in use. The repeated connected-console check passed after waiting for exclusive port release and lifecycle settling. Stop the clone before the host and allow shutdown to finish before starting another host. The verification runner checks port availability; it does not kill arbitrary port owners. This observed restart edge and the retained startup pacing warning are documented limits, not silently suppressed logs.