# V0.2.0.6 — authority, 30-player combat and reliability qualification

Plan written before implementation. Baseline: published V0.2.0.5, UVCS changeset10 on `/main`, source `0f2a31d4a243794d0a7f2e23f655069b9023ff95a3ea86ba598de6f9167b8c25`. User authorizes implementation, fixes, testing and a new reviewed Unity Version Control checkpoint. This means a new project version; retain Unity6000.6.8f1 and installed networking packages unless evidence requires a separately documented change.

## Objective and proof standard

Demonstrate that clients submit bounded intent while server state determines movement, permission, costs, cooldowns, hits, damage, effects, ownership and spawns. Run 30 independently connected client processes in combat against a dedicated server, retain latency/reliability/performance evidence and correct reproducible project errors. No finite run proves every possible failure absent. Mark each planned test PASS, FAIL, BLOCKED or NOT RUN, distinguish source audit from executed attacks, preserve failures and disclose limits. A client-side correction alone is not proof that a forged packet was rejected by the server.

The lab remains loopback-only with existing no-PvP rules, shared spawn, six attacks, five modifiers, passive shield and ramp collision. This is not permission to deploy a public service, add third-party infrastructure or weaken validation to make tests pass.

## Execution gates

1. **Freeze and inspect baseline.** Verify UVCS state, original/clone Edit Mode, source/configuration identity, compile status and complete console/log evidence. Read installed framework authority/input parsing and current application guards. Record CPU/RAM/tool/package versions without credentials. Run the existing580 checks before changing behavior. Preserve previous evidence.
2. **Review capacity and contracts.** Current limits are8 players/16 actors/64 projectiles/32 areas. Support30 actual connections and at least30 players plus six authored targets. Propose64 actors,256 projectiles and128 areas, retaining bounded per-source limits, query/hit budgets and explicit overflow behavior. Confirm actual memory/query cost and adjust only from evidence. Do not introduce unbounded lists. Keep sixteen victims per attack unless a proven gameplay requirement demands a snapshot-safe redesign. Update authored UDP capacity through the original Editor, validators and compatibility identities. Include player capacity in the fingerprint. Protocol/content bump for any state/input or acceptance-semantic change.
3. **Add independently checkable security tests.** Build a smoke-only hostile client using the ordinary input/wire path. Add pure malformed/fuzz/transition tests; combine them with executed server observations. No shipped debug damage setter, bypass or cheat RPC. Audit ownership checks in the installed receiver and test wrong-owner/entity input and forged server/state messages where the public/installed API permits. Any unavailable wire injection gets an explicit NOT RUN plus the exact source boundary, not a claimed pass.
4. **Add measurements and trustworthy runners.** Per-process telemetry is bounded and disabled in ordinary release. Preserve original timestamps/sequence IDs and distinguish deliberate rejection from lost legal intent. Atomic/robust report reads; unique run directory/port; deterministic seed; expected actor/owner mapping; process deadlines, graceful shutdown and named-process cleanup. Record machine pressure and protect available memory while staging2→8→16→30 clients. Thirty server-side bots do not satisfy the30-client test. If this16GiB/12-thread PC cannot sustain30 full clients, retain the failed capacity result and explain the hardware boundary instead of silently substituting fewer clients.
5. **Validate each fix.** Reproduce, add a targeted check, fix the cause, rerun the failing check and affected regression. Do not suppress exceptions, skip simulation, increase grace indefinitely or whitelist arbitrary logs. Independent runners must fail on missing/stale reports, unexpected process exits, wrong player count, state corruption or illegal outcomes. Do not edit source during active Editor network sessions; stop/refresh/restart first.
6. **Qualify final artifacts.** Rebuild four matching client/server smoke/release artifacts in a new isolated V0.2.0.6 workspace with strict source-drift checks. Repeat required functional/security/network/load checks against the final identity. Recheck ordinary release exclusions and one rendered client/UI. Any later behavioral edit invalidates affected evidence and requires retest.
7. **Publish concrete evidence.** Write `changelogV0.2.0.6.md`, `User-ManualV0.2.0.6.md`, authority/load qualification and measured latency/reliability tables. Retain JSON/CSV time series, percentiles, failure ledger, source/configuration identities, build manifests and artifact hashes in a credential-sanitized evidence archive. Inspect current errors before clearing consoles, then verify a fresh session. Review exact pending hashes and publish only a justified checkpoint; UVCS assigns its actual changeset. Do not call a failed30-player target production-ready.

## Authority and abuse matrix

