# V0.2.0.2 — raw predicted combat

Validated raw combat checkpoint, 2026-11-07, following V0.2.0.1 / changeset 6. Actual publication and the assigned changeset are established by UVCS history and the local publication receipt; no changeset number is preassigned here.

## Player behavior

Added seven raw skills to the existing controller: LMB Box Strike, RMB Bolt, Q Historical Ray, E Ground Box, hold R Channel, hold/release F Charged Bolt and 1 Shield. Mouse aim uses the world surface. Added health/mana/shield, cooldown and cast phases, slow/stun, capsule-driven knockback, death and scheduled respawn. All admitted players use the upgraded controller. No animations, sounds, VFX, art assets or stair solver were added.

Existing camera-relative WASD, Shift +30%, Ctrl 2× dash with a 2-second start cooldown, jumping, gravity, ceilings, continuous slopes/crests and ramp-backed visual stairs remain on the same motor. Combat constraints feed that motor; no second component writes a competing locomotion root. Fall recovery clears forced motion and interrupted casting while preserving health/resources/cooldowns/request history.

## Files and important calls

| Change | What changed and why |
| --- | --- |
| `Runtime/Combat/CombatContract.cs` | Stable ability IDs, explicit resource/timer/geometry/object/query budgets, immutable catalogue identity, history/rewind/forward-offset contract. Combat semantics now include bounded repeated frozen delivery and total rewind capping. |
| `Runtime/Combat/AbilityCatalogue.cs`, `Config/Combat/RawAbilities.asset` | Seven validated editable definitions; runtime installs a copy so asset mutation is not a hidden mid-match rule change. |
| `Runtime/Combat/CombatState.cs` | Packed command/input and actor state, absolute cooldowns/phases, actor lifetimes, per-skill accepted counters and a fixed 16-entry value victim ledger. Snapshots cannot alias a pooled hit collection. |
| `Runtime/Combat/CombatInputCapture.cs` | Captures frame edges and frozen aim, handles focus/lifetime reset and held channel/charge. It does not compute damage or victims. |
| `Runtime/Combat/CombatCommandDelivery.cs` | Four-entry local retransmission cache. Repeats original identity/timestamp/aim for up to six ticks; expired/future/wrong-life entries disappear. Found and fixed a lost-press reliability issue under actual packet impairment. |
| `Runtime/Combat/AbilitySimulation.cs` | `Begin → Start / ReleaseCharge`, legality, idempotent recent repeats, recovery buffer, resource payment, hold expiry/interruption, `Movement`, `Respawn` and total historical-time clamp. A denied request stays denied when retransmitted. |
| `Runtime/CapsuleInputReader.cs` | Adds combat to the existing owner input stream; current prediction tick drives bounded delivery. |
| `Runtime/CapsuleMotor.cs`, `CapsuleSimulation.cs` | Actor state runs ability legality, then the original typed capsule kernel with movement constraints/external motion. Pending transients are created in the instigator's native context after its movement. Respawn and positional recovery stay distinct. |
| `Runtime/Combat/CombatActor.cs`, `Hurtbox.cs` | Resolve actor state/identity and fixed current/native historical capsule geometry. Hurtboxes sit outside smoothed graphics. |
| `Runtime/Combat/CombatShape.cs`, `CombatQueries.cs` | Shared finite descriptors; nonalloc overlap/casts, initial overlap, static cover, source/dead filtering, stable contact ordering, 64→256 retry, bounded work and safe saturation. |
| `Runtime/Combat/CombatWorld.cs` | `SpawnPending` runs in the instigator's native context so simultaneous casts have stable creator identities. `LateSimulate → Step` resolves queries/projectiles/areas/effects after all actors move. Adds reservations, budgets and deterministic damage batch. Historical rays use original command time within the total cap. A newly spawned actor outside a ray does not globally block it; an actual missing-history contact fails closed. |
| `Runtime/Combat/CombatProjectile.cs` | World-driven swept sphere, range/lifetime/first impact, full-charge knockback, original source-lifetime attribution and predicted creation/deletion. No trigger-callback damage. |
| `Runtime/Combat/CombatArea.cs` | World-driven delayed finite-box detonation, per-victim visibility, slow and predicted deletion. |
| `Runtime/Combat/CombatEffects.cs` | Shield then health, bounded status/external motion, death once and timed respawn. All hits are collected before effects so declared lethal trades remain possible. |
| `Runtime/Combat/CombatDummy.cs` | Static/patrolling server-relayed targets use the same capsule kernel for gravity, slow, stun and knockback. |
| `Runtime/Debug/CombatTraceHub.cs` | Optional bounded query/effect records and admitted server feed; actor/lifetime/cast/tick/per-cast ordinal identities, replay replacement, separate source provenance, counterpart comparison and new-session cleanup. |
| `Runtime/Debug/CombatDebugView.cs`, `Shaders/CombatDebugLines.shader` | Runtime wire mesh and labels; actual primitive dimensions, exterior capsule/sphere-sweep surface, previews, paired differences, historical sampled pose and inspection controls. No physics colliders are created by drawing. |
| `Runtime/ControllerContract.cs`, `LocalLabAuthenticator.cs` | Release 0.2.0.2, protocol 3 and combat content/configuration identity. Diagnostic capability is separate from gameplay compatibility and is not authentication proof. |
| `Runtime/LabSessionBootstrap.cs`, `SessionOverlay.cs` | Contracted locomotion/hurtbox layers, dedicated-server presentation policy, raw controls and health/mana/phase HUD. |
| `Editor/CombatLabAuthoring.cs` | Unity API authoring for player hurtbox/history, catalogue, bolt/area/target prefabs, registration, coordinator and six targets. Forwards view offsets for historical-ray replay; history 0.5 seconds, total query rewind 0.15 seconds. |
| `Editor/CombatContractValidator.cs` | Actual scene/prefab/catalogue checks: single coordinator, target+player count, layer, fixed geometry, exact collider set, graphics separation, CC patch, ownership/relay policies, registry uniqueness/non-pooling, component roles and history/cap/offset settings. |
| `Editor/CombatChecks.cs` | Fresh throwing custom TXT/JUnit regressions for command delivery, timing/costs, hold/cancel, state/life, shields/statuses, collider queries/cover/height/saturation, forced movement and configuration faults. |
| `Editor/NetworkCombatProbe.cs`, `NetworkProbeScope.cs` | Real Input System actions through ordinary upload, authoritative observation, isolated devices, measured blackout restoration and cleanup. Failed focus/interrupted runs stay failures. |
| `Runtime/Combat/CombatPhaseProbe.cs` | Editor-only phase/replay fixture, absent from saved lab and release assemblies. |
| `Runtime/CapsuleSmokeAgent.cs`, `Combat/CombatSmokeScenario.cs` | Explicit smoke-build-only ordinary input scenario, admission negatives, metrics, transport payload counters and PurrDiction telemetry. Legal sustained input starts only after initial assertions. Ordinary release excludes these types. |
| `Editor/ControllerBuild.cs` | Both Windows Mono backends normalized before source hashing; four matching smoke/release client/server artifacts; per-build test/diagnostic symbols; preflight denies permanent symbols. Provenance covers Game assets/metas, Scripts, manifests and selected settings. |
| `Scripts/CI/` | Fresh movement/combat report gates, independent-process movement/admission/lifecycle and seven-skill combat runners, optional impairment/capacity/soak, report-read retries, UTC freshness and owned-process cleanup. Principal combat clients are admitted first so capacity startup cannot randomly place them outside their intended target lane. Server placement rules remain enforced. |
| `ProjectSettings/ProjectSettings.asset` | Bundle version 0.2.0.2; unused template InputActionAsset preload cleared. Controller input reads Keyboard/Mouse directly; the template asset itself remains. |
| `AgentTools/` | Reproducible local inspection/geometry/correction/release-capture/UVCS helpers; excluded from player compilation. Review captured release screenshots/logs before assigning a pass. |

