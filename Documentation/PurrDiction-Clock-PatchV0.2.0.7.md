# PurrDiction 1.4.1 client clock patch, V0.2.0.7

This project embeds its installed PurrDiction 1.4.1 source under `Packages/dev.purrnet.purrdiction`, with a local correction for skipped client simulation ticks. This is a project-maintained patch, not a claim that the upstream package contains the change. PurrNet remains the installed 1.25.0 dependency.

## Reason

The original two-client diagnosis reproduced missing new attacks after a client pause. Input windows carried their command identities, but all command-bearing slots could arrive after the server had simulated them. Moving fresh capture away from overdue slots fixed loopback trials but still failed with simulated latency. The SDK advanced its network clock through the entire elapsed interval while running only the configured normal-tick budget. Its prediction head could remain behind until delayed feedback arrived.

The final design combines an application capture guard with bounded accounting for skipped native clock callbacks. The project [diagnosis](History/Releases/V0.2.0.7/diagnosis.md) retains the original evidence. The V0.2.0.7 changelog and validation receipt distinguish the failed application-only candidate from the revised result.

## Changes in the embedded SDK

`PredictionManager.cs` has five small integration points: reset clock bookkeeping with world reset; count client normal-tick callbacks; count completed client forward ticks; recover skipped clock progress before client resends/reconciliation; and remember the final prediction head and network tick after reconciliation.

`PredictionManager.InputClock.cs` contains the bookkeeping. Per rendered frame it compares the public native network tick delta against actual normal callbacks. Deliberate pacing pauses consume elapsed slots before recovery is calculated. Recovery cannot exceed the existing retained-history capacity minus two ticks; at60Hz that is94 ticks. It also accounts for head progress already made by a checkpoint, so the same gap is not recovered twice. Two read-only counters expose observed skipped ticks and recovered prediction-head ticks.

Only a spawned client that is not the server executes recovery. The correction does not run gameplay for skipped slots, create attacks, inject input, alter server simulation time, grant client hit authority or change the packet layout. Future/old packet bounds, ownership validation, cooldowns, resources, modifier rules, deduplication and six-tick combat expiry remain server-controlled.

The bounded correction does not promise seamless behavior during an arbitrarily long freeze, server overload or a disconnection. Oversized gaps remain subject to existing checkpoint/history recovery. One-second client pauses and the recorded network profiles are tested limits, not a universal latency guarantee.

## Application integration

`InputCaptureClock` mirrors the installed TickManager boundary and pacing interval. `CapsuleInputReader` samples fresh edges in a live slot; a frame that exceeds the normal-tick budget captures after Update reconciliation. A newly owned reader also waits for clock initialization. Normal timely ticks retain their ordinary sampling path. A frame latch prevents the same Jump/Dash edge being counted in both tick and frame callbacks.

`CombatInputCapture.Read` copies already captured commands. It does not independently generate a fresh command during an overdue tick. Existing commands keep their original identity, aim and tick, and expire normally. The smoke workload uses the same capture readiness decision.

The `InputTimingProbe` fixture is compiled only into explicit smoke builds and requires a command-line flag. It writes no simulation outcome and exposes no network endpoint. Ordinary builds exclude it. Native SDK observer hooks used during diagnosis are absent from the embedded shipping package.

## Maintenance and rollback

For the Git checkout, follow [the maintained SDK decision](Decisions/0001-PatchedPurrDiction.md). The package is already patched. References below to the old installer and frozen workspaces describe the original qualification procedure; those tools and directories are not required to open or build this repository.

Keep the original SDK license and metadata with the package. The baseline is the installed `dev.purrnet.purrdiction@b7ea1f0920b2` cache, whose locked Git revision is `6b12714dc71beb2a87e7b752f17e728019b3610c`. Its original `Runtime/Core/PredictionManager.cs` SHA-256 is `0e761c58d0499208156fd36de7777a173035f8aff43e8e4520796e7e75341e60`. The original project's inactive Git cache disappeared after resolving the embedded package; the frozen V0.2.0.6 source copy remains available and its original hash was verified.

The reviewed installer is `AgentTools/InputFix/InstallSkippedClockFix.ps1`; it requires exact anchors and fails if already applied. The new partial file is maintained beside it. The final package inventory and source digest cover exact files, including generated metadata. Build provenance uses scope `all-assets+scripts+project-settings+embedded-sdk-v4` so a package edit invalidates the build identity.

Before a package upgrade, compare the upstream tick-budget, lead/pause, checkpoint and reconciliation behavior against this patch; merge deliberately and rerun the full timing/security suite. Do not silently replace this folder with a newer package. Rolling back requires a compatible previous project version and its package manifest/lock together; mixing V0.2.0.6 and V0.2.0.7 peers is rejected by the match contract.

ParrelSync copies Packages separately from its Assets/ProjectSettings junctions. Sync the original Packages folder to the stopped clone through ParrelSync before reopening the clone. Author code in the original project.

The authority boundary follows the [PurrDiction security model](https://purrnet.dev/docs/client-side-prediction/security); frame sampling and redundant uploads are described in [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling). Exact scheduling behavior was checked against the installed source rather than assumed from a general networking pattern.