| Surface | Required cases | Server-side evidence |
| --- | --- | --- |
| Movement | NaN/Infinity/extreme vectors, diagonal magnitude, forged jump/dash counters, repeated/default/starved input, rapid input, wall/slope/air/fall transitions | finite bounded authoritative pose/speed, legal jump/dash counts/cooldowns; no time-scale/teleport authority |
| Commands | every invalid enum/count, stale/future ticks, duplicate/reordered/wrapped/huge sequence advances, wrong life, retired Shield, equip/press/release/modifier bursts | bounded parsing, explicit rejection/inert replay, no illegal acceptance/cost/damage |
| Combat permission | wrong equipped skill, mana exhaustion, cooldown spam, active stun/silence, held/released/cancelled casts, late post-reconnect commands | costs/cooldowns/statuses enforced by server; no delayed rejected action |
| Damage and modifiers | all6×5 pairs, frozen buffered/current/projectile/area payloads, overlapping casts, multiple contacts, Channel pulses, nonstacking refresh, DoT/shield/death/respawn | exact per-case and global acceptance/damage accounting; duplicate hit and overflow counters |
| Spatial/history | out-of-range/nonfinite aim, blocked visibility, live/historical rays, extreme claimed rewind/lead, missing history, moving targets and wall contacts | bounded server history/query; no arbitrary victim or damage claim |
| Ownership/topology | another player's input/entity, fabricated state/server-frame packets, client-local health/mana/position/cooldown/modifier edits, attempted local spawn/delete, disconnect/rejoin/lifetime reuse | innocent actor/server state unchanged; verified topology/ownership wins; local tampering is corrected |
| Admission | wrong protocol/content/config/package compatibility, non-loopback policy,30 accepted/31st denied, disconnect frees slot, late join and reconnect | exact admitted count, no denied pawn, cleanup and unique fresh ownership |
| Resource abuse | legal sustained maximum attacks, excessive command frequency, query/instance saturation and identity collisions | bounded work/instances, fail-closed excess, no duplicate effects/crash; unrelated clients continue |

Use deterministic randomized valid/invalid sequences and serialization round trips, including boundary/wrap values. Bound malformed-packet/flood tests to our loopback server and collect its responsiveness; avoid claiming coverage of every arbitrary UDP byte sequence or external transport implementation.

## Network and load schedule

| Stage | Population / duration after warm-up | Traffic and checks |
| --- | --- | --- |
| Functional |2 clients | lifecycle/admission, six skills, full modifier/overlap matrix, real-input UI, authoritative correction and predicted transient restore |
| Capacity ramp |2,8,16,30 clients; ≥30s each | each has a distinct connection/owner and exactly one pawn; memory/CPU/tick rate and fresh reports; no silent bot substitution |
| Baseline soak |30 clients;600s | staggered rotating six-skill/modifier combat, real hits/respawns, common spawn, movement/jump/dash, sustained projectile/area activity |
| Impaired soak |30 clients;600s | configured100ms endpoint delay,20ms jitter,3% loss; same mixed work; measured RTT and input outcomes recorded separately from settings |
| Recovery |30 clients;≥120s | bounded loss burst/outage, restore, selected disconnect/rejoins/late join, clean slot reclaim; innocent peers remain active; converge after recovery |
| Stress boundary |30 clients;≥120s | synchronized lawful bursts and aimed-away projectiles to exercise high instance counts; bounded overload rejection tested separately from normal-load success |
| Reproducibility |focused repeats | repeat any failed scenario after fixes and a deterministic security seed; final source must satisfy the required matrix again |

Run load profiles sequentially so their numbers are interpretable. Disable trace rendering/feed for the primary production-like load. Record a smaller diagnostics-enabled comparison separately. Thirty headless clients qualify simulation/network load; a rendered representative client qualifies UI/input/presentation separately. This hardware cannot establish30 rendered-client GPU performance or cloud/WAN capacity.

## Measurements and acceptance

