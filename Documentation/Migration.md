# Git migration record

Gameplay baseline: V0.2.0.7. Required Editor: Unity 6000.6.8f1. Migration date: 2026-11-09.

The Unity source was copied from the former UVCS workspace into the Git root. The original workspace and ParrelSync clone remain local migration references and are excluded from this repository. Assets and their GUIDs were preserved; runtime and Editor assembly boundaries were introduced and ordinary release inspection was adapted.

PurrNet is pinned to its previously resolved Git revision. The embedded PurrDiction correction remains present. Maintained CI runners were retained, machine-dependent historical helpers were omitted from the development source, and current onboarding was added. Historical documentation remains versioned and evidence ZIPs use Git LFS.

## Executed validation

The verified source commit is `4f9da523bef087f5625eb517ae2122e7a684938d`. Its build source digest is `e9e29f1547654543e68442c7996d7624a731a8f6ef58631046d23742847a2f03`; the gameplay/configuration fingerprint remains `6aad28bc4096f5db75ca2ad74bfca00189e642740b515bd1c41510bb591e62ba`.

Validation ran in an independent local Git checkout whose working tree began without Library, builds or populated LFS evidence archives. It restored dependencies and compiled the source using Unity 6000.6.8f1. The authoring root and verified checkout also produced the same source digest after normalizing line endings.

| Check | Result |
| --- | --- |
| Eight regression gates | 1,766 assertions, zero failures/errors |
| Windows x64 Mono builds | Smoke/release client/server completed; all four source digests match |
| Ordinary release inspection | Gameplay/capacity present; smoke/diagnostic hooks and runtime Pipeline endpoint absent |
| Movement/admission | Dedicated server and two clients; ownership, movement, jump/dash, rejection, disconnect/rejoin passed |
| Basic combat | Six skills, shield and settled client/server state passed |
| Authority scenarios | 30 passed; optional non-loopback probe not run |
| Modifier matrix | 33 scenarios per client across two clients passed, including exact damage/activation accounting |
| Controlled input timing | 43/43 requests accepted across three profiles, including 15 FPS, one-second pauses and simulated 80 ms latency / 20 ms jitter / 2% loss |
| Git status after verification | Clean |

The first player build was correctly rejected because URP serialized a temporary stripped-runtime settings list into its global-settings asset. `ControllerBuild` now reserializes that asset outside the player build, using Unity's serialization callback to restore the Editor representation. The asset remains fully included in the digest and drift guard. The full gate was rerun successfully after this correction. Original runtime gameplay C# is unchanged apart from line endings; the Editor build normalization is an intentional maintenance change.

The [structured receipt](Evidence/GitMigration-2026-11-09/validation.json) and [evidence index](Evidence/GitMigration-2026-11-09/README.md) preserve the reports, manifests and checksums. Subsequent documentation/CI-only commits do not change this build source digest.

These tests used an independent checkout on the current Windows PC. Another physical machine remains a separate environment test; no new WAN, other-platform, long or thirty-client qualification is implied. Unity/ILPP emitted native shutdown and duplicate-reference warnings; passing the listed gates is not a claim of warning-free Editor output. Use matching builds from this Git source rather than mixing older UVCS binaries.

The root project is now the development source. Existing open tabs that point into `Game/GameFolder` refer to the preserved original workspace. Open the root project in Unity Hub for subsequent development.

This is a source snapshot migration, not an import of all UVCS changeset history. Existing qualification limitations remain, including loopback-only admission and unresolved production/capacity work.
