# V0.2.0.3 — equipped attacks and training HUD

This version replaces the temporary combat controls with six selectable attacks and a local UI Toolkit HUD. Players share one training spawn and attacks pass through other players to reach dummies. Publication and final qualification are recorded in Documentation/Training-QualificationV0.2.0.3.md and UVCS history.

## Player behavior

- New players start with Bolt equipped and access to Strike, Bolt, Ray, Ground Box, Channel and Charge. Click a slot, press1–6, or scroll over the world to select. LMB uses the equipped attack; hold Channel/Charge and release Charge. RMB or the Shield button requests Shield.
- Charcoal/amber HUD shows selected attack, individual cooldowns, health/mana, dash readiness, cast progress, feedback and aimed dummy health. H/? opens help; F1 opens the lab inspector. UI adapts to smaller Game views.
- Selecting through UI does not also fire. Pointer gestures remain captured when dragged off a panel. Modal help, lost focus and death neutralize combat input. Returning focus while holding a button requires a new gesture.
- Every admitted player starts at LabSpawn(-4.5,0.08,-12), with distinct ownership. Settled capsule feet are slightly lower after grounding. Movement colliders and world collision remain enabled. Training eligibility ignores player-to-player attack contacts before projectile obstruction and again before damage.

## Authority and input

- Equipment is part of predicted CombatState. Ordered Equip intents travel in the existing bounded owner-input stream and receive the existing sequence/lifetime/tick validation. The server rejects Shield/invalid selections and primary attacks that do not match equipment.
- Switching cancels held Channel/Charge and unexecuted/buffered old primary requests. Already committed attacks retain their ability/aim/activation. Recovery, resources and independent cooldowns are preserved. Combat respawn retains equipment; a fresh join defaults to Bolt.
- CombatInputCapture samples once per rendered frame, including when tick collection runs before its frame callback. Frozen command delivery remains independent of UI presentation. No equipment RPC, UI tick RPC or client damage setter was added.
- Protocol4, release0.2.0.3, content controller-training-ui-4. Configuration identity includes equipment/training semantics and the shared spawn; incompatible clients cannot silently join.

## Files and tooling

- New CombatGestureGate and LabUiInput isolate local gesture/UI capture. SessionOverlay now presents UXML/USS through one local UIDocument with a runtime PanelSettings copy. Headless graphics startup returns before creating the HUD; dedicated-server compilation omits the presenter implementation.
- TrainingHud.uxml/.uss/.tss and TrainingPanel.asset supply layout/style/theme/panel configuration. TrainingHudAuthoring authors and validates references through Unity APIs. Scene builder and validators require the one shared spawn.
- Final release review corrected help newline escaping and changed aimed target health to read PurrDiction's verified snapshot explicitly. A clone test confirms live client target-state corruption does not change that label. Retained source inventories distinguish these two presentation fixes from the preceding sustained network profiles.
- CombatDebugView exposes existing volume/source/freeze/history controls to the new inspector; its interactive IMGUI overlay was removed. Preview uses the selected descriptor and respects UI capture. Ordinary release retains gameplay UI and strips diagnostic implementations.
- TrainingChecks adds43 equipment/order/cancellation/gesture/contact cases. Existing101 combat fixtures explicitly arrange equipment to continue testing the original mechanics. NetworkTrainingUiProbe drives UI/keyboard events through normal input and independent server observations. Existing seven-skill/standalone fixtures now select equipment normally and assert equal spawn with distinct owners.
- ControllerBuild hashes all Assets, Scripts, ProjectSettings and package manifest/lock. It normalizes optional Unity Connect startup through the Editor API before/after builds and rejects source/settings drift. Four matching artifact identities are required by the qualification helper.
- ParrelSync compilation helper skips SaveAssets in clones, preventing the clone-save protection dialog. Authoring remains original-Editor only.

## Validation and limits

Fresh original checks:103 movement +101 combat +43 training/equipment/gesture, plus14 geometry/trace. Connected clone checks passed UI capture/selection, all seven skills and Channel input-outage cancellation. Standard1280×720/1920×1080 and smaller800×450 layouts were inspected. See the qualification report for final independent-process profiles, failures, artifacts, measurements and release review; the declared gates passed before publication.

No combat balance, package upgrade, animation, inventory persistence, PvP mode or hosting deployment was added. Public-service authentication and WAN/platform/performance qualification remain separate work. The training rule deliberately prevents PvP testing.
