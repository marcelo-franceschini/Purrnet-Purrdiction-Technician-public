# V0.2.0.2 combat qualification

Validated 2026-11-07 for the raw ControllerLab on Windows x64 Mono. This is not a public-service security or performance certification. UVCS history establishes publication.

## Final identity and evidence

All four smoke/release client/server manifests and the original project's fresh digest agree:

- Source SHA-256: b3564bb7c0354db5dd26b7d413dc6a73acac7372087f67f53feafdc919df878b.
- Configuration: e4709333242fdddc33ec92d549788ede4437cb81ae3a365214d37f0994d70cb1.
- Release0.2.0.2; application protocol3; content controller-combat-lab-3.
- Provenance scope game-assets+scripts+selected-settings-v2: Game assets/metas, CI scripts, manifest/lock and selected settings. Documentation and AgentTools are outside this digest and versioned with the checkpoint.
- Unity6000.6.8f1, PurrNet1.25.0, PurrDiction1.4.1, ParrelSync1.5.3. No package upgrade.

The [controlled evidence index](Evidence/V0.2.0.2/README.md) identifies the archive/hash, raw reports, manifests and artifact file hashes. Build/TestResults remain ignored. Final binaries remain in the separate PurrnetVerification/V0.2.0.2-combat/Build/V0.2.0.2 workspace; source check-in does not include binaries.

## Final independent-process runs

All rows passed on the final digest. Paths are relative to verification TestResults.

| Case | Directory |
| --- | --- |
| Movement, ownership, exact protocol/config/content denials, disconnect/fresh rejoin | Standalone/8f7062eac5e94e41b88a54ea48092cf9 |
| Two clients, 600s, diagnostics off | CombatStandalone/641180ef4dda4d6f8593f138f35fa1dd |
| Two clients, 600s, diagnostics on | CombatStandalone/d10d4debd784488e97ec09a73a0eccab |
| Two clients, 600s, configured100/20/3 latency/jitter/loss, diagnostics on | CombatStandalone/eaf17fb235af40e3bdd49c5be9101de4 |
| Eight clients plus six targets, 120s, diagnostics off | CombatStandalone/dd8a696db842494593b744aec0845b98 |
| Short configured50ms/1% loss | CombatStandalone/453ba071836d4525ba963916f540b73e |
| Short configured200ms/jitter30/5% loss | CombatStandalone/69ac79ce031247bfa4d2b15d0eb6781f |

Before load, both principal clients each exercise all seven skills through ordinary owner input. Assertions require exactly one server acceptance per skill, damage, legal channel pulses, observed shield and settled pose agreement within0.05 units. Diagnostic runs require both sources and a historical server record. Additional capacity peers do not each repeat all seven startup skills.

An explicit smoke-only gate then permits one ordinary Bolt request at most every30 ticks. No resource refill, health reset, teleport or effect bypass occurs. Processes/population remain stable, runtime errors fail, query/effect overflow stays0, and instance limits are checked. The capacity run includes actual projectile player hits/death/respawn:48 deaths in the final retained soak sample,50 in the final server snapshot. Load is principally Bolt traffic; it does not saturate all skills or all64/32 transient slots.

## Measurements

Hardware: Ryzen5 3600X,6 cores/12 logical processors, approximately16GB RAM. Three long profiles ran concurrently on this PC. Editors, capacity/short tests and interactive release verification overlapped portions. These are shared-host observations, not exclusive-server capacity benchmarks.

| Profile | Mean RTT ms | Server forward p99 ms | Managed growth MiB | Native growth MiB | Server payload sent kB/s |
| --- | ---: | ---: | ---: | ---: | ---: |
| Two clients, diagnostics off | 13.80 | 1.65 | +0.020 | -0.0014 | 20.2 |
| Two clients, diagnostics on | 13.84 | 1.83 | +0.098 | -0.0018 | 47.1 |
| Configured100/20/3, diagnostics on | 233.33 | 2.48 | +0.015 | -0.0019 | 47.0 |
| Eight clients,120s | 13.78 | 2.38 | -0.009 | -0.0007 | 164.0 |

Memory compares initial/final stabilized windows after warmup, not GC peaks. No continuing retained growth was observed in those windows; this is not proof of leak freedom for other workloads. PurrDiction forward timing includes prediction simulation/physics/history, not complete process CPU, networking or rendering. Maximum forward samples were approximately101–154ms: a hitch-free16.67ms deadline is **not** established. Allocation sampling includes JSON/diagnostics. Transport counters are callback payload bytes, excluding UDP/IP and bookkeeping/retransmissions outside those callbacks. kB uses1,000 bytes.

Installed LiteNetLib applies half selected latency outbound and half inbound at each endpoint. Setting both endpoints to100 adds approximately200ms RTT before scheduling/jitter. Short50/200 settings ended around126/420ms respectively on client1. These are configured simulator values, not measured50/200ms WAN profiles. Short runs are not10-minute qualifications.

Diagnostic long runs reported309,117/308,295 ring evictions/queue drops. This is bounded visible diagnostic sampling, not gameplay overflow or packet-loss counts. The feed cannot guarantee every query. Highest sampled Bolt count:6 with two clients,18 with eight, below64. Raw samples and native telemetry distributions are retained.