## Authority and collision policy

PurrNet manages transport/admission/players/diagnostic messages. PurrDiction owns fixed-tick input/state history, ownership policies, prediction, replay, predicted object lifecycle and collider-history addressing. Combat uses the existing input stream, with no separate attack/damage RPC.

Server state decides costs, timers, charge duration, hit eligibility, resources, damage and respawn. Historical geometry uses current static blockers and current health/shield eligibility. It does not implement historical parry/invulnerability or full gameplay-state rewind. Missing history and saturated queries fail closed. Already released bolts/areas may survive caster death; deletion of their source actor removes them. Lifecycle identity includes original source lifetime.

The optional debugger is gated by `UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS`, avoiding deprecated Unity DEVELOPMENT_BUILD warnings. Smoke intent additionally requires `CAPSULE_SMOKE_TESTS`. Ordinary release excludes the injector, phase fixture, trace/feed and renderer types. Diagnostics cannot authorize gameplay and have visible bounded loss/evictions.

## Verification and remaining gates

Latest original source checks: **103 movement + 101 combat**. Additional isolated geometry/trace checks: **14**. The original phase spike, host/clone seven-skill actions, 2.40257-second channel outage, client state/pose correction, matching standalone skill/lifecycle runs, three 600-second profiles and the eight-client 120-second exercise are retained as dated evidence. They do not automatically qualify later artifacts after source changes; see exact identities in the qualification record.

