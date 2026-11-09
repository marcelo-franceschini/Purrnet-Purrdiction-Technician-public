# Raw combat lab — V0.2.0.2

V0.2.0.2 raw combat checkpoint, validated 2026-11-07 for Windows x64 Mono and the declared ControllerLab tests. Read the [qualification record](../../../Combat-QualificationV0.2.0.2.md) and [retained evidence](../../../Evidence/V0.2.0.2/README.md) for exact scope. This follows V0.2.0.1 / changeset 6; UVCS history identifies the actual changeset containing this version. Saving a file locally does not automatically publish a revision.

## What you can do

Open `Assets/Game/Scenes/ControllerLab.unity` in the original project and its ParrelSync clone. Start the original before the clone. The original runs the authoritative host; the clone owns its own predicted player. All admitted players spawn with the same controller. This local host can cheat by controlling its server: public play eventually requires a separately operated dedicated server.

| Input | Action | Provisional rules at 60 simulation ticks/second |
| --- | --- | --- |
| WASD | Move relative to the camera | One capsule motor handles world collision and slopes. |
| Shift | Run | 1.3 times walking speed. |
| Ctrl | Dash | Twice walking speed, 0.15 seconds, 2 seconds between starts. |
| Space | Jump | Gravity, ceilings, support and landing use the existing motor. |
| Left mouse | Box Strike | 20 damage; 6 windup + 6 active + 12 recovery ticks; 30-tick cooldown. |
| Right mouse | Bolt | 15 damage, 5 mana; radius 0.15, speed 20, range 24; 18-tick cooldown. |
| Q | Historical Ray | 15 damage, 8 mana, range 20; 30-tick cooldown; short stun. |
| E | Ground Box | 25 damage, 15 mana; range 12; 12 windup + 30 delay ticks; 120-tick cooldown; slow. |
| Hold R | Channel | 3 damage and 1 mana each 6 ticks, first pulse after 6 ticks; maximum 120 ticks. |
| Hold/release F | Charged Bolt | Server measures hold duration: under 12 ticks cancels, 12–60 ramps 10–40 damage; 10 mana on legal release, 45-tick cooldown; full charge knocks back. |
| 1 | Shield | 30 shield, 15 mana, 180-tick duration and cooldown; damage consumes shield first. |

Mouse aiming uses the world surface under the cursor. Commands freeze their aim at the input edge; the channel updates aim while held. Aiming at a slope changes the actual 3D direction. Melee remains horizontal. There is no animation requirement and no invisible animation event that enables damage.

Players and targets have 100 health and 100 mana. Living actors regenerate one mana per 6 ticks. Death cancels the cast and schedules a 120-tick respawn. Respawn increments actor lifetime and preserves command history, cooldowns and counters. Falling outside the lab invokes the existing positional recovery and cancels the cast; it does not grant a combat heal.

Slow halves ordinary speed for 30 subsequent movement ticks. Ray stun blocks actions for 6 subsequent movement ticks. Cast movement restrictions multiply with slow. Ground Box windup stops ordinary movement; Strike windup/active, channel and charge halve it. Jump/dash requests and stun interrupt eligible casts. Forced motion uses the capsule motor, so world collision still applies. Stairs are authored ramps; there is no stair assist.

The included families are finite melee box sweeps, swept sphere projectiles, a finite historical ray, a delayed area, a live channeled sphere sweep, a charge and a self shield. Homing, chain attacks, rotating weapon arcs, persistent fields, summons, combos and designer targeting modes need their own contracts and validation.

## Reading the collider debugger

These are runtime wireframes, so they work without Scene Gizmos. Curved outlines are sampled wire representations of the same primitive parameters used by physics; they do not replace PhysX collision tolerances.

