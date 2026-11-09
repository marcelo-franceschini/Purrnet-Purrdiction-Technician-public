# V0.2.0.7 input-loss diagnosis plan

Baseline: published V0.2.0.6, UVCS changeset 11 on /main. Its archive, builds and failed results remain immutable. This plan authorizes diagnostic work; it does not declare a gameplay fix or a new qualified release.

## Questions to resolve

1. Are missing Press commands present in finalized client input and upload windows?
2. When do those windows reach the server, relative to their simulation deadlines?
3. Does the server discard them as stale, reject ownership/identity, or queue them and lose them later?
4. Which prediction phases consume client time as population and projectile count grow?
5. Can the same failure be reproduced with a controlled stall at small population?

## Method

- Analyse the existing exact request/sanitizer/acceptance journals, phase timings and CPU/memory samples first.
- Create a separate source copy for diagnostic smoke client/server builds. Keep the editable game's movement, combat, input expiry, validation, cooldowns, replay protection, prediction policies and package versions unchanged.
- Add bounded diagnostic callbacks around finalized inputs, upload preparation/send, server RPC receipt, queue insertion and queue consumption/stale discard. Record common Windows QPC, input ticks and immutable command keys. No disk I/O or formatted logging inside simulation callbacks.
- Any SDK instrumentation belongs only to an embedded copy in the diagnostic workspace, behind a diagnostic define. Retain exact before/after package hashes and a patch. It is an observer, not a package fix; published V0.2.0.6 packages and builds are untouched.
- Sample input slack, prediction lead/pacing and backlog alongside phase timings. Validate the instrumentation on a small passing workload before increasing population.
- Run profiles sequentially, with owned-process cleanup and the existing memory safety floor. Keep Editors closed during load. Preserve failures, including memory-limited attempts; never weaken acceptance thresholds.
- Use controlled small-client scheduling stalls to establish cause/effect, then compare matched burst workloads at increasing client counts as resources permit. Avoid attributing a mixed-versus-burst difference solely to population.

## Completion criteria

Produce a diagnosis report with exact artifact identities, command-stage joins, measured timing distributions, controlled experiment outcomes, supported causal conclusions and remaining uncertainty. Propose fixes only for demonstrated causes. A missing sanitizer receipt alone is not proof of UDP packet loss. A passing small-client case does not qualify thirty clients. No cloud deployment, hardware purchase, package upgrade, production gameplay change or automatic publication is part of this diagnosis.

Primary documentation: [PurrDiction input handling](https://purrnet.dev/docs/client-side-prediction/input-handling) and [security](https://purrnet.dev/docs/client-side-prediction/security), checked against the installed PurrDiction 1.4.1 source.

## Diagnostic outcome, 2026-11-08

Diagnostic work completed; see [diagnosisV0.2.0.7.md](diagnosis.md). Two repeated two-client pause sweeps isolated past-tick input-window loss before gameplay validation. New 8- and 16-client short burst probes passed their unchanged gates. A new 30-client attempt stopped at the existing RAM floor during client25 startup, before steady combat; it is incomplete. The older 30-client failures remain unqualified. Full SDK tracing was bounded to owner001; there is no retrospective exact classification of every older missing request.

Shipping source and all1,951 installed SDK files were verified unchanged. No gameplay fix, SDK upgrade, tick-rate change, security relaxation or UVCS publication was performed. A proposed correction and its required validation are documented separately from the established findings. Physical-input reproduction, precise CPU instruction hotspots, distributed 30-client qualification and the prior equipment-loss recovery case remain open follow-up work.

## Authorized implementation and validation

The user subsequently authorized implementation and validation of the proposed correction. Preserve the completed diagnosis and its archives; use a new `V0.2.0.7-input-fix` workspace for candidates.

Candidate: use the public PurrNet tick boundary, pacing interval and maximum ticks per frame to distinguish an overdue catch-up slot from the last live slot. Gate fresh hardware/synthetic intent generation on that clock. If a frame exceeds the SDK's normal-tick catch-up budget, defer fresh capture until after the SDK's Update reconciliation. Preserve the normal same-tick capture path when the clock is current. Centralize frame capture so Jump/Dash edges cannot be counted more than once. Do not renew an already captured combat command's tick, identity, aim or expiry.

Validate clock boundaries, the previous two-client pause reproduction, rendered hardware input, all existing regressions, duplicate/replay/expiry/hostile-input cases, all six skills and modifiers, then sequential 8/16-client load with Editors closed and the existing RAM floor. Compare normal-path latency. No new 30-process attempt is necessary on this host. Promote only a validated candidate to the editable project, document actual limits and produce a V0.2.0.7 changelog. Original server simulation, authorization, six-tick command expiry and packet format remain intact unless new evidence requires a separately justified change.

## Implemented result

The application-only correction passed loopback but failed the impaired stall profile. It was rejected. The revised correction adds bounded client-only skipped-clock bookkeeping to an embedded copy of the installed PurrDiction1.4.1. It counts normal callbacks/forward ticks, respects deliberate pauses, accounts for progress already restored by checkpoints, and caps recovery to the retained-history window. Native server tick/outcome validation is unchanged. SDK files are now included in build provenance scopev4.

Final V0.2.0.7 has protocol9/contentcontroller-input-clock-9 and four matching Windows Mono artifacts. All1766 assertions and the final clean43-case timing matrix passed. A rendered before/after comparison accepted2/5 with the unchanged controller and5/5 with the revised candidate, with one Jump/Dash each. Final lifecycle/admission,30 hostile cases plus LAN denial, six-skill baseline/impaired and both33-case-per-client modifier matrices passed. Final server loss disconnected both clients in5.3658842s without authority promotion.

Eight-player burst/mixed/impaired and sixteen-player mixed/impaired120s profiles were lossless. The first16-player attempt stopped at the unchanged768MiB RAM floor and remains incomplete. After background RAM use fell, a short30-player burst completed at60.004Hz with7,866/7,876 acceptances,111 peak Bolts and no runtime errors/duplicate accounting. Ten requests were absent from the sanitizer. The existing99% runner gate passed, but lossless30-player delivery and full production qualification remain open. Do not call those misses solved or infer their exact native stage without further tracing. The preserved controlled stall failure has direct correction evidence.

Connected ParrelSync package/console review passed: two distinct pawns, one owned pawn per client, and zero warnings/errors at startup, during the 60-second warm observation and in final Edit Mode. The release workflow archives the recorded evidence and publishes an explicitly limited development version; the UVCS changeset and publication receipt establish whether check-in completed. See [changelogV0.2.0.7.md](changelog.md) and [validation report](../../../Input-Fix-ValidationV0.2.0.7.md) for actual scope.
