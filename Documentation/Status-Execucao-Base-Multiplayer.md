# Status de Execução — Base Multiplayer, CI, Diagnóstico e Hospedagem Online

- **Branch base:** `main` (`2f1295198304e4153aca25d8c059d1600ecfcc24`)
- **Estratégia Git (atualizada 2026-12-02):** PR único `feat/base-multiplayer` -> `main` (branches empilhadas mantidas locais como histórico); `main` permanece intacta. Acompanhamento cronológico em [Diario-Execucao-Base-Multiplayer.md](Diario-Execucao-Base-Multiplayer.md).
- **Ambiente local observado (2026-12-01, superado em 2026-12-02):** inicialmente sem Unity, `pwsh`, `appimagetool` e `gh` autenticado.
- **Ambiente local em 2026-12-02:** Linux x86_64 (`cachyos`), `python3` 3.14.10, `dotnet` SDK 10.0.114, `gh` autenticado (`push` sem `admin` em `kenzorxuauj/...`), Unity `6000.6.8f1` com módulos Linux (client + Dedicated Server) e Windows (Mono + Dedicated Server) instalados nesta run, `pwsh` 7.7.0 e `appimagetool` build 370 em `~/.local` (checksums conferidos). **Ausentes:** `actionlint`, `yamllint`, `ruff`, host Windows, segunda rede física.

> [!NOTE]
> Legenda de critérios de aceite:
> - `[x]` **Concluída e comprovada por execução** após a última edição relevante no ambiente atual.
> - `[ ]` **Implementação concluída / validação externa pendente** (ou `Em andamento` / `Bloqueada por permissão externa` / `Trabalho futuro`) quando depender de Unity `6000.6.8f1`, `pwsh`, Windows, `appimagetool`, sessão `gh`/admin ou segunda rede.

---

## Fase 0 — Preparação e Rastreamento

- [x] `F0-T1` **Concluída** — Conferir `git status` e `HEAD` (`2f12951`), preservar `Documentation/Prompt-Execucao-Base-Multiplayer.md` e criar branch inicial empilhada `feat/infra-crossplatform-ci` mantendo `main` intacta.
  - *Evidência:* `git rev-parse main` -> `2f1295198304e4153aca25d8c059d1600ecfcc24`; `git checkout -b feat/infra-crossplatform-ci` executado com preservação do arquivo staged.
- [x] `F0-T2` **Concluída** — Ler `Documentation/AGENTS.md`, `Documentation/ProjectContext.md`, invariantes/validadores (`ControllerContractValidator.cs`, `CombatContractValidator.cs`, `TrainingHudAuthoring.cs`) e inspecionar branches de referência (`847fb7a`, `f30fcf5`, `c499761`, `b95bd2a`, `0c1df4c`).
  - *Evidência:* Leitura completa de todos os contratos, validadores e diffs das branches de referência concluída antes de qualquer edição.
- [x] `F0-T3` **Concluída** — Criar `Documentation/Status-Execucao-Base-Multiplayer.md` antes de editar qualquer código ou workflow.
  - *Evidência:* Este arquivo criado em `feat/infra-crossplatform-ci` previamente a todas as modificações de Fase 1–4.

---

## Fase 1 — Governança, Conventional Commits, Porte Multiplataforma e CI Base (`feat/infra-crossplatform-ci`)

- [x] `F1-T1` **Concluída e comprovada (Linux, 2026-12-02)** — Portado seletivamente de `847fb7a` / `6647ef2`: `PredictedRigidbody.cs`, `PredictedRigidbody2D.cs`, `ParrelSync/{ClonesManager,Preferences}.cs`, `Decisions/0001-PatchedPurrDiction.md`, auditorias (`AuthorityAcceptanceAudit.cs`, `AuthorityIngressAudit.cs`, `CombatLoadScenario.cs`), `Verification.Common.ps1`, `Analyze-InputTiming.ps1`, `Analyze-InputPipeline.ps1`, `Compare-InputObservation.ps1`, `Invoke-CombatLoad.ps1`, `Measure-LoadReliability.ps1`, `Test-LoadQualification.ps1`, `Invoke-CapacityQualification.ps1`, `New-VerificationCheckout.ps1`, `qualification-profile.json`, `Test-VerificationTools.ps1`; excluídas as 26 habilidades experimentais e `ToolingChecks.cs`.
  - *Evidência (2026-12-02, Linux):* `pwsh Scripts/Tests/Test-VerificationTools.ps1` -> `PASS 56 verifier controls`; `Invoke-ControllerVerification.ps1 -ChecksOnly -Target Linux` -> `status PASS`, 9 suítes, 1.783 casos, 0 falhas (commit `168242e`).
  - *Pendente (validação externa):* Executar `pwsh -NoProfile -File ./Scripts/Tests/Test-VerificationTools.ps1` e `pwsh -NoProfile -File ./Scripts/CI/Invoke-ControllerVerification.ps1 -ChecksOnly` em ambiente com `pwsh` 7+ e Unity `6000.6.8f1`; critério: saída 0 e JUnit `verification-tools.xml` + 8 suítes `*-checks.xml` sem falhas; arquivar `TestResults/VerificationTools/` e `TestResults/Verification/`.
