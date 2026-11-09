# PurrNet / PurrDiction Technician

A Unity multiplayer controller and combat laboratory using server authority, client prediction and rollback. The current gameplay baseline is **V0.2.0.7**. This repository places the Unity project at its root so developers can clone it directly into Unity Hub.

## Requirements

- **Windows x64** for the supported build and verification workflow.
- **Unity 6000.6.8f1**, including **Windows Dedicated Server Build Support**. Builds use Mono.
- Git on PATH. Git LFS retrieves optional historical evidence archives.
- Windows PowerShell 5.1 or newer for the maintained verification scripts.

PurrNet is pinned to a full Git revision. PurrDiction 1.4.1 is embedded with a reviewed local clock patch; its complete source is included. Unity downloads the remaining dependencies using the committed manifest and lockfile.

## Start here

1. [Clone, install prerequisites and open the project](Documentation/GettingStarted.md).
2. Open `Assets/Game/Scenes/ControllerLab.unity` and enter Play Mode for a local host. Use a local ParrelSync clone or a standalone client for multiplayer testing.
3. Read the [gameplay manual](Documentation/UserManual.md), [architecture](Documentation/Architecture.md) and [build and validation procedure](Documentation/BuildAndValidation.md).
4. For project decisions, recovered requirements and agent handoffs, start with the [consolidated project context](Documentation/ProjectContext.md).

For a normal checkout, check the environment and run the maintained verification workflow from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\Tools\Test-Environment.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1
```

The Unity CLI is optional for these scripts. A nonstandard Editor installation can be selected with `-EditorPath 'D:\Unity\6000.6.8f1\Editor\Unity.exe'`. Run verification with this checkout closed in Unity.

## Repository layout

| Path | Responsibility |
| --- | --- |
| `Assets/Game` | Gameplay, presentation, authored scene/prefabs, Editor checks and build tools |
| `Assets/ParrelSync`, `Assets/Plugins`, `Assets/Settings` | Preserved development dependency and project assets/settings |
| `Packages` | Dependency manifests and the patched embedded PurrDiction package |
| `ProjectSettings` | Shared Unity configuration and required Editor version |
| `Scripts/CI`, `Scripts/Tools` | Portable verification, process runners and environment/repository checks |
| `Documentation` | Current guidance, decisions, historical reports and evidence indexes |

Generated caches, builds, logs, local Editor settings and ParrelSync clones are excluded. The former `Game/GameFolder` workspace, if present locally, is an ignored migration reference and is not required by this repository.

## Scope

This is a development laboratory. Admission is restricted to loopback; WAN hosting, public authentication, PvP qualification and other target platforms are outside the current supported baseline. Historical reports describe their recorded revision and conditions. See [validation](Documentation/BuildAndValidation.md), the [migration record](Documentation/Migration.md), [security boundaries](Documentation/Security.md), and [contribution rules](CONTRIBUTING.md).

Dependencies retain their own licenses; see [third-party notices](THIRD_PARTY_NOTICES.md). No license for the original game code is inferred from a dependency's license.
