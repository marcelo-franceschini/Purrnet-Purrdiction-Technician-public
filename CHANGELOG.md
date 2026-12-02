# Changelog

SemVer 2.0.0 automated releases start from baseline `0.2.7` (reconciling historical `V0.2.0.7`); see [ReleaseProcess](Documentation/ReleaseProcess.md).

## Git repository migration

- Put the Unity project at the Git root and preserve asset metadata and gameplay baseline V0.2.0.7.
- Pin PurrNet's resolved revision and retain the patched embedded PurrDiction source.
- Separate runtime and Editor assemblies and adapt release inspection to the runtime assembly.
- Add portable environment/repository checks, maintained build verification, onboarding and contributor guidance.
- Keep current documentation and historical reports versioned; store historical evidence ZIPs with Git LFS.
- Restore URP's temporary player-serialization cache to its Editor representation while preserving the full source-drift guard.

See [the migration record](Documentation/Migration.md) for executed validation and limitations. Earlier gameplay changes are recorded in [Releases](Documentation/Releases.md) and [versioned release documents](Documentation/History/Releases).