- [ ] `F1-T2` **Implementação concluída / validação externa pendente** — Portado `ControllerBuild.cs` (`F05` schema v2 staging atômico + suporte `StandaloneLinux64` sem `CAPSULE_COMBAT_DIAGNOSTICS` em `release`, filtro de `__pycache__`/`.pyc` em `SourceFiles()`, 8 suítes contratuais), `SmokeMonotonicClock.cs` (`CLOCK_MONOTONIC` em Linux) e `Scripts/Linux/` (`launch.sh`, `package-appimage.sh`, `capsule-lab.svg`, `tests/{peers,standalone_smoke,combat_smoke,load}.py` com `PYTHONDONTWRITEBYTECODE`, `LAB_PIN=1`, `LAB_HIDE_INPUT=1`, `--input-trace`, 33 casos/36 casts no `combat_smoke.py`, sem `__pycache__` nem paths pessoais).
  - *To-do / possibilidade (2026-12-02):* validar Windows no Docker `WinApps` (`dockur/windows`) **sem alterar o contêiner original**: clonar o volume `winapps_data` (~25 GB) para um volume descartável, montar só uma pasta vazia, rodar smoke dos `.zip`, `Test-Repository`, `Test-VerificationTools` e teste cruzado Windows↔Linux, e apagar o clone. Não substitui o teste em duas redes nem um runner Windows de build Unity.
  - *Parcial (2026-12-02):* Linux comprovado (`-Target Linux` completo `PASS`, smoke standalone e combate). Windows: build + `Test-ReleaseAssemblies` OK, mas o smoke do `.exe` exige host Windows.
  - *Pendente (validação externa):* Executar `Invoke-ControllerVerification.ps1 -Target Linux` e `Invoke-ControllerVerification.ps1 -Target Windows` em ambiente com Unity `6000.6.8f1` + `Linux Build Support (Mono)` / `Linux Dedicated Server Build Support` / `Windows Dedicated Server Build Support` e `pwsh` 7+; critério: `Test-ReleaseAssemblies.ps1` aprovado em ambos SOs sem símbolos proibidos e smoke `standalone_smoke.py` / `combat_smoke.py` aprovados; arquivar `TestResults/Release/` e `TestResults/Linux/`.
- [ ] `F1-T3` **Implementação concluída / validação externa pendente** — Convertidos todos os scripts de `Scripts/Tools/` e `Scripts/CI/` para execução nativa Linux e Windows (`pwsh` 7+ e compatibilidade PS 5.1; removidos `Unity.exe`, `.exe`, `Win32NT` e P/Invoke exclusivo de `kernel32.dll`; adicionados `/proc/meminfo`, `/proc/stat`, `Format-PeerArgument`, `Start-VerificationPeer`, `-Target Windows|Linux`, `Test-Repository.ps1` com detecção de `/home/<user>/` e `__pycache__`) + wrappers `bash`/`python3 -B` (`test-repository.sh`, `run-pwsh.sh`, `verify_repo.py`).
  - *Parcial (2026-12-02):* `pwsh` 7.7.0 no Linux: 22 `.ps1` sem erro de AST, `Test-Repository`, `Test-VerificationTools` e `Test-Environment -Target Linux|Windows` `PASS`. Falta executar em Windows.
  - *Evidência local executada:* `python3 -B Scripts/Tools/verify_repo.py` -> `{"passed": true, "assetEntries": 141, "assetGuids": 141, "gitIndexChecked": true}`; `bash -n Scripts/Tools/*.sh Scripts/Linux/*.sh .github/governance/*.sh` -> exit 0.
  - *Pendente (validação externa):* Executar `pwsh -NoProfile -File ./Scripts/Tests/Test-VerificationTools.ps1` no Linux e Windows (`pwsh` 7+ ausente localmente) e `pwsh -NoProfile -File ./Scripts/Tools/Test-Environment.ps1 -Target Linux|Windows` onde Unity `6000.6.8f1` estiver instalado.
