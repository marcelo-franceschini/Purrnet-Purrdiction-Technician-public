# Contributing

Use Unity 6000.6.8f1 and work from short branches based on `main`. Submit one coherent change per pull request, describe the behavior it changes, and record the checks you ran. Review changes before merging; branch protection is configured in GitHub, not by this document.

The Unity editor version is the one in `ProjectSettings/ProjectVersion.txt`; `environment.check` refuses another installed editor. A version change is its own pull request: update `ProjectVersion.txt`, the `unity-6000.6.8f1` runner label in `.github/workflows` and `.github/actionlint.yaml`, run the checks-only and the full verification on the new editor, and record both receipt ids in the pull request. Several editors on one machine run through Multiplayer Play Mode; ParrelSync was removed.

Start project or agent work with [the consolidated context](Documentation/ProjectContext.md). It links the recovered requirements, code review criteria, invariants and evidence limits; use the current root checkout as the development source.

Keep every asset with its `.meta`. Move assets through Unity so GUIDs remain stable. The game has one runtime assembly (`CapsuleGame.Runtime`) and one Editor assembly (`CapsuleGame.Editor`); keep Editor dependencies out of runtime. Preserve the existing namespaces and serialized types unless the change includes a tested migration.

Before submission run `python3 -B Scripts/capsule.py check` and `python3 -B -m unittest discover -s Scripts/tests -t Scripts`, plus the `ruff`, `pyright` and `python-coverage` commands of `Scripts/capsule.py`. Run the regression/build workflow for changes to code, assets, dependencies or project settings. Network input/state/protocol changes require multiplayer verification; SDK timing changes also require the timing checks and an explicit review of the local patch. Follow [BuildAndValidation](Documentation/BuildAndValidation.md).

Update the relevant current documentation in the same change. Historical reports and evidence archives describe the conditions at their creation; do not rewrite them to imply a new run. Coordinate concurrent edits to the same scene/prefab and inspect merge results in Unity. This repository does not route Unity YAML files (`.asset`, `.prefab`, `.unity`) through UnityYAMLMerge. On the 6000.6.8f1 editor, a merge with `--force` duplicated a list entry when two branches changed the same list element, in a ScriptableObject, a prefab and a scene, and still exited 0; changes to different elements merged correctly. Resolve conflicts in Unity and check the merged values there.

Use four spaces for C# and the committed `.editorconfig`. Keep formatting-only changes separate from behavior changes. Do not introduce computer-specific paths, generated caches, build executables, credentials or local workspace settings.

The embedded SDK is a maintained dependency. Follow [the SDK decision](Documentation/Decisions/0001-PatchedPurrDiction.md) before updating it. Maintained tooling lives under `Scripts`; migration-only and historical desktop helpers are not prerequisites for everyday development.