| Color / control | Meaning |
| --- | --- |
| Gray | Current fixed hurtbox, separate from smoothed graphics. |
| Yellow | Aim/area preview or pending area. A preview is not confirmation of damage. |
| Cyan | Local prediction's query result. |
| Magenta | Query recorded by the server, delivered through the diagnostic feed. |
| Green | Target/contact shape. Applied damage is a separate effect record. |
| Orange | Historical target shape or world contact, according to the label. |
| Red | Rejected/failed query. |
| F1 | Show/hide wireframes and diagnostic HUD. |
| F2 | Both sources / predicted / server. |
| F3 | Freeze the selected record for inspection. Gameplay keeps running. |
| F4 | Select an older retained record while inspecting. |

Each record identifies session, actor/lifetime, activation, simulation tick, query ordinal and target/lifetime. Historical rays show the requested prediction tick, resolved collider query tick and the native sampled pose. The installed package may interpolate or choose a nearby sample; the UI does not claim access to source snapshot indices that the package does not expose.

The ring and server queue are bounded at 256 records. HUD drops include evictions and queue drops. The feed is unreliable and sampled/bounded; absence of a record does not prove absence of a server action. A reconstructed verified client query is never labelled as a server trace. Ordinary release builds compile out the drawing/feed implementation. Diagnostics require the per-build `CAPSULE_COMBAT_DIAGNOSTICS` symbol; test input additionally requires `CAPSULE_SMOKE_TESTS`.

## Front to back

```mermaid
flowchart TD
    Hardware[Keyboard and mouse] --> Capture[CombatInputCapture: freeze bounded command edges]
    Capture --> Input[CapsuleInputReader: movement and combat input]
    Input --> Prediction[PurrDiction input history and owner upload]
    Prediction --> Motor[CapsuleMotor: validate state, then move capsule]
    Motor --> Spawn[Pending bolt/area creation in the instigator context]
    Spawn --> Late[CombatWorld LateSimulate: queries after all actors move]
    Late --> Batch[Deterministic damage/effect batch]
    Batch --> State[Actor state: health, mana, phase, cooldowns, lifetime]
    State --> Correction[Authoritative snapshots, reconciliation and replay]
    Late --> Trace[Optional labelled query/effect diagnostics]
```

PurrNet handles connections, admission, players, transport and optional diagnostic messages. PurrDiction handles fixed simulation ticks, input/state history, ownership policies, prediction, replay, predicted object lifecycle and the historical collider query integration. Both are needed here. Adding a separate attack RPC would create a second timing/input path and is not how these skills work.

The client submits intent: skill, trigger, sequence, actor lifetime, tick, finite aim and held state. It cannot choose damage, mana, cooldown, health, charge strength or a victim list. The server runs the same legality and collision code from its own state. Prediction makes the owner responsive; corrections replace the client's guess. Prediction is not an authorization boundary.

Commands have a bounded 4-entry batch and 6-tick freshness window. The local delivery cache repeats the same frozen command within that window so a missed input tick need not lose the press. Original identity, aim and timestamp stay unchanged; expiry never moves forward. Recent duplicate delivery is inert, including a previously rejected request. Sequence consumption is wrap-aware. Wrong lifetime, future/expired commands, unknown skills and malformed aim cannot become casts. Recovery buffering retains a bounded newest eligible request and does not replay an old input burst after a stall. Missing held input has 6 ticks of grace, then cancels channel/charge; it cannot invent a charge release. A legal accepted cast pays once; interruption does not refund costs/cooldown. Charge pays on its legal release.

An actor creates its pending bolt/area after its own movement, inside that actor's native simulation context. This gives each instigator a stable framework spawn creator when players cast simultaneously. After all actors move, the world gathers them in stable predicted-ID order, generates melee/ray contacts, advances transients in ID order and applies the hit batch. There is no extra frame delay for that separation. Effects become relevant to subsequent movement. All hit eligibility is collected before applying damage, allowing simultaneous lethal trades under the documented ordering. Shield is current state, including for historical rays; historical geometry does not rewind health or resources.