Impairment found the single-input-tick lost-press issue; the delivery cache and its regression cases are the resulting implementation fix. An initial runner bug compared local time with UTC and was fixed without changing gameplay. Earlier mismatched build digests were rejected, then build backend normalization corrected provenance. Pipeline reload disposal errors were reviewed; clean fresh checks subsequently left zero console errors/warnings.

Final four matching Windows x64 Mono artifacts share source SHA-256 `b3564bb7c0354db5dd26b7d413dc6a73acac7372087f67f53feafdc919df878b` and configuration `e4709333242fdddc33ec92d549788ede4437cb81ae3a365214d37f0994d70cb1`. Fresh original/separate-workspace suites passed 103 + 101. Three final 600-second profiles, two short impairment cases, final eight-client 120-second capacity and movement/admission/rejoin checks passed. Measured server prediction-work p99 was 1.65–2.48 ms; shared-PC maximum samples reached 101–154 ms. Managed stabilized-window growth stayed below 0.10 MiB. These are scoped measurements, not a complete-process performance guarantee.

Native projectile/area corruption and forced deletion restored original identities/state. Late join saw live transients across caster death/respawn and source cleanup. Moving target Q/E produced 40 damage with measured stun/slow/resumption. Off-ray fresh-actor churn no longer blocks an unrelated historical ray. Controlled client-only cover preserved different predicted/server records and authoritative effects. Final ordinary release assemblies exclude smoke/phase/combat diagnostics and Unity.Pipeline.dll; D3D11 basic release gameplay and mixed diagnostic-server/release-client compatibility were reviewed. Incidental startup Shield input limits the screenshot capture's exactly-once claims; controlled independent-process runs supply those claims instead.

The [qualification record](../../../Combat-QualificationV0.2.0.2.md) names every final run, failures, hardware, RTT semantics, diagnostic drops and fixture extensions. [Retained evidence](../../../Evidence/V0.2.0.2/README.md) includes reports, raw telemetry, captures, manifests and binary hashes; binaries remain in the separate verification workspace. DX12 presentation failed in one capture, and unused URP postprocessing shader startup warnings remain; this checkpoint qualifies the successful D3D11 capture, not DX12 graphics stability.

Scope remains the local ControllerLab, Windows x64 Mono and explicitly measured populations/conditions. Public accounts/identity, operational transport hardening, hosting, cross-platform/AOT, larger populations, advanced attack families, competitive fairness and final game rules remain later work. There is no public-production security certification.
