# Controller Lab V0.2.0.5

Read this with the [changelog](changelog.md), [plan](plan.md) and [qualification](../../../Modifier-QualificationV0.2.0.5.md). This is a local training facility with server-controlled gameplay and local prediction. UVCS creates a version only when changes are checked in; ordinary file saves are local.

## Running and controls

Open `Assets/Game/Scenes/ControllerLab.unity` in the original and ParrelSync clone. Author only in the original. Play the original first and wait for its player, then Play the clone. Focus the Game view you want to control. Stop clone before host. If source changed while playing, stop both, refresh/compile and start fresh sessions: live script reload is not supported network-session recovery.

| Control | Effect |
| --- | --- |
| WASD | Camera-relative walking |
| Shift | Run 30% faster |
| Ctrl | Dash at 200% speed for 0.15s; 2s cooldown |
| Space | Jump; shared slope/air/fall simulation |
| 1–6 / skill buttons / wheel | Equip Strike, Bolt, Ray, Ground Box, Channel, Charge |
| LMB | Use equipped skill; hold Channel/Charge; release Charge |
| Modifier buttons | Select one modifier for future attack presses |
| RMB | No ability |
| H / ?; F1 | Help; training inspector |

All owners spawn at the same point with separate ownership. Players do not physically block each other. Training attacks ignore other players. Stairs use ramp colliders; there is no stair-stepping subsystem.

Every player has health, mana and a passive shield of 30. Positive damage drains shield first and restarts its five-second recharge wait. It then restores six points per second, capped at 30. Dummies remain health-only. Dark-red numbers above dummies show acknowledged actual damage and can combine hits received together.

## Modifiers and interruption

| Modifier | Rule |
| --- | --- |
| No modifier | No slow/stun/silence/DoT; does not dispel existing effects |
| Slow | Locomotion multiplier 0.5 for 180 ticks / 3s |
| Stun | Blocks movement/actions for 60 ticks / 1s; rejects input instead of queuing it for later |
| Silence | Blocks five spells for 120 ticks / 2s; Strike and movement remain available |
| DoT | 2 damage at one-second intervals, three ticks / 6 total for an isolated application |

These durations use the 60Hz simulation clock. Delivered movement statuses begin on the next movement tick. Each type refreshes rather than stacking strength; different types from different attacks can coexist. One target has one DoT schedule, including across attackers. Repeated Channel pulses can extend it, so a maintained DoT can deal more than six damage over its extended lifetime. The next tick is never postponed by refreshing. Damage uses the usual shield/health and recharge-delay rules.

An ordered attack press freezes the server's selected modifier. Changing the UI afterward cannot rewrite a buffer, charging/channeling cast, flying projectile or waiting area. Selection alone neither fires nor cancels. Changing weapons intentionally cancels held Channel/Charge under existing rules. Jump/dash/stun interrupt applicable active work; silence interrupts spell windup/channel/charge. Already committed projectiles and placed areas continue. Full Charge retains physical knockback.

The previous Ray mini-stun and Ground Box slow have been removed, making the modifier row the explicit status source. A selection is available to every client, not a persistent inventory unlock. Selected modifier survives combat respawn; received statuses and DoT do not.

## What runs behind the screen

1. UI callbacks call `CapsuleInputReader.RequestModifier` or `RequestWeapon`. Hardware gestures enter `CombatInputCapture.Capture`. It blocks UI/modal/focus leakage and produces bounded commands with sequence, life and original tick. A full cache retries modifier selection only within that request's expiry.
2. `CombatCommandDelivery` retains command identity during repeated uploads. PurrDiction transports owner intent and keeps input/state history. Local prediction supplies responsiveness; server simulation decides costs, cooldowns, selection, permitted actions and outcomes.
3. `AbilitySimulation.Begin` validates trigger/enum/sequence/lifetime/tick/equipment. It processes ordered selection and freezes it into a press. `Start` checks resources and mode, records acceptance and starts windup/active/recovery/channel/charge. Consumed repeats remain inert. Rejected stun/silence presses do not later activate by themselves.
4. `CombatWorld.Step` runs after movement. It stages melee/ray/channel/projectile/area results, handles bounded query failure, then deduplicates hit identities before applying effects. This prevents duplicate staging while preserving separate attacks and Channel pulses. Projectile/area state captures the modifier and becomes terminal before deletion.
5. `CombatEffects.Apply` mutates shield/health. `ModifierEffects.Apply` refreshes status state; `TickDot` applies due periodic damage without recursively applying modifiers. Source-life identity prevents later incarnations receiving old-source credit. Death/respawn clears incoming effects.
6. PurrDiction acknowledges/corrects state and replays prediction. Mutating clocks, guard ticks and IDs live in snapshot state so restoration can reproduce a legitimate tick. `SessionOverlay` presents selected weapon/modifier and verified target timers. Damage labels observe verified counters, not a damage setter.