## Regression and Editor integration

Fresh original and separate-workspace custom TXT/JUnit suites passed **103 movement +101 combat checks**. These are custom throwing gates, not attributed Unity Test Runner suites. Fourteen extra geometry/trace checks passed. Reports include malformed data, expiry/wrap/repeats, timing/costs/cancel, lifetime/status, cover/height/saturation, configuration mutations, failure and cleanup cases. Final original scene was clean, digest matched, and console had zero errors/warnings after final Edit Mode checks.

Original TestResults/CombatV0.2.0.2 and NetworkProbes evidence is retained in the archive. Editor probes use the same frozen runtime/configuration; the last rebuild changed only the CI admission-order script.

| Case | Evidence and result |
| --- | --- |
| Cross-actor phase/replay | phase-gate.txt: simulated/late counters and cross-writes corrected after client corruption; temporary fixtures removed. |
| Seven ParrelSync skills/outage | Named NetworkProbes result files: ordinary isolated keyboard/mouse through owner upload; single server acceptance per tested action; full charge40 damage. Measured ≥2.4s channel blackout stopped pulses; retained passes include2pulses/6damage and3pulses/9damage. |
| Owner/target/pose correction | combat-state-pose-correction reports: corrupted health/mana/cast/cooldown, target health/shield and20-unit local pose error corrected. |
| Projectile creator/restoration | spawn-creator-639296324303349764.txt: native creator equals player PredictedID(10,1); locally corrupted damage and forced immediate deletion; original ID25/damage restored. Ordinary server Bolt effect separately passed. |
| Area restoration | area-restore-639296324429812456.txt: corruption/deletion restored ID26 and original detonation tick. Ordinary server Ground Box effect separately passed. |
| Moving target/status | moving-target CSV/TXT at07:04:50 UTC: ordinary Q/E, two server casts/40 damage; patrol1.5→stun0→slow0.75→normal1.5 units/s; settled pose within0.05. |
| Off-ray missing history | history-churn TXT at07:14:21 UTC:210 fresh-actor replacements outside ray; historical server Ray still hit with an unrelated actor newer than the query. |
| Controlled disagreement | controlled-disagreement TXT/JSON at06:56:04 UTC: client-only cover;69 paired records/two differences; authoritative hit persisted. Target had13HP, so applied damage13. |
| Late join/caster death/respawn/source deletion | late-join-7a0f4a0ad3de4cdab4aae0b7571b3a0a: third independent client saw live Bolt+Area, death, new lifetime and original attribution; source deletion cleaned both peers. |

The late-join fixture **explicitly extended** stationary Bolt life/distance and area delay to span OS process startup. Ordinary timing/range is tested separately. Immediate client tree deletion uses installed package internals only in AgentTools corruption fixtures; production uses public predicted hierarchy APIs. Queued public Delete is not immediate absence. Failed focus/no-cast attempts remain failures.

## Ordinary release and mixed capability

Final assembly inspection passed for client/server: gameplay present; smoke agent/scenario, phase probe, trace packet/record/feed/drawing types absent. Unity.Pipeline.dll is absent in both ordinary releases. Editor development CLI remains available.

Reviewed final D3D11 captures:

- Release/ordinary-4c0e5554e115457b9718e8e0b34dfe56: actual hits, Shield30, Rising jump, movement and dash speed10/cooldown1.9; no diagnostic drawing/HUD. Initial capture already had an incidental Shield cast (1cast/0hits); after Bolt3casts/1hit, after Ray4casts/2hits. This is a basic release gameplay pass, **not** a controlled exactly-once or Shield-tap test. No runtime exceptions.
- Release/mixed-e169ab53e14f4804b0f2e52f66b01594: ordinary client against diagnostic smoke server,1player, Bolt1/Ray1/Shield2 accepts,1damaging hit/15damage. Ray accepted but missed. No unknown/unsupported trace packet or runtime exception; client advertises diagnostic capability0 and has no trace implementation.

Unused URP postprocessing shader warnings remain in player startup logs. Earlier DX12 capture ordinary-ecc403e0d16643dca022a088044f3886 failed presentation/focus and is not accepted. D3D11 succeeded; DX12 stability is not qualified here.

## Review, failures and remaining production scope

Changed source/settings/assets were reviewed against exported UVCS baseline cs6, together with new combat modules, authored references, fixed geometry/layers/history/policies and docs. Package files were unchanged. The unused template InputActionAsset preload was cleared; the controller reads Keyboard/Mouse directly as validated in release. The template asset itself remains.

Retained failures include startup starvation, the real lost-command defect before bounded frozen retransmission, UTC parsing, first build digest mismatch, focus interruptions and nondeterministic capacity admission order. The runner now admits principal clients first, preserving their intended nearby target lanes. It does not relax server placement/range rules. Final artifacts and all final listed process runs were repeated after this correction.

This evidence does not certify all attacks against every moving/blocking geometry, every simultaneous legal maximum, every replay interleaving, other platforms/backends, hostile wire traffic or WAN feel/fairness. Public identity/session authorization, transport/DoS hardening, hosting, exclusive-machine hitch investigation, larger populations, final PvE/PvP rules and later skill families remain production work.

