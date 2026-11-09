# Capsule Controller Lab

Current source **V0.2.0.7** corrects client-stall input timing with live-slot capture, a frame edge latch and a bounded local PurrDiction clock patch. Skill/modifier controls,passive shields and dark-red verified dummy damage numbers remain. This is a development version, **NOT fully production qualified**. It follows V0.2.0.6/cs11; actual publication is established by UVCS history. Unity6000.6.8f1 / PurrNet1.25.0 / embedded PurrDiction1.4.1+clock patch / ParrelSync1.5.3.

Read the [manual](../UserManual.md), [changelog](Releases/V0.2.0.7/changelog.md), [plan](Releases/V0.2.0.7/plan.md), [validation](../Input-Fix-ValidationV0.2.0.7.md), [SDK patch guidance](../PurrDiction-Clock-PatchV0.2.0.7.md) and [evidence index](../Evidence/V0.2.0.7/README.md). Saving files alone does not create a changeset. The previous V0.2.0.6 development checkpoint is changeset11; its failed/incomplete thirty-client evidence remains retained.

## Play with ParrelSync

Open Assets/Game/Scenes/ControllerLab.unity in the original Editor and existing GameFolder_clone_0. Save authoring in the original. Play original first (localhost host,UDP5000), wait for its player, then Play clone (client). Focus the desired Game view; stop clone before host.

WASD is camera-aligned; Shift runs30% faster; Ctrl dashes at200% speed for0.15s with2s cooldown; Space jumps. Slopes/falling remain shared simulation; visual stairs use a ramp collider. Players share a spawn with distinct ownership and do not physically block each other.

Equip Strike,Bolt(default),Ray,Ground Box,Channel,Charge using1–6/slots/wheel. LMB uses the selected attack; hold Channel/Charge and release Charge. **RMB has no ability.** H/? opens help; F1 opens inspector. Diagnostic controls remain available only in compatible diagnostic sessions; gameplay UI/damage numbers remain in ordinary clients.

Every player has shield30 beside health/mana. Damage drains shield before health; any positive damage restarts a5-second wait, then shield recharges6 per second to30, including partial depletion. Combat respawn restores it. Dummies remain health-only. Dark-red numbers above dummies show verified actual damage, combining hits delivered in one update. No client damage setters or new damage RPCs.

Training attacks still ignore other players, including projectile obstruction. The server damage fixture qualifies shields without changing that policy. Public identity/hosting, hostile transport, WAN fairness, PvP and full production performance remain future work.

The row above the six skills selects No modifier (default), Slow50%/3s, Stun1s, Silence2s or DoT2 damage/s for3 ticks. Every skill delivers the selected modifier. A press freezes the server's ordered selection; later choices do not rewrite committed casts/projectiles/areas. Same-type effects refresh without stacking strength; DoT shares one target-local cadence across sources. Silence blocks spells, permits Strike/movement. The old intrinsic Ray/Ground statuses are removed. Panel size stays the same, with buttons about15% shorter.

## Code and checks

Runtime Assets/Game/Runtime; layout/style Assets/Game/UI; authoring/validators/checks/builds Assets/Game/Editor; independent-process runners Scripts/CI; desktop/evidence helpers AgentTools. PurrNet handles connection/admission/ownership/spawn; PurrDiction handles ordinary owner input, prediction, server simulation and reconciliation. UI queues intent and presents state.

Checks:103 movement +101 combat +41 equipment/gesture +31 passive shield +304 modifier +913 authority +173 timing +100 SDK clock =1766. Final load population/duration and incomplete attempts are listed in validation. Four Windows Mono artifacts share source provenance that includes the embedded SDK. Run Scripts/CI/Invoke-ControllerVerification.ps1 against a separate source workspace, then Invoke-CombatSmoke.ps1 -ModifierMatrix for the exhaustive scenario. Windows Dedicated Server Build Support is required. Protocol9/content/configuration must match. Older evidence remains historical. Sync Packages from the original to the stopped ParrelSync clone after package changes; author only in the original. Stop/refresh/restart both Editors after source changes; live sessions across script reload are not qualified.
