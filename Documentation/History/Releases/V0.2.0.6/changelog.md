# V0.2.0.6 — authority and 30-player qualification

Status: development checkpoint; **NOT fully qualified**. Follows V0.2.0.5/cs10. Actual new changeset number comes from Unity Version Control history.

Server-controlled near-cooldown buffering now lets the four already-bufferable abilities wait within the existing six-tick expiry for the real server deadline. Aim/modifier/original timestamp stay frozen; resources, status and equipment are rechecked before one commit. This addresses measured cooldown-edge rejections under delay without shortening cooldowns or increasing damage. Sixteen new boundary/replay/cancellation checks cover it; compatibility is protocol8/content controller-authority-load-8.

- Increased admitted players8→30 and bounded shared storage16→64 actors, 64→256 bolts, 32→128 areas. Retained per-source limits, query/hit budgets, shared spawn, no-PvP and existing skill/modifier/shield mechanics. Added player cap to the configuration fingerprint; protocol 8/content controller-authority-load-8.
- Fixed concave world-overlap ClosestPoint warnings. Unsupported world colliders use a descriptive bounds point; damage hurtboxes and actual visibility continue using supported/real collider geometry. Added reproduction and occlusion regression checks.
- Added explicit authoring and validation for 30 UDP connections, version 6 and strict server/owner RPC, spawn and reconnect-cookie policies. Permissive rule assets fail validation.
- Compiled the serialized client frame-rate setting only into client builds, removing the dedicated-server unused-field warning.
- Added913 authority/boundary/fuzz/replay/rule/concave checks to the prior580 checks; both editable and isolated projects execute the six suites.
- Added a real raw-wire hostile client with 30 named cases, including nonfinite/extreme input, sequence/life/timing/equipment abuse, wrong owner/entity, replayed uploads, forged server-frame origin, local tampering and exact positive cooldown/duplicate controls. Optional same-PC LAN admission denial is recorded separately.
- Added smoke-only bounded raw-ingress and accepted-action audits, real-client mixed/burst load generators, per-client request journals and shared Windows monotonic timing. Normal server/gameplay validation is unchanged by the harness.
- Added staged2/8/16/30-client runners, 31st-client capacity check, 600s baseline/impaired combat profiles, burst pressure and outage/disconnect/rejoin recovery, with per-role CPU/memory/GC/tick/bandwidth/RTT samples and exact request-to-acceptance correlation.
- Added reproducible qualification, release exclusion/desktop review, credential-redacted evidence retention and reviewed UVCS publication tools. Updated security documentation to reflect the existing shared spawn and distinguish test instrumentation from production operations.

See [qualification](../../../Authority-QualificationV0.2.0.6.md) for actual results, failures and limits; [manual](UserManual.md) explains the system, files and how to interpret the evidence. No package/Unity upgrade, public deployment, animation or alternate attack RPC path is included.

## Executed results and known limits

- Both source workspaces passed1493 checks. Final matching builds passed30 hostile-client scenarios and same-PC LAN admission denial; all eight legal positive-control activations were independently accounted for.
- Lifecycle, baseline/impaired six-skill runs and both33-case-per-client modifier matrices passed. Dedicated-server loss disconnected/cleaned both clients without promotion in5.375s.
- Sixteen-client mixed baseline647/647, impaired651/651 and burst4204/4204 passed; burst reached65 simultaneous projectiles. Recovery passed723/724 across outage/churn; the single unaccepted attack was rejected for server equipment permission after an unobserved equip.
- Rendered D3D11 releases, ParrelSync UI bindings/layout/pointer/drag, exact damage, client state/world correction, late join/lifetime cleanup and explicit native-area lifecycle restoration passed. The latter uses a trusted server fixture, separately from input permission tests.
- Fresh connected console observation passed60 seconds and both Editors ended in Edit Mode with zero errors/warnings. One clone startup input-starvation warning remains recorded. A prior port-bind startup error invalidated the initial console gate; the corrected gate waits for port release and requires actual connected-session health. Retained helper focus/path/deadline failures are not gameplay passes.
- Thirty-client burst failed:36332/38541 accepted at15 client frames/s over600 seconds and7193/10182 at30 frames/s over120 seconds. Missing actions were not observed at the server sanitizer; no gameplay rejections explained those losses. Follow-up30-client baseline/impaired/recovery attempts stopped at the768MiB physical-memory floor before completing. They remain failed/incomplete.

No validation, original command expiry or cooldown was relaxed to conceal load failures. Native pooling remains behind its qualification guard. Evidence is stored with qualified=false; the strict full-qualification publisher remains separate. See the measurements and qualification records for timing maxima, source identities, failed attempts and remaining production work.
The V0.2.0.6 UVCS tools also use explicit moved-matching defaults for the installed status API. Stale status for newly added files was resolved by restarting the saved original Editor. Exact pending-file hashes and no-delete/no-move guards remain mandatory; the package itself was not modified.