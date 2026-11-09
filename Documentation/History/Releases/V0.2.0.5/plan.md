# V0.2.0.5 — modifiers and combat delivery review

Baseline V0.2.0.4 / UVCS changeset9; clean controlled workspace before edits. User requests unchanged skill-panel dimensions and slots1–6, slightly smaller buttons, a row above for No modifier/Slow50%3s/Stun1s/Silence2s/DoT3s, and a serious interaction/duplication/optimization review.

## Working choices

Optional questions were asked early. Unless the user specifies otherwise: one modifier selected at a time, No modifier by default; DoT2 damage per second for3 ticks (6 total); Silence blocks the five spells while allowing Strike, movement/jump/dash. Stun blocks movement/actions. Slow multiplies locomotion by0.5. Modifiers can be delivered by every attack, including Strike. UI stays client-local; selection travels as validated ordered owner input.

The selected modifier becomes the sole source of slow/stun/silence/DoT: remove hardcoded Ray mini-stun and Ground Box slow. Full-charge physical knockback stays. Repeated status applications refresh duration rather than stack magnitudes. Only one DoT schedule exists per target across sources; refresh extends duration without restarting its next tick or adding parallel timers. Repeated pulses can keep it active; damage itself never recursively applies modifiers.

## Design and audit decisions

- Preserve the old weapon panel's measured outer dimensions; reduce only inner skill buttons (~97px to82px high). Separate modifier strip sits immediately above the panel and is included in pointer capture. Keep slots/hotkeys1–6 and no RMB ability.
- Put selected modifier and committed cast modifier in predicted state. Commands validate trigger/enum/sequence/life/original tick. A press freezes the server's ordered selection; later UI changes cannot rewrite buffered input, current Charge/Channel, melee, in-flight bolts or delayed areas. Switching a modifier alone does not cancel an attack or reset resources.
- Freeze modifier in projectile/area state at creation. Preserve existing weapon-switch cancellation/committed-work rules. Silence/stun interruption is intentional; committed shots/areas remain independent. Consumed/rejected/repeated commands cannot become deferred fresh casts.
- Defensive delivery: duplicate impact/area processing must terminate in rollback state before deletion. Suppress duplicate late-world passes for an already-processed tick using rollback state, with replay restore tests. Stage identical source-life/activation/ability/pulse/target-life effects at most once per pass through a fixed scratch set; allow legitimate Channel pulses and separate source/cast/lifetime hits.
- Tick statuses/DoT in the authoritative/predicted world pass without coroutine/RPC/UI authority. Fixed target-local DoT state, last application source key for credit, reset on death/respawn, no lifetime leakage. Dot damage uses the same shield/health path and restarts shield wait. Incoming on-hit status clocks start next movement tick; exact boundaries tested.
- UI displays selected modifier and verified target statuses. No modifier clicks through into an attack. No new per-frame network messages or unbounded lists. Protocol/content/version/configuration identity bump for input/state/schema and hit semantics.

## Validation

1. Existing movement/combat/equipment/shield suites; revise assertions specifically tied to removed intrinsic statuses.
2. Exhaustive6 attacks ×5 modifier cases, delayed snapshot preservation, ordered selection/equip/press/release, cooldown/recovery/resource invariants, malformed/repeated/stale/future/lifetime commands, held input/focus/UI.
3. Real hit-path duplicate staging, multiple colliders, repeated world/projectile/area passes, Channel pulses, DoT refresh/multi-source/expiry/death/respawn/shield, actor lifetime/activation identity. Replay from entering snapshots must reproduce outcomes without duplicate effects.
4. Deterministic randomized action-combination tests against damage/cost/sequence invariants; do not count legitimate separate attacks as duplication. Use failing cases to fix issues rather than loosen assertions.
5. Original/clone and independent final-build baseline/impaired network scenarios, actual status effects and selection replication; ordinary release UI/assembly exclusions. Render at1280x720 and smaller views and compare exact original panel dimensions.
6. Matching final Windows Mono client/server smoke/release artifacts. Measure bounded modifier/delivery work in available scope; no unqualified gold-standard, zero-GC, WAN or production-readiness assertion.
7. Document discovered flaws/fixes/semantics/limits, actual tests and evidence; changelog/manual and reviewed UVCS checkpoint. Actual changeset assigned after qualification.

## Primary documentation rechecked

[PurrDiction security](https://purrnet.dev/docs/client-side-prediction/security), [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling), [best practices](https://purrnet.dev/docs/client-side-prediction/best-practices). Input remains intent; server validates outcomes. Mutable clocks/IDs/modes belong in rollback state. Simulation can replay, so external one-shot side effects and ordinary RPCs do not belong in the simulation path. Installed1.4.1 sources remain the implementation reference; no package upgrade planned.

Plan written before gameplay edits. Implementation and validation are recorded in [changelogV0.2.0.5.md](changelog.md) and [Modifier-QualificationV0.2.0.5.md](../../../Modifier-QualificationV0.2.0.5.md); the evidence receipt and UVCS history establish final qualification/publication. Working choices above were retained because no alternate balancing instructions were supplied.
