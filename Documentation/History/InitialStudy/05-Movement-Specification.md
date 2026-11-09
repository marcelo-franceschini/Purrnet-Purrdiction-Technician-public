# Proposed movement specification

All mechanics below are project design, not a claim that PurrDiction implements this motor. The prediction hook basis is [Input Handling](https://purrnet.dev/docs/client-side-prediction/input-handling); the selected baseline is explained in [networking decision](02-Networking-Decision.md).

## Walk and run

Clamp the 2D input magnitude to at most one. Diagonal input must never produce sqrt(2) times cardinal speed. On flat ground, target speed = V or 1.30V with Shift. Preserve analog magnitude if the eventual input adapter permits it. Store velocity if acceleration is used. Do not change walk speed when choosing a visual turn rate.

On walkable slopes, interpret speed along the surface, not as guaranteed horizontal map speed. The [slope specification](06-Ground-Slopes-Collision.md) gives the projection rule. A different speed definition is a user-facing design change.

## Dash

Eligibility: a press edge, grounded and stable, no active dash, cooldown expired, and a valid movement mode. At acceptance, lock a unit direction and start duration D and cooldown 2 s. The proposed target speed is 2V along the allowed surface. Shift does not multiply it.

Use active portion min(delta, remainingDuration) for the dash segment. If dash expires partway through a tick, apply ordinary movement only for the remaining portion. This avoids a full extra tick of dash distance. Separate segments must preserve collision/contact results and never integrate gravity twice. Start-to-start cooldown is quantized to simulation ticks; at 60 Hz, 2 s is 120 tick intervals.

Without obstacles or other movement, ideal dash distance is 2V * D: with V=5 and D=0.15, 1.5 units. This is a test target, not a guaranteed collision result. Reject held-key repeats and cooldown spam. A rejected request spends nothing; an accepted but blocked dash spends cooldown. No collision bypass, invulnerability, trail, camera shake, or networking RPC is implied.

If the player leaves a ledge during dash, proposed behavior is to end the burst and fall normally, retaining only the configured airborne horizontal cap. If jump is accepted while dashing, cancel dash and launch. Revisit air dash only through an explicit gameplay decision.

## Jump and falling

Use a ballistic initial estimate jumpVelocity = sqrt(2 * gravityMagnitude * jumpHeight), then verify actual apex under discrete integration. With h=1.2 and g=25, this estimate is about 7.75 units/s. Airborne gravity decreases vertical speed each tick; clamp downward speed at the configured terminal limit. Use a consistent integration order at all render rates.

Coyote time allows one jump shortly after walking off support. Jump buffering remembers a press shortly before landing. Consume the buffer and coyote allowance on accepted jump; do not refresh coyote from the launch surface on the next tick while rising. Ground snapping must be suppressed during jump ascent/launch separation.

A ceiling collision cancels upward velocity immediately; gravity resumes falling. Landing cancels downward velocity and updates support. Walking off a ledge transitions to falling without a hidden upward impulse. The capsule does not rotate to lie on slopes.

Use independent limited air steering and preserve vertical velocity when turning or releasing keys. Do not reset the whole velocity vector just because grounded status changes. No double jump or automatic jump on held Space.

## State composition

Use a small contact enum (grounded, rising, falling, sliding) plus dash data and a computed gait (idle, walk, run). Dash cooldown is a timer, not an exclusive locomotion state. This avoids a separate class for every combination. Consider the documented [Predicted State Machine](https://purrnet.dev/docs/client-side-prediction/predicted-state-machine) only if later behaviors justify its extra structure.

## Boundaries

Input intent is not authoritative velocity. All movement acceptance and cooldown rules execute through the same replayable code on server and predicted client. Exact formulas, duration defaults, and transition priorities require real controller tests; this file is not a replacement for them.
