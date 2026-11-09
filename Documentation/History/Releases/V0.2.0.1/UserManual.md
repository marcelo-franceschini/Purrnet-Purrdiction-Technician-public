# User Manual V0.2.0.1

Written from the installed project source and saved validation evidence on 2026-11-06. The gameplay checkpoint is **V0.2.0.1, Unity Version Control changeset 6, branch `/main`**. This manual documents that checkpoint; writing this document does not create another repository changeset.

Project: `C:\Users\PC\Documents\agents\Purrnet Purrdiction Technician\Game\GameFolder`

## 1. The whole system in one minute

You have a small multiplayer movement laboratory: a capsule, a static obstacle course, a diagonal follow camera, and automatic player spawning. It is a working foundation for a game, with a defined movement contract and repeatable tests. It is not yet a public multiplayer service.

**Your computer reads keys. Your client predicts movement immediately. The server independently applies the movement rules and supplies the authoritative result. PurrDiction corrects the client when its prediction differs.** Other players see verified remote movement through the presentation system.

| Part | Its job |
| --- | --- |
| Unity | Runs the scene, keyboard input, collision queries, capsule movement, graphics, and camera. |
| PurrNet | Connects processes, admits players, supplies ownership/network infrastructure and ticks. |
| PurrDiction | Adds predicted input/state history, simulation, rollback/replay, predicted spawning, and visual smoothing on top of PurrNet. |
| Our C# scripts | Define the actual legal movement, input semantics, local admission, camera, diagnostics, and verification tools. |
| ParrelSync | Opens a second Editor as a client so you can test multiplayer locally. |
| Unity CLI / Pipeline / MCP | Let tools inspect/control the Editor and run verification. They are development tools; the movement rules do not depend on an AI assistant being connected. |
| Unity Version Control, UVCS | Stores explicitly checked-in source checkpoints. Local file saves and Play Mode do not automatically publish one. |

The strongest completed evidence is **103/103 regression checks**, a **Windows dedicated server with two independent standalone clients**, and focused **ParrelSync server/client probes**. Public identity/security, sustained network/performance qualification, and deployment operations remain unfinished.

For a quick decision: keep this checkpoint as the baseline if you like immediate arcade movement, ramp-based stairs, and static-world collision. Reconsider those gameplay assumptions before adding interactions that change them. Complete the public-service gates before opening a server to Internet players.

## 2. How to play and test it yourself

### Start a local multiplayer session

1. Open the original project in Unity **6000.6.8f1** and open [ControllerLab](../../../../Assets/Game/Scenes/ControllerLab.unity).
2. Open `ParrelSync > Clones Manager`, then the existing `GameFolder_clone_0` clone. Open ControllerLab there too.
3. Press Play in the original first. It becomes a **host**, meaning server plus a playable local client.
4. Press Play in the clone. It becomes a **client** connected to `127.0.0.1`, UDP port `5000`.
5. Click inside the Game view you want to control. Only the focused application reads gameplay keys.
6. Stop the clone before stopping the host. Stop both before changing scripts, prefabs, or scene settings.

A standalone ordinary client build starts as a client; a dedicated server build starts as a server. The automated headless test clients explicitly select their client role because the installed networking package treats ordinary batch-mode players differently. Use the provided test runner for that case.

### Controls and exact rules

| Input / situation | Current behavior |
| --- | --- |
| WASD | Camera-relative walk at **5 units/s**. Diagonals are normalized. |
| Either Shift held | **6.5 units/s**, 30% above walk, including while airborne. |
| Either Ctrl pressed | Ground dash at **10 units/s**, twice walking speed, for **0.15 s**. |
| Dash cooldown | **2 s from the accepted dash start**, not from its finish. Rejected requests do not wait in a dash buffer. |
| Dash direction | Current movement intent, or last facing when no direction is held. Direction locks during the dash. Losing ground ends it. |
| Space pressed | Jump of about **1.2 units** on unobstructed level ground. Holding Space does not repeatedly request jumps. |
| Jump and dash together | An eligible jump wins; it cancels dash. Both input requests are consumed. |
| Jump slightly before landing | A **0.10 s jump buffer** can accept it on landing. |
| Jump just after leaving an edge | **0.10 s coyote time** permits it. No double jump. |
| Direction released | Commanded horizontal movement stops immediately; there is no acceleration/deceleration or momentum model. Gravity and other simulation rules continue. |
| Falling below Y = -15 | The same pawn returns to its recorded spawn. Its consumed-action history and existing dash cooldown survive. |
| Another player | Capsules pass through one another. Player body blocking is disabled. |
| Missing network input | Previous ordinary movement can continue for a short **0.10 s grace, quantized by ticks**, then becomes neutral. Gravity, collision, cooldown, and an already accepted dash have their own rules. |
| Application loses focus | Its ordinary keyboard reader supplies neutral movement; this is intentional. Delivery to the server still follows the network path. |

Numbers use Unity world units; the lab treats one unit as approximately one metre. The diagnostic HUD reports **XZ speed**. On a slope this is lower than speed along the surface, so a running capsule can show less than 6.5 while still obeying the contract.

### What to look at

Your owned capsule is **cyan**; remote capsules are **amber**. The small protrusion shows facing. The overlay reports connection status, player owner, grounded/sliding/rising/falling status, horizontal XZ speed, dash readiness, and prediction tick/rate. These are diagnostics, not a finished game UI.

The camera uses a **45-degree heading, 45-degree elevation, 35-degree perspective field of view, and 24-unit distance**. It follows the smoothed graphics, with a focus offset of 0.8 units upward and follow sharpness 15. Despite the `IsometricCamera` class name, projection is perspective. Edit these view settings on Main Camera in Edit Mode and save the scene.

Try both directions on the 25-degree and 40-degree ramps, cross their crests, descend, jump under the ceiling, dash into the thin wall, and climb the visual stairs. The 60-degree slope should block uphill progress. The stair collision is a ramp; visible feet/capsule clearance follows that ramp rather than individual treads.

The floor grid is drawn by a shader on the ground material. It has no separate collision and no overlapping grid-strip objects.

## 3. What runs where, and why we use both networking packages

**Authority** means who decides the result. **Ownership** means which player is allowed to propose input for a pawn. An owner is not allowed to choose authoritative speed, position, jump strength, spawn, or cooldown.