Players and targets use a fixed trigger capsule on layer 9 (`Hurtbox`), height 2/radius 0.4/center y=1. Their locomotion controller is on layer 8 (`Player`). Combat queries include world solids and hurtboxes, exclude locomotion capsules, ignore the source and dead actors, and prioritize a coincident world blocker. Fixed hurtboxes sit beside `Graphics`, not under interpolation. ColliderRollback stores only this hurtbox for 0.5 seconds. Historical rays use the original command tick and native view-offset history, with a total 0.15-second cap relative to current server time; delivery delay cannot extend it. View offsets are forwarded for replay of other players' rays. Missing history fails closed instead of silently hitting a live pose.

Projectiles use sphere sweeps, including initial overlap, rather than relying on rendered movement or trigger callbacks. Areas and melee use finite box queries and per-victim world visibility. Melee maintains a fixed actor/lifetime victim ledger. Paid release-time placement failure does not refund the area. Already released bolts/areas can persist across caster death but disappear if their source actor is deleted. Their attribution keeps the original lifetime.

Limits are part of compatibility: 16 actors, 64 bolts/8 per actor, 32 areas/4 per actor, 16 victims per activation, 256 broadphase candidates, 1,024 late-pass physics query work units and a 2,048-entry damage batch. Queries retry a 64-entry scratch result with 256 entries; saturation fails closed rather than choosing an arbitrary prefix. Placement validation has a separate fixed per-command query bound. Increasing these limits requires measurement, identity changes and new tests.

## Source map and calls

All runtime paths below are under `Assets/Game/Runtime/`; authoring/tests are under `Assets/Game/Editor/`.

| File | Important responsibilities and calls |
| --- | --- |
| `CapsuleInputReader.cs` | Reads existing movement and calls combat capture; emits one owner input stream. |
| `Combat/CombatInputCapture.cs` | Latches frame edges, projects mouse to world, freezes command payloads, neutralizes focus loss. |
| `Combat/CombatCommandDelivery.cs` | Bounded local retransmission of frozen commands; prunes by lifetime/original expiry without becoming gameplay authority. |
| `CapsuleMotor.cs` | `Simulate` calls `AbilitySimulation.Begin`, `Respawn`, `CapsuleSimulation.Step` and decays external velocity. |
| `CapsuleSimulation.cs` | Shared capsule movement/collision, slope/support, jump/dash/fall recovery and combat movement constraint. |
| `Combat/AbilitySimulation.cs` | `Begin`, `Start`, `ReleaseCharge`, `Cancel`, `Movement`, `ValidPlacement`, `Respawn`: deterministic legality/timers/state transitions. |
| `Combat/CombatContract.cs` | Stable IDs, limits/default values and combat content identity. |
| `Combat/AbilityCatalogue.cs` | Validated ScriptableObject data; installed as a copied runtime catalogue. |
| `Combat/CombatState.cs` | Packed commands/input, phases/resources, cooldowns, per-skill acceptance tally and fixed value victim ledger. |
| `Combat/CombatActor.cs` | Binds a player or target's predicted state and fixed hurtbox; bounded world registry. |
| `Combat/Hurtbox.cs` | Produces the current capsule descriptor and resolves native historical sampled geometry. |
| `Combat/CombatWorld.cs` | `SpawnPending` is called inside the instigator's simulation; `LateSimulate → Step` resolves stable query/transient/batch order after all actor movement, with capacity and overflow bounds. |
| `Combat/CombatQueries.cs` | Nonalloc overlap/cast, initial contact, bounded retries/work, filtering, stable sorting and world visibility. |
| `Combat/CombatShape.cs` | Shared primitive descriptor used by collision and drawing. |
| `Combat/CombatProjectile.cs` | World-driven sweep/lifetime/range, first impact, full-charge knockback and original source attribution. |
| `Combat/CombatArea.cs` | World-driven detonation tick, finite box, visibility, damage/slow and deletion. |
| `Combat/CombatEffects.cs` | Shield absorption, capped health loss, statuses, forced motion and death. |
| `Combat/CombatDummy.cs` | Server-relayed targets; same motor for gravity, slow/stun and knockback. One target patrols. |
| `Debug/CombatTraceHub.cs` | Optional bounded records/feed, replay replacement, server provenance, applied-effect records. |
| `Debug/CombatDebugView.cs` | Runtime line mesh, previews, source filters and record inspection. |
| `SessionOverlay.cs` | Ordinary health/mana/shield/phase/controls HUD, refreshed at 10 Hz. |
| `LocalLabAuthenticator.cs` | Protocol/config/content admission and diagnostic capability opt-in. Local lab identity is not production account authentication. |
| `ControllerContract.cs` | Release/protocol/content identity; movement and installed combat configuration fingerprint. |
| `CapsuleSmokeAgent.cs`, `Combat/CombatSmokeScenario.cs` | Test-build-only coordinator/intent producer; excluded from ordinary release. |
| `CombatLabAuthoring.cs` | Unity-API authoring of catalogue, fixed hurtboxes, transient prefabs, targets and coordinator. |
| `CombatContractValidator.cs` | Build-time checks on actual scene/prefabs/catalogue/history geometry. Does not repair bad configuration during verification. |
| `CombatChecks.cs`, `CapsuleMotorChecks.cs` | Throwing custom regression suites with fresh text/JUnit reports. These are not attributed Unity Test Runner suites. |
| `NetworkCombatProbe.cs`, `NetworkProbeScope.cs` | Editor-only isolated input devices, normal owner upload, cross-Editor authoritative observations and cleanup. |
| `ControllerBuild.cs` | Preflight, source digest, manifests and explicit Windows Mono smoke/release client/server builds. |

