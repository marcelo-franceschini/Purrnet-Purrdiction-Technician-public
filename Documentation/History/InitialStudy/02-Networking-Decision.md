# Networking decision

## Documented foundation

PurrDiction is an addon to PurrNet. The owner predicts input immediately; the server determines the result; verified frames permit rollback/replay and visual correction. [PurrDiction introduction](https://purrnet.dev/docs/client-side-prediction)

The docs compare ordinary rigidbody synchronization, input synchronization, and prediction. They describe prediction as suitable for responsive server-authoritative gameplay, while cautioning that mixing ordinary and predicted gameplay needs care. [Physics in Multiplayer](https://purrnet.dev/docs/guides/physics-in-multiplayer)

## Proposed responsibility boundary

| Concern | Use | Project reason |
| --- | --- | --- |
| Connections, transport, session lifecycle | PurrNet | Foundation of the network session |
| Nonpredicted menus and administrative messages | PurrNet RPCs as needed | No immediate replayed simulation required |
| Walk/run/dash/jump/fall and their timers | PurrDiction | Immediate local response with authoritative validation |
| Ground and slope decisions | Predicted motor | Must reproduce movement decisions during replay |
| Capsule position/rotation history and visuals | PredictedTransform | One pose authority and one presentation pipeline |
| Dash UI, camera, capsule visuals | View layer | Presentation reads simulation; never changes collision |
| Player names or similar metadata | Optional ordinary network behavior | Keep outside movement state unless gameplay depends on it |

Do not run NetworkTransform and PredictedTransform as competing pose writers. Do not send per-tick movement RPCs in parallel with predicted input. Do not use a SyncVar as a second authority for dash cooldown.

## When ordinary PurrNet is enough

Use ordinary networking for gameplay that can tolerate delayed authoritative updates, or deliberately owner-authoritative prototypes. If responsive movement and server control both matter, prediction fits the stated goal. This project therefore uses both packages, with a deliberate boundary, rather than treating them as alternatives.

## Proposed motor choice

Start with Unity CharacterController plus a custom predicted motor. It fits an upright capsule, authored movement, jumping, and static ramp collision without requiring force-based locomotion. This is our scope-based recommendation, not a universal industry rule.

The docs include a community CharacterController example using custom velocity state, PredictedTransform for pose, a collider-free graphics child, and PredictedPlayerSpawner. Treat it as a learning baseline, not our finished motor. [Community guide](https://purrnet.dev/docs/community-guides/character-controller-client-side-prediction)

Choose Rigidbody + PredictedRigidbody instead if the user makes physical impulses, player pushing, moving dynamic supports, or force-driven locomotion central requirements. That alternative adds physical tuning and reconciliation work. A custom cast-and-slide capsule motor is another possible route if CharacterController fails the ramp/collision acceptance cases; it is not necessary before measuring those failures.

## Prediction policies

Documented choices include FullPrediction (rollback/replay), ServerRelay (verified client timeline), PredictedIfOwned (owner predicted, others relayed), and supported SoftCorrection (convergence instead of historical restoration). Server authority is unchanged by policy. [Prediction Policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies)

Propose PredictedIfOwned consistently across the capsule's motor and pose identities while player/player collision is disabled. If remote actors must physically block the owner, reassess FullPrediction for the interacting set and test the cost. SoftCorrection is not the baseline for authoritative locomotion. All policy API availability must match the chosen package version.