- [ ] `F1-T4` **Implementação concluída / validação externa pendente** — Criados `Scripts/CI/Package-Builds.ps1` e `Scripts/Linux/package-appimage.sh` gerando Windows `.zip` (com `.bat`) e Linux `.tar.gz` + `.AppImage` (com `AppRun`, `.desktop`, `capsule-lab.svg` e nota de `--appimage-extract-and-run` para hosts sem `libfuse2`).
  - *Parcial (2026-12-02):* Linux: `.tar.gz` + `.AppImage` gerados e `release_package_smoke.py` -> `passed true` (ambos exit 0). Windows: `.zip` gerados (`.bat`, `build-manifest.json`, `server-config.example.json`), execução não testada.
  - *Pendente (validação externa):* Executar `Package-Builds.ps1 -Target Linux` (com `appimagetool` instalado) e `Package-Builds.ps1 -Target Windows` após builds `release` da Unity; critério: geração e execução de `.zip`, `.tar.gz` e `.AppImage --appimage-extract-and-run`.
- [ ] `F1-T5` **Implementação concluída / validação externa pendente** — Evoluídos `.github/workflows/` (`pr-title.yml`, `source-checks.yml`, `unity-build-and-smoke.yml`, `pr-unity.yml`, `unity-windows.yml`) com `concurrency`, `GIT_LFS_SKIP_SMUDGE=1`, ações fixadas por SHA 40-hex, lint `.editorconfig` no diff (`check_formatting.py`), `check_workflows.py`, `ast.parse` Python, `bash -n`, AST PowerShell, testes offline, matriz `[windows, linux] × [client, server]`, cache `Library/` + `appimagetool`, modo `self-hosted` e `game-ci` (`6000.6.8f1`), e upload de artefatos temporários de PR.
  - *Evidência local executada:* `python3 -B Scripts/CI/check_workflows.py .`, `python3 -B Scripts/CI/check_formatting.py --project-path .`, `git diff --check` e `ast.parse` em todos `.py` -> exit 0.
  - *Pendente (validação externa):* Executar `actionlint` / `yamllint` e rodar um PR real no GitHub Actions com `UNITY_EXECUTION_MODE` (`self-hosted` ou `game-ci`) e secrets configurados; arquivar links/logs das runs verdes.
- [ ] `F1-T6` **Implementação concluída / bloqueada por autenticação externa (`gh auth`)** — Criados `.github/governance/apply-branch-protection.sh` e `Documentation/Governance.md` (bloqueio de push direto inclusive admins, PR exclusivo, 0 aprovações, squash merge, auto-delete, bloqueio de force push/exclusão).
  - *Verificado (2026-12-02):* `gh api repos/kenzorxuauj/Purrnet-Purrdiction-Technician --jq .permissions` -> `admin:false, push:true`; `GET branches/main/protection` -> 404. **Bloqueada por permissão externa.** Comando para o administrador: `./.github/governance/apply-branch-protection.sh kenzorxuauj/Purrnet-Purrdiction-Technician main`.
  - *Evidência local executada:* `gh auth status` -> `You are not logged into any GitHub hosts. To log in, run: gh auth login`.
  - *Pendente (ação administrativa):* Autenticar `gh auth login` como admin do repositório e executar `./.github/governance/apply-branch-protection.sh kenzorxuauj/Purrnet-Purrdiction-Technician main` (e definir `REQUIRED_CHECKS` após o primeiro PR verde; se repositório privado retornar HTTP 403, ativar Rulesets ou plano compatível).
