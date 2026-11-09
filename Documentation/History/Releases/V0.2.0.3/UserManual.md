# User manual — V0.2.0.3

This is the raw multiplayer controller/combat testing facility. Each player has the same six attacks, one local HUD and one independently owned predicted capsule. The server decides legal movement, casts, contacts, damage and resources. The local client predicts its own inputs so control responds immediately, then reconciles against authoritative state.

For the unchanged controller/combat foundations and their earlier validation, retain [V0.2.0.2 manual](../V0.2.0.2/UserManual.md). This document describes the current controls and the equipment/UI changes. [Changelog](changelog.md), [implementation plan](plan.md) and [qualification](../../../Training-QualificationV0.2.0.3.md) explain decisions and evidence.

## Start a local session

1. Open Assets/Game/Scenes/ControllerLab.unity in the original Unity Editor and its ParrelSync clone.
2. Play the original first. It hosts the local session. Wait for its player/HUD, then Play the clone, which connects as a client.
3. Both players spawn at the same authored point. Their capsules overlap by design. They still have colliders, ignore each other for locomotion, and collide with the world. Training attacks ignore other players entirely, including projectile obstruction.
4. Save source, scenes and authored assets in the original Editor. The clone is for testing. ParrelSync's clone-save warning is a protection, not a request to create a second project version.

Each admitted client receives the HUD automatically; it is not attached manually to each remote capsule. A scene/session presenter finds the local owned pawn after spawning. There is no HUD per remote player. Before connection, the UI can show connection state but attack controls remain disabled.

## Controls

| Input | Action |
| --- | --- |
| WASD | Camera-aligned walking |
| Shift | Run,30% faster |
| Ctrl | Existing dash at200% speed,2s cooldown |
| Space | Jump; existing grounded/slope/fall rules |
|1 /2 /3 /4 /5 /6 | Equip Strike / Bolt / Ray / Ground Box / Channel / Charge |
| Click attack slot | Equip that attack without firing |
| Mouse wheel over world | Cycle the six attacks |
| LMB | Use selected attack; hold for Channel/Charge, release Charge |
| RMB or Shield button | Request Shield |
| H or ? | Open modal help; H/Escape/close dismiss it |
| F1 / Lab | Open or close nonmodal inspector |
| Volumes | Toggle available combat geometry diagnostics |
| F2 / F3 / F4 | Existing diagnostic source / freeze / older-record controls |

Ordinary attacks remain press-to-use; holding LMB does not repeatedly fire them. Gameplay is blocked while help is open. Clicking a panel and dragging into the world does not become an attack. Switching while LMB is already held requires a fresh press for the new attack. Lost focus cancels the local gesture. A UI input gate improves intent handling; server validation still protects gameplay if a client bypasses it.

## Read the HUD

The amber slot is the equipped attack. Individual cooldown labels continue when you switch weapons. The summary shows how to operate the selected attack and its mana cost; hover a slot for its descriptor details. The thin cast bar reflects the current combat phase. Health/mana/dash status are at the bottom. Rejection feedback explains legal failures such as insufficient mana or cooldown.

The aimed target panel displays a non-player combat target's verified health when the aim ray can see it. World occlusion and other targets affect selection; players are excluded. It is not an exact damage-per-second meter. Labels refresh around10Hz; selection/progress receive more immediate local presentation updates. Prediction can briefly differ from the next server update.

The inspector displays player, network and collision diagnostic information. RTT is the network's observed round-trip value. A configured100ms delay at both simulated endpoints can produce roughly200ms or more measured RTT. Source labels distinguish predicted/server/history records. Freeze stops record inspection, not gameplay. Bounded trace feeds can drop old records; their counters do not constitute a complete combat ledger.

Yellow geometry previews the selected attack. Other diagnostic records describe actual predicted or authoritative query geometry. They use shared shape descriptors, but a preview is not proof of a server hit, and historical records are not necessarily the world's current pose. Ordinary releases retain gameplay UI while volume/source/freeze/history implementations are stripped and those controls report unavailable.

## What weapon switching means

Equipment is a selected ability, not an inventory item or animation rig. Everyone has all six choices. New join: Bolt. Combat respawn: preserve equipment and existing cooldown/history semantics. Disconnect/rejoin creates a fresh pawn.

An equip request consumes ordinary command ordering and validation. You cannot activate an unequipped primary by sending its ID. Shield is a separate action and cannot be equipped. Switching does not restore mana or bypass recovery/cooldowns.

A running Channel or held Charge is canceled when switching away. Charge does not fire as a side effect of switching/releasing the old gesture. An attack that has already committed, including a projectile/area, continues with its original ability, aim and activation identity. Input buffering for the old unexecuted primary is cleared so it cannot surprise you after switching.

## What runs behind the screen

```mermaid
flowchart LR
  Hardware[Mouse and keyboard] --> Capture[CombatInputCapture]
  UI[HUD button intent] --> Capture
  Gate[LabUiInput and CombatGestureGate] --> Capture
  Capture --> Delivery[Bounded frozen command delivery]
  Delivery --> Owner[Owned predicted input]
  Owner --> Predict[Local prediction]
  Owner --> Authority[Server simulation]
  Authority --> State[Authoritative state and reconciliation]
  State --> HUD[Local HUD]
  Authority --> Queries[Combat queries and effects]
  Queries --> State
```

PurrNet supplies connections, admission, ownership, spawning and transport. PurrDiction supplies tick input/state history, prediction, reconciliation and replay. Movement and combat run in that shared simulation path. UI Toolkit is local presentation; it never directly sets server health, equipment or cooldowns. An equip click queues an intent, not an authoritative assignment.

