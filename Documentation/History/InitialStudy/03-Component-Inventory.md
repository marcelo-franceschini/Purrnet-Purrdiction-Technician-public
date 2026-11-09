# Component, asset, and scene inventory

## Installation: documented

Install PurrNet first. Its docs give this Package Manager Git coordinate:

```text
https://github.com/PurrNet/PurrNet.git?path=/Assets/PurrNet#release
```

Git must be available to Unity. [PurrNet installation](https://purrnet.dev/docs/getting-started/installation-setup)

Then install compatible PurrDiction; it does not automatically install PurrNet as a UPM dependency:

```text
https://github.com/PurrNet/PurrDiction.git?path=/Assets/PurrDiction#release
```

Its installation page supports Unity 2022 and Unity 6. Use the release branch for initial evaluation, then record resolved revisions and lock them for repeatability. Do not invent an exact compatible version pair from these instructions. [PurrDiction installation](https://purrnet.dev/docs/client-side-prediction/installation)

## Proposed scene

```text
ControllerTestScene
  Network
    NetworkManager + chosen transport
  PredictionWorld
    PredictionManager + PredictedPlayerSpawner
  World
    static ground, walls, ramps, ledges, low ceilings
  SpawnPoints
    authored safe locations
  LocalPresentation
    Camera + single AudioListener + local camera binding
```

| Component/asset | Required? | Responsibility and setup |
| --- | --- | --- |
| NetworkManager | Yes | Connection settings and central networking configuration |
| UDP transport or another supported transport | Yes | Start with local separate-process testing; assign to manager |
| Network Rules asset | Yes | Proposed ServerStrict starting policy; audit actual operations |
| Network Prefabs asset | Yes for manager setup | Ordinary PurrNet registration, distinct from predicted registry |
| PredictionManager | Yes | One manager for this scene's predicted world |
| Built-in hierarchy and players systems | Yes | Predicted lifetime and player membership |
| Built-in time | Recommended | Shared simulation time if needed |
| Built-in random | Only if used | No random movement baseline; avoid unnecessary systems |
| Physics 3D built-in + Unity Physics 3D provider | Baseline | Enable both; do not enable 2D for this controller |
| PredictedPrefabs asset | Yes | Register the actual player prefab; assign to PredictionManager |
| PredictedPlayerSpawner | Baseline | Assign player prefab; inspect installed lifecycle behavior |
| InterpolationSettings asset | Yes, default initially | Consistent correction tuning |
| Input adapter/action asset | Yes; implementation choice | Isolate hardware bindings from prediction input |
| Motor configuration asset | Proposed | Immutable shared movement/collision tuning |
| Spawn selection policy | Proposed | Choose unoccupied safe spawn locations |

Manager field purposes are documented in [Network Manager](https://purrnet.dev/docs/systems-and-modules/network-manager). Registry creation and provider flags are documented in [prediction installation](https://purrnet.dev/docs/client-side-prediction/installation). Rules offer ServerStrict, ServerOwner, and Unsafe presets; our stricter baseline is a project choice. [Network Rules](https://purrnet.dev/docs/systems-and-modules/network-manager/network-rules)

## Proposed player prefab

```text
PlayerRoot [unit scale; upright; simulation pose]
  CharacterController
  TopDownPredictedMotor : PredictedIdentity<MotorInput, MotorState>
  PredictedTransform [Graphics assigned]
  optional PredictionPolicyScope
  optional PredictedPhysicsCallbacks
  Graphics [capsule mesh + renderer; no colliders]
```

| Piece | Why it exists | Rules |
| --- | --- | --- |
| CharacterController | Capsule collision and constrained movement | Proposed stepOffset = 0; no Rigidbody and no duplicate CapsuleCollider |
| Custom motor | Movement decisions and auxiliary state | A single tick path controls locomotion |
| PredictedTransform | Pose history, restore, smoothed graphics | Enable Character Controller Patch for restoration; tune only after baseline |
| Graphics child | Visible capsule independent of collision | Never query it for ground or authoritative position |
| Policy scope | Optional way to keep policies aligned | Use only if available in selected package |
| PredictedPhysicsCallbacks | Only when hit/trigger events are consumed | Select only needed event mask; not required for simple ground casts |
| Local camera binding | Tracks owned player's visual pose | Exactly one active local camera/listener; no server dependency |

PredictedTransform documents its graphics split, restoration patch, precision, and interpolation asset. [Predicted Transform](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-transform)

PredictedPhysicsCallbacks supports replay-aware controller hits and 3D events without a predicted rigidbody. [Physics callbacks](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-physics-callbacks)

## Conditional components

For a future Rigidbody motor, use Rigidbody, PredictedRigidbody, and PredictedTransform together, with a capsule collider. Drive the predicted wrapper in simulation. [Predicted Rigidbody](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-rigidbody-2d-and-3d)

TimerModule can replace explicit countdown fields if reusable timers become useful. A PredictedStateMachine can replace small state enums when behavior becomes large enough. Neither is necessary for the initial minimal motor. [Timer module](https://purrnet.dev/docs/client-side-prediction/predicted-modules/predicted-timer-module), [State machine](https://purrnet.dev/docs/client-side-prediction/predicted-state-machine)

No combat means no ColliderRollback or lag compensation requirement. No skeletal character means no Animator requirement. No lobby requirement means no PurrLobby dependency.