- Per client and aggregate: measured RTT p50/p95/p99/max, configured delay/jitter/loss, join/rejoin and post-outage recovery time, live/verified tick progress, input sends/bytes/ticks, rollback/replay/correction/starvation/lead-pause counters where available, pose agreement after settling, disconnections/crashes and report freshness. Label unsupported/unavailable fields; do not invent packet-delivery reliability from configured loss.
- Per server: forward tick/prediction frame work distributions, wall-clock tick rate and debt, CPU, private/working-set memory and warm/steady/tail growth, managed/native/GC observations, sent/received application payload bytes/s, active actors/projectiles/areas, query work, accepted/rejected commands by reason, hits/damage and duplicate/overflow totals. Sampling/JSON overhead is part of instrumented measurements and must be identified.
- Reliability denominator: attempted legal unique actions versus accepted/rejected/expired outcomes where individually observable; expected negative tests are separate. All30 clients must actually cast and contribute progress. Do not count mere connected idle peers as combat load. Verify server totals, at-most-once unique events and intentional periodic pulses separately.
- Hard gates: zero unauthorized outcome; zero unexpected runtime/compile error, crash, duplicate damage, nonfinite state or overflow in the normal supported profile; exactly30 distinct connected owned pawns throughout steady load; bounded instance/query counts; eventual post-impairment convergence and valid cleanup. Expected denial/saturation cases require explicit classifications and unaffected innocent peers.
- Performance target for the declared60Hz server: steady forward p99 below16.67ms and sustained tick progress near60Hz without accumulating debt. Report misses honestly and separate machine saturation from isolated server work. Investigate monotonic memory growth after warm-up; do not claim leak freedom from a short slope alone. RTT has no invented universal pass number: compare measured profiles and publish distributions/per-client outliers.
- Console gate: preserve and classify original errors/warnings, fix reproducible project causes, retain engine/package limitations explicitly, clear captured logs only after evidence, then check a fresh original/clone session and final release logs. A cleared Console is not proof of a fix.

## Documentation used

Study stays within [PurrDiction security](https://purrnet.dev/docs/client-side-prediction/security), [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling) and [best practices](https://purrnet.dev/docs/client-side-prediction/best-practices), plus installed pinned source and project code. Input is intent, authorization remains server-side, repeated/missing input needs bounded handling, mutable clocks/IDs belong in rollback state, and replayed simulation cannot perform ordinary irreversible network side effects. Latest documentation is checked against the installed1.4.1 implementation; no silent dependency update.

Execution status: implementation and focused checks completed; full matching-source qualification in progress. Results and deviations will be appended to the qualification ledger rather than rewriting failed attempts as successes.


## Recorded refinements during execution

The server cooldown-edge investigation added sixteen checks (1493 total), bounded near-cooldown buffering using the existing six-tick expiry, and protocol8/content controller-authority-load-8. The server deadline, payment, life, status, equipment and frozen aim/modifier remain authoritative.

The pressure profile was expanded from at least120s to600s, matching the other primary ten-minute windows. Headless pressure uses15 client frames/s; mixed baseline/impaired profiles use30; simulation stays60Hz. Failed30-frame/s and shorter pressure attempts remain explicit failed/historical evidence. Supplemental first30s-versus-later analysis never removes requests from the unchanged whole-run99% acceptance gate.

Test instrumentation now joins emitted attack identity, raw owned-input sanitizer receipt and accepted activation; rejection reasons, conflicting identities and audit overflow are retained. Journals are bounded to65536 server entries and allocated before clients join. The synthetic workload uses one checked command-delivery cache; an accidentally duplicated cache introduced during investigation was diagnosed and removed. Before-assertion server snapshots preserve failed evidence.

Recoverable100% loss lasts2s, leaving margin below the installed5s UDP disconnect timeout. A separate abrupt-server-loss test checks disconnect cleanup and no automatic client promotion. Pooling was studied in the official documentation and installed source; the existing unqualified-pooling guard remains in place.

Performance histograms cover the instrumented interval from recognition of the measurement marker through server shutdown, including settle/cleanup. Steady tick rate and resource samples have separate CSV phase labels. Report histogram quantization, maximums, cold-start behavior and the shared-PC scope; do not describe these distributions as isolated-server or hitch-free guarantees. See the qualification ledger for exact outcomes and deviations.

## Evidence-driven execution additions

Final source a7a6ee6dca8ec9f58fe7eec65a09ff9def98438e271ed4bb30d65c866c080879 remains frozen across the editable workspace, isolated copy and four completed artifacts. Whole-run thirty-client projectile-pressure acceptance failed at both15 and30 client frames/s. Follow-up normal/impaired/recovery attempts encountered the physical-memory safety floor before completing. These are retained failed/incomplete results; qualification thresholds are unchanged.

Continue independent functional/lifecycle/server-loss tests after failures. Add separately labelled sixteen-client baseline/impaired/recovery and projectile-pressure comparisons to establish a smaller operating point on the shared machine. Compare emitted request timing, sanitizer receipts, accepted identities, server work and client prediction work. Do not infer a physical network loss cause from a missing sanitizer receipt or claim a mixed-versus-burst comparison isolates player count.

Keep the strict full qualification archive/publisher unchanged. If the tests establish safe functional behavior but leave capacity failures unresolved, the authorized new version can be a development checkpoint with qualified=false, explicit unresolved-failure records, retained failed evidence, reviewed final source and pending-file hashes, and a check-in message stating NOT fully qualified. Its publication must not imply the thirty-client goal has passed. Final rendered/ParrelSync/console validation is required before either publication path.