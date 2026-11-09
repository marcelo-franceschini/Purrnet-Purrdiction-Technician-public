# Git migration evidence, 2026-11-09

The [structured receipt](validation.json) identifies the tested source commit, common source/configuration digests, suite counts, multiplayer scenarios and limitations. [The migration record](../../Migration.md) explains the implementation and the initial SRP serialization failure that was corrected before the final passing run.

[validation.zip](validation.zip) contains 45 entries: regression XML, four build manifests, release inspection, multiplayer results and controlled timing evidence, plus a manifest of entry sizes and SHA-256 hashes. Creation verified every listed entry's size and hash after reading it back from the ZIP.

- Archive size: 218,887 bytes.
- SHA-256: `edf54594344b5564271d545dbf0e11e6b1d31b1fb1125c8724f48a2ffbb84ee2`.
- Tested source commit: `4f9da523bef087f5625eb517ae2122e7a684938d`.
- Source digest: `e9e29f1547654543e68442c7996d7624a731a8f6ef58631046d23742847a2f03`.

This is optional Git LFS evidence, not a dependency of compilation or gameplay. Run `git lfs pull` to retrieve its contents if the checkout was made with smudging disabled. No executable player builds, raw Editor logs, credentials or desktop captures are included in this archive. This local-checkout validation is not a physical second-PC or production deployment qualification.
