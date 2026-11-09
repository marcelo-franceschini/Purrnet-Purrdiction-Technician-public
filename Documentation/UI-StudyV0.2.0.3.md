# V0.2.0.3 UI and testing-facility discussion

2026-11-07. Design draft following V0.2.0.2 / UVCS changeset7. This is a proposal for discussion, not an implemented or published release. [Layout concept](UI-ConceptV0.2.0.3.svg).

Online research was restricted to purrnet.dev/docs. The current project, installed Input System1.20.1 documentation/source and installed PurrDiction1.4.1 spawner were inspected. Visual design and interaction choices below are recommendations for this project, not a claim that one layout/framework is a universal industry standard.

## Observed baseline

- The active ControllerLab has eight separate spawn transforms. The installed PredictedPlayerSpawner cycles its configured list; one configured transform can serve every joining player without forking the package.
- The player prefab contains two colliders: CharacterController and combat capsule hurtbox. Player movement collision is disabled. Combat currently ignores the attacker and dead actors, but other players remain eligible targets/blockers.
- The current scene has no Canvas and no UIDocument. SessionOverlay uses IMGUI, with a large combined controls/status/diagnostic box. CombatDebugView separately draws diagnostic text and geometry.
- CombatInputCapture hardcodes LMB Strike, RMB Bolt, Q Ray, E Ground Box, R Channel, F Charge and1 Shield. There is no authoritative equipped-weapon state yet.
- CapsulePawnView already maintains the locally owned pawn binding; shared ability definitions, absolute cooldowns and source-labelled collision descriptors already exist.
- The current collider preview draws an aim line and Ground Box together, regardless of selected skill. The proposed preview should correspond to the equipped/active ability instead.

## Recommended appearance

Use a restrained training-range interface: charcoal panels, thin warm amber selection borders, readable off-white text and modest corner rounding. Health/mana have distinct colors **and numeric labels**. Keep cyan/magenta meaningful for existing predicted/server collision records. Selection also has an EQUIPPED label, not just a color change.

| Screen area | Content | Default behavior |
| --- | --- | --- |
| Top left | Lab name, local player ID, compact connection state | Small; expanded network numbers stay in the inspector. |
| Top center | Aimed training target name and verified health | Appears only for an eligible aimed target; does not require a click that would conflict with firing. |
| Top right | Combat Volumes toggle, Lab inspector, Help | Volume visibility and inspector visibility are independent. Preserve easy access to accurate collider representation. |
| Bottom center | Six weapon slots, selected weapon summary, cast/charge/channel progress | Main visual focus; names and hotkeys visible. Mouse hover reveals mana, damage, range and interaction type. |
| Bottom left/along bar | Health, mana, shield, dash readiness | Compact values and bars; shield displayed only when useful. |
| Bottom right | Shield defensive button | Proposed RMB binding; final choice remains open. |
| Right drawer | Player, Targets, Collision, Network sections | Closed initially. Developer details do not occupy the normal combat view. |

Start with simple geometric icons and text, not an art production task. Use consistent spacing and a scalable layout; prototype at 1280×720,1920×1080, small ParrelSync Game views and high DPI. When space is limited, retain readable weapon names/values and collapse secondary details. Tooltips stay inside the viewport. Avoid continuous attention-grabbing animation.

For this testing facility, retain collision-volume access as a first-class control. The concept shows Volumes ON with the inspector closed. Freeze/step freezes record inspection only; it never pauses the multiplayer simulation. Historical, predicted, server and preview labels remain explicit.

## Weapon selection and LMB

Recommended initial bindings:

| Selection | LMB behavior |
| --- | --- |
| 1 Strike | Press for the existing melee attack. |
| 2 Bolt | Press for the existing projectile. Default equipped attack on fresh join. |
| 3 Ray | Press for the existing historical ray. |
| 4 Ground Box | Aim at the surface and press to place the existing delayed attack. |
| 5 Channel | Hold LMB to channel; release stops it. |
| 6 Charge | Hold LMB to charge; release requests the existing charged shot. |

Click a slot, press its number, or scroll while pointing at the world to select. Scroll over an open panel belongs to that panel. Existing combat balance, costs, cooldowns, range and collision kernels stay the baseline for this proposal. Ordinary attacks remain press-per-cast initially; hold-to-repeat would be an explicit later input decision, not an accidental behavior change.

Shield is the open product choice: recommend keeping it on RMB as a defensive action, but all seven abilities can instead occupy the selector, with Shield activated by LMB. Its existing legality rules still apply: the UI must not imply it can override an incompatible cast phase.

