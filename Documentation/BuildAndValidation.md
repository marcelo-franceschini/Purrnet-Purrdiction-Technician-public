# Build and validation

Supported target: **Windows x64 Mono client and dedicated server**, Unity **6000.6.8f1** with Windows Dedicated Server Build Support. Keep the tested checkout closed in Unity. All paths are relative to the repository; supply `-ProjectPath` when invoking a script from another directory.

## Full maintained gate

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1
```

An alternate installation can be selected using `-EditorPath '<path to Unity.exe>'`. The script validates the repository/environment, runs the eight Editor gates, builds four variants, inspects ordinary release assemblies, and runs movement/admission and combat smoke scenarios using separate server/client processes. Exceptions and nonzero Editor exits fail the gate.

For regression checks without player builds:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ChecksOnly
```

The suites are `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing` and `input-clock-sdk`. They are existing custom gates with JUnit XML, not claims that Unity Test Runner automatically discovers every case. Their declared V0.2.0.7 total is 1,766 assertions; executed results for this migration are recorded in [Migration](Migration.md).

Builds are written under `Build/V0.2.0.7/{smoke,release}/{client,server}`. Each directory contains `CapsuleLab.exe` and `build-manifest.json`. Reports are under `TestResults`; these outputs are ignored. Source changes invalidate the recorded digest, so rebuild matching endpoints after editing source or settings.

## Additional multiplayer scenarios

After matching smoke builds exist:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-AuthoritySmoke.ps1 -ProjectPath .
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-CombatSmoke.ps1 -ProjectPath . -ModifierMatrix
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-InputTimingMatrix.ps1 -ProjectPath . -ImpairedFirst
```

The load runner is maintained for deliberate capacity work; its default 30-client/600-second profile is expensive. Do not interpret its mere presence as a passing result. Long, mixed, impaired and thirty-client lossless qualification remains subject to the limitations in [V0.2.0.7 validation](Input-Fix-ValidationV0.2.0.7.md).

## CI

The GitHub source-check workflow validates the tracked source boundary and metadata without importing Unity or downloading evidence archives. The Windows Unity workflow is manually dispatched on a prepared self-hosted runner labelled `unity-6000.6.8f1`. It requires the exact licensed Editor and server module; configure that runner before expecting remote builds. Historical desktop/input-capture helpers are not advertised as headless CI gates.

Configure repository branch protections in GitHub after the desired checks have run. Local migration results and a static CI check do not imply that a remote Unity runner has been configured.

## Independent reproduction

Clone a committed revision to another directory without copying `Library`, `Build`, `TestResults` or the original UVCS workspace. Run the full gate, inspect reports and check `git status --porcelain` afterwards. Compare endpoint source/configuration identities. A second-PC run remains a separate environment verification; this repository records the checks actually performed, without promising byte-identical binaries across machines.
