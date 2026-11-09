# Planned changes for V0.2.0.2

Planning date: 2026-11-06, local project timezone. **Status: implementation in progress. See section 15 for evidence; the checkpoint is not published or fully qualified.**

Objective: build a raw, responsive, server-authoritative combat foundation on the existing predicted capsule controller, with trustworthy representations of its actual combat queries, hurtboxes, contacts and authoritative outcomes. Animation, sound, particles, character art and visual polish are outside this checkpoint.

## 1. Version and baseline

- UVCS history was checked when preparing this file: latest published gameplay checkpoint **V0.2.0.1, changeset 6, branch `/main`**.
- Next sequential project revision: **V0.2.0.2**, following the existing four-part revision convention. This is a project checkpoint label, separate from application protocol and package versions.
- Unity **6000.6.8f1**, PurrNet **1.25.0**, PurrDiction **1.4.1**, ParrelSync **1.5.3** remain the baseline. No package upgrade is needed for this plan.
- Existing validation: 103 movement/configuration checks and qualified Windows Mono local standalone/server and ParrelSync cases. Those results do not establish combat correctness.
- Pending work already present: the V0.2.0.1 user manual, combat study, and README/validation documentation edits. Preserve and review these alongside later changes; do not erase them as a cleanup step.
- This document is saved in the original Unity workspace. Its creation does not change runtime release constants, publish a changeset, implement combat, or authorize a cloud deployment.

Research context: [combat/skills study](../../../Combat-Skills-StudyV0.2.0.1.md), [current manual](../V0.2.0.1/UserManual.md), [previous plan](../V0.2.0.1/plan.md), [current security boundaries](../../../Security.md).

## 2. Scope and user-facing result

At completion, the original Editor and ParrelSync clone should each automatically receive the existing controller plus combat capabilities. The user can aim with the mouse, use representative raw skills, damage test targets/other test players, observe resources/cooldowns/statuses, and inspect precisely what geometry was queried and what the server accepted.

### Included in this checkpoint

1. One coordinated owner input path for movement, aiming, ability requests and hold/release state.
2. Immutable, versioned ability definitions; restorable activation, phase, cooldown, resource, damage and status state.
3. Raw melee, travelling projectile, instant ray, delayed ground area, channel, charged projectile and self-shield examples.
4. Integration with the existing dash/jump, plus bounded forced displacement, slow and short stun as test effects.
5. Simple health/death/respawn behavior, stationary and deterministically moving test targets, and lifecycle cleanup.
6. Game-view collision diagnostics, recorded query inspection, and distinct predicted/server-confirmed evidence.
7. Behavior/replay/adversarial checks, ParrelSync probes, independent server/client integration, build provenance, and documentation.

### Later checkpoints

| Family / work | Why deferred |
| --- | --- |
| Piercing/bouncing/chain/homing/returning shots | Build on the projectile/query/effect contract after first contact/lifecycle behavior is proven. No claim that the initial bolt already supports them. |
| Minions/turrets, advanced traps, AI targeting | Require autonomous actor/visibility/budget policies beyond moving test targets. |
| Leaps, blink, grabs, vertical launch | Add specific path/landing/control validation beyond preserved dash and initial horizontal knockback. |
| Parry/reflect, historical invulnerability, complex shield shapes | Need explicit competitive timing and historical gameplay-state policy. Initial shield is a damage pool. |
| Equipment progression, random criticals, loot/rewards/persistence | No product requirement yet; deterministic raw damage avoids premature economy/random/persistence work. |
| Public accounts, hosting/AWS, Internet exposure, Linux/IL2CPP, ranked fairness | Remain separate public-production/platform gates. The user explicitly postponed hosting. |
| Animation, VFX, SFX, character model, polished UI | User explicitly requested raw functionality and collision representation first. |

This checkpoint establishes reusable delivery/effect primitives. It does not promise every possible ability family in one release. Any change to the included scope must be recorded here with the reason and affected acceptance tests.

## 3. Working defaults and unresolved product decisions

The user has not selected final PvE/PvP rules, input layout or balance. The following are **provisional local-lab defaults** so implementation can be concrete and testable. They are not a decision to ship these controls or competitive rules.

| Topic | Default for this checkpoint |
| --- | --- |
| Game mode | Local combat lab: damageable dummies and other admitted player capsules. All non-self actors can be test victims. No factions, matchmaking or competitive balance claim. |
| Aim | WASD movement plus mouse world aim. Ground skills request a real surface point; directional skills use a bounded world-space direction from an authoritative cast origin. See the elevation convention below. |
| Height | Real 3D queries, simple fixed capsule hurtboxes, finite area height and occlusion. No infinite vertical damage columns or automatic jump invulnerability. |
| Movement | Preserve 5 walk, 6.5 run, Ctrl dash 10 for 0.15 s / 2 s cooldown, Space jump, slope rules and ramp stairs. Skill phases may add explicit restrictions; no second root-motion writer. |
| Input buffer | 6 ticks / 0.10 s at 60 Hz for designated press skills only. One replacement policy and expiration path; no queued old channel/charge release. |
| Cast commitment | Per skill/phase, described below. Explicit jump/dash/stun/death cancellation priority. |
| Authority | Predict own activation/resource preview; server decides accepted actions, collision, effects and final life/resource state. Remote health is verified state. |
| Hit timing | Live/contact-time for melee/projectile/area/channel; bounded attacker-view historical geometry for the instant ray only. |
| History cap | Keep 0.15 s as a candidate ray rewind cap and test it. No double subtraction of RTT. Forward-view-offset settings require measured justification before change. |
| Damage rules | Deterministic integer health/resource amounts; shield absorbs first, then health. No random criticals/resistance system initially. |
| Fairness | Hits gathered from one defined tick phase; simultaneous lethal trades allowed. New hit-caused movement restrictions take effect on the next movement tick. |

If the user later chooses different PvP/aim/cancel rules, update this table and affected definitions/tests before expanding the implementation. Do not silently present these lab defaults as settled game design.

### Reference skill set

Values below are **test fixtures**, deliberately simple rather than balanced. Store timing in validated 60 Hz tick counts for combat; do not change the existing movement kernel's multi-rate behavior merely to match combat timers.

