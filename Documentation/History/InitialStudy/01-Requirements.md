# Requirements and proposed defaults

## User requirements: fixed unless the user changes them

| Requirement | Contract |
| --- | --- |
| Character | Minimal capsule in a 3D top-down game |
| Movement | WASD walking |
| Run | Hold Shift for 30% more than walk speed |
| Dash | Ctrl; 200% speed; 2-second cooldown |
| Jump | Space |
| Falling | Proper airborne movement, gravity, landing, and ceiling behavior |
| Slopes | Recognize surfaces and adjust movement/contact appropriately |
| Stairs | No stair solver; stairs use slopes as collision |
| Multiplayer | Each newly admitted player automatically receives this controller |
| Authority | User clarification: server validates input/actions and owns movement, collision outcomes, cooldowns, and spawning; client prediction is an untrusted responsiveness mechanism |
| Process | Work with user intervention/guidance; professional maintainable workflow |
| Research | PurrNet docs only; preserve linked Markdown knowledge |

## Proposed interpretation, not yet approved gameplay policy

Current implementation after the user's camera-alignment feedback: use camera-relative WASD on the ground plane, with Y up. W follows the camera's flattened forward direction; A/D follow its planar left/right direction. Convert this to world-space intent in tick input collection; never read the camera during server simulation or replay. This supersedes the original provisional world-aligned keyboard mapping.

Let walk speed be V. Run speed is 1.30V. Interpret dash as **2.00V total**, independent of Shift; do not compound to 2.60V or interpret it as +200% (3.00V). The user should confirm this interpretation before final movement sign-off.

Measure cooldown from accepted dash start: another dash may begin at start + 2 seconds. Reject a new request while already dashing. A blocked dash still consumes cooldown. Dash is a movement burst with collision, not a teleport or invulnerability ability.

| Parameter | Suggested initial value | Why it needs tuning |
| --- | --- | --- |
| Walk speed | 5 units/s | Scale and camera determine feel |
| Run speed | 6.5 units/s | Exact required ratio |
| Dash speed | 10 units/s | Proposed interpretation of 200% |
| Dash duration | 0.15 s | User specified speed/cooldown, not duration |
| Dash cooldown | 2 s | Required |
| Jump height | 1.2 units | Proposed |
| Gravity magnitude | 25 units/s² | Proposed |
| Terminal fall speed | 35 units/s | Proposed safety/feel limit |
| Coyote time | 0.10 s | Proposed edge forgiveness |
| Jump buffer | 0.10 s | Proposed early-press forgiveness |
| Maximum walkable slope | 45 degrees | Must suit level geometry |
| Capsule height/radius | 2 / 0.4 units | Starting geometry, not library defaults |
| Simulation tick rate | 60 Hz candidate | Benchmark against 30 Hz and target hardware |

Prefer quick controlled acceleration with a short stopping distance; initially test immediate ground target speed to verify the 1.30/2.00 ratios unambiguously. Tune acceleration only after that baseline passes.

## Explicit proposed interaction policy

- Shift is held input; jump and dash are press edges. Support left/right modifier keys through the input adapter.
- Dash locks its direction at acceptance; absent movement uses last nonzero movement, then initial +Z.
- Ground-only dash initially. Jump cancels an active dash if the jump is valid. If both are newly requested on one tick, a valid jump wins and does not spend dash cooldown.
- Run affects ground target speed; air steering uses an independently capped speed. No double jump.
- Holding Space does not automatically jump again after landing. Fixed jump height initially; variable-height jump is optional later.
- Player/player collision is disabled initially to keep the minimal controller independent of remote collision timelines. Players still collide with world geometry. Enabling body blocking is a gameplay change requiring additional validation.
- Static slopes are baseline. Moving platforms, swimming, crouching, wall jumps, combat, and physics prop pushing are extensions.

These choices fill gaps; none should be silently presented as a user requirement. Outstanding decisions are tracked in [the decision log](11-Decision-Log.md).
