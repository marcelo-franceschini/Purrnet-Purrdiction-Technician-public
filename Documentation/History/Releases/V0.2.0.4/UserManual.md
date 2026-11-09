# User manual — V0.2.0.4

This version adds passive player shields and dark-red numbers above damaged dummies. For unchanged movement, equipment, prediction and lab components, retain [V0.2.0.3 manual](../V0.2.0.3/UserManual.md). This document supersedes its RMB/Shield controls.

## Play

Open ControllerLab in the original Editor and existing ParrelSync clone. Play the original first, wait for its player, then Play the clone. All admitted players have a separate30-point shield, all six attacks and their own local HUD. They share the same spawn and retain distinct ownership.

WASD/Shift/Ctrl/Space still walk/run/dash/jump. Select attacks with1–6, slots or wheel; use LMB, hold Channel/Charge and release Charge. **RMB has no ability binding.** H/? opens help; F1 opens the lab inspector. Save authoring in the original Editor, not the clone.

## Shield

Health, mana and shield appear together at the bottom. Shield starts at30/30 and has no mana cost or activation button. It absorbs damage before health; a40-damage hit at full shield removes30 shield and10 health.

After any damage, including health damage while shield is empty, wait5 seconds without another hit. Recharge then restores6 per second. This also repairs partially depleted shield. At60Hz, recharge adds1 point every10 ticks; the first point follows the first1/6-second recharge interval. A fully empty shield reaches30 ten seconds after the last damage:5-second wait plus5-second refill.

Further damage restarts the wait and fractional recharge interval. Zero-damage/status-only effects do not. Dead players do not regenerate; combat respawn restores full shield. Falling back onto the training floor is positional recovery, not a free shield reset. Rejoining creates a fresh pawn.

The current training policy still ignores player-to-player attack contacts. Dummies do not attack and retain health-only defenses. Therefore ordinary lab attacks do not deplete another player's shield; the qualification uses an explicit Editor-only server damage fixture through the actual effect path. That helper is not a player action or a shipped damage endpoint.

## Damage numbers

Dark-red values rise from dummies when their verified damage-received counter increases. They show actual absorbed/lost damage, so overkill is limited to what the target actually received. Misses, rejected attacks and speculative client health changes produce no numbers.

Each client independently presents the same server-confirmed outcome when it receives verified state. Numbers can therefore follow network delay. Hits delivered together are shown as one combined amount. Initial snapshots/late joins seed counters without replaying old damage. A fixed24-label pool limits rendering cost; under extreme simultaneous damage the oldest number can be replaced. This cosmetic presentation is not a full combat event ledger.

## Important code

| File under Assets/Game | Responsibility |
| --- | --- |
| Runtime/Combat/CombatState.cs | hasShield,shield,shieldRechargeAt; initialization, value snapshots; six active cooldown/tally fields. |
| Runtime/CapsuleMotor.cs | Player initialization explicitly enables full passive shield. Generic CombatDummy initialization does not. |
| Runtime/Combat/CombatEffects.cs | Absorbs damage, spills into health, records actual damage and restarts recharge after positive damage; death clears its schedule. |
| Runtime/Combat/AbilitySimulation.cs | Tick-based RechargeShield and respawn policy. Rejects retired Shield command ID7 before activation. |
| Runtime/Combat/CombatContract.cs | Shield30,delay300,point interval10; six attack descriptors, compatibility semantics. |
| Runtime/Combat/CombatInputCapture.cs / CombatGestureGate.cs | LMB primary gesture capture; RMB Shield/request path removed. |
| Runtime/Combat/CombatActor.cs | Read-only verified target-state view used by presentation. |
| Runtime/SessionOverlay.cs / UI/TrainingHud.uxml/.uss | Shield vital/progress; no Shield slot; client-local popup lifecycle and help. |
| Runtime/DummyDamageNumbers.cs | Fixed pool, verified damage cursor, world-to-panel placement and rise/fade; no gameplay mutations or diagnostic-feed dependency. |
| Editor/PassiveShieldAuthoring.cs | Original-Editor migration retains first six authored abilities and saves version through Unity APIs. |
| Editor/ShieldChecks.cs |31 timing/damage/lifecycle/replay/rejection assertions. |
| AgentTools/PassiveShieldServerProbe.cs | Outside player compilation; trusted Editor fixture applies damage to two actual server-owned player states. |
| AgentTools/PassiveShieldClientWatch.cs | Observes the clone's replicated health/shield/HUD for the fixture. |

PurrNet still owns admission/connection/spawn; PurrDiction still owns input history/prediction/server simulation/reconciliation. Shield uses the existing combat state stream. UI and number timers never grant damage, resources or cast permissions.

## Validation and decisions

Read [qualification](../../../Shield-QualificationV0.2.0.4.md) for final source/build identities, exact results and retained evidence. Gates are103 movement,101 combat,41 equipment/gesture and31 new shield checks, with connected authoritative damage/replication and UI/number tests. Older version evidence remains historical rather than a new-version certification.

This remains a local Windows training lab. Public identity/hosting, hostile transport, WAN fairness, other platforms and full production performance are separate work. Choose future enemy/PvP rules explicitly rather than disabling the training policy incidentally. No new active shield skill or resource inventory was introduced.

Saving source is local. UVCS check-in creates the recoverable version; actual changeset/receipt establish publication. To return to the prior equipment/HUD version, use V0.2.0.3/changeset8 as a coherent workspace revision with both Editors stopped.
