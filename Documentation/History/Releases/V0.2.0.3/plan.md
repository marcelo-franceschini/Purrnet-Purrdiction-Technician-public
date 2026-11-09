# V0.2.0.3 — equipped attacks, local HUD and shared training spawn

2026-11-07. Implementation authorized by the user's “another check ... then go”. Baseline: V0.2.0.2 / published UVCS changeset7. Next source version V0.2.0.3; actual publication number is assigned by UVCS after qualification. No package upgrade, animations or combat balance changes planned.

## Accepted behavior

- Six weapon selections:1 Strike,2 Bolt,3 Ray,4 Ground Box,5 Channel,6 Charge. LMB activates the equipped attack; hold for Channel/Charge and release for the existing charge release. RMB requests the existing Shield. Default selection Bolt.
- Click slots, number keys or wheel over the world. Clicking/selecting through UI never also attacks. No hold-to-repeat addition for ordinary attacks.
- Every admitted player spawns at one authored LabSpawn and gets all six choices and one owner-bound local HUD. Combat respawn preserves equipment/cooldowns/history. Fresh join starts with Bolt.
- Training attack eligibility excludes player-to-player contacts, including projectile obstruction. Keep locomotion and hurtbox colliders and all player/world collision rules. Dummies/world remain combat contacts. No user-facing match-rule mutations or free reset/heal controls.
- Charcoal/amber UI Toolkit HUD, compact vitals/dash, selected weapon summary/cast progress, verified aimed target health, help and a collapsible collision/network inspector. Volume visibility is independent of inspector visibility. Existing diagnostic source/history labels remain honest; ordinary release retains gameplay UI while diagnostic implementation is stripped.

## Recheck corrections and exact semantics

1. Equipped selection affects gameplay and belongs in predicted state, not a UI field or SyncVar/RPC. UI queues bounded ordered equip intent through the existing owner input. Use stable existing ability IDs. Bump game protocol/content/configuration identity for the schema/semantics change.
2. Equip consumes normal command freshness/lifetime/sequence validation. Invalid IDs and Shield-as-equipment fail. An unequipped attack fails on the server. Same-tick command order is explicit: changing equipment clears previously selected/unexecuted primary requests and buffered primary input; a following new primary press may run under normal legality. Repeated consumed equip/attack requests stay inert.
3. Already committed melee/area/projectile work keeps its original ability/aim/activation. Equip does not reset recovery, counters, costs or per-skill cooldowns. Switching away from held Channel/Charge cancels it without firing/refunding. A fresh LMB press is required for the new weapon.
4. Frozen release still belongs to its original Charge gesture. Capture press/release and held flags from one local sample, with frame deduplication if final tick input runs before frame capture. Do not produce an uncaptured raw held=false transition that accidentally cancels a valid release.
5. UI capture must gate direct mouse polling, not just stop UI event propagation. Hit-test presented interactive panel bounds when collecting gameplay input; capture entire press/drag/release gestures. Full-screen decoration stays transparent to picking. Modal help/focus loss neutralizes gameplay. Nonmodal inspector buttons do not steal WASD/Space through keyboard navigation.
6. Current players have CharacterController + hurtbox; movement ignores player bodies, combat does not. Filter player-to-player eligibility before selecting a blocking contact, rather than applying zero damage after a projectile has already hit.
7. A trace feed drops records by design. Target health uses verified state; do not implement an “exact DPS” meter from that feed. New lab administration permissions are outside this version.
8. Initial/respawn position and ownership are different properties. Retain unique owned actors while allowing equal positions. Update old eight-spawn validators and lane-dependent smoke fixtures rather than pretending previous expectations still apply.

## Implementation work

| ID | Change | Validation |
| --- | --- | --- |
| U01 | Preserve fresh baseline and inspect current Editor/clone state; stop Play before changes. | Existing103 movement/101 combat gates, clean scene; record actual pending user work. |
| U02 | Equipment input/state/legality, independent cooldowns, cancellation and respawn preservation. | Focused typed regression for default, invalid/non-equipped actions, order/repeats/expiry, switching active/held/recovery, release binding and rollback-copy behavior. Preserve existing mechanic cases with explicit equipped test setup. |
| U03 | Pure pointer/gesture gate and bounded selection capture; new LMB/RMB/key/wheel bindings. | UI press/drag/release, focus loss, switching while held, missing mouse/keyboard, stale pending selection, duplicate frame sampling. Movement and legacy action-counter rules preserved. |
| U04 | Training player-contact eligibility and one spawn through Unity APIs. | Player contact ignored while dummy/world contacts remain; original collision tests; shared first spawn/rejoin/respawn and unique ownership assertions. |
| U05 | UXML/USS UI Toolkit HUD, client-only bootstrap and cached presenter. | Compile/live layout probe first; original/clone owner binding, no duplicate HUD, headless0 HUD, readability1280×720/1920×1080/small Game view, selected preview, no IMGUI overlap. |
| U06 | Inspector/volume/source/freeze/step integration and verified target display. | Controls actually work, local inspection does not pause simulation, source/history/drop labels preserved, no exact-stat inference from sampled traces. |
| U07 | Update real-input and standalone fixtures to equip through normal input and use shared spawn. | Seven skills on independent clients, UI click-through/focus/hold probes, shared-spawn projectile pass-through, compatibility denials, late join/rejoin and state correction. |
| U08 | Review, matching four Windows Mono artifacts, release checks, sustained/measurement scope. | Fresh original + separate-workspace suites; baseline and configured100/20/3 two-client600s profiles, eight-client120s; normal release UI real input and diagnostic-server/release-client capability; release diagnostics/injector/runtime Pipeline exclusion. Measure rendered HUD update/GC/layout and retained objects in its available scope; no fabricated zero-allocation/WAN claim. |
| U09 | Actual changelog/manual, scoped qualification, retained evidence and coherent UVCS checkpoint. | Review full diff/pending inventory, archive ignored reports/manifests/captures/hashes explicitly; publish only after required checks, record actual assigned changeset. |