- [x] `F1-T7` **Concluída** — Atualizados `README.md`, `Documentation/GettingStarted.md` e `Documentation/BuildAndValidation.md` refletindo Linux x86_64 e Windows x64, `pwsh`/`bash`, módulos Unity e secrets/variáveis (`UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `RELEASE_PLEASE_TOKEN`, `UNITY_EXECUTION_MODE`, `UNITY_BUILDER_IMAGE`).
  - *Evidência:* `python3 -B Scripts/Tools/verify_repo.py` e `python3 -B Scripts/CI/check_formatting.py --project-path .` aprovados após edição.

---

## Fase 2 — Versionamento (Release Please) e Releases Automatizadas (`build/release-please-semver`)

- [x] `F2-T1` **Concluída** — Documentada a decisão SemVer (`0.2.0.7` -> `0.2.7` baseline -> próximo corte planejado `0.3.0`, rejeitando reset para `0.0.1` e preservando integralmente o histórico em `Documentation/Releases.md`) em `Documentation/ReleaseProcess.md`.
  - *Evidência:* `python3 -B Scripts/Tools/verify_repo.py` e `python3 -B Scripts/CI/check_formatting.py --project-path .` aprovados após edição.
- [x] `F2-T2` **Concluída e comprovada (Linux, 2026-12-02)** — Criados `release-please-config.json` e `.release-please-manifest.json` (`0.2.7`), atualizados `ControllerContract.cs` (`0.2.7` + `// x-release-please-version`), `ProjectSettings/ProjectSettings.asset` (`bundleVersion: 0.2.7 # x-release-please-version`), `CHANGELOG.md` (preservando `## Git repository migration`) e checagens de sincronia em `Scripts/Tools/Test-Repository.ps1` + `Scripts/Tools/verify_repo.py` (`$rootFiles`/`ROOT_FILES` e paridade de versão/marcador).
  - *Evidência (2026-12-02):* `pwsh Test-Repository.ps1` -> `passed True, 144/144`; `Test-ReleaseAssemblies` Linux/Windows `PASS` com `Release 0.2.7`. **Mudança de desenho:** o Unity remove o marcador `x-release-please-version` de `ProjectSettings.asset`; o asset saiu de `extra-files` e só a paridade é exigida (ver `ReleaseProcess.md`).
  - *Evidência local executada:* `python3 -B Scripts/Tools/verify_repo.py` (`gitIndexChecked` e checagem de versão/marcador `0.2.7`) e `python3 -B Scripts/CI/check_workflows.py .` (validação JSON) aprovados.
  - *Pendente (validação externa):* Executar `pwsh -NoProfile -File ./Scripts/Tools/Test-Repository.ps1` e `pwsh -NoProfile -File ./Scripts/Tests/Test-VerificationTools.ps1` em ambiente com `pwsh` 7+, além de compilar cliente/servidor na Unity `6000.6.8f1` validando `ControllerContract.Release == "0.2.7"` via `Test-ReleaseAssemblies.ps1`.
- [x] `F2-T3` **Concluída e comprovada (Linux, 2026-12-02)** — Auditada a leitura dinâmica da versão a partir de `ControllerContract.cs` (`Get-ProjectReleaseVersion` em `Scripts/CI/Verification.Common.ps1` e `project_release()` em `Scripts/Linux/tests/peers.py`) e alinhado `Scripts/Tests/Test-VerificationTools.ps1` para `0.2.7` (zero referências fixas a `0.2.0.7` em scripts).
  - *Evidência (2026-12-02):* `Test-ReleaseAssemblies` (Linux e Windows) `PASS`; `Package-Builds.ps1` gerou `CapsuleLab-*-v0.2.7.*` (Linux `.tar.gz`/`.AppImage`, Windows `.zip`).
  - *Evidência local executada:* `rg` nos diretórios `Scripts/`, `.github/`, `Assets/` e `ast.parse` em `Scripts/**/*.py` sem ocorrências residuais em código/scripts.
  - *Pendente (validação externa):* Executar `Scripts/CI/Test-ReleaseAssemblies.ps1` e `Scripts/CI/Package-Builds.ps1` após build Unity real confirmando artefatos `V0.2.7` e `CapsuleLab-*-v0.2.7.*`.
- [ ] `F2-T4` **Implementação concluída / validação externa pendente** — Criado `.github/workflows/release-please.yml` com `googleapis/release-please-action` (pinado por SHA), encadeamento pós-`release_created == 'true'` reutilizando `.github/workflows/unity-build-and-smoke.yml` na tag criada (`ref`, `artifact_prefix: release`), geração de `SHA256SUMS.txt` e upload via `gh release upload --clobber`, além de documentação sobre `GITHUB_TOKEN` vs `RELEASE_PLEASE_TOKEN` em `Documentation/ReleaseProcess.md`.
  - *Evidência local executada:* `python3 -B Scripts/CI/check_workflows.py .` -> `PASS offline workflow SHA pinning and JSON syntax checks.`
  - *Pendente (validação externa / ação administrativa):* Rodar `actionlint` no CI/localmente, configurar opcionalmente `RELEASE_PLEASE_TOKEN` nas secrets do repositório caso queira checks automáticos no PR do Release Please, e validar um ciclo completo de PR de release + publicação de release no GitHub Actions.

---

## Fase 3 — Multiplayer Online pela Internet e Cross-OS (`feat/private-internet-multiplayer`, Marco 2)

- [x] `F3-T1` **Concluída e comprovada (Linux, 2026-12-02)** — Criado `Assets/Game/Runtime/SessionConfig.cs` (+ `.meta` único) com `SessionAccessMode` (`Loopback` vs `PrivateInternet`), `SessionBootRole` (`Auto`, `InteractiveMenu`, `Host`, `DedicatedServer`, `Client`), leitura de `server-config.json` (inclusive `-config`, diretório `$APPIMAGE`, diretório do executável e `persistentDataPath`), flags CLI (`-host`, `-server`, `-connect`/`-address`, `-port`, `-token`, `-allowInternet`, `-maxPlayers`, `-sessionName`, `-timeout`), preferência IPv4 em DNS (`ResolveEndpoint`) e hash SHA-256 sem expor segredo bruto.
  - *Evidência (2026-12-02):* `TestResults/session-network-checks.xml` -> `tests=17 failures=0` na Unity `6000.6.8f1`. A compilação revelou e corrigiu `CS0246 DenialKind` e `CS1061 timeoutInSeconds`.
  - *Pendente (validação externa):* Compilar e executar `SessionNetworkChecks.Run()` na Unity `6000.6.8f1`; critério: `TestResults/session-network-checks.xml` com 0 falhas.
- [x] `F3-T2` **Concluída e comprovada (Linux, 2026-12-02)** — Atualizados `ControllerContract.cs` (`Protocol = 10`, `LabDenial` estendido no fim com `InvalidToken`, `ServerFull`, `LabAdmission` com `tokenProof`) e `LocalLabAuthenticator.cs` (`EvaluateAdmission` com comparação em tempo constante `SessionConfig.FixedTimeEquals`, limite dinâmico `MaxPlayers`, modo `Loopback` vs `PrivateInternet`, preservando `Permits(IPAddress)` e `LabDenial.LocalOnly`).
  - *Evidência (2026-12-02):* suíte `authority` 913 casos/0 falhas e `Invoke-StandaloneSmoke` Linux: `reject-protocol/config/content` negados sem pawn, rejoin OK. O smoke `-NonLoopbackAddress` (`-Full`) não foi executado.
  - *Pendente (validação externa):* Rodar `Invoke-ControllerVerification.ps1` (incluindo `CapsuleMotorChecks`, `SessionNetworkChecks` e `Invoke-StandaloneSmoke.ps1`) na Unity `6000.6.8f1`; critério: admissão loopback/privada/negativa com códigos esperados e 0 regressões.
- [ ] `F3-T3` **Implementação concluída / validação externa pendente** — Atualizado `LabSessionBootstrap.cs` aplicando configuração em runtime sem alterar os valores serializados de `ControllerLab.unity` exigidos por `ControllerContractValidator.ValidateLab()`, bloqueando auto-start loopback no cliente desktop interativo sem flags (`InteractiveMenu`), deferindo integralmente quando `-capsuleSmoke`/`-labBot` estiver presente, verificando conflito síncrono de porta UDP (`TryCheckUdpPortAvailable`), emitindo banner estruturado (sem vazar token) e encerramento limpo (`Application.quitting` + `Console.CancelKeyPress`).
  - *Parcial (2026-12-02):* servidor dedicado: banner `[CapsuleServer] Ready`, sem vazar token e encerramento limpo por `SIGTERM` comprovados no smoke de pacotes; smoke `-capsuleSmoke` OK. Menu interativo do cliente não verificado visualmente.
  - *Pendente (validação externa):* Executar build `release` cliente desktop (verificando menu inicial desconectado), servidor dedicado `-server` (verificando banner + `SIGTERM`/`Ctrl+C`) e smoke completo `-capsuleSmoke`.
- [ ] `F3-T4` **Implementação concluída / validação externa pendente** — Atualizados `SessionOverlay.cs`, `TrainingHud.uxml` e `TrainingHud.uss` (botão `Sessão`, modal Host/Entrar/Lab Local/Desconectar/Reconectar com máscara de senha `isPasswordField`, bloqueio de teclado/ponteiro durante digitação, classificação de erros DNS/porta ocupada/timeout UDP/denials/queda de rede, mantendo `TrainingHudAuthoring.Validate()` intacto) e `ProjectSettings/ProjectSettings.asset` (`1280x720`, `resizableWindow: 1`, `fullscreenMode: 3`, `productName: CapsuleLab`).
  - *Pendente (validação externa):* Executar `TrainingHudAuthoring.Validate()` + teste visual/manual dos fluxos Host, Conectar, Reconectar e controles de combate após fechar o modal em Unity Windows e Linux.
- [x] `F3-T5` **Concluída e comprovada (Linux, 2026-12-02)** — Criados `server-config.example.json` (copiado por `Package-Builds.ps1` e `package-appimage.sh` e incluído em `$rootFiles`/`ROOT_FILES`), `Assets/Game/Editor/SessionNetworkChecks.cs` (+ `.meta`, registrado em `ControllerBuild.RunChecksBatch` e `Invoke-ControllerVerification.ps1`) e `Documentation/Guia-Sessao-Privada.md` (passo a passo Windows/Linux, checksums, firewall, Port Forwarding, CGNAT, Tailscale/ZeroTier, CLI, troubleshooting e nota gamepad/HID).
  - *Evidência (2026-12-02):* `-ChecksOnly -Target Linux` -> `PASS`, `session-network` 17/17. Correção: detecção de porta UDP ocupada em Linux (`ReuseAddress=false`).
  - *Pendente (validação externa):* `pwsh -NoProfile -File ./Scripts/CI/Invoke-ControllerVerification.ps1 -ChecksOnly` em ambiente Unity `6000.6.8f1`.
- [ ] `F3-T6` **Implementação concluída / validação externa pendente (2 redes / cross-OS)** — Auditoria estática cross-OS (`ControllerContract.Fingerprint`, `CombatContract.Identity`, `Protocol = 10`, `LabAdmission`, `UDPTransport` `_useNativeSockets`/`_adaptToEdgegap`, preferência IPv4 em DNS, Mono `.NET Standard 2.1`) documentada na Seção 7 de `Documentation/Guia-Sessao-Privada.md`.
  - *Pendente (validação externa real):* Executar sessão real **Windows Cliente ↔ Linux Servidor** e **Linux Cliente ↔ Windows Servidor** entre duas redes distintas (via Port Forwarding ou Tailscale/ZeroTier) usando builds `release` empacotadas, registrando logs e métricas observadas.

---

## Fase 4 — Diagnóstico O0–O9, Telemetria S4-a, Smoke de Release e Consolidação (`feat/o0-o9-diagnostics-and-s4a`)

- [x] `F4-T1` **Concluída e comprovada (Linux, 2026-12-02)** — Implementada correlação O0–O9 enxuta sob `CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS` (`PredictionManager.InputDiagnostics.cs` + `.meta`, hooks em `PredictionManager.cs`, `InputPipelineJournal.cs` + `.meta` com captura via `SessionConfig` sem depender de `CapsuleSmokeAgent`, `SmokeMonotonicClock.cs`, captura O0 em `CombatInputCapture.cs` / `CapsuleInputReader.cs`, expiração O1 em `CombatCommandDelivery.cs`, O1/O8 em `CapsuleMotor.cs`, O9 aceitação/rejeição em `AbilitySimulation.cs`, O0 simulado em `CombatLoadScenario.cs` e auto-gravação diagnóstica em `CapsuleSmokeAgent.cs` / `LabSessionBootstrap.cs`) + `Analyze-InputPipeline.ps1` com contagem explícita de `"etapa desconhecida"`, atraso/poda e duplicatas sem inferências sem prova física.
  - *Evidência (2026-12-02):* `Analyze-InputPipeline.ps1` sobre `TestResults/Linux/Load-smoke/73bf8015...` (60 FPS, 150±50 ms, 5% loss, `--input-trace`) -> `cohort 21`, `accepted 21`, `lateOrPruned 0`, `etapaDesconhecida 0`, `dropped 0`, `faults 0`, `nativeCallbackFailures 0`.
  - *Evidência local executada:* Checagem sintática C# via Roslyn `csc.dll` + `netstandard.dll` sob defines `[]`, `[UNITY_SERVER]`, `[UNITY_EDITOR;CAPSULE_SMOKE_TESTS;CAPSULE_COMBAT_DIAGNOSTICS]` e `[CAPSULE_COMBAT_DIAGNOSTICS]` sem erros sintáticos/BCL.
  - *Pendente (validação externa):* Rodar `pwsh -NoProfile -File ./Scripts/Tests/Test-VerificationTools.ps1` e `pwsh -NoProfile -File ./Scripts/CI/Invoke-InputTimingMatrix.ps1` (ou `python3 -B Scripts/Linux/tests/load.py --input-trace`) na Unity `6000.6.8f1`; critério: `input-pipeline-analysis.json` com `cohort == accepted + ...` e 0 `faults`/`dropped`/`nativeCallbackFailures`.
- [x] `F4-T2` **Concluída e comprovada (Linux, 2026-12-02)** — Atualizado `Scripts/CI/Test-ReleaseAssemblies.ps1` (`$forbidden` inclui `PredictionManagerInputDiagnostics` e checa classes/tipos aninhados em `CapsuleGame.Runtime.dll` além de `InputPipelineDiagnostics`/`InputPipelineDiagnosticHooks` em `PurrNet.Prediction.dll`).
  - *Evidência (2026-12-02):* `PASS ordinary Linux client/server` (assemblySHA256 `3507a060...`/`1f5543b2...`) e `PASS ordinary Windows client/server` (`f59bbb0f...`/`60015b56...`).
  - *Pendente (validação externa):* Compilar builds `release` Windows/Linux na Unity `6000.6.8f1` e executar `Test-ReleaseAssemblies.ps1 -Target Windows|Linux`; critério: `PASS` sem tipos de smoke/diagnóstico nos binários finais.
- [ ] `F4-T3` **Implementação concluída / validação externa pendente** — Aprimoradas métricas em `SessionOverlay.cs` (`RTT transporte` separado de `Acao -> predicao local` e janela confirmada servidor, tempo de frame suavizado, `starvationJumpsTotal`, skip/rec do relógio, minLead snaps/pauses, rejeições, RAM managed/native vs piso `768 MiB`, cabeçalho de execução) e cabeçalhos `executionHeader` em `Measure-LoadReliability.ps1` e `Analyze-InputPipeline.ps1`.
  - *Pendente (validação externa):* Validar `F1` Lab Inspector em build `release` e diagnostic com cliente conectado em Windows e Linux (`RTT` vs `ação -> resultado visível` legíveis e sem impacto de frame com gaveta fechada).
- [ ] `F4-T4` **Implementação concluída / validação externa pendente** — Criado smoke test real dos pacotes `release` finais sem `CapsuleSmokeAgent`: `Scripts/Linux/tests/release_package_smoke.py` (testa `.tar.gz` e `.AppImage --appimage-extract-and-run` quando presente, subindo servidor com `server-config.json` loopback temporário, handshake cliente válido, rejeição `InvalidToken`, zero vazamento de segredo e encerramento limpo via `SIGTERM`) e `Scripts/CI/Invoke-ReleasePackageSmoke.ps1` (`.zip` Windows / delegação Linux), já integrados em `.github/workflows/unity-build-and-smoke.yml`.
  - *Parcial (2026-12-02):* Linux `package-smoke.json passed true`. Windows pendente.
  - *Evidência local executada:* `ast.parse` em `Scripts/Linux/tests/release_package_smoke.py` e `check_formatting.py` -> exit 0.
  - *Pendente (validação externa):* Gerar pacotes com `Package-Builds.ps1` após build Unity `6000.6.8f1` e executar `python3 -B Scripts/Linux/tests/release_package_smoke.py --dist Dist` (Linux) e `pwsh -NoProfile -File ./Scripts/CI/Invoke-ReleasePackageSmoke.ps1 -Target Windows -DistDirectory Dist` (Windows); critério: `package-smoke.json` com `passed: true`.
- [ ] `F4-T5` **Implementação concluída / validação externa pendente** — Especificado experimento controlado S4-a em `Documentation/S4-a-Controlled-Experiment.md` e criado orquestrador `Scripts/CI/Invoke-S4aExperiment.ps1` (`15` vs `60` vs `120 FPS`, `0`/`80±20ms`/`150±50ms`, `0%`/`2%`/`5%`, observador `OFF` vs `ON` <= `5%`, piso `768 MiB`), mantendo constantes PurrDiction intactas até medição real em `60 FPS`.
  - *Parcial (2026-12-02):* `Invoke-S4aExperiment.ps1 -Target Linux -Quick` (2 clientes, 30 s/célula, 18 células). 15/18 `passed`; as 2 de `15 FPS`+`150±50 ms`+`5%` perderam 1–2 de ~19–20 ações (`18/19`, `18/20`), nenhuma perda a `60`/`120 FPS`. Piso de RAM: mínimo livre 49.621 MiB (>= 768). Overhead do observador (`--input-trace` ON vs OFF) oscilou entre -3,6% e +18,5% de CPU com CPU absoluta de ~2%: **ruído, não qualifica o limite de 5%**. Escala reduzida: não decide mudança em PurrDiction (critério exige perda a 60 FPS reais, não observada).
  - *Pendente (validação externa):* Executar `pwsh -NoProfile -File ./Scripts/CI/Invoke-S4aExperiment.ps1 -Target Linux|Windows` após builds `smoke` da Unity `6000.6.8f1`; arquivar `TestResults/S4a/s4a-summary.json`.
- [x] `F4-T6` **Concluída** — Documentadas lacunas arquiteturais e sequência recomendada para o Marco 3 em `Documentation/Marco3-PublicService-Gaps.md`.
  - *Evidência:* Revisão aderente a `Documentation/ProductVision.md` e `Documentation/Guia-Sessao-Privada.md`, validada por `verify_repo.py` e `check_formatting.py`.
- [x] `F4-T7` **Concluída (PR único aberto na run de 2026-12-02; CI remoto acompanhado no PR)** — Gerado roteiro de PRs empilhados em `Documentation/PR-Plan.md`, executadas todas as verificações locais viáveis após a última edição nesta estação Linux e consolidado este documento de status.
  - *Evidência:* Execuções finais registradas abaixo em `feat/o0-o9-diagnostics-and-s4a` sem falhas offline; abertura remota dos PRs e validação em runner com Unity `6000.6.8f1` / `pwsh` / Windows / 2 redes registradas como pendências explícitas.

---

## Registro Cronológico de Verificações Executadas

- **Fase 0 / Fase 1 (`feat/infra-crossplatform-ci`, 2026-12-01):**
  - `python3 -B Scripts/Tools/verify_repo.py` -> `{"passed": true, "assetEntries": 141, "assetGuids": 141, "gitIndexChecked": true}`
  - `python3 -B Scripts/CI/check_workflows.py .` -> `PASS offline workflow SHA pinning and JSON syntax checks.`
  - `python3 -B Scripts/CI/check_formatting.py --project-path .` -> `PASS formatting checks on 48 file(s).`
  - `bash -n Scripts/Tools/*.sh Scripts/Linux/*.sh .github/governance/*.sh` -> exit 0
  - `ast.parse` em todos `.py` (`Scripts/Tools/*.py`, `Scripts/CI/*.py`, `Scripts/Linux/tests/*.py`) -> exit 0
  - `git diff --check` -> exit 0
  - `gh auth status` -> exit 1 (`You are not logged into any GitHub hosts.`)
- **Fase 2 (`build/release-please-semver`, 2026-12-02):**
  - `python3 -B Scripts/Tools/verify_repo.py` -> `{"passed": true, "assetEntries": 141, "assetGuids": 141, "gitIndexChecked": true}`
  - `python3 -B Scripts/CI/check_workflows.py .` -> `PASS offline workflow SHA pinning and JSON syntax checks.`
  - `python3 -B Scripts/CI/check_formatting.py --project-path .` -> `PASS formatting checks on 12 file(s).`
  - `bash -n Scripts/Tools/*.sh Scripts/Linux/*.sh .github/governance/*.sh` -> exit 0
  - `ast.parse` em `Scripts/**/*.py` -> exit 0
  - `git diff --check` -> exit 0
- **Fase 3 (`feat/private-internet-multiplayer`, 2026-12-02):**
  - `python3 -B Scripts/Tools/verify_repo.py` -> `{"passed": true, "assetEntries": 143, "assetGuids": 143, "gitIndexChecked": true}`
  - `python3 -B Scripts/CI/check_workflows.py .` -> `PASS offline workflow SHA pinning and JSON syntax checks.`
  - `python3 -B Scripts/CI/check_formatting.py --project-path .` -> `PASS formatting checks on 20 file(s).`
  - `xml.etree.ElementTree.parse('Assets/Game/UI/TrainingHud.uxml')`, `ast.parse` em `Scripts/**/*.py`, `bash -n` e `git diff --check` -> exit 0
- **Fase 4 (`feat/o0-o9-diagnostics-and-s4a`, 2026-12-02):**
  - `python3 -B Scripts/Tools/verify_repo.py` -> `{"passed": true, "assetEntries": 144, "assetGuids": 144, "gitIndexChecked": true}`
  - `python3 -B Scripts/CI/check_workflows.py .` -> `PASS offline workflow SHA pinning and JSON syntax checks.`
  - `python3 -B Scripts/CI/check_formatting.py --project-path .` -> `PASS formatting checks on 25 file(s).` (re-validado após última edição)
  - `ast.parse` em todos `.py` (`Scripts/**/*.py`), `bash -n Scripts/Tools/*.sh Scripts/Linux/*.sh .github/governance/*.sh` e `git diff --check` -> exit 0
  - Roslyn `csc.dll` (`/usr/share/dotnet/sdk/10.0.114/Roslyn/bincore/csc.dll` com `netstandard.dll`, filtrando referências Unity/PurrNet ausentes) sob `[]`, `[UNITY_SERVER]`, `[UNITY_EDITOR;CAPSULE_SMOKE_TESTS;CAPSULE_COMBAT_DIAGNOSTICS]` e `[CAPSULE_COMBAT_DIAGNOSTICS]` -> 0 erros sintáticos/BCL.
- **Run de continuação (`feat/base-multiplayer`, 2026-12-02):** ver [Diario-Execucao-Base-Multiplayer.md](Diario-Execucao-Base-Multiplayer.md) para horários, comandos e SHAs.
  - `Test-VerificationTools.ps1` -> `PASS 56 verifier controls`; `Test-Repository.ps1` -> `passed True, 144/144`.
  - `Invoke-ControllerVerification.ps1 -ChecksOnly -Target Linux` -> `PASS` (motor 103, combat 101, training 41, shield 31, modifier 304, authority 913, input-timing 173, input-clock-sdk 100, session-network 17; 0 falhas).
  - `Invoke-ControllerVerification.ps1 -Target Linux` -> `PASS` (assemblies, smoke standalone, smoke de combate).
  - `Invoke-ControllerVerification.ps1 -Target Windows` -> builds e `Test-ReleaseAssemblies` `PASS`; smoke do `.exe` não executável no Linux.
  - `Package-Builds.ps1 -Target Linux|Windows`; `release_package_smoke.py --dist Dist` -> `passed true` (tar.gz e AppImage).
  - `Invoke-S4aExperiment.ps1 -Target Linux -Quick` -> 18 células coletadas (ver `F4-T5`).
