# V0.2.0.5 — modifier and delivery qualification

Local Windows x64 Mono ControllerLab, Unity 6000.6.8f1, PurrNet 1.25.0, PurrDiction 1.4.1. Baseline V0.2.0.4 / changeset 9. No package upgrade. Final publication is determined by UVCS history.

## Identity

- Source SHA256: `0f2a31d4a243794d0a7f2e23f655069b9023ff95a3ea86ba598de6f9167b8c25`.
- Configuration: `5cde20b6eaa97c2f764eb8113248b06b58eb5366ec6487c2a0731443caae399d`.
- Release 0.2.0.5; protocol 6; content `controller-modifiers-6`.
- Provenance covers all Assets, Scripts, ProjectSettings and package manifest/lock. Four final smoke/release client/server manifests agree. Final original-source verification and evidence receipt gate publication.

## Rules and audit findings

One selected modifier applies to every skill. Defaults: None; Slow 50% / 3s; Stun 1s; Silence 2s blocking five spells but allowing Strike; DoT 2 damage per second for three ticks. Different types coexist; same-type refresh does not stack magnitude. One target-local DoT schedule exists across sources, extends expiry without delaying the next tick, and attributes future ticks to the most recent application's source life. DoT uses the shield/health path and never recursively triggers modifiers. Death/respawn clears received effects.

Ordered server input selection is frozen on press, including buffering. Selection changes cannot rewrite current casts, flying projectiles or delayed areas, reset cooldowns or refund costs. Old intrinsic Ray/Ground statuses were removed. Full Charge knockback remains. UI queues ordinary intent; it has no damage authority or new RPC.

Hit identities include source life, activation, ability, pulse and target life. Fixed scratch deduplication occurs only after query staging is complete. Doing it earlier could retain keys for a truncated/rolled-back query and suppress a legitimate later hit. Separate Channel pulses/casts/lifetimes remain distinct. World/projectile tick guards are rollback state; projectile/area terminal state is set before deletion.

Actual edge fixes: preserve DoT cadence through the final-pulse/expiry gap so a refresh does not reset its next pulse; clear recovery buffers and consume/reject new presses while stunned so a short stun cannot produce a delayed surprise attack. These cases are tested explicitly. Deduplication/terminal guards are additional protection; the audit does not assert every protected path previously caused a reproduced double-damage bug.

## Typed checks and scoped cost

Original and isolated suites: 103 movement + 101 combat + 41 training/equipment + 31 shield + 304 modifier checks, zero failures. Modifier checks cover 6×5 acceptance/frozen-effect contracts, ordered/malformed/repeated/stale/future/lifetime input, cooldowns/resources/buffering, silence/stun interruption, refresh and exact status/DoT boundaries, shield/death/respawn/source lives, replay state, hash collisions/capacity/generation wrap and 64 seeds × 600 simulation ticks with identical entering-state replay.

The fixed hit table has 4096 slots, approximately 128KiB plus headers per world; no per-target coroutine or growing timer list. A warm Editor Mono microbenchmark ran 1000 passes of 2048 unique plus 2048 duplicate inserts: 4.096 million operations in 214.76ms, zero measured current-thread allocated bytes in that section. This is a synthetic table measurement, not a whole-frame, whole-game, real-player capacity or zero-GC certification.

## Final independent builds

| Profile | Run under verification TestResults |
| --- | --- |
| Lifecycle, shared spawn, distinct owners, movement/jump/dash, protocol/config/content rejection, disconnect/rejoin | `Standalone/ca226ceff81d493ba2fac496f3cd47b4` |
| Ordinary six skills, baseline | `CombatStandalone/7ce98214b623412ca3d4e77fbbd71187` |
| Ordinary six skills, configured 100ms latency / 20ms jitter / 3% loss | `CombatStandalone/f09d7779689e418db7752a8bc169b83a` |
| Modifier matrix, baseline | `CombatStandalone/ca086cda73704744864564fbea194ccb` |
| Modifier matrix, configured 100ms / 20ms / 3% | `CombatStandalone/848d21bb6b0e43e0a655e1159c8cf80f` |

All passed. Each matrix drives 30 skill/modifier pairs plus three overlapping-cast cases for each of two clients: 132 cases across both profiles. Modifier changes after press test committed payloads; overlap cases change the subsequent cast's modifier before the earlier projectile/area resolves. Verified target statuses, exact damage and exactly one acceptance per request are required. Global server damage and acceptance counts must equal case totals plus explicitly recorded ordinary preparation shots used to respawn depleted dummies. No duplicate staged hits, query/effect overflow or runtime error. Channel's separate authoritative pulses remain legitimate damage.

These runs use ordinary owner inputs and actual built dedicated-server simulation; they do not inject damage or write authoritative state. Endpoint simulator settings are configured impairment, not measured RTT or a real WAN. The test is short integration, not a fresh sustained/capacity qualification.

## Connected Editor checks

At 1280×720, 1920×1080 and 800×450, the panel's measured outer size before/after shrinking is identical within one pixel. Buttons shrink from 97 to 83, 99.29 to 84.29, and 88.75 to 76.25 logical pixels respectively; modifier strip stays above the panel. UI scale differs with viewport; no fixed outer-size assumption is substituted for measurement.

