# V0.2.0.7 — client input timing correction

This version corrects the demonstrated client-stall input-loss path. It remains a development release; thirty-client production qualification is still open. Exact completed profiles and resource-limited attempts are recorded in the [validation report](../../../Input-Fix-ValidationV0.2.0.7.md).

## Controller behavior

Fresh input is captured in a live simulation slot. If a frame exceeds the normal-tick catch-up budget, capture waits until Update reconciliation has finished. Normal timely ticks retain their existing input path. A newly owned reader waits for clock initialization. One frame latch covers both frame and tick callbacks so Jump/Dash edges are not counted twice.

`CombatInputCapture.Read` now reads already captured combat data. It no longer independently creates a command from an overdue tick. Existing command identities, aim and original ticks remain frozen; their four-command capacity and six-tick expiry are unchanged. The smoke load generator follows the same capture-readiness decision.

Movement speeds, jump/gravity, slope handling, zero stair step, shared spawn, six weapons, modifiers, shield behavior, damage numbers and camera/UI assets are unchanged.

## SDK correction

PurrDiction1.4.1 is embedded as a reviewed local source patch. The prediction manager counts skipped normal clock callbacks and recovers only the missing client head progress, after accounting for intentional pauses and progress already restored by a checkpoint. Recovery is bounded by the existing retained-history capacity. It does not simulate attacks or physics for skipped slots.

The correction executes only on a spawned client that is not the server. Server clocks, ownership, packet tick bounds, gameplay validation, cooldowns, costs, collision/hit decisions, replay protection and command expiry retain their existing authority. Two read-only counters expose skipped and recovered client clock ticks.

The package changes are `PredictionManager.cs`, a new `PredictionManager.InputClock.cs` partial and its generated metadata. Native SDK observer hooks used during diagnosis are absent from the shipping package. See [patch details and upgrade/rollback guidance](../../../PurrDiction-Clock-PatchV0.2.0.7.md).

## Build and test workflow

- Compatibility contract: release0.2.0.7, protocol9, content`controller-input-clock-9`. This rejects older peers; movement/combat packet field layout is unchanged.
- Build provenance now covers the embedded SDK as well as Assets, Scripts, ProjectSettings and package metadata. Four Windows Mono artifacts share one source/configuration identity.
- Application version normalization runs before validation. CI checks all eight regression reports, accepts their actual XML root elements, and rejects stale/error/empty reports. Existing smoke runners select V0.2.0.7 or the newest built version.
- Added173 application input-clock/expiry checks and100 SDK clock-boundary/pause/wrap checks, bringing project regression assertions to1,766.
- Added a smoke-only timing fixture and repeatable test/analyzer scripts. Ordinary builds exclude test fixtures and the runtime CLI/MCP endpoint. Clock recovery methods remain private local callbacks.
- Diagnostic tools, failed candidates and invalid fixture attempts are retained separately from passing evidence. The first final build stopped on a stale application version label; normalization order was corrected and the full regression build rerun.

## Demonstrated correction

The application-only candidate passed loopback trials but failed the impaired profile. It was rejected. The revised candidate accepted43/43 controlled attacks across15/30/60FPS, pauses up to1s and the recorded latency/loss profile. The final clean V0.2.0.7 artifacts repeated43/43 with exact request/ingress/activation joins and no duplicated activation.

A rendered Windows input comparison exercised the production reader. The unchanged controller accepted its two zero-stall controls and lost three clicks during150/350/750ms pauses; the revised candidate accepted all five. Jump and Dash each activated once. These were OS-injected device events, not a measurement of human click-to-display latency. The final clean-build timing suite supplies the separate release-source acceptance evidence.

Lifecycle/admission,30 hostile-input cases plus real non-loopback denial, both six-skill profiles, and both33-case-per-client modifier matrices passed on the final source. Load and ParrelSync results are in the validation report; resource-limited attempts are not passes.

Eight-player burst/mixed/impaired profiles and sixteen-player mixed/impaired profiles were lossless in their120s measurements. After background RAM use fell, a short30-player burst completed at60.004Hz and accepted7,866/7,876 attacks. It met the unchanged99% gate, but ten pre-sanitizer delivery misses remain unresolved. The version does not claim lossless or full production qualification at30 players.

## Files to read

- [User manual](../../../UserManual.md)
- [Implementation plan and diagnosis](plan.md), [original diagnosis report](diagnosis.md)
- [Validation and limits](../../../Input-Fix-ValidationV0.2.0.7.md)
- [SDK patch maintenance](../../../PurrDiction-Clock-PatchV0.2.0.7.md)

Publication is established by Unity Version Control history and the check-in receipt; saving files or building alone does not publish a changeset.
