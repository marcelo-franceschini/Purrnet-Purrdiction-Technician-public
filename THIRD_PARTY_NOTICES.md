# Third-party notices

This repository includes or resolves the following development dependencies. Their licenses do not select a license for the original game code.

| Dependency | Revision / version | Notice |
| --- | --- | --- |
| PurrNet | `ac449b34c66371911d438db56f8b1bd2a1ecd169` (installed baseline 1.25.0) | [Upstream license at that revision](Documentation/ThirdParty/PurrNet-LICENSE.txt) |
| PurrDiction | Embedded 1.4.1, based on `6b12714dc71beb2a87e7b752f17e728019b3610c`, with project clock correction | [Upstream license at that revision](Documentation/ThirdParty/PurrDiction-LICENSE.txt); [local patch decision](Documentation/Decisions/0001-PatchedPurrDiction.md) |
| ParrelSync | Imported 1.5.3; upstream tag `8072a6094026686562e8a866ca856897a24e9c79` | [Upstream license at that tag](Documentation/ThirdParty/ParrelSync-LICENSE.txt) |

The embedded SDK also contains notices for SoftFloat, libm and FixedPoint. Preserve the license files distributed in their respective `Runtime` subdirectories. Unity-provided packages are restored using their own manifests/licenses; preserve applicable notices when distributing player builds.

No open-source license grant is added here for the original game code. Collaborators should agree with the rights holders on its licensing and distribution terms separately.
