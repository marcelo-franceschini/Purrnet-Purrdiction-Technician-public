# Proposed validation and diagnostics

Status: none of these Unity tests has been run. This is the acceptance plan. The documentation review validates architecture choices, not controller behavior or performance.

## Test scene and setup

Create a flat lane, ramps at 0/15/30/44/45/46/60 degrees, convex crests, concave transitions, cross-slope lanes, ledges, a low ceiling, a thin wall, corners, and a visual staircase with a continuous ramp collider. Choose the configured slope limit explicitly; 45 is only the initial candidate. Add spawn obstruction cases and a kill plane. Visualize the capsule, probe, chosen normal, support distance, velocity, contact mode, dash time, and cooldown.

Run a host plus a separate client process. Also run a server without a local player plus two clients before sign-off. Use matching versions/content. Exercise render rates below and above tick rate; include 30, 60, and 144 fps and deliberate render hitches.

## Functional matrix

| Case | Expected observable outcome |
| --- | --- |
| Cardinal and diagonal WASD | Same maximum flat speed; no diagonal boost |
| Shift held/released | Steady-state speeds V and 1.30V; no hidden multiplier |
| Ctrl with/without Shift | Same accepted dash speed 2V under proposed interpretation |
| Dash press/hold/spam | One accepted activation per eligible press; no early second dash |
| Cooldown boundary | Reject before 2 s start-to-start; allow on first eligible tick at/after it |
| Dash duration | Free-space burst distance matches partial-tick duration model |
| Dash into wall/corner | No pass-through, unbounded penetration, or uphill wall climb |
| Jump from ground | Single launch and measured apex; no grounding during ascent |
| Jump near edge | Coyote window works once, then expires |
| Press jump before landing | Buffer works inside window, expires outside it |
| Hold Space | No repeated jump on subsequent landing |
| Jump + dash same tick | Agreed priority consistently applied locally/server-side |
| Low ceiling | Upward speed canceled; no sticking to ceiling |
| Walk off ledge | Falling begins without artificial jump or cliff snap |
| Long fall | Terminal limit, safe landing/reset behavior |
| Walkable ramp up/down/sideways | Stable support; surface speed follows defined contract |
| Threshold and steep ramp | Consistent classification; no wall-generated jump permission |
| Crest, seam, foot of ramp | No jitter, arbitrary pop, or large ground pull |
| Ramp-backed staircase | Same behavior as ramp; no contact with visual treads |
| Dash leaves support | Proposed cancel-to-air behavior; no lingering ground snap |
| Idle dash | Deterministic last-direction/initial-forward fallback |
| Two nearby players | No blocking under baseline collision policy; independent ownership |

For speed/height measurements use simulation data and clear geometric tolerances. Proposed initial flat speed tolerance: 1% in steady state without collisions. Cooldown must never accept early; late acceptance allowance is less than one simulation tick for clean input. Propose jump apex within 5 cm of configured height at the chosen tick rate, or deliberately calibrate/document the discrete result. These are initial project gates, not framework promises.

## Network and lifecycle matrix

| Condition | Required result |
| --- | --- |
| Host, first client, later client | One owned capsule per player; camera binds locally |
| 50/100/200 ms RTT | Responsive input, correction converges; capture errors |
| Jitter 0/20/50 ms | No unstable oscillation or timer corruption |
| Loss 0/1/5%, plus burst loss | No repeated dash/jump from extrapolation; quantify missed requests |
| Long pause then recovery | No permanent divergence; report input/correction behavior |
| Late join while someone jumps/dashes | Current authoritative motion/state appears correctly |
| Disconnect/reconnect | Matches selected lifecycle policy, no duplicate pawns |
| Gameplay scene unload/reload | No stale cameras, subscriptions, mappings, or extra managers |
| Intentional correction/teleport | Simulation correct; visual discontinuity reset appropriately |
| Malformed direction or spam | Nonfinite/range checks and action gates enforce limits |
| Spawn point occupied / concurrent joins | Safe allocation or bounded defer/failure |
| Pool reuse if enabled | No old cooldown, facing, ownership, or camera binding |

State whether impairment values are RTT or one-way; do not accidentally double them. Validate automated semantic tests where practical, but use actual multiplayer sessions for topology, physics, and view behavior. Avoid tests that merely copy implementation formulas without checking an external behavior.

## Measurement record

Capture build/revision, OS/editor, tick and render rates, transport, player count, impairment configuration, test duration, speed/apex/dash distance, accepted action ticks, maximum/RMS correction distance, visible jitter notes, CPU tick/replay time, allocation rate, and bandwidth per client. Set final performance and correction budgets after target hardware and player count are known.

The documented Bandwidth Profiler is available at Tools/PurrNet/Analysis/Bandwidth Profiler and supports live inspection and saved captures, including fragmented-message drops. [Bandwidth Profiler](https://purrnet.dev/docs/systems-and-modules/bandwidth-profiler)

Instrument predicted ticks, verified progress, lead, rollback counts, and motor timers only through APIs confirmed in the installed package. Do not claim an unverified profiler window or diagnostics field exists. Keep verbose per-tick logs off during performance captures.

## Sign-off

All mandatory functional/lifecycle tests pass on the chosen versions and targets; remaining feel issues are visible to the user; no runtime claim is based on host-only testing. Attach the actual test results to the implementation change. The package is not considered proven merely because this plan exists.