An actual clone corruption probe changes local owner selection/cast modifier, all received status/DoT clocks, health/tallies, target state and the world's processed tick/hits. Framework rollback restores authoritative state; the world resumes beyond its original tick. It observed 50 rollback-finished callbacks. This complements value-state replay tests with actual installed-framework reconciliation.

Native pointer/keyboard input passes all five selections, cancelled-drag capture and exactly one ordinary Bolt/15 damage with server-observed Slow. A separate full UI regression passes equip without fire, drag capture, Bolt15, help/modal movement and attack capture, inert RMB, shield30, Charge-switch cancellation, one HUD and settled authoritative equipment/pose. Both host and clone pass all five Clickable callback/pointer-center bindings and six-slot/one-HUD invariants.

Six direct tests exercise the actual `CombatInputCapture`/delivery classes: queue saturation does not advance sequence, retry retains its original tick, expired requests do not become fresh commands, rapid choices coalesce to None, None can undo an unacknowledged Slow selection, and the server's ordered undo has no cast/resource side effect.

## Failed attempts and limitations

- The first isolated build was rejected by source drift in the URP global settings asset. After Editor exit the asset matched original and prior V0.2.0.4 verification exactly. A warmed retry passed the unchanged strict guard. Initial import/build serialization is implicated; an exact transient cause was not established.
- The first exhaustive test hit its old two-minute smoke shutdown limit after 26 valid combinations. Exhaustive mode now has a bounded eight-minute process lifetime and a seven-minute runner deadline. This affects smoke builds only.
- Two overlap attempts aimed from the near target toward a distant fixture. A physics check showed the Bolt sphere sweep intercepted another dummy before the intended target. Both were retained as failed. The final fixture uses ordinary movement to separate open lanes eight metres behind each principal's own target, preserving exact damage/acceptance assertions.
- Live script reload broke running Editor network sessions and produced PurrNet module null-reference errors. Stop/refresh/restart recovered them. Network sessions across live domain reload are not qualified; no package internals were patched to conceal this.
- Early UI attempts lost focus; a helper incorrectly focused the toolbar after arming Game-view input. Another used a 199px-high Game view, so the intended world click lay beneath the HUD and was correctly blocked. Failures remain in evidence; final input requires a usable viewport and stable focus.
- Another pointer test incorrectly expected a button press followed by release outside to select Slow. UI Toolkit correctly cancelled that click, leaving the prior DoT selection. The final probe separates a completed Slow click from a cancelled Stun drag and checks both independently; assertions remain exact.
- The temporary observer initially tried to serialize Unity vectors through generic JSON and failed; it now records scalar fields only. This observer is outside player compilation.
- Unity batch shutdown can emit JobTempAlloc/thread/debugger/ILPP warnings. No runtime gameplay leak is inferred from shutdown warnings. The prior Editor assembly-scan warning was removed by resolving the known UnityConnect module directly.

No universal bug-free, industry-certification, public-hosting/authentication, hostile-transport, WAN fairness, PvP, AOT/other-platform or whole-game performance claim is made. Training no-PvP and health-only dummies remain. Final balance/stacking/cleanse/immunity and deployment decisions belong to subsequent work. [Security](Security.md) and the [manual](History/Releases/V0.2.0.5/UserManual.md) describe those boundaries.

## Completion

Ordinary `ordinary-4f95cdf4643e4857a8c6b867908a0d72` and mixed `mixed-d27d17e364db4389aa8becec29a29046` D3D11 captures passed review. The ordinary client displays all five modifiers/None selected, smaller six skill buttons, shield30 and dark-red15; target health85/70 follows Bolt/Ray. Help/inspector and movement captures are retained. The mixed diagnostic server observes Bolt1/Ray1, two casts, two hits,30 damage, shield30 and zero rejections: RMB causes no extra cast. No runtime exception or unsupported packet appears in release logs.

Assembly inspection requires `ModifierEffects` and core gameplay and verifies absence of smoke injectors, modifier matrix, phase fixture, trace/feed/renderer classes and runtime Pipeline endpoint from ordinary clients/servers. Dummy-number presentation is present only in client code. Final original identity agrees with all four manifests; both Editors are stopped.

The [retained evidence receipt](Evidence/V0.2.0.5/qualification.json) gates the original/isolated suites, four identities, lifecycle, four combat profiles, UI/queue/correction/layout, release review and archive hash. Its [archive](Evidence/V0.2.0.5/qualification.zip) retains failed attempts as well as passes and final artifact file hashes. Binaries stay outside source control under `C:/Users/PC/Documents/agents/PurrnetVerification/V0.2.0.5-modifiers/Build/V0.2.0.5`. Previous V0.2.0.4 evidence is unchanged. Reviewed pending-file hashes plus qualified source/archive identity gate the authorized UVCS checkpoint; history and the local publication receipt establish its assigned number.

Unity batch logs contain Hub launch authentication arguments. Retained copies redact the argument line and its following value before archival; `retention-redactions.json` records the policy/counts. Raw logs remain ignored locally and are not added to the checkpoint.
