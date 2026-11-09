# V0.2.0.3 training UI qualification

Local Windows x64 Mono ControllerLab qualification,2026-11-07. This covers equipment selection, the local HUD, shared spawning and training contacts while preserving existing movement/combat mechanics. UVCS history establishes publication. Public hosting/security, WAN fairness and full production performance remain outside this checkpoint.

## Source identities

- Final source: `f2ace7b7222b6523e68362c4595ac49d4075435b21262755661b3d1058260d37`.
- Sustained-profile source: `b97c481bcdff52891f6d443d8e8f9e958beb5c3392b41e1d9eaeaf4c76c6b2aa`.
- Shared configuration: `5b2f9be1970e9289d9ad763c75324d9e040cac5adccd8e736011bed508bce716`.
- Release0.2.0.3, protocol4, content controller-training-ui-4; Unity6000.6.8f1/PurrNet1.25.0/PurrDiction1.4.1/ParrelSync1.5.3; no package upgrade.
- Source digest scope: every Assets/Scripts/ProjectSettings file plus package manifest/lock, with relative paths and bytes. Documentation and AgentTools are independently versioned outside that build digest.

The sustained profiles retain their actual earlier source identity. Release review found literal backslash-n characters in the help label. Final presentation fixes convert those escapes to XML newline entities in TrainingHud.uxml and read CombatDummy.verifiedState in SessionOverlay.RefreshTarget instead of live simulation health. Before/after inventories of all253 source/configuration files prove these are the only two changed files. The transition helper verifies their exact reviewed transformations. A connected clone test displayed verified100 while live client target health was deliberately set to1. Simulation/input/query/settings bytes and configuration are identical. This justifies retaining the completed network-duration evidence without presenting it as a run of the final UI bytes. Four final artifacts, final-build short integration and corrected release UI are checked separately. Both identities/manifests and the transition proof are retained.

## Regression and connected-client evidence

Fresh original and separate-workspace checks pass103 movement +101 combat +43 training/equipment/gesture. The older101 cases explicitly arrange equipment to isolate mechanics; the43 new cases exercise default/invalid/not-equipped commands, sequence/lifetime/tick checks, ordering/repeats/buffering, held/committed/recovery/cooldown switching, respawn/replay copies, gesture capture and actual player/dummy query eligibility. Additional14 geometry/trace checks pass.

Original host plus ParrelSync clone passed:

- Slot-click Ray equips without casting; UI press/drag/release stays captured; selecting Bolt and pressing world LMB applies exactly15 damage.
- Modal help blocks WASD/Space/Ctrl/LMB, including a held button across closing help. RMB Shield activates once. Switching Charge to Bolt during a hold cancels without releasing extra damage.
- One owned HUD, settled local/server equipment and pose. Two distinct owners share the authored spawn, with grounded feet near(-4.5,0.04,-12).
- All seven skills through ordinary owner input and independent server observation: Strike20,Bolt15,Ray15,Ground Box25,Channel18 over6 pulses,Charge12 for the tested hold,Shield activation. These are fixture observations, not new balance rules.
- A2.403s Channel input outage cancels after3 observed pulses/9 damage and settles.
- Deliberately corrupted client equipment, health/mana/casts/cooldown, remote target health/shield and capsule pose are restored by authoritative state. This mutation helper is Editor-only and outside player compilation.

NetworkProbeScope records release/configuration, server state and result rather than relying only on the local display. The final help fix is presentation-only and does not alter that input path.

## Independent processes and sustained profiles

The dedicated-server/two-client standalone fixture passes equal spawn with distinct owners, ordinary movement, one jump/dash each, grounding/peer poses, protocol/configuration/content rejection without admitting a pawn, disconnect cleanup and fresh owned rejoin.

Required profiles are baseline two-client600s, configured100ms latency/20ms jitter/3% loss two-client600s, and eight-client120s. Principal clients execute all seven skills through normal commands with exactly-once authoritative accepts; capacity peers sustain legal Bolt input. Players must remain connected with fresh reports, bounded instances and no query/effect overflow. Training ignores PvP; zero player deaths is expected and does not qualify PvP or death/respawn load.

All required profiles passed. Paths are relative to verification TestResults/CombatStandalone.

| Profile | Run | Server forward P99 / max ms | Mean measured RTT ms | Managed growth MiB |
| --- | --- | --- | --- | --- |
| Baseline2 clients,600s | b818f7a50c6c4d7db1e59b05eab237a1 |1.414 /18.086 |13.47 |0.024 |
|100/20/3 configured,2 clients,600s |3c23f00147d94965b522933f5227076f |1.509 /107.302 |231.41 |0.053 |
|8 clients,120s | a3a569449bbb46828298e373f8402d54 |3.364 /136.514 |14.40 |0.115 |