| Control | Raw skill and query | Initial test parameters | Commitment / interruption |
| --- | --- | --- | --- |
| LMB press | **Box Strike**: upright oriented box, plus swept translation during active ticks | Half-extents `(0.9,0.8,1.2)`, center one unit above actor feet plus 1.2 forward; 20 damage once per target; 6 windup, 6 active, 12 recovery ticks; 30-tick start-to-start cooldown; no mana cost | Aim basis locks on acceptance; actor can move at half ordinary speed during windup/active; jump/dash/stun cancel remaining active work. |
| RMB press | **Bolt**: swept sphere | Radius 0.15; speed 20; 24-unit maximum travel / 72-tick maximum life; 15 damage, first eligible blocking contact; cost 5; 18-tick cooldown; 6 recovery ticks | Instant launch after validation; ordinary movement/jump allowed; cannot start during active dash. |
| Q press | **Ray**: finite ray | Range 20; 15 damage and 6-tick stun; cost 8; 30-tick cooldown; historical target geometry within cap; 6 recovery ticks | Instant, aim locked for that request; can cast airborne; cannot start during active dash. |
| E press | **Ground Box**: finite upright box at requested surface | Center surface point + `(0,1,0)`, half-extents `(2,1,2)`, world-axis orientation; range 12; 12-tick cast then 30-tick placed warning before detonation; 25 damage and 30-tick 50% slow; cost 15; 120-tick cooldown | Movement locked during initial cast; jump/dash/stun cancel before placement. Once placed, area persists through caster death to its scheduled detonation. |
| R hold | **Channel**: sphere-cast beam | Radius 0.15; range 12; 3 damage and cost 1 each 6 ticks; first pulse after 6 ticks; maximum duration 120 ticks; 30-tick cooldown from acceptance | Aim tracks fresh input; half ordinary movement; release/jump/dash/stun/death or stale hold cancels; no pulse after cancellation. |
| F hold/release | **Charged Bolt**: same projectile primitive | 12–60 ticks charge gives 10–40 damage; cost 10 paid on legal release; 45-tick cooldown from release; maximum hold 120 ticks; 6 recovery ticks after firing; full charge also requests horizontal knockback | Half movement while charging; jump/dash/stun/death/stale hold cancel; early release before 12 ticks cancels without firing. Aim tracks during charge and freezes in the release command. No invented release on loss. |
| 1 press | **Self Shield**: effect state, no hit query | Shield pool 30 for 180 ticks; cost 15; 180-tick cooldown; replace/refresh to configured maximum, never accumulate above it | Instant while otherwise eligible; no persistent cast lock. Shield activation resolves before the tick's gathered damage. |
| Existing Ctrl | **Dash integration** | Existing movement contract preserved, no new damage or invulnerability | May cancel designated casts, subject to the existing grounded/cooldown checks. |

Common defaults: player health 100; mana 100; alive actors regenerate 1 mana every 6 ticks; maximum shield 30. Press skills pay cost/start cooldown on accepted activation except Charged Bolt, which pays/starts on release. Cancellation after an already paid start does not refund in this fixture set. Validate target placement both at acceptance and release; a failed later release cancels remaining work under the stated cost policy.

Directional cast origin is actor feet + `(0,1,0)` initially. When the mouse selects ground, lift that surface aim point by 1 unit for directional bolt/ray/beam aim; Ground Box retains the actual surface point. A directly selected hurtbox point can be used as a bounded aim point subject to normal validation. This convention avoids forcing all top-down shots downward into the floor and is shared by input preview and server reconstruction. Melee uses the captured planar aim basis. No rendered hand/bone is required.

After placement Ground Box releases its cast lock; its placed timer runs independently. Channel cancellation has 6 recovery ticks, while an unfired cancelled charge returns to ready subject to external stun/death/dash restrictions. Reaching a channel/charge maximum does not synthesize another activation while the key remains held; a fresh permitted start command is required.

Only one new skill activation starts per actor per tick. Apply death/stun/cancel first; Self Shield has priority over a same-tick offensive start; remaining simultaneous press requests use stable capture order and the bounded buffer. A newer eligible press replaces the older buffered press; record replacement/expiry. Channel and charge requests are never buffered. An active exclusive cast/recovery blocks another offensive start until its cancel/ready rules permit it. Define and test the exact boundary ticks.

## 4. Authority, input and replay contract

### Command data

Extend the existing owner sample rather than adding independently sampled movement and combat loops. Preserve existing `hasSample`, movement and action-counter semantics.

A combat command contains a bounded sequence ID, known loadout slot, trigger kind, and frozen aim/target payload captured for that command. Actor authority, origin, damage, resource cost, range, elapsed charge, cooldown and allowed prefab come from authoritative state/catalogue. Stable target references use predicted IDs plus actor lifetime where needed.

Keep continuous held/aim data separate from frozen press/release payloads. Limit capture and transmission to a small fixed batch; initial target **4 commands per input sample**. More input events do not create an unbounded backlog. Specify serialization and overflow behavior; unsupported excess is rejected/diagnosed, not executed later as a burst. Consume each ID once in restorable state and distinguish consumed/received from accepted/executed.

Use framework tick-stamped inputs and redundancy. A buffered command has a defined original simulation tick/expiry. If a command is repeated for delivery, its original identity/payload/expiry must remain attached; do not continually refresh it into a new legal action. Reject too-old/future/stale commands under bounded application rules. Client timestamps are intent metadata subject to server validation, never authority over charge duration or the rewind cap.

Missing samples do not consume action counters or synthesize charge release. Continuous channel/charge liveness expires after at most 6 missing ticks, with specified tick quantization. A real neutral/focus-loss sample clears holds as defined. No movement, ability, spawn or damage RPC is added as an alternate client authority path.

### State ownership

Retain one player prediction/input adapter. Prefer composing typed `AbilityState` and `CombatantState` into its restorable player state and delegating to plain simulation modules. Keep movement snapshots/accessors compatible with existing probes, or migrate all call sites deliberately. Do not duplicate health or cooldown authority in SyncVars.

State must contain accepted activation/cast IDs, actor lifetime, phase/timers, costs/cooldowns, charge/channel state, bounded buffered commands, relevant targets, health/mana/shield/statuses, and external movement. State across projectile/area lifetimes holds source actor lifetime, immutable skill ID/version, activation ID, lifetime/pulse counters and per-target hit history where needed.

No hidden mutable timers in plain MonoBehaviour fields, coroutines, Animator events, render frame count or wall-clock callbacks. Query scratch is bounded and rebuilt for each simulation pass. Work surviving ticks belongs in restorable state. Deep-copy/dispose owned variable buffers correctly.