Selection feedback should be immediate. An active cast retains its original skill/aim/activation identity; changing the selector cannot transform an already released projectile or buffered request. Proposed switch policy:

- Selection changes the next attack. Melee/area work already committed continues under its original rules; remaining recovery still applies.
- Switching away from channel/charge cancels the held action. It never releases a charged shot automatically, refunds paid costs or resets a cooldown.
- After switching during a held gesture, require a fresh LMB press before starting the new weapon. A release always belongs to the gesture that began it.
- Each skill retains its own cooldown when switching away and back. Selection alone grants no resources and creates no combat object.
- Preserve the chosen weapon through ordinary death/respawn. A fresh connection starts with the configured default; reconnect persistence would be a separate feature.

Show a small cast/charge meter and a concise reason when an action is unavailable: cooldown, insufficient mana, invalid placement or current cast restriction. These should describe actual state, not obscure engine error codes. Predicted feedback can be corrected; actual damage/hit claims use verified results.

## Framework choice and code responsibilities

Recommend **UI Toolkit** for this screen-based bar, tooltips and inspector. It is available in the installed Unity setup and allows UXML layout, USS styling and a thin C# presenter. The installed Input System documentation states UI Toolkit on Unity2023.2+ supports direct UI actions without requiring an InputSystemUIInputModule. We still need to author and verify UI input explicitly; existing raw Keyboard/Mouse polling will not automatically become a correct UI/gameplay router.

uGUI is also supported and already installed; it would be a reasonable alternative for a Canvas-centric/world-space-heavy UI. There is no existing retained UI here to preserve. Framework choice alone does not guarantee lower CPU/GC; measure the finished layout. Avoid operating parallel IMGUI/uGUI/UI Toolkit control layers for the same actions.

Suggested responsibilities, rather than final filenames:

| Component | Responsibility |
| --- | --- |
| Client HUD document + style | Layout, reusable slot styling, responsive presentation. |
| Local HUD presenter | Binds exactly one local pawn, reads display data, updates changed fields, unsubscribes on despawn/ownership changes. |
| Input router | Resolves UI capture, keyboard navigation, world clicks, weapon selection and held gestures before ordinary predicted input is built. |
| Predicted equipment fields/commands | Compact stable ability ID, ordered switch intent, selected result and required replay/consumption state. |
| Existing ability simulation | Enforces selection/activation legality and existing combat rules; creates/query/effects through the established path. |
| Lab rules/configuration | Shared spawn and training target eligibility. Not a collection of unrestricted UI callbacks. |
| Diagnostic presenter | Displays existing bounded records with provenance; remains conditional development functionality. |

PurrDiction's recommended integration is player intent in input, gameplay results in predicted state, and presentation in view callbacks. Equipment that changes future attacks belongs in replayable state, while layout/hover/focus stay local. [Best practices](https://purrnet.dev/docs/client-side-prediction/best-practices), [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling).

The UI should enqueue an equip request into the existing bounded input route. Shared simulation applies it in a defined order relative to fire. Frozen attack commands retain their skill and must be checked against the valid equipped state at their command point; a modified client cannot activate another slot merely by naming it. Same-tick equip/fire, delayed retransmission and press/release order need explicit tests. No second attack RPC or UI-owned mutable gameplay state is needed.

Every client gets one local HUD from client presentation bootstrap and access to all configured lab weapons. It binds to that client's owner; it is not duplicated per remote pawn or network-spawned as a gameplay object. Dedicated servers do not instantiate HUD documents/panels. Gameplay input/state changes require compatibility/schema migration and matching builds, even though a purely local cosmetic UI would not.

## Input capture is a correctness boundary

Installed Input System documentation says UI and gameplay can consume the same click unless explicitly arbitrated. Its sample also warns that IsPointerOverGameObject inside InputAction callbacks can reflect the previous UI update. Stopping UI event propagation alone does not stop direct Keyboard/Mouse polling elsewhere.

Therefore:

- A slot click selects only. Press, drag and release stay captured by the UI until the gesture ends, even if the pointer leaves the button.
- Opening an inspector/text field or losing focus sends neutral/cancelled gameplay intent as appropriate. Closing it does not replay old presses or invent a charge release.
- Decorative full-screen containers do not intercept all world clicks; only interactive panel regions capture them.
- UI navigation does not make WASD move the character while entering text or navigating a modal panel. Multiplayer time keeps running.
- Avoid a fragile assumption about arbitrary MonoBehaviour Update order. Use one deliberate sampling/capture path, then freeze gameplay intent for the predicted tick.

