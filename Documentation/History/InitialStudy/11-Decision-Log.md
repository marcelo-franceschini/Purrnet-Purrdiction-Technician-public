# Decision log and next implementation handoff

Date: 2026-11-06. All choices marked Proposed remain revisable with user guidance.

| Decision | Status | Rationale / next action |
| --- | --- | --- |
| Research restricted to PurrNet docs | User requirement | Preserve in future study work |
| WASD / Shift +30% / Ctrl dash / Space jump | User requirement | Exact key mechanics retained |
| Dash cooldown 2 s | User requirement | Proposed start-to-start interpretation |
| No stair solver | User requirement | Ramp collision beneath visual stairs |
| Every player gets controller | User requirement | One owned pawn via authoritative predicted spawn |
| Server-authoritative gameplay | User clarification, binding requirement | Validate all input/actions server-side; clients never dictate authoritative movement or cooldowns |
| PurrNet + PurrDiction | Recommended | Session infrastructure plus responsive authoritative motor |
| CharacterController motor | Proposed | Minimal upright capsule with static ramps |
| PredictedIfOwned policy | Proposed, version-dependent | Suitable while players do not physically block each other |
| Dash = twice base walk speed | Proposed interpretation | Confirm 200% total vs +200% and Shift stacking |
| Dash 0.15 s, ground-only | Proposed | Duration/air eligibility unspecified |
| Jump can cancel dash | Proposed | Clear initial transition priority |
| Camera-relative movement / diagonal ARPG camera | Implemented after user feedback | Capture camera-relative keys as world-space tick intent; server/replay never read the camera |
| 45-degree slope limit and sliding | Proposed | Tune against level design and desired steep-slope behavior |
| Jump height/gravity/coyote/buffer | Proposed | See requirements table; test feel |
| Disable player/player collision | Proposed | Limits baseline remote-interaction complexity |
| Despawn and fresh spawn on reconnect | Proposed | Simple initial lifecycle; no persistence promised |
| 60 Hz starting candidate | Proposed | Compare with 30 Hz; choose using measurements |
| Exact editor and package versions | Inspected | Unity 6000.6.8f1, PurrNet 1.25.0, PurrDiction 1.4.1; see project audit |
| Target platforms/player count | Unknown | Needed for final CPU/bandwidth/performance budgets |

## Guidance worth collecting at implementation start

First identify the Unity project path and installed versions. Then present a small concrete set of feel choices: dash speed interpretation/duration/air use; movement relative to world or camera; and whether players should physically block each other. Other tuning can proceed with the documented provisional values and a playable validation scene.

The user has authorized this study and these Markdown files. This study does not imply a request to modify an unidentified Unity project, install packages globally, publish a build, or deploy servers.

## Future-agent brief

Read README, requirements, prediction contract, and this log first. Maintain one movement simulation and one spawning path. Treat documented package behavior separately from our proposals. Use the user's latest guidance to update this log and affected specifications together. If the chosen motor fails a requirement, report measured evidence before adding complexity or switching architecture.

## Completion record

Completed: focused docs study; linked architecture and component inventory; explicit movement/slope/spawn contracts; professional implementation sequence; validation plan; source caveats and open decisions.

Not performed: Unity project discovery, package installation, C# implementation, scene/prefab edits, play-mode testing, multiplayer runtime testing, or production performance validation. Those are the next implementation phase, not hidden unfinished work in this documentation task.
