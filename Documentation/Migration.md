# Git migration record

Gameplay baseline: V0.2.0.7. Required Editor: Unity 6000.6.8f1. Migration date: 2026-11-09.

The Unity source was copied from the former UVCS workspace into the Git root. The original workspace and ParrelSync clone remain local migration references and are excluded from this repository. Assets and their GUIDs were preserved; runtime and Editor assembly boundaries were introduced and ordinary release inspection was adapted.

PurrNet is pinned to its previously resolved Git revision. The embedded PurrDiction correction remains present. Maintained CI runners were retained, machine-dependent historical helpers were omitted from the development source, and current onboarding was added. Historical documentation remains versioned and evidence ZIPs use Git LFS.

The initial Unity import and the eight regression gates passed locally after the assembly split. Full verification of an independent Git checkout is in progress. Executed results and source identity will be recorded here before delivery.

The root project is now the development source. Existing open tabs that point into `Game/GameFolder` refer to the preserved original workspace. Open the root project in Unity Hub for subsequent development.

This is a source snapshot migration, not an import of all UVCS changeset history. Existing qualification limitations remain, including loopback-only admission and unresolved production/capacity work.
