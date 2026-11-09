# Build and validation

Supported target: **Windows x64 Mono client and dedicated server**, Unity **6000.6.8f1** with Windows Dedicated Server Build Support. Keep the tested checkout closed in Unity. All paths are relative to the repository; supply `-ProjectPath` when invoking a script from another directory.

## Full maintained gate

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1
```

An alternate installation can be selected using `-EditorPath '<path to Unity.exe>'`. The script validates the repository/environment, runs the eight gameplay/SDK gates plus the Editor tooling regression, builds four variants, inspects ordinary release assemblies, and runs movement/admission and combat smoke scenarios using separate server/client processes. Exceptions and nonzero Editor exits fail the gate.

Use `-Full` to include the independent authority scenarios, impaired combat, modifier matrices at baseline and 80/20/2 impairment, and the controlled timing matrix. The default remains the shorter regression/build/smoke scope. Both scopes produce a receipt under `TestResults/Verification`; neither qualifies capacity, ordinary-release interaction or another physical PC.

The script also runs the positive/negative verifier controls. Run these alone using `Scripts/Tests/Test-VerificationTools.ps1`. They reject inconsistent timing journals, malformed metadata, altered player files and incomplete JUnit evidence.

For regression checks without player builds:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ChecksOnly
```

The gameplay/SDK suites are `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing` and `input-clock-sdk`; `tooling` adds four Editor regression cases. These are custom gates with JUnit XML, not claims that Unity Test Runner automatically discovers every case. The historical V0.2.0.7 total is 1,766 assertions; executed results for that migration are recorded in [Migration](Migration.md). Current results belong to the candidate receipt.

Builds are written under `Build/V0.2.0.7/{smoke,release}/{client,server}`. Each directory contains `CapsuleLab.exe` and `build-manifest.json`. Reports are under `TestResults`; these outputs are ignored. Source changes invalidate the recorded digest, so rebuild matching endpoints after editing source or settings.

New manifests use schema 2, with a shared build runId and a SHA-256 inventory of every player file. Generation uses staging and invalidates an earlier manifest before building. Standalone runners reject earlier manifest schemas, modified files, incompatible variants, and source drift. Previous outputs remain under quarantined `.previous-*` directories; they are not selected by the runners.

## Additional multiplayer scenarios

After matching smoke builds exist:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-AuthoritySmoke.ps1 -ProjectPath .
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-CombatSmoke.ps1 -ProjectPath . -ModifierMatrix
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-InputTimingMatrix.ps1 -ProjectPath . -ImpairedFirst
```

The load runner is maintained for deliberate capacity work; its default 30-client/600-second profile is expensive. Do not interpret its mere presence as a passing result. Long, mixed, impaired and thirty-client lossless qualification remains subject to the limitations in [V0.2.0.7 validation](Input-Fix-ValidationV0.2.0.7.md).

Load defaults to `-Profile Qualification`, requiring all legal emitted commands to be accounted for by valid acceptances. `-Profile Diagnostic` retains the historical 99% threshold and is explicitly labelled diagnostic. Recovery experiments may intentionally expire commands and do not qualify lossless delivery. Missing performance/journal evidence prevents PASS. The candidate profiles and resource budgets are committed in `Scripts/CI/qualification-profile.json`; see [implementation progress](ReadinessImplementation.md).

`Invoke-CombatLoad.ps1 -InputTrace` enables bounded native/application observation in smoke builds. Compare otherwise equivalent runs without/with the flag before using its evidence for diagnosis. The observer CSV is written only during controlled shutdown and analyzed by `Analyze-InputPipeline.ps1`; collector errors, drops and incomplete accepted-command paths invalidate the analysis. Ordinary assemblies must contain neither `InputPipelineJournal` nor `InputPipelineDiagnostics`. Do not use tracing for the long capacity qualification or infer physical packet identities from repeated window headers.

## CI

The GitHub source-check workflow validates the tracked source boundary and metadata without importing Unity or downloading evidence archives. The Windows Unity workflow is manually dispatched on a prepared self-hosted runner labelled `unity-6000.6.8f1`. It requires the exact licensed Editor and server module; configure that runner before expecting remote builds. Historical desktop/input-capture helpers are not advertised as headless CI gates.

Configure repository branch protections in GitHub after the desired checks have run. Local migration results and a static CI check do not imply that a remote Unity runner has been configured.

## Independent reproduction

Clone a committed revision to another directory without copying `Library`, `Build`, `TestResults` or the original UVCS workspace. Run the full gate, inspect reports and check `git status --porcelain` afterwards. Compare endpoint source/configuration identities. A second-PC run remains a separate environment verification; this repository records the checks actually performed, without promising byte-identical binaries across machines.