No query/effect overflow; maximum active bolts6/6/24 and negligible native-memory growth in the declared windows. These are shared-machine prediction-work measurements, not full-frame SLOs. Maxima107/137ms remain hitch outliers requiring controlled-machine investigation before production performance claims. Profiles overlap some Editor/build/desktop work. Diagnostic feeds recorded bounded drops/evictions308718/308668/267636; this is expected sampling loss, not an exact combat ledger. Long-run load is legal Bolt input; area and all-skill concurrency are not sustained capacity qualifications.

## UI and release scope

Rendered layouts inspected at1280×720,1920×1080 and800×450. One HUD; slots remain within the root; the near target's aim point is not blocked by the attack panel. The smaller layout devotes more area to controls; a larger Game view remains preferable. The corrected help label contains18 actual lines, uses a scrollable modal and was visually inspected.

Idle local-host Editor observation:1000 manual private Refresh invocations after20 warmups averaged15.6884µs each. This includes reflection/string/target-query costs and excludes ordinary Update, layout, rendering and whole-game frame work. The per-thread allocation counter returned0 even for a known4096-byte allocation, so allocation cost is unavailable, not zero. Over30s, all7 observations retain1 UIDocument,1 runtime PanelSettings copy and141 elements. Managed memory fluctuates with Editor GC; this is not a leak-proof certification. Source/freeze/older/volume operations changed the actual diagnostic state, while the scene remained clean.

Dedicated-server compilation omits presenter implementation; headless graphics startup returns before creating a document; authored scene validation forbids a saved UIDocument. Ordinary release assembly inspection verifies required gameplay and excludes smoke injectors, phase fixtures, combat trace/feed/renderer types and Unity.Pipeline.dll. Ordinary gameplay HUD is retained. Final release rendering/input review is recorded below, using D3D11 because existing DX12 presentation qualification is outside scope.

## Failures and corrections retained

- An early box-contact test fixture intersected the floor; its bounds were corrected, not gameplay collision rules.
- Editor probe compilation hit an ambiguous MouseButton enum; explicit Input System alias fixed it. CLI console counts alone missed the compiler error; batch compilation and loaded-type checks were used.
- Early clone desktop attempts had no owned player or stale compiled probe. They remain failed setup attempts. Explicit connection/import/readiness checks preceded successful probes.
- ParrelSync blocked a clone SaveAssets request from the compile helper. The helper now guards clones; no clone authoring is required.
- First build changed UnityConnectSettings during BuildPipeline. Editor API normalization preserves the lab's disabled optional startup before/after each build; source/settings drift now fails the build.
- Initial release capture caught the startup splash and lost its window focus. Startup wait/reacquisition was corrected; failed captures remain failed evidence.
- First HUD observation used an incorrect reflection visibility mask; corrected helper and calibrated allocation counter produced the scoped observation above.
- Help newline escaping was found in screenshots, corrected and explicitly separated from prior network identities.

## Final completion record

Four final Windows Mono smoke/release client/server manifests and the original project's identity agree on the final digest above. Final independent integration passed Standalone/bcc9fe3ac8aa4c689f18b38af469b7a4 and CombatStandalone/19710937d9f54af6b0856b04ef8b6f48. The earlier lifecycle run477a40552694496a90fe891aa314021d belongs to the sustained-profile source and also passed.

Final D3D11 ordinary release capture ordinary-f813a45299de43db8b30521fc33eb498 and mixed diagnostic-server/release-client capture mixed-6e605ec5094041348bcbda7722525d71 were reviewed. Both retain final manifest snapshots. Slot selection, selected LMB attacks, verified target85/70 HP, Shield, corrected help, inspector, jump/dash/movement and diagnostic unavailability were visible. Mixed authority recorded Bolt1/Ray1/Shield1,3 casts,2 hits,30 damage,0 rejections and equippedRay, with no unsupported diagnostic packet or runtime exception. Failed/pre-correction captures remain distinct evidence.

Controlled [evidence archive](Evidence/V0.2.0.3/qualification.zip): SHA25619e0d26d6b3423e035f1dd38d0ce59589bc9284c59a8e571d922eb0234d9afe7,18,387,723 bytes;1066 final artifact file hashes. [Receipt](Evidence/V0.2.0.3/qualification.json), [measurements](Evidence/V0.2.0.3/measurements.json) and [index](Evidence/V0.2.0.3/README.md) retain identities and scope. Earlier profile binaries were replaced by the final presentation rebuild; their original manifests and full source inventories/exact transformation proofs are retained. Final binaries remain outside source control under C:/Users/PC/Documents/agents/PurrnetVerification/V0.2.0.3-training-ui/Build/V0.2.0.3.

Both Editors are left in Edit Mode. Qualification/evidence is complete for this local scope; the reviewed UVCS check-in creates the checkpoint. Actual publication number and final pending status are established by UVCS history and TestResults/TrainingV0.2.0.3/publication-receipt.txt, not a preassigned number in this document.
