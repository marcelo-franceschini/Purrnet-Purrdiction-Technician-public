# First playable milestone — 2026-11-06

Implemented in `Game/GameFolder`. Open `Assets/Game/Scenes/ControllerLab.unity`.

The original Editor and prepared `GameFolder_clone_0` are running the test scene as host and client. PurrNet starts the main Editor as host; its clone starts only a client. Local UDP port is 5000. Stop clone before host; restart host before clone.

## Implemented

- One automatically spawned capsule per admitted player, predicted ownership, and disconnect cleanup.
- WASD 5 units/s; Shift 6.5; Ctrl dash 10 units/s for 0.15 s with 2-second start-to-start cooldown.
- Space jump, gravity, fall-speed cap, landing, ceiling blocking, coyote time, jump buffer, and fixed out-of-bounds recovery.
- Walkable slope projection, descending contact, steep-slope restriction/sliding, and ramp-backed visual stairs with stepOffset zero.
- Separate simulation/collision root and interpolated graphics, local follow camera, controls/status overlay.
- ServerStrict rules and server-executed movement/action validation. Client input contains intent only. No movement/teleport/spawn/cooldown RPC bypass.
- Player/player collision disabled for the initial static-world scope.

## Verified

17 behavioral checks passed in the actual motor. Host and ParrelSync client connected with correct ownership. Real keyboard-device input moved the remote client pawn by 3.917 units and the host pawn by 4.000 units; peers reported matching final positions. Disconnect/rejoin removed the old client pawn and produced one fresh pawn.

The clone initially used cached pre-change assemblies; it was refreshed and recompiled before final testing. Its first import also logged a UnityEditor.Search.SearchDatabase exception unrelated to the controller; see the in-project validation record. Editor hitches produced prediction input-starvation correction warnings. Deliberate impairment, scale profiling, and dedicated-server tests are not yet completed.

## In-project handoff

- `Game/GameFolder/README.md`: exact play instructions and controls.
- `Game/GameFolder/Documentation/Security.md`: current authority guarantees, assumptions, and production gaps.
- `Game/GameFolder/Documentation/Validation.md`: measurements and remaining test matrix.
- `Game/GameFolder/TestResults/`: local check output/screenshots; ignored by UVCS.

Published to Unity Version Control on 2026-11-06 at 15:08 São Paulo time: changeset 2 on /main in GameFolder/GameFolder, titled v0.1.0 - First playable server-authoritative capsule controller. Remote changeset lookup confirmed publication, and the project workspace had no pending changes afterward. Local TestResults captures and generated caches are excluded.
