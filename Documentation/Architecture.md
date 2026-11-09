# Architecture

`Assets/Game/Scenes/ControllerLab.unity` composes the network manager, prediction world, shared configuration, authored level and training UI. `Assets/Game/Config` contains the network/predicted-prefab registries and contracted gameplay data. Preserve their asset GUIDs and review registry changes across client and server.

## Runtime

The game compiles into `CapsuleGame.Runtime`. PurrNet handles connection, admission, ownership and network infrastructure; PurrDiction handles owner input, predicted state, server simulation and reconciliation.

- `CapsuleInputReader`, `CombatInputCapture` and `InputCaptureClock` collect and latch local intent. UI queues intent rather than assigning authoritative gameplay outcomes.
- `CapsuleMotor`, `CapsuleSimulation` and combat simulation advance input/state. State includes consumed action sequences and timing/resource data required by replay.
- `CombatWorld` performs its late simulation pass after actor movement. Projectiles, areas, hurtboxes and effects use the existing contracted bounds.
- Pawn view, camera, overlay and damage-number presentation consume appropriate view/verified state. They are distinct from authoritative effect application.
- `ControllerContract` and `CombatContract` define compatibility and gameplay limits. A state/schema or behavior change can require protocol/content revision and matching builds.

Movement and combat currently reference one another. They intentionally remain in one runtime assembly; extracting them requires a separate dependency refactor. This migration does not introduce a second implementation of the simulation.

## Editor and verification

`CapsuleGame.Editor` contains scene/prefab authoring, contract validators, the eight regression gates and `ControllerBuild`. It references runtime and its required Editor dependencies. No Editor assembly is shipped to players.

`ControllerBuild.RunChecksBatch` invokes the existing gates; `RunBatch` also creates smoke/release client/server builds. Source provenance covers Assets, Scripts, ProjectSettings, package manifests and the embedded SDK. Smoke and diagnostic code is controlled by per-build defines, with release-assembly inspection checking its exclusion.

## Dependencies

PurrNet is pinned to `ac449b34c66371911d438db56f8b1bd2a1ecd169`. PurrDiction 1.4.1 is embedded because V0.2.0.7 requires the [local clock correction](PurrDiction-Clock-PatchV0.2.0.7.md). See [the maintenance decision](Decisions/0001-PatchedPurrDiction.md). ParrelSync 1.5.3 is preserved as an imported Editor dependency.

The multiplayer framework's current online documentation may describe APIs newer than the installed revision. Use the installed source and committed dependency versions when assessing compatibility.
