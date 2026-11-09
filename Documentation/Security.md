# Authority and security baseline

V0.2.0.6 adds strict rule validation, a thirty-player capacity contract, raw-wire hostile-client tests and bounded test-only ingress/acceptance telemetry. Executed conditions and remaining limits are tracked in [the authority qualification](Authority-QualificationV0.2.0.6.md). These local tools are excluded from ordinary builds; operational public-service telemetry remains separate.

V0.2.0.5 modifier selection is ordinary bounded owner intent. Server sequence/life/original-tick/enum validation precedes selection; a press captures the server's ordered selection, ignoring a client-claimed press modifier. Timers and committed payloads live in predicted state, not UI/coroutines/RPCs. Same-type refresh cannot create parallel DoT schedules; periodic damage uses existing shield/health validation and cannot recursively apply modifiers. Stunned recovery input is consumed/rejected and existing buffers cleared.

Delivery protection uses rollback processed-tick/terminal state and a fixed per-pass hit set keyed by source life, activation, ability, pulse and target life. Deduplication follows completed query staging, so aborted work cannot poison later keys. Legitimate separate casts and Channel pulses remain distinct. Actual framework correction and independent exact damage/accounting matrices complement pure-state replay checks. These guards do not establish hostile-transport/public-authentication/WAN/PvP certification; see Modifier-QualificationV0.2.0.5.md for scope.

Gameplay is server-authoritative from the first implementation. PurrDiction receives owner input and runs the same capsule rules on the server, which supplies verified state. The local predicted copy is a responsiveness mechanism and may be corrected. Ownership does not grant authority over the result.

## Enforced now

- Scene uses a project copy of PurrNet ServerStrict network rules.
- Clients submit move/run intent, jump/dash sequences and a bounded combat input batch (skill/trigger/sequence/lifetime/original tick/frozen aim and held state). They never submit trusted position, velocity, speed, damage, victims, health, mana, shield, cooldown, charge strength, spawn location or elapsed time.
- Camera-relative keys are converted to a planar world-space direction during local input collection. Server simulation and rollback read the recorded direction, never a local camera; the same finite/magnitude validation and authoritative limits apply. Camera orientation is not additional authoritative state or an extra input payload field.
- Reject nonfinite movement components and clamp input magnitude. Validate again in simulation, including default/replayed input paths.
- Walk/run/dash limits, cooldown, dash duration, gravity, fall-speed cap, support, jump eligibility, and collision resolve in the authoritative simulation.
- Each action sequence is consumed once in rollback state before eligibility is evaluated. Repeated exact-tick or extrapolated input cannot retrigger it after landing/cooldown. Rejected dash requests are consumed too. Unsigned wrap is supported; stale sequences and advances above 1024 are rejected. A forward jump admits at most one request, never a burst of inferred presses. This is replay protection, not proof of human input.
- V0.2.0.1 distinguishes actual samples from missing/default input. Missing samples never consume actions, including zero following a consumed `uint.MaxValue`. Continuous fallback intent and age are rollback state; framework missing-input repetition is disabled and ordinary movement expires after a 0.10-second grace period with tick quantization. Active dash/gravity/collision and cooldowns keep their normal rules.
- A ground probe distinguishes proximity from contact using normal separation. Ground actions require actual support; coyote time remains an explicit grace rule. Tangential slope motion preserves commanded surface speed. A separate downward snap is bounded to 0.15 m and requires prior grounding; jumping detaches from it.
- Automatic fall recovery preserves consumed request history and the active dash cooldown. Only a verified recovery transition resets visual interpolation; replay does not call presentation code.
- PredictedPlayerSpawner consumes the predicted membership roster, prevents duplicate player entries, assigns the actual player owner, and removes the capsule on disconnect.
- Only the server's admitted players receive pawns. The built-in UDP transport is limited to thirty connections in this lab.
- `LocalLabAuthenticator` checks the transport peer's loopback IP, application protocol, movement/configuration fingerprint, and content revision before admission. Typed rejection payloads are explicitly registered and tested in built players. These are compatibility checks, not secrets or account proof. PurrNet package mismatch denial is also enabled; its package version is separate from the game version. The stock UDP socket still binds network interfaces: these checks limit admission, not pre-authentication UDP exposure or packet-processing work.
- No custom client-callable RPC directly sets movement outcomes, damage, teleports, spawns or cooldown resets. The native owner-input upload RPC is exposed by PurrDiction and is tested through its real network wrapper; actual sender/ownership and server simulation remain the authority boundary. Editor probes use isolated Input System devices and ordinary owner input. Standalone smoke artifacts explicitly compile test intent production with `CAPSULE_SMOKE_TESTS`; ordinary releases exclude those types. Test intent still uses normal authoritative legality and collision.
- Player collision is disabled consistently on both peers. Ground queries exclude player colliders and visual geometry has no collision.
- Build validation checks actual prefab/scene settings, including scale/orientation, capsule geometry, masks, graphics separation, Character Controller Patch, matching prediction policies, clear spawn points, and explicit local admission. Unsupported configuration fails validation instead of being normalized silently by a test fixture.

## Raw combat controls enforced in V0.2.0.2

The server consumes each command once in rollback state. A four-entry local delivery cache may repeat the same frozen command for at most six ticks; it never refreshes the original tick, aim or identity. Recent delivery repeats are inert, including requests already rejected for cost/cooldown. Wrong lifetimes, stale/future timestamps, unknown IDs, malformed aim and illegal forward sequence advances cannot become casts. Missing held input cancels channel/charge after six missing ticks; focus loss supplies an explicit release/neutral state. A dropped or expired command is not reissued later as a new cast.

