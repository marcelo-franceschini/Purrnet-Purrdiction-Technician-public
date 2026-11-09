# V0.2.0.4 — passive player shield

Baseline V0.2.0.3 / UVCS changeset8. User requests a shield beside health/mana,30 maximum, absorbs damage, waits5 seconds without damage and regenerates6 per second; remove RMB Shield and make it automatic for every player.

## Behavior and implementation

- Each player has an independent passive shield, full30 on join/respawn. Existing health-only training targets remain unchanged. Existing training no-PvP contact policy remains; damage fixtures exercise authoritative player effects explicitly.
- Standard recharge assumption: any missing shield recharges after5 damage-free seconds; further positive damage, including health damage after depletion, restarts the wait. Zero-damage/status-only effects do not. An optional user clarification is pending on whether recharge should instead require complete depletion.
- Deterministic60Hz tick state:300-tick delay then1 shield per10 ticks (6/s), capped30; first point after the first recharge interval and full refill5 seconds after the wait. No wall clock, timer coroutine, UI mutation, new RPC or physics query. Rollback copies preserve the recharge schedule.
- Remove paid/expiring Shield casting and client request APIs, RMB latch and HUD slot. Keep retired numeric ability ID7 rejected rather than recycling it. Six active descriptors/tallies/cooldowns. Player initialization enables the passive resource; generic NPC initialization does not; respawn preserves that policy.
- Add shield label/progress beneath health/mana. Update help, contract identity/protocol/content/version, catalogue and validators through original-Editor APIs. No YAML scene/asset edits.

## Validation and checkpoint

- Preserve baseline/inspect pending changes and save authoring only through the original Editor.
- Focused shield tests: player/NPC defaults, absorption/overflow, exact delay/rate/cap, partial refill and interrupted refill, repeated health damage, zero/negative/status-only damage, dead/respawn, missing input, snapshot/replay and forged retired Shield commands.
- Update existing combat/equipment/UI/standalone fixtures for six attacks and passive shield. Run movement/combat/training plus new shield gates, original and isolated build workspace.
- Connected clone: all players spawn30; server applies fixture damage, observe shields/health/recharge on clients and correction of corrupted local values; RMB produces no cast/cost/reset. Check HUD on host/clone and ordinary release.
- Matching Windows smoke/release client/server artifacts; short independent lifecycle/admission/six-attack integration. This bounded resource change does not justify repeating unrelated ten-minute query/capacity load profiles; retain V0.2.0.3 as historical evidence, not a new-version certification.
- Write changelog/manual delta and actual validation results, retain evidence, review pending files and make the next UVCS checkpoint using the established workflow. Actual changeset assigned by UVCS.

User added dark-red numbers above damaged dummies and said proceed. Add a bounded client-only label pool driven by verified cumulative damage. Seed initial snapshots without historical popups; ignore players; combine hits delivered in the same verified update. No diagnostic-feed dependency, damage RPC or authoritative mutation. Check misses/initial snapshots, values and position in connected/release play. Proceed uses standard any-missing-shield recharge.

Execution complete within the stated local scope; this plan preceded gameplay edits. Original/isolated103/101/41/31 gates passed; catalogue migration retained authored attack values. Connected server fixture/clone observation passed shielding, overflow, restart, rate and cap. Full UI probe passed inertRMB and modal/held behavior. Verified dark-red15 captured from dummy; fixed pool24. Four matching final artifacts plus baseline/impaired short independent lifecycle/admission/six-attack and ordinary/mixed release presentation passed. Source d5901706c61f984f9556213d1d4da22512f11656e096d9539f22469d01724c36,configuration d6af832a379530dd51d23e1c36d213299f25521dc97707092717073b26f2e133.

Failed UI capture/focus attempts and first-build transient source-guard rejection remain distinct evidence; guard diagnostics improved without bypass. Final warm-workspace build set is stable. No new duration/capacity or production certification claims. Manual/changelog/qualification/source map updated; controlled archive SHA2561c7745881415557a59bff2c130c1951b824ea8971ba6beab2e45f1199cf494d2 retained. UVCS assigns the checkpoint's actual publication number after reviewed-pending/source/archive gates.