The actual editable defaults are `Assets/Game/Config/Combat/RawAbilities.asset`; player prefab is the existing controller prefab, and transient/target prefabs are under `Assets/Game/Prefabs/Combat/`. The scene owns one CombatWorld attached to PredictionManager and six raw targets. Predicted prefab registration is required for bolt/area creation. Do not add NetworkIdentity or attack RPCs to those predicted transient prefabs.

## Validation and deciding the next step

Run the fresh Editor suites through Unity CLI or the provided Editor methods, then use `Scripts/CI/Invoke-ControllerVerification.ps1` against a separate source workspace. `Invoke-StandaloneSmoke.ps1` covers movement, exact admission denials and disconnect/rejoin. `Invoke-CombatSmoke.ps1` covers ordinary combat intent in separate server/client processes and can record bounded legal sustained load with transport simulation. Its latency argument configures the installed transport simulator; measured RTT must be read from reports, not inferred from the flag alone.

`TestResults` and `Build` are ignored by version control. A source changeset alone does not save test evidence or binaries. Keep an explicit evidence archive with matching source digest/configuration/manifests. Development and release artifacts must be distinguished. A successful Editor run is not a standalone pass, a host pass is not a remote pass, and a short impairment sample is not the required long qualification profile.

Fresh original and separate-workspace checks passed 103 movement + 101 combat cases; 14 additional geometry/trace checks passed. All seven skills passed independent client/server input, with separate ParrelSync action/outage evidence. Native projectile/area corruption and deletion were corrected, a new client observed live transients through caster death/respawn and cleanup, and moving-target ray/area tests measured stun/slow/resumption. Three 600-second profiles and an eight-client 120-second run passed. These are scoped lab observations; the qualification record explains fixture extensions, measured RTT, diagnostic drops and shared-PC hitch outliers.

Ordinary release assemblies exclude combat diagnostics, test injection and the runtime CLI endpoint. The basic ordinary-release gameplay capture used D3D11; a DX12 presentation attempt failed and is retained as a failure. Do not assume other graphics backends/platforms are qualified. The release capture contained incidental startup Shield input, so its exactly-once claims come from the separate controlled skill runs, not the screenshots.

Read `changelogV0.2.0.2.md` for actual changes and the plan's final execution section for coverage mapping. Public identity/authorization, deployment, hostile network defenses, competitive fairness, a final PvE/PvP ruleset, larger capacity, other platforms and exclusive-machine hitch investigation remain later work. Decide those before expanding the skill catalogue or promising public production readiness. The server host is still a trusted operator, not a secure account service.
