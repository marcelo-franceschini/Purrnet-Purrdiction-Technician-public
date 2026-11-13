# Build and validation

Supported target: **Windows x64 Mono client and dedicated server**, Unity **6000.6.8f1** with Windows Dedicated Server Build Support. Keep the tested checkout closed in Unity. All paths are relative to the repository; supply `-ProjectPath` when invoking a script from another directory.

**Estado conferido em 2026-11-13:** seguir a [síntese de validação](ValidationStatus.md). O gate integrado e as cargas curtas passaram no candidato 17ca184…; o relatório local posterior registrou aceite funcional concluído. Capacidade global continua INCOMPLETE: diagnóstico de 30 clientes com 87 ações legais ausentes e CPU média de 98,834% > 85%; matriz/soak NOT RUN. Esta revisão documental não executou testes. Não repetir gate, builds ou aceite já aprovado com fonte igual sem mudança ou problema novo que justifique. O [handoff Luna](Luna-AcceptanceHandoff-2026-11-10.md) é histórico; o [estado da migração](AIWorkflow/MigrationStatus.md) define a autorização atual.

On Windows, launch Unity verification under the same Windows user as the licensed Unity Hub session. Codex's isolated `CodexSandboxOffline` account could not access that session's Licensing Client IPC endpoint; launching the runner outside the sandbox as the desktop user resolved the startup failure. Request the corresponding execution permission rather than resetting the desktop license. See the [2026-11-10 continuation](UnityRunner-LunaHandoff-2026-11-10.md).

Use a resolved project path of at most 97 characters. The pinned Unity Mono import/build APIs fail on required package/player paths beyond the Windows path limit. CI prepares an independent short checkout of the exact commit using `New-VerificationCheckout.ps1`; it shares only Git objects and inherits no Library or builds. Existing verification attempts are preserved.

## Identidade e licenciamento na migração

GitHub deve usar kenzorxuauj; Unity deve corresponder ao login Google joaocolitti. CLI e Hub mantêm sessões distintas. Ativação local permite usar o Editor na máquina; não é licença vinculada à pasta do projeto. Verificar conta, licença e instância correta antes de controlar Unity. Falta de acesso no usuário isolado do agente não autoriza redefinir a licença desktop. Não houve troca de conta/ativação nesta revisão.

O digest de verificação inclui todo Scripts. Alterar o classificador de raiz para instruções comuns ou adicionar automação muda a identidade; planejar checks e endpoints correspondentes antes de reutilizar recibos. Não alterar o algoritmo ou os critérios para preservar artificialmente um PASS antigo.

## Full maintained gate

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -Full
```

An alternate installation can be selected using `-EditorPath '<path to Unity.exe>'`. The script validates the repository/environment, runs the eight gameplay/SDK gates plus the Editor tooling regression, builds four variants, inspects ordinary release assemblies, and runs movement/admission and combat smoke scenarios using separate server/client processes. Exceptions and nonzero Editor exits fail the gate.

Use `-Full` to include the independent authority scenarios, impaired combat, modifier matrices at baseline and 80/20/2 impairment, and the controlled timing matrix. The default remains the shorter regression/build/smoke scope. Both scopes produce a receipt under `TestResults/Verification`; neither qualifies capacity, ordinary-release interaction or another physical PC.

Full verification also tests actual non-loopback admission denial using an active IPv4 address on the same machine. It does not contact another host. Without a suitable local interface it fails explicitly. Each attempt retains its own Editor log, source identity and last phase; `-EditorAllocationDiagnostics` enables native temporary-allocation callstacks for investigation.

The script also runs the positive/negative verifier controls. Run these alone using `Scripts/Tests/Test-VerificationTools.ps1`. They reject inconsistent timing journals, malformed metadata, altered player files and incomplete JUnit evidence.

For regression checks without player builds:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ChecksOnly
```

The gameplay/SDK suites are `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing` and `input-clock-sdk`; `tooling` adds four Editor regression cases. `ability-example` covers the 28 definitions, input/state, selection/modifier commitment and original radial/pulse lifecycle; `ability-next` covers piercing/emission/pass ledgers, finite cone/ring queries, new channel/area lifecycles and lunge collision. These custom gates produce JUnit XML; Unity Test Runner does not automatically discover them. The historical V0.2.0.7 total is 1,766 assertions; see [Migration](Migration.md). The [new ability receipt](Evidence/AbilityNext-2026-11-10/README.md) records 2,037 fast checks and short host/client scenarios. O estado da qualificação longa é o de ValidationStatus; não iniciar etapas dependentes após FAIL/INCOMPLETE; these checks do not qualify player builds, impairment, capacity or final animation assets.

Builds are written under `Build/V0.2.0.7/{smoke,release}/{client,server}`. Each directory contains `CapsuleLab.exe` and `build-manifest.json`. Reports are under `TestResults`; these outputs are ignored. Source changes invalidate the recorded digest, so rebuild matching endpoints after editing source or settings.

New manifests use schema 2, with a shared build runId and a SHA-256 inventory of every player file. Generation uses fresh staging and invalidates an earlier manifest before building. Standalone runners reject earlier manifest schemas, modified files, incompatible variants, and source drift. Publication keeps the destination directory in place, verifies copied files and publishes the complete manifest last. Staging trees and quarantined obsolete files are retained; the runners select only the verified destination inventory.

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

Use `Compare-InputObservation.ps1 -ControlRoot '<off>' -ObservedRoot '<on>'` for the paired observer gate. The complete sequential capacity procedure is `Invoke-CapacityQualification.ps1 -ProjectPath .`; it fixes the progression, all repetitions and the two-hour soak from `qualification-profile.json`. Every run enters the ledger before launch. `Test-LoadQualification.ps1` requires the fixed budgets, full client/journal agreement and sufficient measurement coverage. A failed or incomplete stage stops the sequence.

## CI

The GitHub source-check workflow validates the tracked source boundary and metadata without importing Unity or downloading evidence archives. The Windows Unity workflow is manually dispatched on a prepared self-hosted runner labelled `unity-6000.6.8f1`. It requires the exact licensed Editor and server module; configure that runner before expecting remote builds. Historical desktop/input-capture helpers are not advertised as headless CI gates.

The optional `run_capacity` input adds a separate sequential capacity job with a 360-minute timeout after functional verification. It is disabled by default; a passing functional job does not imply that capacity ran.

Configure repository branch protections in GitHub after the desired checks have run. Local migration results and a static CI check do not imply that a remote Unity runner has been configured.

## Independent reproduction

Clone a committed revision to another directory without copying `Library`, `Build`, `TestResults` or the original UVCS workspace. Run the full gate, inspect reports and check `git status --porcelain` afterwards. Compare endpoint source/configuration identities. A second-PC run remains a separate environment verification; this repository records the checks actually performed, without promising byte-identical binaries across machines.