The server applies sequence/life/tick checks, equipment rules, recovery/cost/cooldown rules, aim bounds, shape/contact eligibility and effect budgets. Compatibility admission checks protocol/content/configuration before admitting a pawn. The local admission mechanism is for this lab; a public service still requires production identity and deployment work.

## Code and asset map

Paths below are relative to the project. Runtime C# is under Assets/Game/Runtime; combat code is in its Combat subfolder.

| File/component | Responsibility and important calls |
| --- | --- |
| ControllerContract | Release/protocol/configuration fingerprint, movement/world constants, SharedSpawn. Changing gameplay semantics requires compatible identity changes. |
| LabSessionBootstrap / LocalLabAuthenticator | Choose local host/client role, run compatibility admission and deny mismatches before spawning. |
| CapsuleMotor / CapsuleSimulation | Owned predicted state and tick simulation, server/replay motion, grounding, slopes, jumping, dashing. |
| CapsuleInputReader | Collect movement/action edges and combat input; RequestWeapon/RequestShield forward local UI intent. |
| CapsulePawnView / IsometricCamera | Present pawn and camera; movement basis follows the established camera-aligned contract. |
| CombatInputCapture | Capture seeds per life, samples once per Time.frameCount, checks focus/UI/alive state, queues Equip/Press/Release and held flags; Read copies bounded frozen commands into tick input. |
| CombatGestureGate.Sample | Pure local press/hold/release ownership, drag capture, focus neutralization and switch-while-held protection. |
| LabUiInput | Session-local pointer/modal delegates installed by the HUD and removed on teardown; no simulation authority. |
| CombatCommandDelivery | Bounded frozen edge delivery/pruning; commands retain original tick, sequence and aim for validation/replay. |
| CombatState / CombatContract | Value-type predicted combat state including equipped and committed ability; command/ability definitions and training CanTarget policy. |
| AbilitySimulation | Validate/consume ordered commands; equip/cancel/buffer/recovery/cost/cooldown/cast/respawn rules. Start rechecks equipment, rather than trusting a buffered request. |
| AbilityCatalogue / CombatShape | Immutable skill descriptor data and query geometry shared with diagnostics. |
| CombatWorld / CombatQueries | Bound work and resolve contacts/effects. Player eligibility is filtered before blocking-contact selection and rechecked before damage. |
| CombatActor / Hurtbox / CombatDummy | Target identity, verified combat state, query shape and training target behavior. |
| CombatProjectile / CombatArea / CombatEffects | Existing committed projectile/area lifetime, effect/damage and replay behavior. |
| SessionOverlay | One client HUD, cached element/button bindings, local owner lookup, input gating, vitals/cooldowns/progress, verified target ray, responsive sizing and teardown. OnEnable skips headless graphics; server builds omit presentation. |
| CombatDebugView / CombatTraceHub | Optional selected-attack preview and bounded labelled query/history feed. New inspector controls reuse these; no second interactive IMGUI HUD. |
| UI/TrainingHud.uxml/.uss/.tss | Structure, charcoal/amber styling and default runtime theme. |
| UI/TrainingPanel.asset | Authored panel configuration; the presenter instantiates a runtime copy for scaling. |
| Editor/TrainingHudAuthoring | Original/Edit Mode migration and validation of UI assets, one shared spawn and scene references through Editor APIs. |
| Editor/ControllerSceneBuilder / contract validators | Reproducible authored lab and required shared-spawn/UI/content checks. |
| Editor/TrainingChecks |43 deterministic equipment/order/gesture/contact assertions. |
| Editor/NetworkTrainingUiProbe / NetworkCombatProbe | Real UI/keyboard test input through ordinary owner upload and independent server observations; Editor-only. |
| Editor/ControllerBuild | Preflight, source digest, four Windows artifacts, manifests and source/settings drift rejection. |
| CapsuleSmokeAgent / CombatSmokeScenario | Smoke-only independent-process input/reporting; absent from ordinary release assemblies. |
| AgentTools | Review/desktop/evidence helpers outside player compilation. TestResults and Build are generated/ignored; selected evidence is archived explicitly. |

## Validation and how to decide

Read the [qualification report](../../../Training-QualificationV0.2.0.3.md) for the final identities, profiles, exact results, failures and evidence archive. Current unit-style gates are103 movement +101 combat +43 training and14 geometry/trace. The101 older combat cases explicitly arrange equipment to isolate existing mechanics; the43 new cases exercise actual equip legality and ordering. Connected probes additionally test UI events and actual server results.

Local Windows results establish the documented lab scope. They do not establish internet fairness, hostile public hosting, all hardware/platform performance, zero GC or production readiness. The new training rule deliberately removes PvP, so this version cannot qualify player-versus-player combat. Long-run timings include a shared development machine; compare like-for-like conditions.

To move forward, first judge controls, target readability, shared spawning and UI behavior in both Editors. Then decide whether to add inventory/design rules, PvP/friendly-fire presets, animations or public identity/hosting. Each changes a different contract. Preserve the raw deterministic path before adding visual timing or server-trusted administration.

To move backwards, use the published UVCS checkpoint for this version or baseline V0.2.0.2/cs7 as a complete source revision. Stop both Editors first and move the original workspace coherently, then let the clone reimport. Mixing old/new individual network state files creates compatibility errors. Saving a file is local; UVCS check-in creates the named recoverable version. UVCS history/publication receipt, rather than this document's filename, establishes what was actually published.
