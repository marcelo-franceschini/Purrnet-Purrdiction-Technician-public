# Project inspection — 2026-11-06

## Follow-up: authorized cleanup and MCP repair completed

The original inspection below is historical. After the user authorized deletion and MCP repair:

- Deleted Assets/Readme.asset and Assets/TutorialInfo through Unity's asset commands, including paired metadata.
- Removed com.unity.ai.inference and com.unity.ai.assistant through Unity Package Manager. Both are absent from manifest.json and packages-lock.json.
- Preserved IDE integrations, rendering settings, ParrelSync, networking packages, Pipeline, Input System, and UVCS.
- Unity reported completed recompilation with no compilation failure and zero current Console errors/warnings. The scene remained saved and unmodified.
- Updated Unity CLI from 1.0.0-beta.14 to 1.0.0-beta.17. This fixed the observed unqualified MCP tool-name failure: tool names now include their groups.
- MCP initialization and tools/list succeeded: 194 tools, zero duplicate names. Actual tools/call requests for console_status, scene_get_hierarchy, and script_eval succeeded. This verifies representative execution, not all 194 possible operations.
- Registered an enabled global Codex MCP server named unity, using the absolute Unity executable and this project's explicit path. codex mcp list --json confirms it. Existing sandbox settings were preserved.

Newly registered tools are not retroactively exposed in this already-running conversation's tool catalog. Reload the Codex client/start a new session if Unity tools do not appear. The tested CLI remains usable immediately. No Unity Editor restart was required for cleanup or the CLI bridge fix.

The temporary test client was stopped after each test; no separate permanently running helper was installed. The MCP server is launched on demand by the configured client. No player controller or network scene setup has been created yet.

---

Project: Game/GameFolder, Unity 6000.6.8f1. Inspection only; no project assets, packages, scenes, or settings changed.

## Verified installation

| Item | Observed version |
| --- | --- |
| PurrNet | 1.25.0 |
| PurrDiction | 1.4.1 |
| ParrelSync | 1.5.3, under Assets/ParrelSync |
| Unity CLI | 1.0.0-beta.14 |
| Unity Pipeline | 0.10.0-exp.1 |
| URP | 17.6.0 |

CLI discovered the running main Editor as ready at localhost:7801. Live hierarchy and console queries succeeded. A read-only script eval also succeeded. Console ground-truth reported no compilation failure, no current errors, and no current warnings at inspection time. This is not a multiplayer runtime test.

MCP protocol initialization and tools/list succeeded, advertising 191 tools. A tools/call for get_hierarchy succeeded. A tools/call for status, exposed from console status, failed because the bridge forwarded the unqualified name and Unity reported multiple matching status commands. Therefore MCP is partly verified, with an observed name-disambiguation defect. Use fully qualified CLI commands such as unity command console status as the working fallback. No upgrade was performed.

This agent session exposes no Unity MCP tool namespace. The inspected user-global Codex config has no Unity MCP registration. The temporary MCP probe verifies the executable/server path, not persistent registration in every possible client/config scope. CLI access is sufficient for current work.

## Project content

The active saved SampleScene contains Main Camera, Directional Light, and Global Volume. No player, NetworkManager, or PredictionManager exists in that scene yet. Packages are installed; server authority and controller behavior are not configured or tested yet.

Quality levels are Mobile and PC. SampleSceneProfile is referenced by SampleScene and both render pipeline assets. DefaultVolumeProfile is referenced by the URP global settings. Preserve these settings while establishing a functioning baseline.

## Recommended cleanup

| Item | Recommendation | Evidence / limit |
| --- | --- | --- |
| Assets/Readme.asset | Safe to remove with tutorial folder | URP template welcome content; no other Assets dependency found |
| Assets/TutorialInfo/ | Safe to remove with Readme.asset | Template Readme scripts, icon, and styles; no gameplay code |
| com.unity.ai.assistant | Optional removal through Package Manager | Unity's separate in-Editor Assistant; not a Pipeline dependency |
| com.unity.ai.inference | Remove for current scope through Package Manager | Sentis neural-network inference; no asset/script usage or package dependents found |
| Rider / Visual Studio integration | Conditional | Remove only an integration for an IDE the user will not use |
| InputSystem_Actions.inputactions | Keep or deliberately replace | No current Assets reference found; can be adapted for controller bindings |
| Mobile renderer/pipeline | Keep for now | Mobile quality level exists; do not remove based on folder name |

Keep PurrNet, PurrDiction, ParrelSync, Pipeline, Input System, URP, and required dependencies. Keep Unity Version Control: this project has .plastic metadata and was created with UVCS. Do not remove it as supposed template clutter.

Do not delete Library, Temp, Logs, package caches, generated solution files, .meta files independently, or broad Unity module sets to make the project look smaller. Cache removal is maintenance, not useful baseline cleanup. Remove assets through Unity so paired metadata and imports remain consistent; remove packages through Package Manager so dependencies resolve normally.

CLI/Pipeline checkbox: keep for agent Editor access. AI Assistant checkbox: optional; not required for this external agent or multiplayer movement. These are development tools, not the game's network authority model.

## Binding architectural clarification

The user clarified that all gameplay must be safe/server-sided. Treat server-authoritative movement, action admission, cooldowns, spawning, and collision outcomes as a requirement, not a tentative recommendation. Client prediction may simulate an untrusted local guess for responsiveness; clients cannot dictate the authoritative result. ServerStrict rules alone do not replace action/input validation.

## Next step

Remove only the agreed template/optional package items, preserve the working Pipeline connection, then set up one server-authoritative predicted-world scene and player-spawning path. No deletion or package removal was requested or executed during this inspection.
