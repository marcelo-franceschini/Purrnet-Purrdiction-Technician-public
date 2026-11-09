# Input, state, replay, and presentation contract

## Documented API basis

PredictedIdentity<INPUT, STATE> supplies input and simulation hooks. Lifecycle includes initialization, replayable Simulate/LateSimulate, Unity-state restoration, view updates, and cleanup. Ownership flags are useful for local presentation; simulation must not disappear on nonowners. [Predicted Identities](https://purrnet.dev/docs/client-side-prediction/predicted-identities)

UpdateInput caches frame edges; GetFinalInput produces tick input; SanitizeInput clamps it; ModifyExtrapolatedInput strips one-shot actions. [Input Handling](https://purrnet.dev/docs/client-side-prediction/input-handling)

STATE is an IPredictedData<STATE> struct. Unity bridging captures/restores external components; custom interpolation is needed where linear math is inappropriate. [State Handling](https://purrnet.dev/docs/client-side-prediction/state-handling)

## Proposed input schema

| Field | Meaning | Validation |
| --- | --- | --- |
| moveXZ | Player intent in the chosen world basis | Reject nonfinite components, clamp magnitude to 1 |
| runHeld | Shift held | Select configured speed; never accept a speed from client |
| jumpPressed | Latched Space edge | Consume once; clear during extrapolation |
| dashPressed | Latched Ctrl edge | Consume once; clear during extrapolation |

Do not transmit position, velocity, surface normal, delta time, cooldown, or arbitrary requested speed as trusted client input. A client can ask to act; the motor decides whether it can. The authoritative checks must run on the server too. [Security Model](https://purrnet.dev/docs/client-side-prediction/security)

Frame collection should OR press edges into a latch so a press between ticks survives. Verify framework consumption/reset behavior in the installed package. If testing finds dropped one-shot actions unacceptable, evaluate bounded action sequence counters with last-consumed counters in state. This is an optional reliability design requiring abuse limits and wrap handling, not an API guarantee.

## Proposed state ownership

| Data | Owner | Why |
| --- | --- | --- |
| Position and root rotation | PredictedTransform | Avoid duplicate pose history |
| Horizontal velocity and vertical velocity | MotorState | Acceleration, jump, air control |
| Contact mode: grounded/rising/falling/sliding | MotorState | Reproducible transitions |
| Dash active, locked direction, remaining duration | MotorState | Dash survives correction |
| Dash cooldown remaining | MotorState | Authoritative repeat rejection |
| Coyote and jump-buffer remaining | MotorState | Forgiveness also rolls back |
| Last nonzero move direction | MotorState | Idle dash fallback is reproducible |
| Ground normal/support result | Tick local or MotorState | Recompute each tick; store if used across ticks |
| Previous grounded flag / landing event sequence | MotorState if consumed | Reproducible landing detection |
| Static geometry/settings | Scene/configuration | Must match peers and stay immutable during simulation |
| Camera damping, mesh-only tilt, UI animation | View only | Must not affect collision |

This is a semantic schema, not an asserted compilable C# declaration. Names and exact interfaces must be checked against the installed package. Avoid managed mutable collections in this minimal state.

## Proposed tick order

1. Advance existing timers with simulation delta; define expiry before action admission.
2. Probe support from the simulation root; refresh contact/coyote status with jump lockout respected.
3. Latch jump buffer and inspect dash request.
4. Accept a valid jump first; otherwise accept a valid dash if eligible.
5. Calculate ground, air, or sliding motion; dash overrides normal ground target speed.
6. Integrate gravity and vertical speed; calculate bounded displacement.
7. Move the capsule through the collision solver and apply allowed ground snapping.
8. Resolve ceiling/contact flags; detect landing; write resulting state.
9. Emit replay-aware event data if needed; render later.

PurrDiction's documented simulation/physics/late-simulation order must be respected when assigning these operations to callbacks. Never create a second physics step or move this loop into FixedUpdate. [Execution Flow](https://purrnet.dev/docs/client-side-prediction/flow)

## Replay rules

Keep every future-affecting mutable value recoverable. Use simulation delta/predicted time, not wall-clock time. Avoid ordinary RPCs, saves, audio, or particles as direct repeated simulation side effects. Unity physics is not promised bit-identical cross-platform. [Best Practices](https://purrnet.dev/docs/client-side-prediction/best-practices)

Use view callbacks or PredictedEvent for presentation; isVerified alone is insufficient to deduplicate catch-up effects. [Execution Flow](https://purrnet.dev/docs/client-side-prediction/flow)

Render the graphics pose, then follow it with the camera after views update. Never use the smoothed pose to cast ground checks. [Views and Interpolation](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation)
