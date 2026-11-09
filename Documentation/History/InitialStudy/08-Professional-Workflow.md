# Proposed professional implementation workflow

## Working agreement

Keep these notes as a technician knowledge base, not an installed Codex skill or a claim of a finished Unity project. Work in small reviewable increments with the user's guidance. Preserve their project changes, document each behavior choice, and avoid package churn while debugging controller behavior.

## First project pass

1. Identify the Unity project, repository state, target platforms, and editor version.
2. Record exact installed PurrNet/PurrDiction versions and resolved Git revisions, input backend, transport, and simulation tick settings.
3. Compare that pair against the relevant version-selected documentation. Confirm component names and hooks compile before writing a full motor.
4. Choose existing project conventions for folders and assemblies; do not reorganize an unrelated project.
5. Agree on the remaining feel decisions from [the log](11-Decision-Log.md), using the explicit proposed defaults until changed.

## Suggested project layout

```text
Assets/Game/Controller/
  Runtime/       input adapter, predicted motor, ground queries, local view
  Config/        motor settings, interpolation settings, network settings
  Prefabs/       player capsule
  Scenes/        controller validation scene
  Tests/         semantic movement and multiplayer acceptance harnesses
  Editor/        validation/drawing helpers only if useful
```

Keep the initial motor small. Separate hardware collection, tick simulation, support query, spawn selection, and view responsibilities without inventing a framework for each. Promote code into reusable modules only after there is an actual reuse need.

## Milestones and exit criteria

| Milestone | Concrete result | Exit evidence |
| --- | --- | --- |
| M0: compatibility | Packages and scene managers configured | Clean compilation and verified remote frames |
| M1: network capsule | Automatic owned spawn; flat WASD | Host + separate client, ownership and duplicate checks |
| M2: vertical motion | Jump, fall, ceiling, landing | Recorded apex/contact tests at different frame rates |
| M3: movement abilities | Shift run and Ctrl dash | Ratios, duration, cooldown, spam and loss tests |
| M4: terrain | Slopes, snap, sliding, ramp stairs | Geometry matrix passes without stair-specific code |
| M5: correction/view | Smooth graphics and local camera | Remote impairment session and intentional correction |
| M6: hardening | Lifecycle, builds, profiling | Headless/server case, late join, reconnect, saved results |

M0/M1 include prediction immediately; do not postpone all networking until a large single-player motor is finished. During each milestone show the user the observable result and relevant feel controls.

## Version and change discipline

Commit project/package lockfiles, prefab/scene changes with their metadata, settings assets, and behavior decisions. All peers use the same content/build and networking versions. Package updates are separate changes with compatibility checks and a rerun of the meaningful multiplayer matrix.

Keep movement ratios and cooldown authoritative in shared configuration/state. Runtime balance changes require a predicted/authoritative mechanism; a local inspector edit must not silently diverge peers.

Do not edit package examples in place. The docs locate prebuilt top-down controller and Rigidbody patterns under Assets/PurrDiction/Runtime/Prebuilt/ and caution against treating samples as a general-purpose controller. [Built-in Components](https://purrnet.dev/docs/client-side-prediction/built-in-components)

## Review checklist

- One writer per simulation value; one player-spawn path.
- Every new mutable gameplay field has a rollback owner and clear initialization.
- Contact queries and movement run from simulation pose in the appropriate physics scene.
- No stair feature or accidentally active tread colliders.
- No ordinary side effects in replayed motor logic.
- Validate on a remote client, not only host.
- Publish measured results and unresolved failures; avoid calling a feature production-ready based on a video.

## Transport progression

Use a direct local transport first for reproducibility, then a real remote session. If using PurrTransport's default relay, the docs restrict that relay to development and describe self-hosting for production. Decide deployment transport separately from motor design. [Purr Transport](https://purrnet.dev/docs/systems-and-modules/transports/purr-transport)

## Handoff template

Record: change and reason; package/build versions; scene/settings used; tests run and observed results; profiler evidence; unresolved issue; next small milestone. Update the decision log when the user changes behavior, rather than leaving conflicting instructions across files.
