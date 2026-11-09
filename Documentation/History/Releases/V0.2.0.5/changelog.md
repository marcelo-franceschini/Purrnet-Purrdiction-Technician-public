# V0.2.0.5 — attack modifiers and delivery hardening

Baseline: V0.2.0.4, UVCS changeset 9. Publication is established by UVCS history, not this filename. See the [qualification record](../../../Modifier-QualificationV0.2.0.5.md) for final evidence and limits.

## Player-facing changes

- Preserve six skills, hotkeys 1–6 and the weapon panel's measured outer size. Make the skill buttons approximately 15% shorter. Add a separate row above: No modifier, Slow 50% for 3 seconds, Stun for 1 second, Silence for 2 seconds, and damage over time for 3 seconds.
- One modifier is selected at a time. Every skill can deliver it. Default is No modifier. DoT deals 2 damage each second for three ticks; Silence blocks the five spells while allowing Strike and movement. These are explicit initial balancing choices.
- The former intrinsic Ray mini-stun and Ground Box slow are removed. No modifier now means no slow, stun, silence or DoT. Full-charge knockback stays.
- Different status types can coexist. Reapplying a type refreshes its duration without multiplying its strength. DoT has one schedule per target across all attackers: refreshing extends expiry and preserves the next pulse.
- Modifier selection changes future presses. An accepted press, buffered request, held cast, projectile or delayed area retains its captured modifier. Changing selection itself does not cancel attacks, charge mana or reset cooldowns.
- The UI shows selected modifier, verified target effects and Stunned/Silenced skill availability. Modifier clicks and drags are captured by the UI.

## Simulation and security

`CombatCommand` adds a validated SetModifier intent. `AbilitySimulation.Begin` applies commands in sequence and overwrites the press's claimed modifier with the server's ordered selection. `Start` freezes it into cast state. All clocks, selection and delivery guards are rollback state. No damage-claim RPC or client-authoritative damage path is introduced.

`ModifierEffects` owns refresh policy and bounded DoT ticks through the existing shield/health path. Death/respawn clears received effects. Selection survives respawn. The most recent DoT application supplies attribution; future credit requires the same source actor life. Damage never recursively triggers another modifier.

`CombatHitSet` deduplicates source-life / activation / ability / pulse / target-life identities in a fixed scratch table. `CombatWorld` deduplicates after query staging, before effects; duplicate queries cannot cause double damage. Distinct casts and Channel pulses remain valid. World/projectile processed-tick guards restore with prediction history. Projectiles and areas mark terminal state before deferred deletion.

Two edge cases were corrected during implementation: DoT's cadence was initially cleared too early after its last currently scheduled pulse; a refresh in that gap now preserves its next deadline. An attack pressed during recovery while stunned could previously be buffered and fire after stun expired; stun now clears earlier buffers and consumes/rejects these presses.

`CombatInputCapture` coalesces modifier choices, retries a full four-command cache within the original six-tick expiry and advances sequence only after insertion. Ordered None requests can undo an unacknowledged selection. Existing focus/modal/gesture rules remain.

## Files and workflow

- Runtime: `CombatContract`, `CombatState`, `AbilitySimulation`, `CombatEffects`, new `ModifierEffects` and `CombatHitSet`, `CombatWorld`, `CombatProjectile`, `CombatArea`, `CombatInputCapture`, `CapsuleInputReader`, `SessionOverlay` and `ControllerContract`.
- Presentation: `TrainingHud.uxml` / `.uss`; no animation or attack-art dependency.
- Editor: `ModifierAuthoring`, `ModifierChecks`, and build integration. `ControllerBuild` uses the installed UnityConnect module directly instead of scanning all loaded assemblies, removing the prior assembly-enumeration warning.
- Smoke-only `ModifierSmokeScenario` drives 30 pairs and three overlapping-cast cases using ordinary inputs; `CombatSmokeScenario` reports verified results. `CapsuleSmokeAgent` allows this exhaustive mode enough lifetime for expiry/respawn waits. Ordinary release excludes these injectors.
- `Invoke-CombatSmoke.ps1 -ModifierMatrix` checks exact per-case and global damage/acceptance totals. The existing lifecycle and six-skill scenarios remain available. New AgentTools capture layout, pointer input, replay/correction and release evidence without adding shipped gameplay endpoints.
- Release 0.2.0.5; protocol 6; content `controller-modifiers-6`. Configuration identity includes modifier/deduplication/stun-buffer semantics. Packages remain unchanged.

The [manual](UserManual.md) explains controls, call flow, tuning and remaining decisions. This release does not certify public authentication, WAN fairness, PvP balance, AOT platforms or whole-game performance.
