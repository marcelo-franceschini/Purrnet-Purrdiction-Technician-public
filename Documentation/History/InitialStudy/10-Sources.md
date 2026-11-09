# Documentation source ledger

Reviewed 2026-11-06, using the site's default/latest documentation view. Only documentation under https://purrnet.dev/docs is used as evidence. Search engines sometimes returned other PurrNet pages; those pages were not used to support this study. External links and videos embedded in the docs were not followed.

## Reviewed pages and learned facts

| ID | Documentation | Learning / relevance |
| --- | --- | --- |
| S01 | [PurrDiction](https://purrnet.dev/docs/client-side-prediction) | Client prediction, authoritative verification, rollback/replay, and visual correction |
| S02 | [Overview](https://purrnet.dev/docs/client-side-prediction/overview) | Roles of manager, identities, modules, hierarchy, registry, built-ins; prediction is not a replacement for ordinary networking |
| S03 | [Physics in Multiplayer](https://purrnet.dev/docs/guides/physics-in-multiplayer) | Tradeoffs between synchronization approaches; prediction fits responsive server-authoritative control |
| S04 | [PurrNet installation](https://purrnet.dev/docs/getting-started/installation-setup) | Package Manager release/dev coordinates and Git requirement |
| S05 | [Minimal Setup](https://purrnet.dev/docs/getting-started/getting-started) | Basic manager, rules, and network-prefab setup |
| S06 | [PurrDiction installation](https://purrnet.dev/docs/client-side-prediction/installation) | Separate dependency installation; predicted registry and paired physics flags |
| S07 | [Network Manager](https://purrnet.dev/docs/systems-and-modules/network-manager) | Transport, rules, registries, cookie scope, and connection settings |
| S08 | [Network Rules](https://purrnet.dev/docs/systems-and-modules/network-manager/network-rules) | Configurable authority; ServerStrict/ServerOwner/Unsafe and scene-instantiation option |
| S09 | [Predicted Identities](https://purrnet.dev/docs/client-side-prediction/predicted-identities) | Input/state identity variants, hooks, ownership/view responsibilities |
| S10 | [Input Handling](https://purrnet.dev/docs/client-side-prediction/input-handling) | Frame-edge latching, tick gathering, sanitization, extrapolation, and compact input |
| S11 | [State Handling](https://purrnet.dev/docs/client-side-prediction/state-handling) | State interface, Unity bridge, interpolation and restoration |
| S12 | [Execution Flow](https://purrnet.dev/docs/client-side-prediction/flow) | Callback ordering and replay/catch-up distinction for side effects |
| S13 | [Prediction Policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies) | Client timeline choices; server authority remains intact |
| S14 | [Built-in Components](https://purrnet.dev/docs/client-side-prediction/built-in-components) | Available components and location of prebuilt top-down examples |
| S15 | [Predicted Transform](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-transform) | Pose history, graphics separation, Character Controller Patch and correction settings |
| S16 | [Predicted Rigidbody](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-rigidbody-2d-and-3d) | Physics alternative and wrapper-based simulation integration |
| S17 | [Predicted Physics Callbacks](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-physics-callbacks) | Replay-aware collisions/triggers and CharacterController hit support |
| S18 | [Predicted Hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy) | Registered predicted creation/deletion, owner parameter, pooling and authority |
| S19 | [Network Identities in Predicted Prefabs](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-identity-spawner) | Versioned transition from manual bridge to automatic mirroring |
| S20 | [Connection & Player Events](https://purrnet.dev/docs/systems-and-modules/network-manager/connection-and-player-events) | Loaded-scene readiness, host event copies, lifecycle subscriptions |
| S21 | [Spawning & Despawning](https://purrnet.dev/docs/systems-and-modules/network-identity/spawning-and-despawning) | Ordinary network lifetime, distinct from predicted hierarchy |
| S22 | [Views and Interpolation](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation) | Corrected view state, late camera updates, discontinuity resets |
| S23 | [Best Practices](https://purrnet.dev/docs/client-side-prediction/best-practices) | Restorable state, replay safety, predicted time, determinism limits, failure testing |
| S24 | [Security Model](https://purrnet.dev/docs/client-side-prediction/security) | Input is proposed intent; server validates values and legal actions |
| S25 | [Predicted Timer Module](https://purrnet.dev/docs/client-side-prediction/predicted-modules/predicted-timer-module) | Optional rollback-compatible countdown abstraction |
| S26 | [Predicted State Machine](https://purrnet.dev/docs/client-side-prediction/predicted-state-machine) | Optional modular simulation states and separate view transitions |
| S27 | [Community Character Controller](https://purrnet.dev/docs/community-guides/character-controller-client-side-prediction) | Feasible CC baseline, velocity/pose split, graphics and player-spawner example |
| S28 | [Purr Transport](https://purrnet.dev/docs/systems-and-modules/transports/purr-transport) | Development relay, host model, production relay limitation |
| S29 | [Bandwidth Profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler) | Traffic inspection, dropped-fragment diagnostics and saved profiling sessions |
| S30 | [Lag Compensation](https://purrnet.dev/docs/client-side-prediction/lag-compensation) | Historical hit queries; not needed for our movement-only scope |

## Documentation caveats

1. **Version branches matter.** Pages include sections for before 1.4.0 and 1.4.0+. Do not combine code snippets across them. The docs' version selectors warn that version lists may be incomplete/outdated.
2. **Bridge page changed.** The predicted-identity-spawner URL can surface an older standalone spawner description in search while the page itself contains the newer automatic-mirroring instructions. Follow the section matching the installed package.
3. **Tutorial is intentionally small.** Its velocity/jump example does not establish our full dash, slope, input-validation, or lifecycle requirements. Do not copy the whole example and call it the finished controller.
4. **No separate player-spawner reference confirmed.** The community guide confirms the component name and prefab field; exact readiness, spawn-point, reconnect, and cleanup behavior remain project verification tasks.
5. **No current package pair established.** This research did not inspect external release metadata or a local Unity project. Version numbers mentioned by docs are API boundaries, not an installation recommendation for a specific pair.
6. **Docs describe physics as rollback-compatible, not bit-identical.** Reconciliation and testing remain necessary.
7. **Slope mechanics are our design.** Projection, snap limits, sliding, forgiveness windows, and collision-content rules are proposed engineering choices; no claim is made that the docs supply a complete production implementation.
8. **Root page retrieval was unreliable.** Most research used direct child pages and documentation navigation. This is a focused controller study, not a claim to have read every page in the entire site.

## Refresh procedure

Before implementation or upgrades, record installed versions; revisit S06, S09-S19, S23-S24; use matching version sections; compile a tiny identity; run remote-client registration/spawn/correction checks; then update the review date and decision log. Keep the user's source restriction unless they change it.