Costs, phase transitions, cooldowns, resources, charge duration and effects use server state/ticks. Collider queries reconstruct finite server-owned shapes. Fixed hurtboxes are separate from interpolated graphics; locomotion colliders are excluded from combat. Historical rays resolve the original command tick through native view-offset history and enforce a total 0.15-second rewind cap relative to the current server tick, including any delivery delay. Client metadata cannot extend that cap. History contains geometry, not shield/health rewind; current eligibility and shield apply. Missing history fails closed.

All actor movement and forced motion go through the same capsule kernel. Combat death and fall recovery are distinct: respawn is a scheduled lifetime change; positional recovery preserves health/resources/cooldowns/history and clears the interrupted cast and forced motion. Released transients preserve their source lifetime and are removed when the source actor is deleted.

Instance, candidate, victim, query and damage-batch budgets are explicit contract values. Saturation fails closed, and a failed batch does not retain a paid hit ledger without applying damage. Stable actor/transient order defines simultaneous effects. These limits bound application work after input decode; they do not certify the transport against arbitrary hostile packets.

Optional server diagnostic records are bounded, labelled by session/actor/lifetime/cast/tick/query and sent only to admitted peers advertising diagnostic capability. A client cannot provide an authoritative trace. New sessions clear stale trace/feed state. Diagnostics are observability, not authority. Ordinary release excludes trace/feed/drawing types; no diagnostic credential is treated as account authentication.

## Deliberate limitations

Server-authoritative gameplay does not make a player-hosted server trustworthy. A modified host controls its process. Deploy a dedicated authoritative server when the competitive threat model requires host independence.

This localhost lab does not yet add production account authentication, reconnect-session proof, encryption/relay policies, Internet-facing transport abuse qualification, bot detection, operational rate limiting, production telemetry, or a matchmaking admission service. Do not expose this development session as a finished public service.

Cooldown/action validation prevents requests outside legal game rules; it cannot prove the input came from a human keyboard. Macros and bots are separate problems. Physics results require reconciliation and are not guaranteed bit-identical across platforms.

All admitted players use the same authored clear spawn, with distinct ownership and disabled player body blocking. Dynamic obstacle-aware spawn reservation is needed before a different map or blocking policy can obstruct that location. Static ramp collision is supported; moving platforms, force-based prop pushing, and player body blocking require additional predicted interaction work.

## Optimization baseline and next checks

The motor uses fixed-size value input/state, two bounded support casts per tick plus one after a ground snap, no per-tick movement collections and no per-tick gameplay RPC. Dash and ordinary movement use separate ordered sweeps when a dash ends partway through a tick. Remote pawns use the ownership-based relay policy. Unused 2D physics and predicted random remain disabled. Combat now forwards bounded view offsets for accurate replay of other players' historical rays; collider history is 0.5 seconds with a 0.15-second query cap. Networking is 60 Hz. Sequence IDs, combat state and diagnostics add payload/history cost; actual measurements and their scope belong in the qualification record.

The diagnostic IMGUI overlay caches strings at 10 Hz, still allocates during that refresh, and should be disabled for gameplay allocation measurements. Camera component/lens settings are cached. Editor checks call the same typed simulation directly, without reflection; Editor helpers are not compiled into player builds. A local 10,000-tick idle kernel measurement observed 0 managed bytes on the measured thread and 3.74 microseconds/tick. It excludes networking, prediction history/replay, rendering, and other threads; it is not a server capacity result. Package versions and resolved Git revisions live in Packages/packages-lock.json; updates need a new multiplayer regression pass.

## V0.2.0.3 equipment and training UI

Equipment is predicted server-validated state. Equip shares normal command sequence/life/tick validation; invalid/Shield selections and non-equipped primary activations fail. Switching clears unexecuted old primary requests and cancels held Channel/Charge while preserving recovery/cooldowns/resources and committed attacks. UI handlers queue local intent; they do not write authoritative outcomes or introduce RPCs.

The training policy excludes player-to-player contacts before projectile blocking and again at damage application. This is an explicit training rule, not removal of colliders. Shared spawn preserves unique ownership and world collision. It deliberately prevents PvP qualification. UI gesture/focus/modal capture improves control intent; clients cannot be trusted to run it, so all gameplay legality remains server-side. Protocol4/content controller-training-ui-4/configuration semantics include this version's changes.

Ordinary release retains gameplay UI but omits combat diagnostics, smoke injectors and runtime Pipeline endpoint. Public identity/transport/hosting requirements above remain unchanged. See Training-QualificationV0.2.0.3.md for actual evidence and limits.
## V0.2.0.4 passive defenses and dummy numbers

Player shields are predicted server-controlled state:30 capacity,positive damage resets the5-second delay,then6/s recharge. Shield absorption/health overflow and death/respawn operate through the effect/simulation path. Clients cannot request a shield activation/refill; ID7 is retired/rejected, and its client API/RMB/button/cooldown/tally are removed. Six attack IDs remain. Protocol5/content controller-passive-shield-5/configuration identity protect the state/schema change.

Dark-red dummy numbers read verified cumulative damage in a bounded local label pool. They do not mutate combat, trust local health or use an unbounded/new RPC feed. Trusted damage injection helpers are outside player compilation. Training no-PvP and public-deployment limitations remain. See Shield-QualificationV0.2.0.4.md for actual evidence.