## Shared spawn and testing rules

Use one authored, world-clear LabSpawn transform in the existing spawner list. Initial joins and combat respawns use that shared point. Preserve the server connection cap and one owned pawn per admitted player. Update the validator's old eight-spawn assumption and the integration fixtures that depended on separate target lanes.

Keep movement and hurtbox colliders. They are needed for world collision and combat. Because overlapping players currently remain combat contacts, **recommend training mode with player-to-player attacks ignored by both damage and collision eligibility**. Merely setting damage to zero would still let a teammate consume/block a projectile at its origin. Training targets/world solids remain eligible.

If testing PvP is desired, use a separately specified server-controlled lab preset, with safe-spawn/targeting rules agreed first. A local HUD checkbox must not grant authority over the whole match. This proposal does not silently grant healing, cooldown reset, immunity or other server mutations to every connected client. All clients get weapon selection; shared test administration is a separate permission.

Keep the local player visually identifiable at the common spawn with its existing color/outline and clear ID. Labels may spread in screen space; simulation positions remain the same.

Useful facility improvements in this version: selected-weapon-only preview, readable target health, cast feedback, clear session identity and discoverable collision inspection. Exact DPS meters, dummy reset/configuration, teleport and network-impairment controls should follow their own authority/data contracts. In particular, the bounded diagnostic trace feed drops samples and must not be used as an exact damage/DPS ledger.

## Safety and performance

Server validation remains necessary even when every lab player has every weapon: ownership, valid ID, request freshness/order/lifetime, equipped state, phase, resources and cooldowns. Clients request; server simulation determines consequences. [Security model](https://purrnet.dev/docs/client-side-prediction/security).

Keep the UI tree alive and cache elements. Change labels/classes only when needed; update numbers around10Hz and interpolate the few visible progress bars locally. Do not rebuild the hierarchy, scan all actors, raycast every widget or send network messages per visual refresh. Reuse shared ability definitions and collision descriptors. Hover, layout and tooltips create no network traffic. Input adds only compact selection/action intent, not UI strings or screen coordinates.

Measure UI CPU, layout/repaint, GC, draw work and state/input bandwidth with the inspector closed/open, eight clients and resized Game views. There is no zero-allocation or performance claim before implementation/profile evidence.

## Acceptance checks for the implementation plan

1. Host, remote clients, late join/rejoin and ownership changes each have exactly one correctly bound local HUD; headless server has none.
2. Every player starts at the same valid point with all configured selections available and the chosen default equipped. Ordinary respawn preserves selection.
3. Each existing attack works through LMB with its original mechanics; Shield follows the selected product decision. Old shortcuts cannot bypass equipment rules.
4. Click/drag/release on UI, scroll, keyboard/text focus, Game-view focus loss and closing panels produce no accidental shot or charged release.
5. Switching cannot reset cooldowns/resources, transform a live attack, activate a non-equipped slot or circumvent recovery. Same-tick switch/fire and repeated/reordered/stale input reconcile correctly.
6. Shared-spawn players do not accidentally block or damage one another under the agreed training rules; target/world collision still works.
7. UI text and preview dimensions match the active catalogue; historical/predicted/server labels stay honest. Damage statistics never pretend a sampled feed is complete.
8. Existing regressions, new authority/input/lifecycle cases, independent clients, impairment, normal release UI and headless builds pass with matching protocol/content manifests.

After the layout and Shield/switch behavior are agreed, convert this into planned_changes_forV0.2.0.3.md with concrete work packages and validation gates before changing gameplay.

## Primary references inspected

- [PurrDiction best practices](https://purrnet.dev/docs/client-side-prediction/best-practices)
- [PurrDiction input handling](https://purrnet.dev/docs/client-side-prediction/input-handling)
- [PurrDiction security](https://purrnet.dev/docs/client-side-prediction/security)
- [Predicted identities and view ownership](https://purrnet.dev/docs/client-side-prediction/predicted-identities)
- Installed Input System Documentation~/understand-ui-compatibility.md and handling-input-target-ambiguity.md; Samples~/UIvsGameInput/UIvsGameInputHandler.cs.
- Installed PurrDiction Runtime/Core/PredictedPlayerSpawner.cs; project CombatInputCapture, CombatState, AbilitySimulation, CombatQueries, CapsulePawnView, SessionOverlay and CombatDebugView.