Activation identity should include match/session and actor lifetime plus accepted cast sequence. Victim deduplication also includes target lifetime and applicable hit/pulse index. Replaying a cast can recompute state without applying a permanent external side effect twice. No loot/backend persistence is implemented in this checkpoint.

See the [security model](https://purrnet.dev/docs/client-side-prediction/security) for framework authority responsibilities. Our command, catalogue, budget and eligibility checks remain application work.

## 5. Simulation ordering: prove this before building the catalogue

Current callbacks are driven by PurrDiction, with replay/history behavior. Inspect the installed implementation rather than assuming a desired world phase exists. Use the documented [execution flow](https://purrnet.dev/docs/client-side-prediction/flow) as an orientation, then prove the selected callback mapping with traces/tests.

Required logical order:

```mermaid
flowchart TD
    A[Validate and consume commands] --> B[Advance phases and defensive state]
    B --> C[Compute movement constraints]
    C --> D[Advance every actor's movement]
    D --> E[Advance projectiles and placed areas]
    E --> F[Gather ordered candidate hits]
    F --> G[Resolve a stable damage/effect batch]
    G --> H[Record authoritative state and debug traces]
```

Proposed mapping: the player adapter prepares ability/movement state in its simulation callback; a single combat-world coordinator processes projectile/area steps and queries after actor movement, using the framework's suitable late simulation phase. There must be no second automatic projectile `Simulate` writer also advancing those projectiles.

**Blocking engineering gate C02:** prove that motor/pose, projectile and cross-actor state mutations in that phase are captured/restored correctly and that a spawn/delete/replay advances each object exactly once. If that mapping fails, revise it here before implementing the skill set. Do not mask it with ordinary `FixedUpdate`, an extra physics simulation call, incidental component order, or a runtime-only damage RPC.

Capture an attacker's `lagCompensationTick` inside that attacker's valid simulation context when preparing a historical ray request; retain that captured value for the same tick's coordinated query. Do not read another identity's contextual property later and assume it describes the attacker. Test this path against the installed query/tick mapping.

Within the damage batch, use stable contact distance/time and IDs for ties, not Unity query order or GameObject instance IDs. Shield available for the damage phase absorbs ordered hits; both actors alive at the defined batch boundary can complete same-tick lethal trades. Hit-caused slow/stun/knockback constrains the next movement tick. Record this deliberate one-tick boundary in tests and the manual.

## 6. Collision and hit-query design

### Geometry and filtering

- Add a fixed **Hurtbox** capsule child outside `Graphics`, initially matching height 2/radius 0.4/center-up-one, linked to its actor root/lifetime. Root CharacterController remains the sole locomotion collider.
- Reserve a free layer named `Hurtbox` through Unity Editor APIs; layer 9 was free when inspected, but recheck before changing. Ground support remains Default mask 1. Combat queries include appropriate world blockers and Hurtbox separately and exclude duplicate root Player colliders.
- Hurtboxes are queryable triggers, with explicit query-trigger behavior. They do not enable player body blocking or become stair/ground supports. Add no Rigidbody merely to receive trigger callbacks.
- Resolve actor identity and damage grouping independently of collider count. Separate **blocks this skill** from **can receive damage**. Ineligible/dead actors follow an explicit blocking policy; friendly rules are future catalogue policy, not an accidental layer workaround.
- Raw fixture default: self hurtboxes do not block/damage their caster; living other actors block ray/bolt/channel and can receive effects; static world blocks; dead actors are non-damageable and do not block these skills. Melee/areas use world occlusion checks per victim.

Use one `CombatShape`/query descriptor representation for sphere, capsule, oriented box, ray, and linear casts. It carries world pose, dimensions, direction/distance, mask/trigger policy and any discrete sample basis. Query code and debug rendering consume that same data.

Melee Box Strike locks orientation for its active phase. Query the initial overlap and the translated box sweep between simulated anchors, with per-cast target deduplication. Do not draw a curved sword arc that the algorithm never tested. Future rotating arcs need their own sampled/swept algorithm and representation.

Ground Box is a finite upright volume at an authoritatively validated surface point. World occlusion from its defined origin to each victim's legal contact point prevents damage through walls/floors. Aim projection, cast acceptance and the actual effect volume are separate records.

### Projectile choice

Implement a small **project-owned swept-sphere projectile kernel** through the predicted hierarchy. This lets the raw bolt share exact query tracing, caster filtering, static-world impacts, deterministic hit order and explicit lifetime handling with the other skills. No package-cache edits or full general-purpose physics engine.

Reason: inspected `PredictedProjectile3D` uses a single cast hit, a 16-entry overlap buffer, and predicted-ID-dependent callbacks; our ordinary static wall can stop a solid shot without giving the impact event required for its gameplay cleanup. Adapting it is possible, but does not remove the need for a verified impact/filter/query layer. Keep this decision documented and compare against the built-in if a demonstrably smaller correct implementation appears.

Spawn through registered `hierarchy.Create`, delete through `hierarchy.Delete`, carry stable source/activation IDs, and test replay/resurrection initialization. Before travel, check initial overlaps with self excluded. Use ordered non-alloc sweep candidates; terminate at the first eligible blocking contact and record sphere-center travel distance separately from surface contact point. No client-controlled prefab/damage/lifetime. Pooling remains off initially.

### Historical instant ray

Register the fixed actor hurtboxes with `ColliderRollback`; test scene registration, spawn/despawn, ownership and history warm-up. Use captured prediction ticks with `predictionManager.lagCompensation`, not ordinary PurrNet `rollbackTick` or an extra RTT subtraction.

The ray uses historical target geometry within 0.15 s, current static world blockers, and effect eligibility at the explicitly defined damage-batch state. It is **not** full historical shield/stun/health rewind. Therefore the initial live shield pool can absorb a late-arriving historical geometric hit; no historical parry/dodge guarantee is made. Do not offer invulnerability frames in this raw set.

If requested historical target state is unavailable, return a visible `HistoryUnavailable` rejection/result for that activation rather than silently treating a different-time live target as the historical answer. Confirm whether the package's nearest-sample fallback satisfies our history policy; if not, validate available bounds explicitly before querying. Preserve static blockers and diagnostics even when no target qualifies.

The [lag-compensation guide](https://purrnet.dev/docs/client-side-prediction/lag-compensation) documents the query model and attacker/defender tradeoff. Collider history is not historical gameplay-state history.

## 7. Accurate combat geometry display: mandatory, not polish

The requested representation means **the display is driven by actual query inputs/results at identified ticks**. Diagnostic drawing must work in the Game view and the Development standalone client, without depending on the Scene-view Gizmos toggle.

### Display modes

| Mode | What it shows |
| --- | --- |
| Aim/placement preview | Requested aim ray or ground point/volume, explicitly labelled `PREVIEW`; never represented as a server-approved hit. |
| Local prediction | Actual local query descriptor, phase, activation ID, tick and predicted result. |
| Server result | Server-recorded query descriptor/contact/result, authoritative simulation tick and actor/activation IDs. A delayed server record is labelled with its age. |
| Comparison | Both sources, aligned by activation/query ordinal, with mismatches highlighted and reasons visible. |
| Recorded-query inspection | Freeze only the diagnostic record selection, then inspect previous/next retained records while networking/simulation continue. Missing/dropped records are reported. |

Provisional controls: F1 toggles combat geometry, F2 cycles source mode, F3 freezes/resumes diagnostic selection, F4 selects the next retained query while frozen. Display a compact legend. These controls must never pause the authoritative world, change cooldowns, teleport, reset health or inject a gameplay action.

### Required representation

1. Hurtbox endpoints/radius or box pose/extents from the actual collision root/state, not the smoothed mesh. Distinguish current and historical samples.
2. Ray origin/direction/range and the actual clipped travel/hit distance.
3. Sphere/capsule/box overlaps and linear swept volumes, including initial overlap and every discrete subdivision the actual algorithm used.
4. Placed volume during its scheduled delay, active query tick and expiration; channel pulse geometry/pulse count and charge readiness.
5. Closest blocker, contact point/normal, target actor/hurtbox identity, accepted/rejected effect and reason.
6. Any broad-phase bounds separately labelled as broad phase; the display must not imply every broad-phase candidate received a hit.
7. For historical queries, the target hurtbox sample actually queried and its sample tick, plus current position as a separate optional reference. A current target outline is not historical evidence.

Suggested source colors: neutral gray hurtboxes, yellow preview, cyan prediction, magenta server trace, orange world blocker, green accepted contact, red rejected contact. Include text/source labels so meaning does not depend only on color. Draw world-space dimensions honestly; optional depth-visible outlines may aid inspection but do not imply line of sight through walls.

Do not create colliders for diagnostic meshes, alter collision layers to make them visible, use VFX as hit detection, or keep a separately hand-tuned debug radius. Curved wireframes have finite tessellation and PhysX has numerical tolerances; accuracy here means identical query parameters/sample times plus measured renderer tolerances, not infinite-precision pixels.

### Trace contract and transport

`CombatTraceRecord` should include source, session/actor lifetime, activation ID, query ordinal, skill/phase, simulation tick, historical query/sample tick if applicable, full shape descriptor, accepted contact/blocker data, hit/effect result, and rejection/overflow/drop reason. Record final verified server work once; replay must not multiply diagnostics or alter gameplay.

Local replay records may be replaced by their latest prediction for the same key. Authoritative records are identified explicitly; never relabel a client's reconstructed verified query as the actual server's recorded query. Tests must show that the two sources can intentionally disagree and remain distinguishable.

Use bounded local trace rings and a **Development/Editor-only, server-to-client diagnostic feed**. It may use an isolated ordinary-network bridge on the lab/world object, with appropriate admitted observers, not an RPC on every projectile or a new gameplay command endpoint. Strip the feed and drawing/trace capture from ordinary release builds. Generate bounded server evidence files in smoke tests. Diagnostics disabled must avoid their history/drawing cost.

Negotiate diagnostic capability independently of gameplay compatibility and keep the admission wire schema consistent across build modes. The server sends trace payloads only to explicitly opted-in, supported diagnostic observers; a normal release client must never receive an unregistered debug-only payload. Client capability claims grant no gameplay permission and cannot enable a feed compiled out or disabled on the server. Test Development/release interoperability, and use matching ordinary release server/client artifacts for the release gameplay gate.

Server trace batches are size/rate limited and contain no client-supplied authoritative records. If a requested historic sample cannot be read through the available package API, record equivalent fixed-hurtbox historical geometry in a verified project-owned history path and prove it matches the hit query. Do not fake exactness with the current pose. Prototype this before finishing historical-ray diagnostics.

Test: query/render descriptor equality, world transforms/endpoints/extents, traced contact correspondence, history-tick correspondence, source labeling, record deduplication, capped buffers, release exclusion, headless operation and Game-view visibility. Screenshots help inspect legibility; they are not sufficient proof of collision accuracy.

## 8. Movement, life and effect integration

### Preserve one collision-root writer

`CapsuleSimulation.Step` currently computes motion from input and overwrites reported `velocity` from actual displacement. Introduce explicit restorable movement constraints/external motion consumed by that same kernel. Adding to reported velocity, tweening the root or applying Rigidbody force is not a valid knockback implementation.

The absence/default of combat constraints must mean unrestricted original movement; a zero-initialized new field must not accidentally immobilize the existing motor/test fixture. Prove this neutral path before testing restricted phases.

Initial full-charge knockback: horizontal speed impulse up to 6 units/s, decay 18 units/s², capped aggregate external speed 6. Combine/limit according to a stable rule; sweeps still stop at world collision, gravity/ceilings/kill-plane still apply. It is not a vertical launch or force-based prop interaction. Test into walls, across ramps/crests and at map edges.

Slow uses a minimum speed multiplier of 0.5 while active; repeated applications refresh to the later legal expiration, not multiply toward zero. Stun blocks new casts and commanded movement/jump/dash for its explicit ticks; it does not freeze gravity or already travelling independent projectiles. Stun/movement locks cancel applicable active casts under one transition path.

### Life, recovery and cleanup

- Dead actors cannot initiate movement/skills and are non-damageable. Keep their owned pawn/camera binding until its normal lifecycle transition.
- Respawn after 120 ticks through an authoritative predicted transition at the recorded valid spawn. Increment a restorable actor lifetime counter, restore health/mana, and clear shield/status/temporary cast/external motion.
- Preserve consumed request histories and already-started cooldowns across death respawn; ignore old-life commands/target references. Reset input binding using the new lifetime so a held key cannot accidentally launch a fresh cast.
- Existing fall recovery is not a free heal/resource/cooldown reset. Cancel in-progress charge/channel/windup, clear forced motion, preserve health/mana/cooldown/request history, and reset the view only through verified recovery.
- Already launched bolts and placed areas persist to their bounded lifetime after caster death, with the original source lifetime for attribution. On owner disconnect remove its remaining transient combat objects; actor deletion/cleanup must not leave pending damage or stale subscriptions.
- Dummies use the same health/hurtbox/effect contract and predictable reset/respawn policy; their movement is scripted simulation state, not an untracked transform animation.

Trade/resource/respawn behavior needs tests before claiming lifecycle correctness. No runtime debug reset/teleport/cooldown-clear endpoint is introduced for convenience.

## 9. Limits and optimization contract

Initial limits are explicit engineering defaults to validate and fingerprint, not measured capacity results:

| Limit | Initial ceiling / behavior |
| --- | --- |
| Connections | Existing 8 maximum; baseline integration with 2 clients, later full configured load exercise. |
| Input commands | At most 4 captured commands/sample; at most 1 new skill start/actor/tick; strict expiry/sequence bounds. |
| Active combat instances | At most 8 bolts and 4 placed areas per actor; world ceilings 64 bolts / 32 areas. Reject a start before cost/spawn if admission limits would be exceeded. |
| Hit candidates | Scratch starts at 64, one bounded retry up to 256; canonical dedup/order. On unresolved saturation stop the affected attack safely with no arbitrary partial damage, report the reason, and fail the acceptance scenario. |
| Area victims | At most 16 distinct legal actor lifetimes in the raw lab; reaching the configured effect limit uses an explicit deterministic policy, not Unity query order. |
| Active statuses | Fixed shield/slow/stun/external-motion fields first; no unbounded general buff list. |
| Traces | Bounded ring/batch budgets fixed during C06; propose 256 retained records/client with oldest-first eviction and visible drop count. Rate-limit the separate feed and measure its byte cost. |

Set an explicit total query/work budget per tick, including per-victim occlusion and retries, after counting the fixture algorithms in C04. Record that number in the contract before completion. Prevent a saturated query from skipping a wall and letting a bolt continue through it. Bound lifetime and cleanup work as well as spawn count.

No per-frame gameplay RPCs, scene-wide searches for every hit, LINQ/allocating collections in tick kernels, or full history copies merely for drawing. Cache actor/hurtbox resolution; preserve stable references across reuse/despawn. Profile simulation/replay/packing separately from debug tracing/drawing, and record hardware/configuration.

Performance sign-off requires measured total server tick time, allocations/history retention, bandwidth and correction behavior under the selected actor/effect load. Keep the earlier proposed p99 8 ms server-work target as a planning target only; do not claim the old idle motor microbenchmark establishes combat performance.

## 10. File and component map

Names are intended responsibilities. Keep modules small; consolidate only when it improves state/order clarity. All asset/settings authoring must use Unity Editor APIs, preserve GUIDs, and occur in the original project with Play Mode stopped.

| File / location | Planned change |
| --- | --- |
| `Assets/Game/Runtime/ControllerContract.cs` | Release/protocol/content migration at implementation time; composed combat/catalogue/geometry/limits fingerprint. Protocol 3 is the proposed next incompatible schema revision. |
| `CapsuleMotor.cs`, `CapsuleInputReader.cs` | Coordinated player input/state and typed module calls; preserve/migrate Snapshot/Local/test contracts deliberately. |
| `CapsuleSimulation.cs` | Optional explicit constraints/external motion while keeping old unrestricted movement behavior and collision path. |
| `Runtime/Combat/CombatContract.cs`, `AbilityDefinition.cs`, `AbilityCatalogue.cs` | Stable definitions, validation, immutable runtime values, masks and budgets. |
| `Runtime/Combat/CombatInput.cs`, `AbilitySimulation.cs` | Frozen commands, hold/release/liveness, activation/phase/cooldown/resource rules and state. |
| `Runtime/Combat/CombatantState.cs`, `CombatEffects.cs`, `Hurtbox.cs` | Life/resource/status/lifetime data, effect math and actor hit resolution. |
| `Runtime/Combat/CombatShape.cs`, `CombatQueries.cs` | Shared descriptor, live/historical querying, blockers, ordering/deduplication/overflow and trace emission. |
| `Runtime/Combat/CombatWorld.cs` | Proven cross-actor simulation phase, transient instance stepping, batched effects and cleanup. |
| `Runtime/Combat/CombatProjectile.cs`, `CombatArea.cs` | Registered predicted instance state and project-owned projectile/area kernels; no automatic second stepping loop. |
| `Runtime/Combat/CombatDummy.cs` | Deterministic moving/static targets with the common actor contract. |
| `Runtime/Debug/CombatTrace.cs`, `CombatDebugView.cs`, `CombatDebugFeed.cs` | Development-only descriptors/rings, Game-view drawing/inspection, bounded authoritative feed and source labels. |
| `SessionOverlay.cs`, `CapsulePawnView.cs` | Minimal raw health/mana/status/ability/trace diagnostics and verified life/recovery cleanup; no animation work. |
| `Assets/Game/Config/Combat/`, `Assets/Game/Prefabs/Combat/` | Authored fixture definitions/catalogue and registered bolt/area/dummy prefabs/metas. |
| `PlayerCapsule.prefab`, `ControllerLab.unity`, predicted registry, TagManager/settings | Add hurtboxes/ability catalogue/world coordinator/debug bridge and separate raw target fixture group. Preserve original ramp/spawn fixtures and support masks. |
| `Editor/CombatLabAuthoring.cs`, `CombatContractValidator.cs` | Guarded additive migration, actual catalogue/scene/prefab validation and build gating. |
| `Editor/ControllerContractValidator.cs`, `CapsuleMotorChecks.cs` | Update legitimate player component schema; preserve detection of unsupported movement geometry/settings. |
| `Editor/CombatChecks.cs`, `NetworkCombatProbe.cs`, `AgentTools/` | Typed mechanics/replay/mutation checks and server-backed real-input/lifecycle/trace probes. |
| `ControllerBuild.cs`, `CapsuleSmokeAgent.cs`, `Scripts/CI/` | Both test suites, combat process roles/assertions, manifest identities and release exclusion. Remove hardcoded previous-release paths/labels from runners. |
| README, Validation, Security, Releases, new manual/changelog | Exact controls, meanings, evidence, limitations and file/function changes for V0.2.0.2 after implementation. |

Extend source provenance to cover the CI scripts and relevant new assets/settings rather than implying the existing partial `SourceDigest` already covers everything. Record the hash algorithm's scope/version. Changing a catalogue, collision dimension, ordering rule or budget must be visible in compatibility/build identity.

## 11. Work packages and dependencies

All tasks below start **planned**. Update statuses in place with evidence as work happens. `Verified` requires actual fresh results, artifact identity and stated scope; a compiled script alone is not verification.

| ID | Work package | Depends on | Completion evidence |
| --- | --- | --- | --- |
| C01 | Reconfirm baseline/pending changes; freeze controls, fixture values, limits and collision representation contract | — | Baseline record; preserved 103-check result; finalized provisional-value tables and no runtime changes yet hidden in docs. |
| C02 | Prove input/state/history/phase integration with one test actor and one external effect | C01 | Restore/replay and callback-order traces; pose/state matching; no double-step; demonstrated cross-actor capture and captured attacker's history tick. |
| C03 | Build catalogue/contracts, minimum saved world/player/target wiring, and actual configuration validator | C02 | Stable IDs/hash; minimum registered integration fixture usable by following tasks; mutation cases reject bad dimensions, timing, refs, layers, unsafe limits and registry omissions. |
| C04 | Build shared shapes/queries, actor hurtbox resolver and budget/overflow rules | C03 | Shape/contact/ordering/self-filter/occlusion tests; fixed total work limit entered in contract; no source-dependent query/draw dimension drift. |
| C05 | Commands, activation phases, resources/cooldowns, buffer and hold expiry | C03 | Frozen-payload, wrap/replay/expiry, simultaneous input, stale-hold, illegal-cost/state and abuse checks. |
| C06 | Debug descriptors, Game-view rendering, bounded server trace transport and inspection | C02, C04 | Same-data drawing assertions; separate prediction/server records; history-sample accuracy; headless and stripping checks. Prototype before building all skills. |
| C07 | Actor health/shield/status batch and stable hit deduplication | C02, C04, C05 | Shared resolver/replay tests, shield order/trades, target lifetime and no private stale hit cache. |
| C08 | Box Strike and Bolt through complete input → query → effect → trace path | C04–C07 | Static/moving target and wall cases on host, clone and server; one effect per defined hit; no stuck bolts or callback dependence on static IDs. |
| C09 | Ground Box, Channel, Charged Bolt and Shield fixture definitions | C08 | Timing/pulse/liveness/charge/cost/refresh cases; functional raw skill controls and accurate active/swept volume display. |
| C10 | Instant ray historical geometry and explicit eligibility policy | C06–C08 | Cap/no-history/cover tests, correct attacker tick mapping, historical target display and independent server record. |
| C11 | Movement restrictions/slow/stun/knockback/dash/jump integration | C07–C10 | Preserved movement cases plus collision/ground/ceiling/forced-motion/cancellation boundaries and next-tick effect semantics. |
| C12 | Death/respawn/recovery/owner disconnect/target deletion cleanup | C08–C11 | Actor lifetime isolation; cooldown/request preservation; no orphan instances/subscriptions; reconnect/fresh pawn correct. |
| C13 | Finish raw lab fixture layout, metadata and manual usability | C06–C12 | Complete the minimum earlier wiring into an organized fixture group; both Editors can test every included skill; collision view works with Gizmos off; all original movement fixtures still valid. |
| C14 | Consolidated regression/adversarial suite and objective network probes | C03–C13 | Fresh nonempty TXT/JUnit plus named authoritative probe traces/results; failure/cleanup gates themselves verified. |
| C15 | Separate-workspace builds, standalone combat integration, load/impairment measurements | C14 | Matching server/two clients, rejection/lifecycle tests, measured impairment, ordinary-release exclusion and reproducible artifact identity. |
| C16 | Final code/config/doc review, actual changelog/manual and checkpoint publication | C15 | Reviewed pending diff, evidence ledger, `changelogV0.2.0.2.md`, `User-ManualV0.2.0.2.md`, assigned UVCS changeset recorded only after success. |

Implementation waves: C01–C03 foundation; C04–C07 collision/commands/effects/debugger; C08 first complete attack path; C09–C12 remaining raw mechanics; C13–C16 authoring, qualification and checkpoint. Inspect/debug one bolt and one melee hit before adding more delivery combinations.

C02 can use disposable integration fixtures to prove the framework mapping. C03 establishes the minimum persisted player/world/catalogue/target setup and each skill task registers its needed prefab through Editor APIs. C13 is completion of the manual course and usability, not a prerequisite that delays all earlier network tests. C08/C09 exercise core delivery/effects first; C11 completes and qualifies all movement restrictions/forced-motion behavior before any release gate can pass.

Task evidence template:

```text
Task/status:
Changed code/assets:
Decision/deviation:
Verification command/procedure:
Expected versus measured result:
Evidence path, UTC, source/config/artifact identity:
Remaining scope limits:
```

Do not ask the user to approve a hypothetical implementation halfway through routine authorized work. If a product decision becomes genuinely blocking, present the concrete alternatives and continue independent tasks. This request currently authorizes writing the plan first; implementation starts with the user's subsequent instruction.

## 12. Acceptance matrix

Test cases below are requirements to implement, not already passing results. Count final cases only after execution. Keep custom batch/JUnit reporting honest; do not claim these are attributed Test Runner tests unless that integration is actually added.

| ID | Required case / assertion |
| --- | --- |
| T01 | Existing 103 movement checks remain meaningful and pass, including slopes/crests, thin walls, ceilings, missing input and counter wrap. Any changed assumption is explicitly reviewed. |
| T02 | Input payload is frozen per command; multiple edges, malformed fields, illegal slots, wrap/stale/duplicate/future/expired commands and bounded excess cannot cause wrong-aim casts or delayed bursts. |
| T03 | One accepted activation pays/starts exactly once; replay/rejection/interrupt does not grant a free cast, double-spend or unintended cooldown refund. |
| T04 | Box Strike start overlap and translated sweep match shapes; targets with multiple hurtboxes take exactly the configured one-hit damage; walls/height filter correctly. |
| T05 | Bolt initial overlap, self filtering, thin-wall contact, actual radius, maximum distance/life and source attribution work at different render rates and during reconciliation. |
| T06 | Ground Box placement/release validation, 12+30-tick timing, finite height, obstruction and exact per-target detonation count; caster death persistence follows the contract. |
| T07 | Channel first/last/pulse timing, resource exhaustion, target switch/occlusion, real release, focus loss and ≥2.4 s outage cannot produce extra pulses after allowed expiry. |
| T08 | Charge duration is server-derived/capped; early/stale release cancels, legitimate release uses the captured release aim policy, maximum hold cancels, full charge knockback admitted once. Freeze release payload just like press payload. |
| T09 | Shield cap/expiration/refresh and same-tick damage order; slow/stun refresh, next-movement-tick boundary and channel/cast interruption; simultaneous lethal trades deterministic. |
| T10 | Forced motion into wall/ceiling/ramp/crest/edge uses the motor; no duplicate root writer, support changes, stair assistance or free recovery heal. |
| T11 | Historical ray uses proper prediction tick space/cap; no-history and stale target lifetimes fail as specified; current shield policy applies; blockers and historical target samples shown correctly. |
| T12 | Target death/deletion, late join, disconnect/rejoin, fresh ownership, actor lifetime change and respawn do not reuse stale commands/effects or leave orphan transient objects. |
| T13 | Restoring full player/pose/projectile/area/effect state and replaying identical input reproduces the defined result within recorded tolerances. Test cross-actor writes and deletion/resurrection. |
| T14 | Query descriptors and rendered primitives share dimensions, endpoints, transforms, tick and source; no collider/physics side effect from diagnostic drawing. Boundary contacts use documented PhysX tolerances. |
| T15 | Server trace intentionally differs from a local prediction in a controlled case; UI/evidence preserves both identities/results, shows delayed history honestly and deduplicates replay records. |
| T16 | Debugger works in Game view/Development standalone with Scene Gizmos off; freeze/step affects only record selection; buffer overflow/drop is visible. |
| T17 | Query saturation and maximum legal object/effect counts follow safe bounded policy; illegal spawn/cast floods cannot create unbounded loops/queues/query cost. |
| T18 | Protocol/catalogue/geometry/budget mismatch denied with exact typed reasons and no player/pawn promotion; ordinary release has no smoke injector/debug command/feed path. |
| T19 | Real ParrelSync mouse/keyboard actions pass through ordinary owner input; server counts/damage/pulses and settled state agree. Focus-interrupted runs remain failed diagnostics, not accepted passes. |
| T20 | Dedicated Windows server + two independent clients execute all included attack families against static/moving targets and each other, disconnect/rejoin and late join during a live bolt/area. Unexpected runtime errors fail. |
| T21 | Fresh reports, setup failures, throwing failure gate, scene/fixture cleanup, settings/focus/transport restoration and process cleanup are verified. Stale previous reports cannot pass CI. |
| T22 | Debug-off/on server tick work, replay/corrections, history/GC, active instances and traffic are measured on named hardware. Legal sustained load, churn and effects produce no unbounded retained growth. |

Suggested impairment qualification: baseline plus measured 50/100/200 ms RTT profiles, jitter and 1/3/5% loss, short total outages, a stalled/slow peer alongside a healthy one, and repeated joins/leaves. State supported combinations/durations and failures precisely. Target at least 10 minutes for each selected sustained profile; define an explicit soak/load duration before C15. An unchanged final position alone does not establish acceptable responsiveness or fairness.

Record timing/count thresholds per skill, not just screenshots: accepted requests, damage before/after shield, pulse count, cancellation tick, effect expirations, alive/lifetime transitions, live/historical query tick, correction magnitude/frequency, object counts and trace drops. Compare stationary settled peer pose within the established 0.05-unit integration tolerance; moving predicted heads need time-aligned comparison, not comparison to an older unlabelled server pose.

## 13. Build, documentation and publication gates

1. Version constants, bundle version, protocol/content/catalogue identity and manifests agree. Old V0.2.0.1 artifacts remain distinguishable and are not overwritten as evidence for this version.
2. Actual scene/prefab/catalogue validation passes; no test silently fixes a broken setting. Release build preflight covers inappropriate persistent smoke/debug symbols.
3. Fresh original and separate-workspace regression reports pass; failure/cleanup gates are proven.
4. Matching Windows Mono dedicated-server and client artifacts pass standalone combat and admission/lifecycle integration. Explicitly state if other platforms/backends remain unqualified.
5. Normal release client and server artifacts are built and their assemblies checked for absence of smoke injection, debug feed/trace drawing and inappropriate development input endpoints. Execute that release pair for a basic real-input attack/movement/lifecycle pass; assembly inspection alone does not establish release gameplay. Development-server/release-client diagnostic-capability behavior is also checked without sending unsupported trace payloads.
6. Server headless operation does not require a camera, Game view, keyboard/mouse device or debug renderer. Missing diagnostic display cannot change gameplay.
7. Reviewed evidence includes raw data, manifests and named measurements. `Build`/`TestResults` are ignored by UVCS, so define an explicit retained artifact copy/archive for the checkpoint rather than assuming a source check-in saves them.
8. Update README, security/validation/releases, `User-ManualV0.2.0.2.md` and a factual `changelogV0.2.0.2.md`. Document provisional controls/values, source labels, exact test scope, unresolved product decisions and later skill families.
9. Review the complete pending source/assets/metas/settings/docs diff. Publish the coherent checkpoint through the existing UVCS workflow only when its required gates are met and publication is within the user's authorized scope. Record the actual assigned changeset; do not preassign changeset 7 in the plan.

Public-production security, deployment/identity, larger capacity, additional platforms, fog/stealth, persistence and competitive fairness remain visible in the roadmap. Completion means a tested raw local combat foundation within the declared scope, not a public-service security sign-off.

## 14. Current execution record

| Item | Current status |
| --- | --- |
| Planning document and verified version choice | Written; V0.2.0.2 follows published V0.2.0.1 / changeset 6. |
| User's latest scope | Raw working combat; no animation/polished visuals; accurate combat geometry representation required. |
| Product defaults | Provisional lab controls/values/policies recorded above; final PvE/PvP design remains open. |
| C01–C16 implementation | Raw checkpoint implemented; final execution/coverage record below supersedes the initial planning statuses. |
| New combat tests/builds/performance results | Final original/separate-workspace103 movement +101 combat pass;14 geometry/trace pass; final standalone/lifecycle/load/release evidence named in the qualification record. |
| Runtime/scene/prefab/package changes | Raw combat source and Unity-authored fixtures added; no package upgrade. |
| New release publication | UVCS history and actual publication receipt identify the changeset containing this checkpoint. A local planning/status document alone is not publication evidence. |

Maintain this section and the task table during implementation so future work can resume from evidence instead of recreating the design or treating planned capabilities as existing features.

## 15. Implementation notes and evidence in progress

- C01: fresh baseline 103/103 preserved in `TestResults/CombatV0.2.0.2/Baseline/`.
- C02: two full-prediction scene fixtures maintained equal simulation/late/cross-write counters on server and clone. Injected +1000 client errors corrected; exact record in `TestResults/CombatV0.2.0.2/phase-gate.txt`. Temporary scene objects were removed. Actual actor/pose/projectile/effect replay integration remains a separate required gate.
- State decision: use a fixed 16-entry value hit ledger, rather than an owned variable collection, so snapshots and views cannot alias a mutable pooled hit list. Payload/history cost must still be measured.
- C03–C09/C14 partial: raw catalogue/assets/validators and typed kernels compile; 103/103 movement and 65/65 initial combat checks pass. Reports: `TestResults/motor-checks.*` and `combat-checks.*`.
- Initial host probes through actual Input System mouse/keyboard and normal owner upload passed Bolt (15), Ray (15), Ground Box (25), Channel (6 pulses/18), Charge (27 actual damage against 27 remaining HP), and Box Strike (20). Named server-evidence reports are in `TestResults/NetworkProbes/`. These are host cases; they do not replace independent remote-client tests.
- Game-view capture `TestResults/CombatV0.2.0.2/raw-combat-expanded.png` confirms runtime wireframes and preview exist with ordinary Game-view rendering. Shape equality, historical/server feed, bounded capture and release stripping still require verification.
- Historical diagnostic convention: record the native returned sampled hurtbox pose plus the requested prediction/collider query ticks. Label interpolation/nearest sampling according to package behavior; do not claim unexposed source-snapshot indices are known.

The notes above are historical implementation progress. Use the final record below and the qualification document for current status and precise scope.

## 16. Final checkpoint execution — 2026-11-07

The raw V0.2.0.2 implementation and declared local qualification are complete. [Qualification](../../../Combat-QualificationV0.2.0.2.md), [retained evidence](../../../Evidence/V0.2.0.2/README.md), [changelog](changelog.md) and [manual](UserManual.md) are the final record. UVCS history establishes actual publication and assigned number.

| Packages | Result / evidence |
| --- | --- |
| C01–C03 | Baseline retained; native phase/cross-write correction proved; catalogue, fixed geometry/history/policies and actual scene/prefab validation implemented. |
| C04–C07 | Shared finite queries/drawing, frozen bounded delivery, idempotent replay, resources/statuses, deterministic effect batch and visible bounded diagnostics implemented; regression/mutation and geometry/trace reports pass. |
| C08–C11 | Seven raw skills; ordinary ParrelSync and independent clients; moving-target Q/E stun/slow and corrected ray history; preserved103 movement cases plus forced-motion/status cases. |
| C12 | State/pose corruption, native Bolt/Area deletion/restoration, source lifetime, death/respawn, disconnect/rejoin, third-client late join and source cleanup passed. |
| C13 | Unity-authored six-target lab, registered transients, fixed hurtboxes and runtime Game-view wireframes; original movement fixtures retained. |
| C14 | Final original/separate-workspace103+101 custom checks and14 external geometry/trace checks; actual input, outage, disagreement, freshness/failure/cleanup evidence retained. |
| C15 | Four matching artifacts; final seven-skill, rejection/lifecycle, short impairment, three600-second and eight-client120-second runs pass; ordinary release and mixed capability inspected/reviewed. |
| C16 | Source/config/assets reviewed against cs6; actual manual/changelog and explicit evidence archive prepared for the coherent checkpoint. Publication is established by the actual UVCS result. |

| Acceptance group | Executed coverage and practical limits |
| --- | --- |
| T01 | All103 existing movement checks pass in both workspaces. |
| T02–T03 | Frozen aim/sequence/life/expiry/wrap/duplicate/cost/buffer/cancel checks; real impaired delivery exposed/fixed lost presses; per-skill server exactly-once assertions pass. |
| T04–T11 | Typed mechanics/shape/cover/height/saturation/status/forced-motion/history checks, static-target seven-skill input, moving-target Ray/Ground Box, and off-ray fresh-actor churn. This does not certify every attack/geometry combination. |
| T12–T13 | Owner/target/pose correction; native projectile/area corruption and immediate deletion restore original IDs/state; life/cooldown/request preservation; disconnect/fresh rejoin; live-transient late join/death/respawn/deletion. Lifecycle fixture duration was extended explicitly for process startup. |
| T14–T16 | Fourteen shape/mesh/trace checks; Game-view capture; independent server feed/history source labels; controlled prediction/server disagreement; replay identity and visible bounded drops. Feed is sampled, not a complete audit log. |
| T17 | Query/work/effect failure bounds, capacity reservations/validator checks, eight clients/fourteen actors under sustained legal input. Observed18 active bolts maximum; full64-bolt/32-area simultaneous saturation is not a claimed load qualification. |
| T18–T19 | Exact built-player compatibility denials; final release excludes injector/trace/feed/runtime CLI; normal ParrelSync input and ≥2.4s outage. Failed focus attempts remain failures. |
| T20–T21 | Independent server/two principal clients all seven skills; actual player Bolt hits/death/respawn during capacity; moving-target Q/E; late-join lifecycle fixture; fresh throwing gates, cleanup and retained failed attempts. This is not exhaustive cross-actor/replay permutation coverage. |
| T22 | Three600-second off/on/impaired profiles; eight-client120-second exercise; named hardware/RTT/memory/CPU/traffic/instance/drop metrics. Shared-PC hitch maxima and diagnostic sampling loss remain visible. |

Final source digest: b3564bb7c0354db5dd26b7d413dc6a73acac7372087f67f53feafdc919df878b. Final configuration: e4709333242fdddc33ec92d549788ede4437cb81ae3a365214d37f0994d70cb1. Last rebuild changed only CI principal admission ordering; it did not relax gameplay placement rules. Earlier notes/counts/digests are historical, not final artifact identities.

Implementation decisions: create transients inside each instigator's native simulation context, then query/apply effects in the world late pass; use original command-time ray history within the total0.15s cap; validate only the actual historical ray contact rather than rejecting because of unrelated new actors. Public auth/deployment/hostile transport, final PvE/PvP rules, WAN feel/fairness, other platforms and exclusive-machine hitch/performance work remain future production scope. Successful ordinary release capture used D3D11; DX12 stability is not claimed.
