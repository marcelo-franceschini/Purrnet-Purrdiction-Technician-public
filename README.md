# PurrNet / PurrDiction Technician

A Unity multiplayer controller and combat laboratory using server authority, client prediction and rollback. The current gameplay baseline is **V0.2.0.7** (SemVer line `0.2.7`+). This repository places the Unity project at its root so developers can clone it directly into Unity Hub on **Windows x64** or **Linux x86_64**.

## Requirements

- **Windows x64** or **Linux x86_64** for the supported build and verification workflow.
- **Unity 6000.6.8f1** (`237b6593792b`), including:
  - **Windows Dedicated Server Build Support** (for Windows builds), and/or
  - **Linux Build Support (Mono)** + **Linux Dedicated Server Build Support** (for Linux builds).
  All builds use **Mono**.
- Git on PATH. Git LFS retrieves optional historical evidence archives.
- **Python 3.10+** (`python3` on Linux, `python` on Windows) for the single tooling entry point `Scripts/capsule.py`. It uses only the standard library.

PurrNet is pinned to a full Git revision. PurrDiction 1.4.1 is embedded with a reviewed local clock patch; its complete source is included. Unity downloads the remaining dependencies using the committed manifest and lockfile.

## Start here

1. [Clone, install prerequisites and open the project](Documentation/GettingStarted.md).
2. Open `Assets/Game/Scenes/ControllerLab.unity` and enter Play Mode for a local host. Use a local ParrelSync clone or a standalone client for multiplayer testing.
3. Read the [gameplay manual](Documentation/UserManual.md), [architecture](Documentation/Architecture.md), [build and validation procedure](Documentation/BuildAndValidation.md), and [governance policy](Documentation/Governance.md).
4. For project decisions, recovered requirements and agent handoffs, start with the [consolidated project context](Documentation/ProjectContext.md).

For a normal checkout, check the environment and run the maintained verification workflow from the repository root:

**Linux:**
```bash
python3 -B Scripts/capsule.py check
python3 -B Scripts/capsule.py environment --target Linux
python3 -B Scripts/capsule.py verify --target Linux
```

**Windows:**
```bat
python Scripts\capsule.py environment --target Windows
python Scripts\capsule.py verify --target Windows
```

Run `python3 -B Scripts/capsule.py --help` (Windows: `python Scripts\capsule.py --help`) to list every command. The Unity CLI is optional for these commands. A nonstandard Editor installation can be selected with `--editor-path '<path to Unity or Unity.exe>'`. Run verification with this checkout closed in Unity.

## Repository layout

| Path | Responsibility |
| --- | --- |
| `Assets/Game` | Gameplay, presentation, authored scene/prefabs, Editor checks and build tools |
| `Assets/ParrelSync`, `Assets/Plugins`, `Assets/Settings` | Preserved development dependency and project assets/settings |
| `Packages` | Dependency manifests and the patched embedded PurrDiction package |
| `ProjectSettings` | Shared Unity configuration and required Editor version |
| `Scripts/capsule.py`, `Scripts/capsule/` | Single Python entry point (`python3 -B Scripts/capsule.py <command>`) and command modules for checks, verification, smokes, load runs, packaging and governance; standard library only |
| `Scripts/CI`, `Scripts/Linux`, `Scripts/tests` | Formatting and workflow checkers, the qualification profile, the AppImage icon and the offline unit tests of the tooling |
| `Documentation` | Current guidance, decisions, governance, release process and historical evidence |
| `.github` | GitHub Actions CI/release workflows; branch protection is applied with `python3 -B Scripts/capsule.py protect-branch` |

Generated caches, builds, logs, `__pycache__`, local Editor settings and ParrelSync clones are excluded. The former `Game/GameFolder` workspace, if present locally, is an ignored migration reference and is not required by this repository.

## Scope

This is a development laboratory moving through staged multiplayer readiness. See [validation](Documentation/BuildAndValidation.md), the [migration record](Documentation/Migration.md), [security boundaries](Documentation/Security.md), [release process](Documentation/ReleaseProcess.md), [governance](Documentation/Governance.md), and [contribution rules](CONTRIBUTING.md).

Dependencies retain their own licenses; see [third-party notices](THIRD_PARTY_NOTICES.md). No license for the original game code is inferred from a dependency's license.