| Process | What it does |
| --- | --- |
| Host in the original Editor | Runs the authoritative server and one local player's client in one process. Useful for iteration. The person controlling a host can modify that server process. |
| ParrelSync clone / ordinary player client | Reads its owner's intent, predicts locally, receives verified results, reconciles, and displays remote pawns. |
| Dedicated server | Runs authoritative networking/simulation without a playable local owner. Our server bootstrap disables camera objects and the overlay. |

PurrNet and PurrDiction are complementary here. Keep **PurrDiction** for movement and state that must replay with movement. Use ordinary **PurrNet** facilities for connection/session infrastructure and future non-predicted features where appropriate. A future inventory or chat feature does not automatically need predicted physics. Combat, moving platforms, or interactions that affect predicted movement need a deliberate shared-timeline design.

Both `CapsuleMotor` and `PredictedTransform` explicitly use **`PredictedIfOwned`**: the owning client predicts; other client copies use server-relayed verified ticks. The server still simulates every pawn. This is the documented [prediction policy](https://purrnet.dev/docs/client-side-prediction/prediction-policies), confirmed against the installed package.

Do not add a second `NetworkTransform` or an independent `FixedUpdate` movement loop to drive this same collision root. That would give two systems control over the same object and bypass the intended prediction history.

## 4. From opening the scene to receiving your capsule

```text
Unity loads ControllerLab
  -> LabSessionBootstrap.Awake sets background/frame/collision policy
  -> NetworkManager starts the configured role and UDP transport
  -> LocalLabAuthenticator exchanges/checks admission data
  -> accepted connection becomes an admitted player
  -> predicted player membership becomes available in the scene
  -> PredictedPlayerSpawner creates a registered PlayerCapsule for that player
  -> ownership is assigned; motor and pose enter the prediction world
  -> local view binding selects the owned capsule and follows its graphics
```

The **Network** scene object holds `NetworkManager`, `UDPTransport`, `LocalLabAuthenticator`, `LabSessionBootstrap`, and `SessionOverlay`. The **Prediction World** holds `PredictionManager`, `PredictedPlayerSpawner`, and eight spawn-point children.

`PredictionManager` enables the built-in **3D Physics, Hierarchy, Players, and Time** systems. It uses Unity 3D physics and a late view pass. It manages prediction physics; our movement does not use a separate ordinary physics loop.

The installed package's `PredictedPlayerSpawner` subscribes to predicted player additions/removals. Its `OnPlayerLoadedScene` avoids duplicate entries; `SpawnPlayerInternal` cycles the authored spawn points, calls `hierarchy.Create`, records the player/object relationship, and assigns ownership with `SetOwnership`. On removal it calls `hierarchy.Delete` and removes that relationship. Initial existing members are handled by `SimulationStart` too.

The player prefab is registered in **PredictedPrefabs** with pooling disabled. The separate **NetworkPrefabs** asset serves ordinary PurrNet registry configuration; it is not a second controller spawner. These are separate systems, not interchangeable lists.

The eight authored spawn points are checked for static obstructions during validation. That does not reserve safe space against future moving obstacles. Rejoining creates a fresh pawn; fall recovery teleports the existing pawn. Player IDs such as `001` and `002` are session networking identifiers, not accounts or permanent character saves.

Admission occurs before promotion to a player, as described in [PurrNet authentication](https://purrnet.dev/docs/systems-and-modules/network-manager/authentication). A live transport connection by itself does not entitle someone to a capsule.

## 5. One key press, through the actual code

The methods below are callbacks called by Unity or PurrDiction. We do not manually call them from a giant game loop.

```text
Local render frames:
  CapsuleMotor.UpdateInput -> CapsuleInputReader.Capture
    records Space/Ctrl press sequence changes

Each prediction tick:
  CapsuleMotor.GetFinalInput -> CapsuleInputReader.Read
    collects direction/run, marks a real sample, includes action sequences
  CapsuleMotor.SanitizeInput -> CapsuleMotor.Validate
  PurrDiction records/uploads owner input and prepares it on the server
  CapsuleMotor.Simulate -> CapsuleSimulation.Step
    computes the legal result using state + input + tick delta + collision

When verified server history arrives:
  PurrDiction restores the relevant state/pose and replays newer inputs

Client presentation after predicted graphics:
  CapsuleMotor.LateUpdateView -> CapsulePawnView.Render
    -> IsometricCamera.Render -> IsometricCamera.Preview
```

The overall tick/rollback pipeline belongs to the package; see [execution flow](https://purrnet.dev/docs/client-side-prediction/flow). Our adapter callbacks above connect game logic to it.

### Example: pressing W

`Read` makes a keyboard vector, then `CapsuleMotor.CameraRelativeInput` flattens the camera's forward direction onto the ground and constructs its planar right direction. W becomes a bounded **world XZ direction** toward the top of the view. The recorded input contains that direction, so the server and replay never read a camera. A modified client can propose any legal direction; camera orientation is not a security credential.

`Validate` rejects NaN/infinite direction components and limits magnitude to one. Its large-value path avoids overflow when normalizing unusually large finite values. `Step` validates again, so direct tests/default input paths use the same protection.

### Example: pressing Ctrl

`Capture` increments a `uint` dash request sequence. `Read` keeps sending the latest value. `ConsumeAction` checks the unsigned advance relative to the last consumed sequence: zero is a repeat; stale/huge advances are rejected; a forward advance of at most 1024 represents one request, not a batch of dashes.

Consumption happens **before eligibility**. An airborne or cooldown-blocked dash is consumed and does not become a surprise dash later. An accepted request starts the authoritative dash timer/cooldown and locks its direction. Counter wrap is supported. These rules prevent replay/repetition of one request from becoming repeated actions; they do not prove a human pressed a key.

### Why `hasSample` matters

A real neutral input is different from no input arriving. `hasSample = true` says a sample exists, even if its movement is zero. Default/missing input has `hasSample = false` and must not consume action counters. Otherwise default zero could look like a valid wrap after `uint.MaxValue`.

Framework repetition is disabled on both the manager and motor. `ResolveContinuousInput` instead records the last movement/run intent and its missing age **inside rollback state**. It can reuse that intent briefly, then clears it. A genuine neutral sample stops ordinary motion immediately when simulated; a missing sample uses the bounded fallback. An outage does not freeze gravity or reset a cooldown.

At 60 Hz, a tick is approximately 16.67 ms. Timer comparisons are discrete, so grace behavior has tick quantization rather than a guarantee of exactly 100.000 ms of wall-clock travel.

## 6. How movement, slopes, jumping, and falling are calculated

`CapsuleSimulation.Step` is the single typed movement kernel used by prediction, authoritative simulation, and behavioral verification. It rejects invalid `dt` values; accepted deltas are finite, above zero, and at most 0.1 s.

The important work happens in this order:

1. Validate input; consume real action requests; resolve continuous-input fallback.
2. Advance cooldown, jump-buffer, and detachment timers.
3. `Probe` the supporting surface and decide grounded/sliding state and coyote eligibility.
4. Admit jump first, otherwise admit a legal ground dash.
5. Apply grounded surface movement or airborne gravity/steep-slope behavior through `CharacterController.Move`.
6. Stop upward motion if the controller reports a ceiling hit.
7. Probe again; when allowed, perform a separate bounded downward snap and check support again.
8. Record actual velocity, update facing, and recover an out-of-bounds/invalid position when needed.

### Collision root versus graphics

```text
PlayerCapsule root: unit scale, upright, Player layer
  CharacterController       collision and swept movement
  PredictedTransform        pose history/restoration and graphics smoothing
  CapsuleMotor              input/state adapter
  CapsuleInputReader        local keyboard intent
  CapsulePawnView           ownership color/local binding/camera dispatch
  Graphics                  smoothed child; no colliders
    Body                    visible capsule
      Facing                visual direction marker
```

There is **no Rigidbody**. `CharacterController.Move` performs movement/collision; our kernel supplies gravity. `PredictedTransform` maintains pose separately from `MoveState`, and its **Character Controller Patch** is required for correct controller/pose restoration. Graphics can be smoothed without changing authoritative collision.

The root and its ancestors must have unit scale, and the root must remain upright. Visual mesh scaling is a separate concern. Do not resize the player by scaling its collision root or adding colliders to `Graphics`.

### Support and slopes

`Probe` performs a downward sphere cast with an inset radius. It returns whether a surface was found, its normal, separation, whether its angle is walkable, and whether it is close enough for actual contact. Finding ground nearby does not automatically permit a ground dash/jump.

`Surface` projects commanded movement onto the supporting plane and restores the intended vector length. Therefore **speed along a walkable slope** remains 5 or 6.5. On a straight 40-degree climb, 5 along the surface is about 3.83 in horizontal map distance per second. That explains the HUD reading.

Ground attachment is a separate downward move, limited to **0.15 units**, requiring previous grounding and other eligibility checks. Jump detachment prevents it from pulling the player back down immediately. It is not an unlimited ground magnet or a stair-climbing feature.

Above the **45-degree slope limit**, the kernel removes uphill intent against a contacted steep face and adds a downward slope component based on slide speed 5. This supports the tested static lab; it is not a complete arbitrary-terrain/moving-platform solver.

The support mask is `1`, meaning **Default layer only**. This mask controls ground queries; Unity's collision-layer matrix separately affects controller collision. Players are on the Player layer and player/player collision is ignored.

### Why crests and stairs need correct map geometry

The original crest stoppage came from overlapping ramp/landing boxes creating an internal vertical collision face. The current ramps use continuous closed ramp-and-landing meshes without that internal riser. `Geometry/Ramp25.asset`, `Ramp40.asset`, `Ramp60.asset`, and `Ramp30.asset` hold these meshes; Ramp30 backs the visual stairs.

`stepOffset = 0` deliberately disables stair assistance. Decorative stair treads have no colliders. Future maps must preserve continuous ramp collision and sensible seams. This removes the need for a stair algorithm, but map collision still needs authoring and regression checks.

### Jump, dash, and recovery details

Jump starts with upward velocity `sqrt(2 * gravity * jumpHeight)`, about 7.75 at gravity 25 and height 1.2. Air motion integrates gravity with a fall-speed cap of 35. Ceiling collision cancels upward velocity. Horizontal air control remains immediate; there is no inherited momentum/stamina/crouch system.

When dash ends partway through a tick, its portion is swept first, then ordinary movement uses the remaining time. Combining them into one displacement would change collision order. Unobstructed dash travel is about **1.5 units**.

Below the kill plane, or for a detected invalid position, the kernel temporarily disables the controller, restores the recorded spawn, and re-enables it. Motion/temporary action windows/fallback are cleared; consumed sequences, activation history, and active cooldown remain. `recoverySequence` increments. The view waits for verified recovery information before resetting interpolation and snapping camera focus, avoiding presentation side effects during replay.

## 7. Input and state: what is remembered and who owns it

### `CapsuleMotor.MoveInput`: proposed intent

| Field | Meaning |
| --- | --- |
| `move` (`Vector2`) | World X/Z movement intent, bounded to length one. |
| `hasSample` | Distinguishes a real input, including neutral, from missing/default data. |
| `run` | Requests the run speed; does not contain a client-selected speed. |
| `jumpSequence`, `dashSequence` | Latest action request counters. |

The client does **not** send trusted position, velocity, surface normal, time delta, jump strength, cooldown, or spawn coordinates as movement intent.

### `CapsuleMotor.MoveState`: restorable simulation memory

| Fields | Why they exist |
| --- | --- |
| `velocity`, `vertical` | Measured displacement velocity and the vertical integration value; these serve different purposes. |
| `facing`, `dashDirection` | Last facing and locked dash direction. |
| `spawn` | Recovery destination initialized from the created pawn's pose. |
| `cooldown`, `dashLeft` | Remaining dash cooldown and active dash duration. |
| `coyote`, `jumpBuffer`, `detach` | Jump forgiveness/ground detachment windows. |
| `grounded`, `sliding` | Support classification used by movement/presentation. |
| `jumpConsumed`, `dashConsumed` | Action replay/admission history. |
| `jumpActivations`, `dashActivations` | Recorded accepted-action counts used by diagnostics/tests. |
| `recoverySequence` | Identifies automatic recovery transitions. |
| `fallbackMove`, `fallbackRun`, `missingTime` | Last continuous intent and bounded missing-input age. |

Pose history is also kept by `PredictedTransform`. Restoring motor state alone without pose would be incomplete. Camera focus, cached renderers, HUD strings, and keyboard-device references are presentation/input plumbing, not authoritative movement state.

These structs implement PurrDiction packing/state interfaces; package generation handles their serialization. Their `Dispose` methods are empty because they hold no disposable collections. This is a compact custom movement state, not a large general-purpose state-machine framework.

Replay can call simulation repeatedly for historical ticks. Put any future mutable timer that changes results in predicted state, use the supplied tick delta, and keep camera/audio/persistence/external requests out of unguarded simulation. See [state handling](https://purrnet.dev/docs/client-side-prediction/state-handling) and the [security model's side-effect guidance](https://purrnet.dev/docs/client-side-prediction/security).

## 8. What protects the game now, and what it does not prove

The server runs its own movement limits, collision, jump eligibility, dash duration/cooldown, and input validation. PurrDiction handles input in the owner's context. There is no game-side client RPC to teleport, set speed, spawn a pawn, or reset cooldown. Action sequencing prevents accidental replay from becoming multiple activations.

`LocalLabAuthenticator` adds **local development admission**. It checks the transport peer's loopback address, protocol, configuration fingerprint, and content label before accepting a player. `GetClientPayload` resets stale denial UI on retry; `ValidateClientPayload` accepts/denies; `OnDeniedByServer` records the typed reason. The request envelope and denial enum are explicitly registered for built-player serialization.

| Identity/check | V0.2.0.1 value / interpretation |
| --- | --- |
| Release label | `0.2.0.1`; human/build version, separate from protocol. |
| Application protocol | `2`; input/state compatibility revision. |
| Content label | `controller-lab-2`; declared map/content revision, not an automatic hash of every scene asset. |
| Configuration fingerprint | Ordered invariant SHA-256 of the selected simulation/geometry/schema contract. |
| PurrNet package mismatch | Configured to deny; separate from game release/protocol. |
| Loopback | Only local peer addresses are admitted. IPv4 and IPv6 predicates are tested. |

Configuration fingerprint:

```text
ba30f2ac75477a9850ea3c0c17509fb8489c2f6f34f5a5e9bb9e8ef6067aa489
```

**A matching fingerprint is compatibility metadata, not proof of an unmodified client.** A hostile client can claim the expected string. Server-side rules enforce legal movement; the hash is not a secret, account token, signed executable attestation, or general anti-cheat system. The content label likewise needs deliberate revision when content assumptions change.

Important remaining boundaries:

- A modified player-host can change its server. Competitive host independence requires a trusted dedicated deployment.
- The stock UDP socket still binds network interfaces. Loopback admission does not turn it into a loopback-bound socket or prevent pre-authentication packet work. Changing only the address field does not establish public security.
- There is no public account/ticket backend, reconnect identity proof, completed hostile-packet/abuse qualification, or chosen production transport-protection/hosting policy.
- Legal movement requests can still come from bots/macros. Action counters cannot establish human intent.
- Physics/reconciliation is not a guarantee of bit-identical results across platforms.
- Player blocking, moving platforms, dynamic prop pushing, combat, crouching, pooled reuse, and multi-map transitions are outside the qualified scope.

For framework authority and validation responsibilities, see the [PurrDiction security model](https://purrnet.dev/docs/client-side-prediction/security). For project-specific enforcement and limits, see [Security.md](../../../Security.md).

## 9. The files and functions you will actually work with

All project runtime classes below are in namespace `CapsuleGame`. Unity serializes component assignments into the scene/prefab; a script's existence alone does not attach it to an object.

### Runtime code

| File | Important entry points and responsibility |
| --- | --- |
| [ControllerContract.cs](../../../../Assets/Game/Runtime/ControllerContract.cs) | Movement/geometry constants; `ComputeFingerprint`; `ValidateCapsule`. Also `LabAdmission.Current`, `Check`, and `LabDenial` for compatibility. Start here for the contract. |
| [CapsuleMotor.cs](../../../../Assets/Game/Runtime/CapsuleMotor.cs) | `Awake` caches/validates; `GetInitialState` records spawn/facing; `UpdateInput`, `GetFinalInput`, `SanitizeInput`, `ModifyExtrapolatedInput`, `Simulate`, `LateUpdateView`, `Destroyed` bridge framework callbacks. `Interpolate` selects the newer motor state; pose smoothing is separate. `Validate` and `CameraRelativeInput` are shared helpers. `Snapshot`, `HorizontalSpeed`, `Local`, and `WorldMask` expose diagnostics/configuration. |
| [CapsuleInputReader.cs](../../../../Assets/Game/Runtime/CapsuleInputReader.cs) | `Seed` initializes counters from consumed history; `Capture` catches key-down edges; `Read` builds intent; `ResetBinding` clears cached ownership/input context. Reads `Keyboard.current` directly. |
| [CapsuleSimulation.cs](../../../../Assets/Game/Runtime/CapsuleSimulation.cs) | `Step` runs legal movement; `Probe` classifies support; `Surface` computes slope tangents; `ConsumeAction` admits counter advances; `ResolveContinuousInput` bounds missing movement. |
| [CapsulePawnView.cs](../../../../Assets/Game/Runtime/CapsulePawnView.cs) | `Awake` caches presentation objects; `Render` sets ownership color, updates `Local`, handles verified recovery, and dispatches camera follow; `Release`/`OnDisable` clear bindings and view state. Falls back to finding the `Graphics` child when its own reference is unassigned. |
| [IsometricCamera.cs](../../../../Assets/Game/Runtime/IsometricCamera.cs) | `Render` follows the graphics with exponential smoothing; `Preview` applies camera pose/lens; `OnValidate` marks lens settings dirty. View-only work. |
| [LocalLabAuthenticator.cs](../../../../Assets/Game/Runtime/LocalLabAuthenticator.cs) | `Permits`, `GetClientPayload`, `ValidateClientPayload`, `OnDeniedByServer`; development admission and structured rejection. `UnAuthenticateClient` has no account/session cleanup because that service does not exist here. |
| [LabSessionBootstrap.cs](../../../../Assets/Game/Runtime/LabSessionBootstrap.cs) | Early `Awake`: run in background; target client 120 FPS/server 60; disable server camera/HUD; require Player layer; ignore player/player collision. Frame-rate targets are not measured performance guarantees. |
| [SessionOverlay.cs](../../../../Assets/Game/Runtime/SessionOverlay.cs) | `Update` caches diagnostic text every 0.1 s; `OnGUI` draws it with screen scaling. Still allocates on refresh; disable it when measuring gameplay allocations. |
| [CapsuleSmokeAgent.cs](../../../../Assets/Game/Runtime/CapsuleSmokeAgent.cs) | Compiles only with `CAPSULE_SMOKE_TESTS`. `Initialize`/`OnSceneLoaded` configure explicit automation; `TryRead` supplies normal owner intent; `ModifyAdmission` creates deliberate mismatches; `Update` writes samples/quits; `OnLog` records failures; `OnDestroy` removes subscriptions. Absent from ordinary release assembly. |
| [AntialiasedWorldGrid.shader](../../../../Assets/Game/Shaders/AntialiasedWorldGrid.shader) | `Vert` provides world/screen data; `Frag` shades derivative-filtered grid lines and lighting/shadows. Adjust its floor material for cell size/line appearance. |

### Scene, assets, settings, and dependencies

| Location | What you need to know |
| --- | --- |
| [ControllerLab.unity](../../../../Assets/Game/Scenes/ControllerLab.unity) | Saved network/world setup, camera, lighting, obstacle course, spawn references. This is the supported single scene. |
| [PlayerCapsule.prefab](../../../../Assets/Game/Prefabs/PlayerCapsule.prefab) | Reusable pawn root/components/graphics. Edit the original prefab through Unity, not a clone or scene-only instance. |
| [ServerStrict.asset](../../../../Assets/Game/Config/ServerStrict.asset) | Project network-rule asset with strict ordinary-network permissions and package mismatch denial. This is a baseline, not a complete public-security policy. |
| [PredictedPrefabs.asset](../../../../Assets/Game/Config/PredictedPrefabs.asset), [NetworkPrefabs.asset](../../../../Assets/Game/Config/NetworkPrefabs.asset) | Separate predicted/ordinary prefab registries. The predicted player is non-pooled. |
| `Assets/Game/Geometry/` | Continuous ramp meshes and their `.meta` files. Geometry is part of controller correctness. |
| `Assets/Game/Materials/` | Capsule, floor/grid, ramp, obstacle, and marking materials. Presentation assets do not choose legal speed. |
| `Assets/Settings/` | URP renderer/pipeline configuration. Some cache/graphics serialization changed during verified builds; see changelog. |
| `Assets/InputSystem_Actions.inputactions` | Project input asset, preloaded in settings. Current controller reads `Keyboard.current` directly; editing action bindings alone does not rebind these controls. |
| `Assets/ParrelSync/` | Editor clone tool. Keep original as the authoring/version-control workspace. |
| [manifest.json](../../../../Packages/manifest.json), [packages-lock.json](../../../../Packages/packages-lock.json) | Declared dependencies and resolved versions/Git revisions. PurrNet 1.25.0, PurrDiction 1.4.1, ParrelSync 1.5.3 at this checkpoint. Git release references can resolve differently after updates; review the lockfile. |
| `ProjectSettings/` | Editor version, application version, Player layer/collision configuration, build backends, graphics/input settings, and project metadata. |
| `.meta` files | Unity GUID identity linking assets. Preserve them when moving/restoring project assets. |
| `Library/PackageCache/` | Generated installed package source, useful for inspection. Do not implement project fixes here; regenerated caches/updates can replace edits. |

### Editor and automation code

Files under `Assets/Game/Editor/` are Editor-only. `AgentTools` contains eval snippets outside Unity's normal compiled Assets tree. `Scripts/CI` contains PowerShell scripts; these do not run inside the player.

| File / entry | Purpose and when to use it |
| --- | --- |
| [ControllerContractValidator.cs](../../../../Assets/Game/Editor/ControllerContractValidator.cs): `PrefabErrors`, `ValidateLab`, `OnPreprocessBuild` | Checks actual prefab/scene settings; fails validation/builds for unsupported configuration. Requires only ControllerLab open in Edit Mode. |
| [CapsuleMotorChecks.cs](../../../../Assets/Game/Editor/CapsuleMotorChecks.cs): `Run`, `RunBatch`, `RequireSuccess` | Custom 103-check regression gate, fresh TXT/JUnit reports, failure propagation, temporary-scene cleanup. |
| [ControllerBuild.cs](../../../../Assets/Game/Editor/ControllerBuild.cs): `Preflight`, `Build`, `SourceDigest`, `RunBatch` | Windows x64 Mono artifacts, per-build smoke defines, manifests, and combined batch verification. `Build("client", false)` is an ordinary client; `Build("server", true)` is a Development server smoke artifact. |
| [NetworkProbeScope.cs](../../../../Assets/Game/Editor/NetworkProbeScope.cs) | Scoped server-backed probe infrastructure. `ObserveServer`, `ReadServer`, `ServerAgrees` collect evidence; `SetSimulation`, `RestoreSimulation`, `Finish`, `Dispose` manage loss, results, and cleanup. Ownership changes/exit/reload abort a probe. |
| [NetworkInputProbe.cs](../../../../Assets/Game/Editor/NetworkInputProbe.cs): `Begin`, `BeginCrest`, `Result` | Keyboard camera-right/40-degree crest probes. Crest releases input before comparing stopped authoritative positions. Requires correct starting position/focus. |
| [NetworkActionProbe.cs](../../../../Assets/Game/Editor/NetworkActionProbe.cs): `Begin(false)`, `Begin(true)`, `BeginMovementOutage`, `Result` | Jump, dash, and bounded-movement tests through real owner upload across measured transport blackout. |
| NetworkRecoveryProbe.cs (historical path: `AgentTools/NetworkRecoveryProbe.cs`) | Eval snippet: moves with normal keyboard intent off the map and checks same-pawn recovery, counters, server agreement, and camera settling. |
| NetworkSnapshot.cs (historical path: `AgentTools/NetworkSnapshot.cs`) | Read-only eval snippet reporting role, owner, position, grounding, speed, and action counts. |
| [KernelProfile.cs](../../../../Assets/Game/Editor/KernelProfile.cs): `Run` | Small idle simulation microbenchmark. Does not measure an entire server or networking. |
| [ControllerSceneBuilder.cs](../../../../Assets/Game/Editor/ControllerSceneBuilder.cs): `Build`, `FixGraphicsOrigin` | Authoring/bootstrap and legacy graphics migration. `Game > Build Controller Lab` refuses to overwrite an existing lab. Not a reset button. |
| [LabPresentationUpgrade.cs](../../../../Assets/Game/Editor/LabPresentationUpgrade.cs): `Apply`, `ConfigureRamp` | Guarded scene migration/continuous mesh generation. Menu `Game > Repair Lab Surfaces And Camera` can overwrite authored lab layout; use intentionally. |
| [ControllerHardeningUpgrade.cs](../../../../Assets/Game/Editor/ControllerHardeningUpgrade.cs): `Apply` | Guarded migration of prefab components, admission, prediction repetition, version/rules. Already applied for this checkpoint; not needed every play session. |
| [Invoke-ControllerVerification.ps1](../../../../Scripts/CI/Invoke-ControllerVerification.ps1) | Batch checks/builds in a separate workspace, verifies a fresh nonempty passing report, then runs standalone integration. |
| [Invoke-StandaloneSmoke.ps1](../../../../Scripts/CI/Invoke-StandaloneSmoke.ps1) | Starts a matching server/client artifact set on an isolated test port, asserts authoritative outcomes/denials/rejoin, saves results, and cleans up its processes. |

### Read the code in this order

Read `ControllerContract` → `MoveInput`/`MoveState` in `CapsuleMotor` → `CapsuleInputReader` → `CapsuleSimulation.Step` and helpers → `CapsulePawnView`/`IsometricCamera` → admission/bootstrap → validator/checks/build scripts. This moves from the rules to their execution, presentation, and evidence.

Small C# vocabulary: `struct` is value data; `ref state` lets the method change that state; `override` implements a callback offered by a base class; `[SerializeField]` exposes a stored Unity setting; `const` is a compiled constant. `#if UNITY_SERVER` selects server-specific code, and `#if CAPSULE_SMOKE_TESTS` excludes test automation unless explicitly requested. A `Vector2` here represents planar X/Z intent; `Vector3` holds world X/Y/Z.

## 10. What you can configure, and what changes require coordination

Authoritative constants live in `ControllerContract`, not in a client options menu.

| Area | Current values |
| --- | --- |
| Simulation/session | Tick rate 60; maximum transport connections 8; support mask 1. |
| Locomotion | Walk 5; run 6.5; dash 10; dash duration 0.15; cooldown 2. |
| Air | Gravity 25; jump height 1.2; max falling speed 35. |
| Input/windows | Jump buffer 0.10; coyote 0.10; detach 0.12; missing grace 0.10; maximum action-sequence advance 1024. |
| Support | Contact tolerance 0.008; max downward snap 0.15; probe lift 0.08; probe range 0.35; steep slide base speed 5. |
| Recovery | Kill plane Y = -15. |
| Capsule | Height 2; radius 0.4; center `(0,1,0)`; skin 0.04; slope limit 45 degrees; step offset 0; minimum move distance 0. |

A movement/geometry/input/state-schema change needs coordinated code, prefab/scene configuration, compatibility review, rebuilt peers, and regression tests. Changing a constant while leaving the prefab inconsistent should fail validation. Changing the networking limit/tick rate also needs scene changes and new capacity/timing evidence.

Camera/color/grid tuning is usually presentation-only, but must still be checked visually. Collision geometry, layer masks, spawn placement, or adding physical interactions changes behavior and deserves behavioral/network tests. Adding remappable input requires changing the input reader; it is not accomplished by editing the unused action bindings alone.

For a new release, update the application/release labels and any required protocol/content revisions. The standalone PowerShell runner currently contains literal `V0.2.0.1` paths/report labels; update those as part of a future version migration, rather than assuming every tool discovers the version automatically.

## 11. How this version was validated

### Layer 1: actual configuration and movement checks

Both the original project and separate verification workspace passed **103/103**. The harness validates the real prefab first, copies its geometry into a temporary test controller, calls the same `CapsuleSimulation.Step`, and guarantees cleanup in an additive scene sharing the authored collision world. It does not silently repair invalid prefab settings to make tests pass.

Coverage includes:

- Nonfinite/oversized input, huge finite normalization, camera headings/cardinal directions/diagonal normalization.
- Walk/run distance, dash distance/cooldown/wall collision/partial-tick ordering, jump apex/landing/ceiling.
- All supported ramp crests, descent, steep-slope rejection, ramp-backed stairs, and contact versus nearby ground.
- 24 slope-speed combinations: 25/40 degrees, uphill/downhill, walk/run, at 30/60/120 Hz.
- Repeated/rejected/stale/large/wrapped action sequences; missing input cannot fabricate wrapped actions.
- Missing-input bounds at 30/60/120 Hz, airborne Shift, simultaneous jump/dash, coyote/buffer cases, pose-plus-state replay, and recovery preserving history/cooldown.
- Actual-prefab configuration and deliberately invalid copies: step offset, move threshold, scale, tilt, controller patch, graphics, support mask.
- Matching and mismatched protocol/configuration/content, loopback predicates, and a check that the failure gate throws.

This is a **custom batch/JUnit gate**, not 103 attributed Unity Test Runner tests, not a count of every possible edge case, and not cross-platform determinism proof. Production networking remains configured for 60 Hz despite selected kernel tests at other rates.

### Layer 2: independent built processes

A separate source workspace compiled and built **Windows x64 Mono** client/server Development smoke artifacts plus an ordinary release client. The source workspace initially imported from scratch; corrective reruns reused generated caches. A hosted CI service was not provisioned.

The final standalone integration passed:

| Test | Required observed outcome |
| --- | --- |
| Dedicated server plus two clients | Unique owned pawns, ordinary walk/run/dash displacement, one accepted jump/dash each, and grounding. |
| Peer agreement | Settled client/server positions within 0.05 units. This tolerance is not a guarantee of zero visible corrections while moving. |
| Protocol/config/content mismatch | Each rejected with its exact typed reason, no admitted player/pawn, unchanged accepted population. |
| Disconnect/rejoin | Old pawn removed and a new client received one fresh owned pawn. |
| Runtime errors | Unexpected errors/asserts/exceptions fail the run; timeouts fail. The package's exact intentional server authentication-error prefix is classified only during declared negative-admission tests. |
| Cleanup | Only processes created by the runner are stopped/cleaned up. |

The ordinary release client's assembly metadata was inspected: `CapsuleMotor` exists and `CapsuleSmokeAgent` is absent. Gameplay integration above used Development smoke builds. A complete release-mode gameplay qualification and IL2CPP/AOT/Linux qualification were **not** performed.

### Layer 3: real Editor input and lifecycle probes

ParrelSync tests exercised normal keyboard/device input and owner upload, rather than a runtime teleport/movement bypass:

- Separate jump and dash probes used **at least 2.4 s of total packet blackout**, each with one accepted activation checked on client and server.
- Movement blackout checked authoritative fallback expiry and stationarity, followed by peer convergence.
- Keyboard movement off the map recovered the same pawn to `(-1.500, 0.040, -6.000)`, incremented recovery once, preserved action counts, matched the server, and settled the camera.
- The final independent 40-degree crest run stopped grounded at `(0.000, 3.904, 8.416)` and matched the server.
- Ownership handoff/restoration changed the local binding correctly; clone disconnect cleared its Local reference and removed its pawn. Same-process rejoin created a fresh pawn with zero action counts and exactly two active correctly owned pawns overall.

Earlier focus-interrupted/mixed-ownership exploratory crest runs failed and remain diagnostic history; they are not accepted passing evidence. Input focus is part of the real behavior. Editor starvation/correction warnings during stalls/outages were observed, not treated as performance sign-off.

### Evidence you can inspect

| Evidence | Location |
| --- | --- |
| Final readable regression results | motor-checks.txt (historical path: `TestResults/VerificationV0.2.0.1/motor-checks.txt`) |
| Machine-readable 103-check report | motor-checks.xml (historical path: `TestResults/VerificationV0.2.0.1/motor-checks.xml`) |
| Final standalone pass and exact build identity | FinalStandalone/result.json (historical path: `TestResults/VerificationV0.2.0.1/FinalStandalone/result.json`) |
| Batch log and three build manifests | `TestResults/VerificationV0.2.0.1/` |
| Named server/client blackout/crest reports | `TestResults/NetworkProbes/` |
| Recovery / ownership / release boundary | `TestResults/network-recovery.txt`, `ownership-handoff.txt`, `release-boundary.txt` |
| Scope, historical results, limitations | [Validation.md](../../../Validation.md), current V0.2.0.1 section first |

The final standalone report is dated `2026-11-06T22:54:41.9730232Z` and used isolated port `52011`. Its artifact source digest is:

```text
3ea6200e1b6de870e15fb6f4bd5a0fedc66cbfcffe0aeb74d1432f3fb3d17c04
```

`ControllerBuild.SourceDigest` hashes `Assets/Game` including metas, package manifest/lockfile, and selected project/player/layer/version settings. It does **not** hash the entire dependency graph or every project file, including these PowerShell scripts and this manual. It helps match the selected source set, not prove a reproducible bit-identical binary or secure provenance.

Builds copied into the original workspace are under `Build/V0.2.0.1/smoke/client`, `smoke/server`, and `release/client`. Their manifests retain the original verification-workspace artifact paths. Older generated builds were retained under `Build/superseded-V0.2.0.1-20261106-230840`; they are not the final evidence set.

The separate build workspace was `C:\Users\PC\Documents\agents\PurrnetVerification\V0.2.0.1-4b74a40a`. Do not assume its source automatically follows later edits in the original.

### What has not been established

The eight-connection cap is a configuration, **not an eight-player load result**. No current whole-game CPU/GPU/memory/bandwidth/correction budget has been established. The historical V0.2.0 idle kernel result of 3.74 microseconds/tick and zero measured-thread managed allocation excludes networking, replay storage, rendering, other threads, and player builds. It is not a V0.2.0.1 server-capacity benchmark.

Sustained RTT/jitter/loss matrices, malicious packets, reconnect under loss, long soaks, map seam stress, full timer-boundary matrices, more player counts, public admission, actual production hardware/platforms, and staged release/rollback operations still need work. Historical version sections in Validation.md describe earlier checkpoints; use its current version section and the plan's current gate statuses for what has now passed.

## 12. How to rerun verification without confusing it with gameplay

### Fast manual acceptance

Start host/clone as described earlier. Check independent control and colors; walk/run diagonally; jump/land and jump under the ceiling; dash into the wall and try again before cooldown; cross and descend ramps/stairs; fall off; disconnect/rejoin. Check **both peers**, not only the client animation. Record expected versus observed behavior and inspect Console errors. This is a useful playtest, not a replacement for automated checks.

### Regression gate only

Use a separate source workspace with this exact checkpoint and its package lockfile. Do not run a batch Editor against the workspace already open for authoring. From PowerShell:

```powershell
$verificationProject = 'C:\path\to\separate\GameFolder'
unity run $verificationProject --timeout 1800 -- -executeMethod CapsuleMotorChecks.RunBatch
```

Require a successful process exit and fresh passing `TestResults/motor-checks.xml`. `CapsuleMotorChecks.Run()` can also be evaluated in the connected original Editor in Edit Mode with only ControllerLab open. There is no dedicated Test Runner tab entry for these custom checks.

### Full local checks, builds, and standalone integration

Prerequisites: the matching Unity Editor, working local build/license environment, Windows build support including **Windows Dedicated Server Build Support**, matching source/dependencies, and enough time/disk space for imports/builds.

From the project root, with a separate source workspace prepared:

```powershell
.\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath $verificationProject
```

The runner calls `ControllerBuild.RunBatch`: opens the lab, runs checks, builds smoke client, smoke dedicated server, and ordinary release client. It then verifies the fresh nonempty JUnit report and launches standalone integration. The script does not create or refresh the separate workspace for you.

To retest already built matching smoke artifacts in the original workspace:

```powershell
.\Scripts\CI\Invoke-StandaloneSmoke.ps1 -ProjectPath .
```

The standalone runner chooses an available local test port rather than interfering with the Editors on 5000. Each run creates `TestResults/Standalone/<unique-id>/result.json` and logs. Check `passed`, `failure`, release, configuration, and source digest. A previous PASS belongs to its recorded artifacts; it does not automatically validate new code.

Editor network probes are developer tools requiring connected peers, correct starting geometry, and uninterrupted Game-view/OS focus. Use them one at a time. They restore transport settings and release injected keys on completion/abort. A tool focus change can invalidate a keyboard probe. Built-in packet simulation also has build restrictions; do not assume ordinary release builds simulate loss merely because a setting was selected. See [latency simulation](https://purrnet.dev/docs/systems-and-modules/transports/simulating-latency).

## 13. Saving, publication, moving backward, and preserving evidence

There are four different kinds of saved information:

| Kind | Meaning |
| --- | --- |
| C# / Markdown file save | Writes the file to disk. It becomes a local pending change relative to UVCS history. |
| Unity scene/prefab save | Stores authoring changes. Ordinary Play Mode changes generally disappear when Play Mode ends unless a tool explicitly saves authoring data. |
| UVCS check-in | Publishes the selected pending source/assets/docs as a repository changeset. Changeset 6 is the published V0.2.0.1 gameplay checkpoint. |
| Runtime player progress | Not implemented. There is no permanent account/position/progression save service. |

Asking for a fix does not by itself create a new named release or publish a changeset. Review changes, validate them, and explicitly check in a coherent checkpoint. The release label `V0.2.0.1` and repository changeset number `6` are different numbering systems.

Author in the **original**. ParrelSync clones share/mirror project content and can block saves intentionally. A UVCS window in a clone is an Editor integration issue, not a movement requirement; do repository operations from the original. If a clone reports an external scene change, save the intended original first, stop Play Mode, and reload the saved scene in the clone. Inspect the actual dialog rather than blindly dismissing unrelated errors.

Tracked source includes project scripts/assets/metas, package manifest/lock, project settings, and checked-in documentation. ignore.conf (historical path: `ignore.conf`) excludes generated `Library`, `Temp`, `Build`, `Logs`, `UserSettings`, and **TestResults**. Therefore UVCS alone does not retain the local executables and raw validation captures. Archive evidence/builds separately when you need durable release records. The earlier research Markdown files in the parent technician directory are also outside this Unity workspace.

To evaluate an older version, preserve pending work and use a separate UVCS workspace for that changeset where possible. For an actual rollback, restore/revert a coherent set of code, prefab/scene assets, metas, settings, and dependencies using UVCS, then retest. Reverting a published change with a new changeset preserves history; switching a local workspace to an older changeset is a different operation.

Do not combine an old executable with a new server/source set and call it a valid rollback. Protocol/config/content checks may deny it; unchanged metadata can also conceal an incompletely coordinated content change. Keep artifact manifests with their build sets. Never delete `.meta` files or package-lock data as a shortcut to rollback.

## 14. Common symptoms and the first useful checks

| Symptom | Check first |
| --- | --- |
| Keys do nothing | Game view and application focus; connected state; whether this peer owns a pawn; compile errors. Background simulation does not imply background keyboard control. |
| Direction feels diagonal/wrong | Camera-relative expectation; saved Main Camera heading; matching refreshed scripts on both Editors; camera-right mapping test. |
| No client capsule | Host started first; correct clone role; same protocol/config/content/packages; denial text; port 5000 availability; scene loaded. |
| Denied connection | Read exact reason. `Protocol`, `Configuration`, `Content`, or `LocalOnly` describe admission failure; rebuild/refresh matching peers rather than disabling checks. |
| Capsule stops at a ramp crest | Inspect continuous collider geometry/seams/internal faces; run crest regression. Do not enable step offset to hide broken ramp collision. |
| Running looks slower uphill | Compare surface-path speed with XZ HUD speed. If true surface speed regresses, run the slope-speed checks. |
| Grid flickers or looks aliased | Floor material/shader, extra coplanar floor/grid geometry, render settings/resolution; grid is presentation, not motor collision. |
| Camera drifts after recovery or follows wrong pawn | Ownership Local binding, `Graphics` reference, predicted-transform settings, verified recovery transition, stale clone code. |
| Duplicate/stale pawns | Compare server player/pawn counts and owners; check predicted spawner/cleanup/registry and whether a second custom spawner was added. |
| Blackout probe fails | OS focus, correct start pose, ownership stable, fresh authoritative report, one probe at a time. Keep failed evidence; do not equate a local animation with server acceptance. |
| Build validation fails | Read the actual contract error; stop Play Mode, save/open only ControllerLab, close prefab editing, check prefab/scene settings and server module. |
| Prediction starvation/corrections | Separate Editor stalls from sustained network problems; use standalone measurements. Eventual convergence alone does not establish acceptable responsiveness. |
| Old test report says PASS | Check timestamp, source digest, configuration, release, and which final artifact set it belongs to. |

## 15. Your decisions before moving forward

The remaining plan is in [planned_changes_forV0.2.0.1.md](plan.md). N01-N08 describe the completed local checkpoint; P01-P06 describe public-production work. Current gates are **G1 local controller correctness passed within scope**, **G2 Windows Mono executable validation passed within scope**, and **G3 public security, G4 network/performance, G5 release operations/UX open**.

| Decision you own | Why it affects the next work |
| --- | --- |
| Is this movement feel correct? | Confirm immediate starts/stops, strong air steering, run in air, fixed dash direction, jump priority, 0.10 s forgiveness, and slope-path speed before polishing around them. |
| What interactions will the real game need? | Player blocking, moving platforms, physics props, combat, knockback, crouching, and map transitions can change prediction/collision design. They are not free extensions of the static lab. |
| Who must be trusted? | Cooperative player-hosted games and competitive dedicated servers have different threat models. Choose before implementing public admission. |
| Which platform/server OS/hardware? | Windows Mono is the qualified path today. Linux, IL2CPP, consoles/mobile, and minimum client hardware need deliberate builds/testing. |
| How many players and what network envelope? | Eight at 60 Hz is the initial configured target; choose supported RTT/jitter/loss and measure 1/2/4/8 players and churn. |
| What identity/rejoin policy? | Decide account/platform identity or session tickets, issuer, expiry, concurrent sessions, reconnect proof, and data retention. Session PlayerID is not sufficient. |
| Where/how will servers run? | Select operating owner, hosting, transport protection, configuration/secrets, admission boundaries, health monitoring, and costs. No provider is selected. |
| What counts as fast enough? | Choose named hardware, frame-rate/resolution, traffic/memory/correction limits. The plan proposes p99 server simulation/serialization under 8 ms as a target, not a measured achievement. |
| What user-facing features are required? | Rebinding/controller support, connection/retry UI, camera obstruction handling, accessibility, aspect ratios, and shipped-map visuals need product decisions. |
| How will releases be operated? | Decide CI/artifact retention, telemetry, staged playtests, alerting/incident responsibility, and rehearsed rollback. |

A practical next sequence is: confirm movement/interaction scope → select a trusted server/identity/deployment target → implement and attack-test public admission → run standalone network/load/soak profiling on reference hardware → finish input/camera/session UX → rehearse staged deployment and rollback. P01-P06 contain the detailed work; none is completed simply by renaming the version.

Keep V0.2.0.1 as the comparison baseline. Advance when new requirements pass their relevant tests and you prefer the observed behavior. Move backward when a known regression violates that baseline, after identifying whether the cause is input, simulation, geometry, networking, or presentation. Change those pieces in reviewable groups so a rollback has a clear meaning.

## 16. Where to go for detail

- [README](../../ProjectOverviewV0.2.0.7.md): short start/run guide.
- [Changelog V0.2.0.1](changelog.md): exactly what changed in the published gameplay checkpoint.
- [Implementation/research plan](plan.md): decisions, source ledger, acceptance matrix, and remaining production gates.
- [Validation](../../../Validation.md): current and historical measured evidence, with scope limitations.
- [Security](../../../Security.md): authority baseline and deliberate limits.
- [Release history](../../../Releases.md): checkpoint progression.

Online references in this manual stay within `https://purrnet.dev/docs`. Framework explanations use those official pages plus the installed source; exact project behavior and test outcomes come from this workspace and its saved evidence. The attempted live fetch of the Predicted Transform documentation page was unavailable during this manual pass, so its specific configuration description here is grounded in the installed component, prefab, and validator.
