# Source boundary

The Git repository contains the following maintained groups:

| Group | Why it is included |
| --- | --- |
| `Assets` with every `.meta` | Game code, authored content, rendering/input settings and imported Editor dependency |
| `Packages/manifest.json` and `packages-lock.json` | Exact direct dependencies and Package Manager resolution |
| `Packages/dev.purrnet.purrdiction` | Embedded SDK source required by the local clock correction |
| `ProjectSettings` | Editor version, layers, physics, graphics and build configuration |
| `Scripts/CI`, `Scripts/Tools` | Maintained portable checks, build runners and process verification |
| `Documentation` | Current instructions, design decisions, historical reports, license notices and optional LFS evidence |
| Root guidance and repository configuration | README, contributor rules, changelog, notices, ignore/attributes/editor conventions |
| `.github/workflows` | Source validation and an opt-in Windows Unity workflow |

`Scripts/Tools/Test-Repository.ps1` enforces the tracked root boundary, required source files, metadata, embedded SDK and pinned networking dependency. The build/peer gates validate actual behavior; a file inventory alone cannot establish runtime correctness.

Excluded groups are generated `Library`, `Build`, `TestResults`, logs, IDE/local settings, UVCS metadata, ParrelSync clones and the former workspace under `Game`. The historical `AgentTools` directory is not a prerequisite: production checks and maintained scripts are included directly, and the already patched SDK is authoritative. Historical documents can mention old helper paths as records of their original runs.

Evidence ZIPs are not required for compilation or gameplay. Git LFS preserves their versioned identities; a source-only clone can skip their downloads and retrieve them later. No executable builds or raw test-output directories are committed.