Suggested code boundaries: CombatState/AbilitySimulation for authority; CombatInputCapture plus a testable gesture gate for local collection; SessionOverlay replacement + local presenter/UXML/USS for view; CombatDebugView exposes inspection controls without a second interactive IMGUI HUD; guarded Editor migration authors PanelSettings/theme/layout references and the shared spawn. Keep view code out of Simulate and avoid package internals in production.

UI starts with persistent cached elements, change-driven labels at approximately10Hz and local progress display. No UI-driven per-frame RPCs, physics colliders or per-remote-player HUDs. UI Toolkit/default theme/font setup must be tested in this exact Unity build; installed support alone does not prove runtime presentation.

## Scope limits and decisions

Public accounts/hosting/transport hardening, PvP presets/admin controls, full inventory/weapon art, additional attack families, auto-fire, other platforms/AOT, and production performance SLOs remain separate. Existing DX12 capture instability is not solved by a new UI; use the previously successful D3D11 path for ordinary-release capture and report actual results. Do not erase failed/focus-interrupted evidence.

References: [UI study](../../../UI-StudyV0.2.0.3.md), [concept](../../../UI-ConceptV0.2.0.3.svg), [PurrDiction best practices](https://purrnet.dev/docs/client-side-prediction/best-practices), [input](https://purrnet.dev/docs/client-side-prediction/input-handling), [security](https://purrnet.dev/docs/client-side-prediction/security); installed Input System compatibility/input-ambiguity documentation and installed spawner source.

## Execution record

Plan written before gameplay changes. U01-U08 completed within the declared local scope. U09 qualification/documentation/evidence is complete and included in the reviewed checkpoint; UVCS assigns the publication number. See Documentation/Training-QualificationV0.2.0.3.md for exact identities, run IDs, failures, measurements and production limits.

- U01: baseline103/101 preserved; cs7 source retained; original/clone inspected and stopped before authoring.
- U02-U04: ordered equipment rules, gesture/frame capture, training eligibility and one API-authored shared spawn;43 new checks pass with103 movement/101 combat unchanged.
- U05-U06: UXML/USS/theme/panel HUD; one owned document;1280x720/1920x1080/800x450 layouts; inspector/source/freeze/older/volume controls; verified snapshot target label, proven against live client corruption. Headless guard/server compile exclusion and scene no-document validation reviewed.
- U07: real UI/keyboard/drag/modal/hold tests, seven skills,2.403s outage, authoritative equipment/state/pose correction; independent spawn/ownership/admission/rejoin and final-build seven-skill integration passed.
- U08: four final matching Windows Mono artifacts; baseline/impaired two-client600s and eight-client120s passed on the explicitly retained preceding presentation source. Exact inventories prove only help escapes and verified HUD target reads changed afterward; all simulation/input/query/settings bytes are identical. Final artifacts passed short integration and D3D11 ordinary/mixed release review. Scoped HUD refresh mean15.6884us; allocation counter failed calibration, so no zero-GC claim. Retained1 document/1 runtime panel/141 elements across30s. Shared-machine hitch maxima and diagnostic drops are reported rather than hidden.
- U09: new manual/changelog/README/security/validation/release records;18,387,723-byte evidence archive SHA25619e0d26d6b3423e035f1dd38d0ce59589bc9284c59a8e571d922eb0234d9afe7;1066 final binary hashes. Reviewed-pending hash manifest and qualified source/archive gates precede the authorized UVCS checkpoint. No future changeset number preassigned.

Corrections discovered during implementation: test bounds intersecting floor, ambiguous probe MouseButton enum, stale clone/ownership setup, clone SaveAssets guard, first-build Connect setting drift, splash-window capture timing, helper reflection/counter calibration, help newline escaping, and explicit verified target display reads. Failed attempts remain distinguishable from passes. No balance/package/animation/PvP/hosting changes were added.