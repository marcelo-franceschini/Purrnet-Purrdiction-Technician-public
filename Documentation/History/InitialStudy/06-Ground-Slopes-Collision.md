# Proposed grounding, slopes, and collision design

The docs demonstrate a ground sphere cast in their [community controller guide](https://purrnet.dev/docs/community-guides/character-controller-client-side-prediction). They do not provide a complete production slope solver for our requirements. Everything specified below is a project proposal that must be proven in Unity. No claim is made that a ramp eliminates every collision edge case forever.

## Level collision contract: stairs are ramps

- Visible stairs may have individual treads; their gameplay collision is one continuous ramp.
- Disable/remove tread colliders from the player's world collision mask. There must be no hidden overlapping step collision.
- Set the proposed CharacterController stepOffset to zero. No step-up probes, step-height budget, stair detection, or stair-climbing code.
- Ramp angle must be below the walkable limit with a content margin; avoid building levels exactly at a tolerance boundary.
- Author flush transitions at ramp start/end. Avoid tiny lips, gaps, reversed faces, and overlapping competing surfaces.
- Use a stable upright unit-scale simulation root. Derive all ground casts from the actual capsule center, height, and radius, not a hard-coded world origin offset.

This removes stair-specific support work while retaining normal slope, seam, and collision testing.

## Probe result

Represent grounded support as a result containing hit validity, distance, normal, walkability, and optional stable support identity. Ground masks include intended world collision and exclude self, triggers, and visual-only geometry. Use explicit trigger-query behavior. If geometry moves, query the correct simulation physics scene rather than assuming the global default scene.

Start with a downward sphere/capsule support query near the lower capsule, a short reach, and a small clearance. A single central ray is insufficient as the baseline because ledge and edge normals matter. Handle initial overlap separately: a sweep that starts inside geometry may not provide a useful support result. During multi-hit selection, ignore invalid/self hits and use a consistent tie-breaking rule.

On edges and seams, add secondary validation only when the simplest query fails acceptance tests. Do not average a floor normal with a wall normal into a fictitious walkable ramp. Draw the query and selected normal while tuning.

## Classification

Let up=(0,1,0), unit support normal n, and maximum walkable angle a. A support is walkable when dot(n,up) >= cos(a), after a small documented numerical tolerance. Reject invalid/nonfinite/zero normals. Use a narrow enter/exit hysteresis only if threshold chatter appears, and document its effective limits.

| Contact | Response |
| --- | --- |
| Walkable support, descending or resting | Ground motion and limited support snap |
| Walkable surface while rising | Remain airborne; no downward snap |
| Surface steeper than walkable limit | No stable grounded jump/run; downhill sliding policy |
| Near-vertical wall | Collision obstruction, never ground |
| No support within reach | Fall; coyote timer may remain available |
| Ceiling | Cancel positive vertical velocity |

CharacterController's own slope limit is a backstop aligned with the custom classification. Test its interaction with explicit sliding and ground projection rather than assuming both mechanisms combine cleanly.

## Walkable slope velocity

Take desired world XZ direction d. Project onto the support plane:

```text
p = d - dot(d, n) * n
surfaceVelocity = normalize(p) * targetSpeed * inputMagnitude
```

Guard against near-zero p. Normalize after projection to keep speed along the surface; preserve input magnitude separately. Avoid repeated projection that erodes speed each tick. Ascending and descending the same slope should have the same commanded surface-speed magnitude unless later design adds an explicit slope-speed curve.

Separate slope-tangent motion from ballistic vertical motion. While supported, do not mistake the tangent's positive Y component for a jump. When leaving support, transition under the chosen air-velocity policy without a hidden launch boost. Resolve wall contacts so pushing diagonally into a wall produces a slide without climbing it.

## Ground attachment and snap

Use a short bounded downward correction when descending/resting over verified walkable support. Limit snap by probe distance, configured snap range, and sensible geometry tolerances. Snap must not pull the player across a hole or down an entire cliff. Do not snap while launching, rising, or intentionally airborne. Query/contact and snap results are simulation decisions, not camera tricks.

At a convex crest, decide from support availability whether to remain attached or fall. Never increase snap range merely to hide a badly authored ramp seam. On a concave transition, prevent accumulating downward penetration.

## Steep slopes

Project gravity onto the steep plane to derive downhill acceleration. Remove only the movement component that would drive uphill through an unwalkable face; permit safe lateral/downhill movement. Clamp sliding speed and treat sliding as nonstable support. Do not refresh grounded jump permission from a wall or steep contact. Review this policy with the user if sliding is undesirable; blocking uphill movement alone is a simpler alternative.

## Dash collision and robustness

Use the capsule movement solver for every dash segment. Test the maximum per-tick displacement against thin walls and corners. If a failure is observed, evaluate a forward capsule sweep or bounded collision substeps, with deterministic limits. No unlimited penetration loops and no endpoint-only teleport.

If embedded by spawning or correction, prefer preventing the invalid spawn and applying a bounded recovery policy. Record and surface repeated recovery failures instead of hiding them with large warps. A kill plane can trigger an authoritative reset to a safe spawn; that is separate from ordinary falling.

## Extension boundary

Dynamic supports require support identity, local contact offset, support velocity, and replay-compatible motion. Physics pushing requires prediction-aware interaction. Those features are not accidentally provided by a static support normal. [Predicted Physics Callbacks](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-physics-callbacks) is the documented controller-hit integration point when such interactions are intentionally added.
