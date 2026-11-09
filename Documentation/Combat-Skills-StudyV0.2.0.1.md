# Combat, action skills, attacks, and spells: decision study

Date: 2026-11-06. Baseline: V0.2.0.1 / published gameplay changeset 6. **Status: research and proposed design; combat has not been implemented or tested.** This document does not assign the next release number.

Online research stays within `https://purrnet.dev/docs`, as requested for this project. Installed PurrNet/PurrDiction source and our current controller were also inspected. Statements labelled **Observed** describe available code/configuration; **Proposed** describes our recommended implementation. This is a stack-specific engineering recommendation, not an independent survey proving a universal industry standard.

## 1. Recommendation in one minute

Build a **data-driven, server-authoritative ability system integrated with the existing predicted player simulation**. Predict the owner's activation, local resource/cooldown UI, animation, and appropriate projectile motion. The server validates the request, resolves legal hits/effects, and corrects predictions.

Use shared activation, targeting, timing, cost, interruption, and effect rules. Give different attack families the collision/timing method that fits them. An instant beam, a slow fireball, and a poison pool need different hit-resolution policies.

The initial implementation should prove a small representative set: **melee swing, travelling bolt, instant ray, ground-targeted delayed area, held channel, and the existing dash integrated with ability restrictions**. Charge can be a bolt variant. Add a self-shield to exercise effect expiration if it fits the first scope. After those work under remote-client prediction and adverse networking, extend the catalogue.

Responsiveness has two distinct meanings:

- **Immediate response:** input acknowledgment, reticle, cast pose, anticipation audio, local cooldown/resource preview, predicted movement/projectile. These can begin without a network round trip.
- **Confirmed consequence:** authoritative damage, shield consumption, stun, death, rewards. These require the server's result; latency cannot be eliminated by architecture.

Make feedback immediate while keeping predicted and confirmed outcomes distinguishable. Do not promise an instantly confirmed kill under arbitrary latency.

## 2. Architecture alternatives

| Approach | Responsiveness | Authority/accuracy | Fit here |
| --- | --- | --- | --- |
| Client announces a hit/damage result | Immediate client feedback | Unsafe when the server trusts the claim | Reject as authoritative gameplay design. |
| Server executes every action after an RPC; client waits for all feedback | Simple to reason about initially | Server can validate, but local feedback depends on network delivery | Suitable for some menus/persistent transactions; poor baseline for this action controller. |
| Local visual anticipation plus ordinary server execution | Responsive cast visuals | Legal consequences remain server-controlled; visual projectile and real projectile need explicit matching | Useful selective fallback for hard-to-predict features. |
| Shared predicted ability simulation with server verification | Immediate owner prediction and replay | Strong fit when state, physics and side effects are correctly handled | **Recommended foundation**, using PurrDiction already installed. |
| Predict every actor/interaction on every client | Can improve close interaction prediction | Larger CPU/history/input/AI complexity; unknown opponent intent still causes correction | Evaluate for interactions that need it, rather than selecting globally by default. |

