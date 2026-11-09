# Contributing

Use Unity 6000.6.8f1 and work from short branches based on `main`. Submit one coherent change per pull request, describe the behavior it changes, and record the checks you ran. Review changes before merging; branch protection is configured in GitHub, not by this document.

Start project or agent work with [the consolidated context](Documentation/ProjectContext.md). It links the recovered requirements, code review criteria, invariants and evidence limits; use the current root checkout as the development source.

Keep every asset with its `.meta`. Move assets through Unity so GUIDs remain stable. The game has one runtime assembly (`CapsuleGame.Runtime`) and one Editor assembly (`CapsuleGame.Editor`); keep Editor dependencies out of runtime. Preserve the existing namespaces and serialized types unless the change includes a tested migration.

Run `Scripts/Tools/Test-Repository.ps1` before submission. Run the regression/build workflow for changes to code, assets, dependencies or project settings. Network input/state/protocol changes require multiplayer verification; SDK timing changes also require the timing checks and an explicit review of the local patch. Follow [BuildAndValidation](Documentation/BuildAndValidation.md).

Update the relevant current documentation in the same change. Historical reports and evidence archives describe the conditions at their creation; do not rewrite them to imply a new run. Coordinate concurrent edits to the same scene/prefab and inspect merge results in Unity. Configure UnityYAMLMerge locally using the executable from your Editor installation.

Use four spaces for C# and the committed `.editorconfig`. Keep formatting-only changes separate from behavior changes. Do not introduce computer-specific paths, generated caches, build executables, credentials or local workspace settings.

The embedded SDK is a maintained dependency. Follow [the SDK decision](Documentation/Decisions/0001-PatchedPurrDiction.md) before updating it. Maintained tooling lives under `Scripts`; migration-only and historical desktop helpers are not prerequisites for everyday development.