PurrNet supplies transport, connections, admission, ownership and network spawning. PurrDiction supplies input history, predicted simulation, verified state and reconciliation. Use ordinary PurrNet networking for session/control-plane facts; keep replayable movement/combat in PurrDiction. Do not add ordinary damage RPCs inside replayed simulation.

## Where to work

| Location | Purpose |
| --- | --- |
| `Assets/Game/Runtime/Capsule*` | Input, controller contract, movement and pawn presentation |
| `Assets/Game/Runtime/Combat/CombatContract.cs` | Modifier constants, skill identity and balancing contract |
| `CombatState.cs`, `AbilitySimulation.cs` | Rollback state and permitted action transitions |
| `ModifierEffects.cs`, `CombatEffects.cs` | Refresh/DoT and shield/health rules |
| `CombatWorld.cs`, `CombatHitSet.cs`, `CombatQueries.cs` | Bounded delivery and exact identity deduplication |
| `CombatProjectile.cs`, `CombatArea.cs` | Predicted transient state and frozen payloads |
| `CombatInputCapture.cs`, `CombatCommandDelivery.cs` | Local intent capture/retry; never damage authority |
| `Assets/Game/UI`, `SessionOverlay.cs` | Layout, styles and client presentation |
| `Assets/Game/Editor` | Authoring, contract validators, regression gates and builds |
| `Scripts/CI` | Independent built-process qualification |
| `AgentTools` | Editor/desktop observation and release/evidence helpers |
| `Documentation/Evidence` | Controlled evidence receipts/archives; generated builds stay outside source control |

Modify scene/prefabs/settings through the original Editor, not the clone. Skill descriptors are authored assets validated against the contract. Changes to gameplay/input/state semantics require compatible protocol/content/configuration identity, targeted regression, rebuilt matching client/server artifacts and a reviewed UVCS checkpoint. Never bypass a mismatched-config rejection to connect old builds.

## Validation and decisions

The new typed suite contains 304 modifier checks alongside 103 movement, 101 combat, 41 equipment/gesture and 31 shield checks. Cases include all skill/modifier combinations, sequence abuse, buffers, cooldowns, status boundaries, refresh/cadence, lifetimes, collision/capacity deduplication and 64 deterministic 600-tick randomized/replay sequences. Typed replay checks complement actual network tests; they do not substitute for them. The qualification document records which final built-process, UI and correction tests actually passed, identities, failures and scope.

The hit scratch set uses fixed arrays (4096 slots, approximately 128KiB plus headers per world); modifier simulation has no per-target coroutine or unbounded timer collection. This does not imply whole-game zero allocation. The UI and diagnostics have their own cost; absolute performance and transport security require separate measurement.

Before expanding the game, decide whether Silence should block Strike, the final DoT damage/attribution/refresh policy, PvP/friendly-fire rules, stacking/cleanse/immunity and interruption rules, and real server authentication/hosting. Current defaults are explicit, testable training rules. Public hosting, hostile network input, WAN lag/fairness, sustained release load, cross-platform/AOT and animation/feel still need their own qualification. Reverting a version means selecting an earlier UVCS checkpoint in a safe workspace, with matching client/server builds; saving files does not publish a new version automatically.

Primary study: [PurrDiction security](https://purrnet.dev/docs/client-side-prediction/security), [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling), [best practices](https://purrnet.dev/docs/client-side-prediction/best-practices). Package versions remain unchanged.