The [security model](https://purrnet.dev/docs/client-side-prediction/security) places validation and authoritative results on the server. Prediction policy affects a client's timeline, not permission to dictate results.

## 3. Separate the ability definition, execution, effect, and presentation

**Proposed:** four layers with explicit ownership of data.

| Layer | Contains | Does not decide |
| --- | --- | --- |
| Immutable `AbilityDefinition` / catalogue | Stable ability ID, targeting/delivery type, ranges/shapes, timing, resource/cooldown policy, interruption/cancel rules, effect specifications, presentation references | Mutable cooldowns, current targets, active casts, or authoritative client-supplied overrides |
| Predicted execution state | Activation ID, phase/timers, locked/evolving aim according to the skill, consumed requests, resource/cooldown state, charge/channel/combo progress, pending buffered command | External persistence or sound playback |
| Hit/effect simulation | Collision queries, eligibility, damage/healing/shields/status changes, per-target hit history, projectile/area lifetimes, movement constraints | Untrusted target lists/damage values from the client |
| View/presentation | Animation, particles, audio, reticles, UI, camera response, predicted/confirmed feedback | Cast permission, gameplay collision, actual damage or movement authority |

Use ScriptableObjects for editable definitions if useful, then validate/compile a stable runtime catalogue. Keep definitions immutable during a match. Runtime balance/profile changes require a versioned authoritative transition; modifying a client asset is not a valid way to change server rules.

Reference skills by stable IDs, not array order or Unity instance IDs. Include ability definitions and relevant gameplay collision/timing content in an expanded compatibility fingerprint. The current movement fingerprint and manually maintained content label do not automatically cover a new ability catalogue.

Use a compact set of typed delivery/effect handlers: melee volume, ray, projectile, area, channel; damage, heal, shield, status, displacement, spawn. Add unusual mechanics with dedicated code when they require it. Avoid starting with a giant visual scripting graph, an unbounded reflection-driven effect system, or one independent `Update`/coroutine per skill.

PurrDiction has an installed [predicted state machine](https://purrnet.dev/docs/client-side-prediction/predicted-state-machine). It is an available option for complex modes/stances. A small phase enum and typed state is sufficient for the first ability slice; using the component is not itself evidence of production quality.

## 4. A single cast from input to result

```mermaid
flowchart TD
    A[Key or mouse intent] --> B[Bounded command with frozen payload]
    B --> C[Shared predicted ability simulation]
    C --> D[Owner sees immediate cast feedback]
    C --> E[Server validates and simulates]
    E --> F[Authoritative hit and effect state]
    F --> G[Verified frame and reconciliation]
    G --> H[Confirm or correct local presentation]
```

**Proposed lifecycle:** ready → optional windup/charging → active/release/channel → recovery → ready. Cooldown is a separate resource constraint with an explicitly defined start point. Interruption, cancellation, and death are explicit transitions.

At acceptance the server checks: owner, available loadout slot/ability, living/usable actor, resource, cooldown/charges, current phase, crowd-control restrictions, legal target/aim, range, line of sight, map/surface restrictions, and configured rate/object/query limits. Recheck the conditions that can change at release or at each channel pulse.

Every skill must define:

- When cost is reserved/paid, when cooldown starts, and whether interruption refunds anything.
- Whether aim locks at press, at release, or tracks during a channel.
- Whether movement/turning/jumping/dash are allowed or reduced in each phase.
- Whether and when another skill can cancel it; animation completion is not the authority.
- What happens if the target dies, disappears, becomes hidden/ineligible, or leaves range.
- Whether the skill persists after caster death/disconnect, and how ownership is retained for damage attribution.

Start with a brief configurable input buffer, such as **80–120 ms**, and tune it through playtests. This is a proposed feel range, not a measured result or universal standard. Buffer only eligible command types, expire them, define replacement/priority, and never let a rejected command fire unexpectedly seconds later.

### Input command integrity

Our existing action counters are a useful baseline, but combat needs **a request ID bound to the payload captured for that request**. If a press stores only a counter and reads the current cursor/selected skill later, loss or buffering can fire the wrong skill toward a later aim point.

Proposed command data: action sequence, equipped slot/known ability identifier, trigger mode, captured aim direction/point or stable target ID, and bounded modifier flags. Use the framework's tick-stamped input path. Keep continuous aim/held-channel intent separate from the frozen press payload. If multiple presses between ticks must survive, use a small bounded command batch/latch with defined expiry; do not infer an unbounded burst from a counter advance.

The server derives origins, skill parameters, elapsed charge, cooldown, damage, resource costs, random outcomes, and hit lists. The client supplies intent, not those results. Sanitize finite values, enum/slot bounds, magnitude, valid references, and legal world bounds before expensive queries.

**Missing input must not create presses/releases.** A held autoattack is allowed to repeat only at server-controlled cadence. Channels use a bounded input-liveness grace and stop when it expires. Charging should cancel safely on stale input unless the skill explicitly defines server-timed auto-release; a lost packet is not evidence of a deliberate charged release. Focus loss must not leave a beam running indefinitely.

The [input handling](https://purrnet.dev/docs/client-side-prediction/input-handling) API supports frame-edge capture and per-tick collection. Our command identity/expiry design is additional application logic; package examples are not a complete security contract.

## 5. Recommended handling by attack family

All rows below are **proposals**, not completed features. The common server validation and lifecycle rules apply to every row.

| Family / examples | Simulation and hit resolution | Local response and important rules |
| --- | --- | --- |
| Melee: slash, cone, thrust, combo | Authored 3D volumes or swept capsules/boxes during tick-driven active windows; angle/range/height/occlusion checks; deduplicate by target lifetime for the defined swing/pulse | Predict swing/anticipation immediately. Damage follows server results. Define combo queue/cancel windows and whether multiple targets/trades are allowed. |
| Instant: hitscan, lightning ray | Server-derived origin and bounded aim; nearest legal blocker/target query; consider bounded historical collider queries for remote target presentation delay | Predict muzzle flash/ray immediately; distinguish speculative contact from confirmed hit. A ray should not pass through a wall because the target query ignored blockers. |
| Travelling: arrow, fireball, orb | Predicted registered projectile with swept collision, lifetime/range, caster/team filtering, and stable activation attribution | Owner sees it immediately. Resolve contact at travel/contact time. Do not continuously rewind targets to the original firing view for the whole flight. |
| Ballistic/lobbed: grenade, meteor | Predicted launch state and gravity/path, collision and fuse/impact policy; detonation becomes an area effect | Render arc/landing preview locally. Server validates launch/reachable placement; synchronize explosion timing and blocked paths. |
| Piercing, bouncing, ricochet | Ordered sweep hits, stable tie-breaks, bounded hit/bounce count and repeat-hit policy; use custom queries if the simple built-in projectile cannot express it | Match visible path to collision radius. Prevent multiple collider hits from multiplying damage to one actor. |
| Homing, chain, returning/boomerang | Stable target IDs, legal target acquisition, bounded retargeting/turn rate/chain distance/hops, visited-target state | Prediction may be incomplete for hidden/server-selected targets. Confirm selection and correct path cleanly; do not let a client supply the chain victim list. |
| Ground-targeted delayed area | Validated 3D surface point, cast range/visibility, telegraph, authoritative detonation tick, overlap plus height/occlusion rules | Reticle/telegraph responds immediately. At detonation evaluate actors at the agreed detonation time, allowing advertised dodges. |
| Persistent area/aura/trap | Registered predicted instance or caster-owned persistent state; bounded lifetime and tick cadence; apply at most the specified pulses per target | Visible state survives late join/reconciliation. Enter/exit bookkeeping must survive deletion; don't depend on visual particles for collision. |
| Beam/channel/flamethrower | Tick-driven aiming/pulses, resource drain and interruption; collision/occlusion each relevant pulse; bounded input liveness | Predict beam/pose locally. Do not multiply damage by render frame rate or leave it active on lost release. Beam visuals can update per frame while damage uses simulation ticks. |
| Charge/hold/release | Start/hold/release in predicted state; server computes duration/power cap; cancellation/stale-input policy | Predict charge meter/anticipation, then normal delivery type on legal release. Client-reported held seconds are not trusted. |
| Self buff, heal, shield, cleanse | Effect state with explicit duration/stack/refresh/consumption rules and legal recipients; server resolves effectiveness | Predict own cast/UI where reversible. Never create permanent health/resource authority from a presentation callback. |
| Dodge, dash attack, leap, blink | Ability modifies the single movement simulation; capsule sweep/path/landing validation; invulnerability and movement are separate explicit rules | Predict own motion. Keep existing dash behavior until a deliberate rule change is approved. Teleport recovery/interpolation handling is required. |
| Knockback, pull, root, stun, slow | State-driven displacement/constraints integrated into the motor; immunity/diminishing-return/priority rules if required | Opponent-caused effects can arrive with correction. Do not rely on Rigidbody forces or a visual position tween for this CharacterController. |
| Block, parry, reflect, counter | Defined active ticks, facing/arc and effect precedence; reflection changes ownership/attribution using server rules | Predict stance/pose. Choose how historical hit queries interact with defense timing; collider rewind alone does not solve it. |
| Summons, turrets, minions | Server-authoritative predicted hierarchy objects with bounded count/lifetime and AI/targeting cadence | Predict the summon cast/placement. ServerRelay may suit server-driven AI; full AI prediction needs inputs/state and visibility assumptions to support it. |
| Interaction, revive, placement | Target eligibility, range/visibility, progress/interruption and placement collision checks; commit persistent consequences server-side | Predict interaction progress; confirm rewards, inventory changes, and irreversible outcomes through an explicit commit path. |

These families compose: a charged homing fireball can explode into a damage-over-time pool. Composition reuses lifecycle/delivery/effects; it does not require a unique networking protocol for each combination.

## 6. Lag compensation and fairness: the decision that matters most for PvP

**Observed:** the installed package provides `lagCompensationTick` and `predictionManager.lagCompensation` ray/cast/overlap wrappers backed by PurrNet collider history. Targets need appropriate `ColliderRollback` registration. Our scene currently has a **0.15 s maximum**, with forwarding other players' view offsets disabled. No combat target setup or hit validation has been tested.

Proposed starting policy:

| Attack | Initial time policy |
| --- | --- |
| Instant ray / fast instant target check | Evaluate bounded historical geometry matching the attacker's presented view, subject to blocker/target rules. |
| Melee | Begin with live simulation queries and forgiving authored volumes; measure moving-target misses. Evaluate limited rewind only if needed for the chosen PvP feel. |
| Travelling projectile | Contact-time simulation; no repeated firing-time rewind. Any historical catch-up at spawn is a separate, bounded feature with its own dodge/fairness tests. |
| Telegraph explosion / persistent hazard | Resolve at its simulation detonation/pulse time. Do not defeat a successful telegraphed dodge by checking where the victim was at initial cast. |
| Defense / invulnerability | Specify which action/effect instant governs eligibility. Store the required gameplay history if historical defense checks are selected. |

The framework's [lag-compensation guide](https://purrnet.dev/docs/client-side-prediction/lag-compensation) explains the attacker-view tradeoff and differentiates prediction tick queries from ordinary PurrNet `rollbackTick`. Use its predicted API inside simulation; do not subtract RTT again or mix tick spaces.

The defender can be hit after appearing to reach cover when attacker-favoring history is allowed. A cap bounds that tradeoff; it cannot remove it. The client's presentation offset is still a client report, clamped by the server, not trusted evidence of exactly what a human saw. Keep 0.15 s as a candidate for experiments, not a balance decision already approved for combat.

**Critical local finding:** `Collider3DState` stores position, rotation, local scale and collider enabled state. It does not store health, team, block/parry state, invulnerability, or arbitrary shape-property changes such as capsule height. Collider rewind is not whole-character-state rewind. An historical hurtbox query cannot by itself establish whether an earlier shield/parry/dodge was active. Prefer fixed simple combat hurtbox dimensions initially and explicitly test any changing shapes.

Use collision masks that include relevant blockers and damageable actors. The inspected rollback query code combines live unregistered scene collision with historical registered colliders. Moving doors/shields need an intentional history policy; a current door combined with a past target is a design choice, not automatically historically accurate cover.

If history is unavailable/insufficient, define a safe result/fallback and expose a diagnostic. Do not silently make all geometry hittable or extend the allowed time arbitrarily. Replicated offset forwarding can improve other clients' shot replay consistency; it does not strengthen server authority, and its traffic cost should be measured before enabling it.

## 7. Hitboxes, targeting, camera aim, and slopes

**Proposed:** separate movement collision, damageable hurtboxes, and cosmetic geometry. Begin with simple capsule/sphere hurtboxes attached to the collision root, outside the smoothed `Graphics` subtree. Use distinct layers/masks; keep the motor's world support mask unchanged. Player body blocking can remain off while combat queries still hit their hurtboxes.

Use actor/root lifetime identity to group multiple hurtboxes. A head/body overlap should not unintentionally count as two victims. Add per-body-part damage only when the design requires and tests it.

Keep **can block a trace/projectile** separate from **can receive damage**. Friendly actors, invulnerable actors, shields and walls can have different blocking rules even when they cannot be damaged by that skill. Simply filtering an ineligible victim out of damage must not accidentally let a projectile pass through an intended blocker.

For WASD top-down play, a strong starting option is **mouse aim with a world-space reticle and optional self/targeted/ground modes per skill**. The client raycasts from its camera to choose an intended surface/target; the server receives bounded intent and reconstructs legal world interaction. It does not trust the camera ray as proof of line of sight.

Validate the launch origin from the authoritative actor/skill socket; cast from the actual muzzle/hand gameplay origin to handle nearby walls. Camera aim can select a point the muzzle cannot reach. Resolve origin overlap, self filtering, zero-length aim, out-of-range points, and stale/deleted target IDs explicitly.

Our ramps, jumping, and different floor heights make a flat XZ-only hit test insufficient for a physically 3D game. Decide whether skills are:

- **Height-aware 3D:** volumetric paths/ranges can pass above/below actors; grounded reticles follow actual surfaces.
- **Simplified 2.5D:** intentionally generous vertical bands keep top-down targeting forgiving, with explicit floor/height/occlusion rules.

Recommended initial compromise: real 3D collision and surface targeting, simple forgiving hurtboxes/volumes, clear height limits and occlusion. Jumping should not implicitly grant invulnerability; that must be an explicit ability rule. Test firing uphill/downhill, over ledges, beneath ceilings, and between different levels. Avoid an infinite vertical area cylinder that hits through floors by accident.

## 8. Prediction scope, damage, effects, and ordering

**Observed:** the player motor and pose use `PredictedIfOwned`, so remote actors follow verified timelines on clients. This is appropriate for current non-blocking locomotion. Reading a relayed remote target during local prediction can disagree with the server's current target pose; legal server results remain final.

**Proposed:** keep immediate owner activation prediction. Treat remote health/hit results as authoritative replicated state, with optional clearly reversible local previews. Measure close-contact interactions before expanding `FullPrediction` to interacting actors. Full prediction does not give a client knowledge of future opponent input or hidden AI decisions. `SoftCorrection` is unsuitable as the correctness model for hit-critical state. See [prediction policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies).

Use an explicit simulation order, rather than relying on incidental component order:

1. Prepare and validate owner commands against the agreed start-of-tick state.
2. Advance ability phases and derive movement restrictions/requests.
3. Advance movement and projectile/area simulation.
4. Gather and order candidate hits at the defined contact/pulse phase.
5. Resolve effects in stable order; apply the chosen simultaneous-hit/trade rules.
6. Publish state for rendering/verification; handle irreversible server commits separately.

These phases must be mapped deliberately onto the installed framework callbacks, potentially using a central coordinator and late simulation phase. They are a design target, not an existing execution guarantee. Test that each module advances exactly once per simulated tick and that history captures cross-identity writes correctly.

Queries can return candidates in an unsuitable order. Sort/tie-break using distance/time of contact and stable IDs. Distinguish simultaneous damage/trades from sequential shield absorption and interrupts. A stun applied after movement may constrain the next movement tick; a same-tick interrupt priority requires an explicit earlier phase. Decide and test rather than allowing GameObject creation order to choose winners.

Gameplay state must be restored and updated on relevant replay passes. Hit deduplication belongs in restorable state, keyed by activation, target lifetime and relevant hit/pulse index. A private non-restored `HashSet` of already-hit victims can break replay. Transient query/command scratch can be rebuilt each pass; pending work that survives ticks belongs in state.

Damage/healing/status math should be a typed shared resolver with legal caps and defined modifier order. Start with simple bounded health/resource values. Define shields, resistances, stack/refresh, damage-over-time cadence, invulnerability and death once; do not reinvent them per skill.

Use stable predicted references for actors, projectiles and areas. The [multi-identity guide](https://purrnet.dev/docs/client-side-prediction/multi-identity-interactions) supports resolving IDs and changing other identities during simulation, and recommends consolidating order-sensitive logic. Our proposed phases and damage policy are application design beyond that API.

For rewards/persistence, use an authoritative idempotent commit ledger with a stable execution key, such as session + actor lifetime + accepted activation sequence + effect ordinal + target lifetime/pulse where relevant. A replayable damage calculation is different from exactly-once external persistence. Do not put rewards or gameplay damage in a presentation event listener.

## 9. Animation, effects, sound, and responsiveness

**Proposed:** simulation phases drive presentation. The Animator displays the cast phase and normalized progress. The server should not need a rendered Animator bone, animation event, particle collision, or `Time.time` coroutine to decide when damage occurs. If melee needs a weapon sweep, author/sample a gameplay path tied to simulation phase independently of visual bone evaluation.

Keep authoritative movement in the motor. Root motion can be cosmetic, or its movement curve can be authored as a predictable motor request. Letting visual animation write the collision root creates a competing movement authority.

Use `PredictedEvent`/view callbacks for one-shot presentation, and state-driven visuals for sustained beams, casts, shields and areas. Predicted events filter local occurrences; they are not a reliable RPC transcript and cannot undo a sound already played for a misprediction. Short-lived objects can disappear before some peers have enough state to reconstruct an event; design important visible state accordingly.

**Observed:** installed `PredictedEvent.cs` includes `Auto`, `View`, delivery-history reset, and tick/invocation-order suppression. Some online text labels these newer behaviors as dev-branch features. The installed source confirms availability here, but lifecycle behavior still needs tests before relying on it. The server path invokes normally, so the event is not an exactly-once backend transaction mechanism.

Suggested feedback policy:

| Moment | Feedback |
| --- | --- |
| Input/target preview | Immediate reticle, target highlight and button response. |
| Predicted legal cast | Immediate anticipation pose, swing/muzzle sound, own resource/cooldown preview. |
| Predicted projectile/contact | Show the projectile and modest reversible contact feedback if useful. |
| Server-confirmed outcome | Confirm hit marker/damage number, strong target reaction, shield break or kill indication. |
| Rejected/mispredicted cast | Reconcile resource/cooldown, fade/cancel speculative visuals, show an appropriate reason when relevant. |

Keep hitstop and camera shake local to presentation. Globally changing `Time.timeScale` to make a hit feel heavy would disturb multiplayer timing; a gameplay freeze/stun is explicit simulation state. Render trails/beam shapes smoothly per frame while their collision/pulses remain tick-driven.

Proposed responsiveness metrics: input-to-local-feedback distribution, cast/impact confirmation delay, correction magnitude/frequency, duplicate/missed visual occurrences, and visual/collision alignment. At 60 Hz the next simulation opportunity is normally within a tick; rendering, scheduling and presentation buffering still add delay. Establish measurements rather than promising zero latency.

The official [views guide](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation) describes the simulation/view separation and late view ordering. Our feedback/animation policies are design recommendations for this game.

## 10. Installed projectile: useful building block, specific limits

**Observed from `PredictedProjectile3D.cs`:** spherical swept movement, optional gravity/bounce/trigger behavior, `PredictedTransform`, and modern predicted collision/trigger callbacks are available. The [component guide](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-projectile-3d) describes the supported role; full Rigidbody interactions need a different component/design.

Important source findings for this project:

- The travel query is a single `Physics.SphereCast` hit per step, not an ordered all-hit piercing solver.
- Its additional overlap scratch buffer has 16 entries. Dense trigger scenes require saturation tests; this is not an arbitrary-density guarantee.
- Predicted event registration requires the other collider to resolve to a predicted component ID. Our ordinary static floor/wall meshes have no such identity. A solid projectile can physically stop/bounce there without producing the gameplay callback needed to despawn/explode. Trigger projectiles have different pass-through behavior.
- It does not provide our game's damage, owner/team ignore policy, spell lifetime/range, per-target hit limits, homing/chain state, or area effects.
- Initialization during replay/resurrected spawns has a specific skip guard. The installed shooter example checks `shouldSkipReplaySpawnInitialization`; repeated subscriptions/initial impulses need proper lifetime handling.

**Proposed selection:** try the built-in for a simple bolt, with a verified impact/lifetime adapter and explicit collision filtering. For piercing, multiple ordered contacts, specialized world impacts, or crowded interactions, compare a project-owned cast-based projectile kernel using the same prediction/hierarchy contracts. Do not edit `Library/PackageCache` as the implementation path. Choose after the bolt prototype proves static-wall and actor impact behavior.

Projectiles should be created/deleted through [predicted hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy) during simulation, with registered prefabs and stable IDs. Avoid an ordinary `NetworkIdentity` on every shot unless a concrete ordinary-network feature needs it; it adds bookkeeping and does not make collision more authoritative. Pooling should be introduced with reuse/replay tests, rather than assumed safe automatically.

## 11. Security, randomness, visibility, and performance rules

**Proposed application checks:**

- Bound casts, projectiles, chains, area targets, active effects, lifetime, query count and recursion per actor/world. Never loop a client-reported count into unlimited spawns or damage.
- Validate target lifetime/existence, team/friendly-fire policy, visibility/eligibility, range and occlusion. Knowing an ID does not authorize attacking through a wall or acquiring an invisible target.
- Revalidate client-selected placement using authoritative map data. Restrict blink destinations and spawnable prefabs to the equipped skill catalogue.
- Distinguish receipt/consumption from legal activation. Reject duplicate/stale commands, impossible slot IDs, invalid floats, illegal state transitions, forged charge durations and attempts to cast another actor's skill.
- Apply costs/cooldowns exactly once per accepted activation in predicted state; define every refund/interrupt path. Reconnect, recovery, ownership changes, and pooling must not reset exploit-sensitive history accidentally.
- Keep the local-development authenticator/public-hosting limitations visible. A combat subsystem does not finish public authentication or protect a modified player-host.

**Randomness:** the installed `PredictedRandom` can reproduce a state-held stream; the scene currently does not enable the world random built-in. Use a per-actor/per-cast restorable stream when prediction needs random spread, with a server-approved seed/state and stable advancement. A global random stream can diverge when clients simulate different sets of actors. Do not accept arbitrary client seeds/results.

Reproducible public randomness is predictable to a modified client. If advance knowledge of a critical hit/loot roll would be exploitable, keep the unrevealed outcome server-side and replicate its authoritative result when due. Start deterministic damage if random criticals are not yet a product requirement. Prediction-friendly randomness is not cryptographic secrecy.

**Visibility:** all actors currently receive the lab. If stealth/fog/hidden traps become requirements, restrict transmitted object/state information and validate targeting on the server. Hiding a renderer does not hide network data. [Predicted visibility](https://purrnet.dev/docs/client-side-prediction/predicted-visibility) is available for spawned roots, with ownership/acquisition rules and separate behavior for scene objects. It needs a game-specific visibility/reveal policy and tests.

**Performance:** no per-render-frame damage RPC, unbounded effect lists, or scene-wide search for every hit. Cache resolvers, use narrow masks and bounded query buffers, handle overflow explicitly, deduplicate/sort deterministically, and keep state compact. Spill/overflow policy must be observable, not silently choose arbitrary victims. Tick persistent effects at their defined cadence, not necessarily all at 60 queries per second. Restrict callbacks to those actually needed.

Disposable state collections need correct duplication/disposal; inspect [disposable collections](https://purrnet.dev/docs/client-side-prediction/disposable-collections). Small local scratch is not the same as owned history data. Use profiling to budget bytes, state-copy/replay cost, casts, active actors and allocation. [Bandwidth Profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler) is available; tool availability does not mean the budget has been met.

## 12. Proposed project changes, if you choose this direction

These names describe responsibilities; they are not files already added to gameplay.

| Component / change | Responsibility |
| --- | --- |
| `AbilityDefinition`, `AbilityCatalogue`, editor validator | Immutable, stable, versioned skill definitions with legal limits and presentation references. |
| Player input extension / `CombatInputReader` | Capture aim/press/hold/release and frozen command payloads; suppress UI/focus conflicts; supply one coordinated owner-input path. |
| `AbilitySimulation` and restorable ability state | Validate, buffer, advance phases, spend resources/charges, apply cooldown/cancel/interruption rules. |
| Player simulation coordinator | Order ability restrictions, movement, casts, hit collection and effects explicitly. Retain the existing typed capsule kernel as a reusable module. |
| `CombatantState` / effect resolver | Health/resource/shield/status rules, stable actor lifetime, damage attribution and death/cleanup policy. |
| `CombatQuery` / hurtbox setup | Target/root resolution, shapes, filters, blockers, stable hit ordering, deduplication, history policy and overflow handling. |
| Projectile / area simulation | Predicted spawn state, movement/contact, bounded lifetime/pulses, and integration with shared effects. |
| Motor extension | Movement restrictions, forced displacement and validated mobility integrated into the existing collision path. |
| `AbilityView` / animation bridge | Predicted/confirmed presentation and persistent visual state, including clean rejection/recovery. |
| Regression and standalone combat probes | Objective server/client checks and hostile-input cases, alongside the existing controller suite. |
| Compatibility/build tooling | New input/state/catalogue contract revisions, registered prefabs, actual configuration validation and matching artifacts. |

**Critical observed motor detail:** `CapsuleSimulation.Step` derives ordinary movement from input and writes `state.velocity` from actual displacement afterward. Adding knockback to `MoveState.velocity` alone will not drive the capsule. Implement a dedicated restorable external-motion/constraint path consumed by the movement kernel, with wall/ground/decay/priority rules. Keep one collision-root writer.

Separate components are fine when ordering/data ownership remain explicit. The first implementation should not add a second independently sampled ability input stream, a separate movement coroutine, or `SyncVar` cooldowns competing with predicted state. The [best-practices guide](https://purrnet.dev/docs/client-side-prediction/best-practices) identifies the package equivalents for input/state, hierarchy, transforms and animation; the exact module layout above is our proposal.

## 13. Validation required before calling the ability foundation ready

Existing 103 movement checks do not validate any combat feature. Keep them passing and add meaningful tests for the new behavior.

| Area | Required evidence |
| --- | --- |
| Commands | Frozen aim/slot payload, multiple edges between render frames/ticks, wrap/stale/duplicate/missing input, held repeat cadence, lost release, focus/UI suppression and bounded backlog. |
| Admission and resources | Illegal slot/state/target rejected; cost/cooldown/charge/refund consistent across prediction/replay; spam cannot exceed configured cast/object limits. |
| Melee | Moving targets, one/multiple hurtboxes, active-window boundaries, combo/cancel timing, simultaneous trades, wall/height rules, low/high frame rates. |
| Rays and history | Historical versus live target cases, cap boundaries, no/insufficient history, cover changes, self-hit, forged offsets, defense timing and no wrong tick-space conversion. |
| Projectiles | Thin walls, spawn overlap, shooter/team filtering, fast travel, crowded triggers, multiple contacts, lifetime, bounce/pierce, replay initialization, deletion/pooled reuse if enabled. |
| Areas/channels | Correct detonation/pulse count, enter/exit/deleted target, stale channel stop, charge cancel, caster death/disconnect persistence policy, no tick/render-rate damage multiplier. |
| Damage/effects | Per-target dedup restored on replay, stable ordering, shield/defense precedence, status expiration/refresh/stack caps, death once, healing/death boundary and attacker attribution. |
| Movement | Casting on ramps/in air, dash cancel/locks, knockback wall/ceiling/ground behavior, blink destination rejection, recovery while effects/cooldowns remain active. |
| Presentation | Immediate local response; no duplicate VFX/audio across replay; cancel/fade corrections; valid late join; hit/death confirmation consistent with authoritative outcomes. |
| Lifecycle | Join mid-cast/projectile/area, disconnect/rejoin, ownership transfer, target deletion, actor lifetime IDs, no stale subscriptions or wrong-owner input. |
| Independent processes | Dedicated server + two clients executing attacks against moving actors; server-observed activation/damage/pulse counts and matching settled state. |
| Abuse/load | Malformed values, unknown IDs, target/through-wall spoofing, spam limits, dense candidate buffers, maximum concurrent legal effects, memory/history growth and bandwidth. |

Proposed network profiles: start at baseline, then approximately **50/100/200 ms RTT**, controlled jitter and **1/3/5% packet loss**, plus short total outages. These are test candidates to define a supported envelope, not claims that every skill remains equally fair at 200 ms. Measure input-to-feedback, authoritative hit correctness, correction distributions, server tick time, replay cost, memory and traffic. Test a slow peer alongside a healthy peer.

Use Development artifacts where built-in impairment is enabled and verify it actually occurs. Ordinary release builds can omit transport simulation. A final release test should use a controlled real impaired path or appropriately qualified instrumentation, not assume an Editor checkbox applies.

No cloud deployment is needed for the first slice. Local independent processes and controlled simulation can establish the basic contract; later real Internet playtests validate the selected operational/network envelope.

## 14. Decisions for you

| Question | Proposed starting choice | Alternatives / consequence |
| --- | --- | --- |
| PvE, PvP, or both? | Build authority compatible with both; qualify a small PvE-style test target first if you have no competitive design yet. | PvP makes defense timing, hit fairness, information visibility and opponent prediction urgent design decisions. |
| Aiming? | WASD plus mouse world aim, per-skill self/ground/target modes. | Lock-on, gamepad aim assist, directional-only or auto-targeting change validation and feel. |
| Commitment during attacks? | Configurable per phase; moving instant casts and committed heavy casts can coexist. | Unrestricted cancel makes timing forgiving but can undermine readability/balance; heavy commitment feels deliberate but less responsive. |
| Height model? | Real 3D queries with forgiving simple volumes and explicit vertical bounds. | Simplified 2.5D reduces aiming burden but needs explicit floor/ledge rules. |
| Hit/defense fairness? | Bounded attacker-view rewind for instant rays; live/contact-time melee/projectiles/areas initially. | Defender-favoring rules and historical parry/invulnerability need deliberate tuning/history/tests. |
| Hit feedback? | Immediate cast, conservative predicted contact, strong confirmed damage/death. | Aggressive speculative hit reactions feel instant but cause more visible false-positive corrections. |
| First skills? | Swing, bolt, instant ray, delayed ground area, channel; existing dash as mobility integration; charge variant and shield as scope permits. | Choose actual representative game skills rather than building every family before testing the feel. |

Recommended first implementation order: **target/health and query contract → command/lifecycle/costs → bolt and swing with immediate feedback → areas/channel/ray history → movement restrictions/forced movement → broader skills/AI and load qualification**. Each increment needs independent server/client evidence. Select final abilities and control/commitment choices before implementation; this study does not silently choose the game's combat design for you.

## 15. Source and local evidence ledger

All linked documentation was consulted under PurrNet's documentation site. Some direct fetches initially failed; the projectile/physics pages were successfully reached through the built-in components index. No external combat framework/vendor comparison was used under the current source restriction.

| Official reference | What it establishes |
| --- | --- |
| [Security model](https://purrnet.dev/docs/client-side-prediction/security) | Intent versus authority, gameplay validation, replay side effects and bounded historical queries. |
| [Input handling](https://purrnet.dev/docs/client-side-prediction/input-handling) | Frame capture, final tick input, sanitization and redundancy. |
| [Prediction policies](https://purrnet.dev/docs/client-side-prediction/prediction-policies) | Owner prediction, verified relay, full prediction and soft-correction roles. |
| [Execution flow](https://purrnet.dev/docs/client-side-prediction/flow) | Simulation/physics/late-simulation/verification/view phases. |
| [Lag compensation](https://purrnet.dev/docs/client-side-prediction/lag-compensation) | Attacker-view prediction ticks, queries, caps and timing tradeoffs. |
| [Collider rollback](https://purrnet.dev/docs/systems-and-modules/collider-rollback) | Target collider history registration and ordinary-network distinction. |
| [Multi-identity interactions](https://purrnet.dev/docs/client-side-prediction/multi-identity-interactions) | Stable references, cross-identity state mutation, ordering and predicted presentation events. |
| [Predicted hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy) | Registered predicted creation/deletion and lifecycle/pooling. |
| [Predicted Projectile 3D](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-projectile-3d) | Cast-based spherical projectile role and callbacks. |
| [Predicted physics callbacks](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-physics-callbacks) | Replay-aware collision callbacks on non-Rigidbody predicted objects. |
| [Views/interpolation](https://purrnet.dev/docs/client-side-prediction/views-and-interpolation) | Simulation/presentation separation and view hooks. |
| [Predicted state machine](https://purrnet.dev/docs/client-side-prediction/predicted-state-machine) | Optional modular state nodes and view transitions. |
| [Predicted visibility](https://purrnet.dev/docs/client-side-prediction/predicted-visibility) | Server-controlled visibility for spawned predicted roots. |
| [Disposable collections](https://purrnet.dev/docs/client-side-prediction/disposable-collections) | Owned state buffers, duplication and cleanup. |
| [Best practices](https://purrnet.dev/docs/client-side-prediction/best-practices) | Restorable state, replay-safe work and ordinary/predicted networking boundaries. |
| [Bandwidth profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler) | Traffic inspection and saved measurements. |

Local source evidence, relative to the Unity project:

- `Assets/Game/Runtime/CapsuleMotor.cs`, `CapsuleSimulation.cs`, `CapsuleInputReader.cs`: current input/state and the actual motion/velocity path.
- `Assets/Game/Scenes/ControllerLab.unity`, `Assets/Game/Config/PredictedPrefabs.asset`: current world systems, lag cap/forwarding, registry and pooling scope.
- `Library/PackageCache/dev.purrnet.purrdiction@b7ea1f0920b2/Runtime/Core/PredictedEvent.cs`: installed event modes, suppression, reset and server behavior.
- Same package `Runtime/Core/PredictedLagCompensation.cs`, `PredictionManager.LagCompensation.cs`: installed query wrappers, mapping, offset history/cap helpers and view diagnostics.
- Same package `Runtime/UnityPhysics/PredictedProjectile3D.cs`, `ProjectileState3D.cs`: single sweep, overlap buffer, ID-dependent events, collision behavior and state ownership.
- Same package `Examples/ProjectileShooter.cs`: illustrative spawn/initialization guard, not a finished secure ability implementation.
- Same package `Runtime/StateMachine/PredictedStateMachine.cs`, `Runtime/Random/PredictedRandom.cs`, `Runtime/Core/PredictedRandomSystem.cs`: available state/random building blocks.
- `Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/ColliderRollback/ColliderRollback.cs`: registration, child discovery and default history duration.
- Same package `Runtime/CoreModules/ColliderRollback/Collider3DState.cs`, `RollbackModule.cs`, `RollbackModule3D.cs`: recorded fields, post-tick capture, history and current-plus-historical queries.
- [packages-lock.json](../Packages/packages-lock.json): PurrDiction Git revision `6b12714dc71beb2a87e7b752f17e728019b3610c`; PurrNet `ac449b34c66371911d438db56f8b1bd2a1ecd169` at study time.

Research did not modify runtime scripts, prefabs/scenes, packages, or server deployment. No combat correctness, responsiveness or security tests have passed yet because these systems are still proposals. Existing movement validation remains evidence for the movement checkpoint only.
