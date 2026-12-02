# PurrNet / PurrDiction Technician

A Unity multiplayer controller and combat laboratory using server authority, client prediction and rollback. The current gameplay baseline is **V0.2.0.7** (SemVer line `0.2.7`+). This repository places the Unity project at its root so developers can clone it directly into Unity Hub on **Windows x64** or **Linux x86_64**.

## Requirements

- **Windows x64** or **Linux x86_64** for the supported build and verification workflow.
- **Unity 6000.6.8f1** (`237b6593792b`), including:
  - **Windows Dedicated Server Build Support** (for Windows builds), and/or
  - **Linux Build Support (Mono)** + **Linux Dedicated Server Build Support** (for Linux builds).
  All builds use **Mono**.
- Git on PATH. Git LFS retrieves optional historical evidence archives.
- **PowerShell Core (`pwsh` 7+)** on Linux and Windows (Windows PowerShell 5.1+ also remains supported for Windows verification scripts), plus `bash` and `python3` (`-B`) wrappers on Linux.

PurrNet is pinned to a full Git revision. PurrDiction 1.4.1 is embedded with a reviewed local clock patch; its complete source is included. Unity downloads the remaining dependencies using the committed manifest and lockfile.

## Start here

1. [Clone, install prerequisites and open the project](Documentation/GettingStarted.md).
2. Open `Assets/Game/Scenes/ControllerLab.unity` and enter Play Mode for a local host. Use a local ParrelSync clone or a standalone client for multiplayer testing.
3. Read the [gameplay manual](Documentation/UserManual.md), [architecture](Documentation/Architecture.md), [build and validation procedure](Documentation/BuildAndValidation.md), and [governance policy](Documentation/Governance.md).
4. For project decisions, recovered requirements and agent handoffs, start with the [consolidated project context](Documentation/ProjectContext.md).

For a normal checkout, check the environment and run the maintained verification workflow from the repository root:

**Linux (`pwsh` / `bash`):**
```bash
bash ./Scripts/Tools/test-repository.sh
pwsh -NoProfile -File ./Scripts/Tools/Test-Environment.ps1 -Target Linux
pwsh -NoProfile -File ./Scripts/CI/Invoke-ControllerVerification.ps1 -Target Linux
```

**Windows (`pwsh` or PowerShell 5.1+):**
```powershell
pwsh -NoProfile -File .\Scripts\Tools\Test-Environment.ps1 -Target Windows
pwsh -NoProfile -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -Target Windows
```

The Unity CLI is optional for these scripts. A nonstandard Editor installation can be selected with `-EditorPath '<path to Unity or Unity.exe>'`. Run verification with this checkout closed in Unity.

## Repository layout

| Path | Responsibility |
| --- | --- |
| `Assets/Game` | Gameplay, presentation, authored scene/prefabs, Editor checks and build tools |
| `Assets/ParrelSync`, `Assets/Plugins`, `Assets/Settings` | Preserved development dependency and project assets/settings |
| `Packages` | Dependency manifests and the patched embedded PurrDiction package |
| `ProjectSettings` | Shared Unity configuration and required Editor version |
| `Scripts/CI`, `Scripts/Tools`, `Scripts/Tests`, `Scripts/Linux` | Cross-platform verification, packaging, process runners and environment/repository checks |
| `Documentation` | Current guidance, decisions, governance, release process and historical evidence |
| `.github` | GitHub Actions CI/release workflows and declarative branch-protection scripts |

Generated caches, builds, logs, `__pycache__`, local Editor settings and ParrelSync clones are excluded. The former `Game/GameFolder` workspace, if present locally, is an ignored migration reference and is not required by this repository.

## Scope

This is a development laboratory moving through staged multiplayer readiness. See [validation](Documentation/BuildAndValidation.md), the [migration record](Documentation/Migration.md), [security boundaries](Documentation/Security.md), [release process](Documentation/ReleaseProcess.md), [governance](Documentation/Governance.md), and [contribution rules](CONTRIBUTING.md).

Dependencies retain their own licenses; see [third-party notices](THIRD_PARTY_NOTICES.md). No license for the original game code is inferred from a dependency's license.
