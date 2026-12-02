# Status de Execução — Base Multiplayer, CI, Diagnóstico e Hospedagem Online

- **Branch base:** `main` (`2f1295198304e4153aca25d8c059d1600ecfcc24`)
- **Estratégia Git:** Branches empilhadas (stacked branches) por falta de sessão `gh` autenticada nesta estação; `main` permanece intacta.
- **Ambiente local observado (2026-12-01):** Linux x86_64 (`cachyos`), `python3` 3.14.10 (sem `PyYAML`), `dotnet` SDK 10.0.114, `gh` 2.106.0 (não autenticado), `git-lfs` instalado; **ausentes:** Unity Editor `6000.6.8f1` (`237b6593792b`), `pwsh` nativo (`/usr/local/bin/powershell` é wrapper `winapps`), Windows, `actionlint`, `yamllint`, `ruff`, `appimagetool`, segunda rede física.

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

- [ ] `F1-T1` **Pendente** — Portar seletivamente de `847fb7a`: validadores `F01`/`F02` (`Verification.Common.ps1`, `Analyze-InputTiming.ps1`, `Analyze-InputPipeline.ps1`, `Compare-InputObservation.ps1`, `Invoke-CombatLoad.ps1`, `Measure-LoadReliability.ps1`, `Test-LoadQualification.ps1`, `Invoke-CapacityQualification.ps1`, `New-VerificationCheckout.ps1`, `qualification-profile.json`, `Test-VerificationTools.ps1`), fix `PredictedRigidbody*.cs` + `ParrelSync` (`6647ef2`), auditorias (`AuthorityAcceptanceAudit`, `AuthorityIngressAudit`, `CombatLoadScenario`), excluindo as 26 habilidades experimentais e `ToolingChecks.cs`.
- [ ] `F1-T2` **Pendente** — Portar `ControllerBuild.cs` (`F05` publicação atômica schema v2 + suporte Linux x86_64 Mono com `release` Linux **sem** `CAPSULE_COMBAT_DIAGNOSTICS`, mantendo as 8 suítes contratuais e ignorando `__pycache__`/`.pyc` no `SourceDigest`), `SmokeMonotonicClock.cs` (`CLOCK_MONOTONIC`) e `Scripts/Linux/` (`launch.sh`, `bot.sh`, `tests/*` com `PYTHONDONTWRITEBYTECODE=1`, `LAB_PIN=1`, `LAB_HIDE_INPUT=1`, `--input-trace`, sem `__pycache__` nem paths pessoais).
- [ ] `F1-T3` **Pendente** — Converter integralmente `Scripts/Tools/*` e `Scripts/CI/*` para execução nativa Linux e Windows (`pwsh` 7+ / compatível PS 5.1, sem `Unity.exe`/`.exe`/`Win32NT`/`kernel32.dll` exclusivos, `-Target Windows|Linux`, `Test-Repository.ps1` com detecção de `/home/<user>/` e `__pycache__`) + wrappers `bash`/`sh` (`test-repository.sh`, `run-pwsh.sh`, `verify_repo.py`).
- [ ] `F1-T4` **Pendente** — Criar empacotamento multiplataforma (`Scripts/CI/Package-Builds.ps1`, `Scripts/Linux/package-appimage.sh`) para Windows `.zip` e Linux `.AppImage` + `.tar.gz` (com nota de `libfuse2` / `--appimage-extract-and-run`).
- [ ] `F1-T5` **Pendente** — Evoluir `.github/workflows/` (`pr-title.yml`, `source-checks.yml`, `unity-build-and-smoke.yml`, `pr-unity.yml`, `unity-windows.yml`) com `concurrency`, `GIT_LFS_SKIP_SMUDGE=1`, ações fixadas por SHA, lint/formatação no diff, AST PowerShell, testes, matriz `[windows, linux] × [client, server]`, cache, suporte `self-hosted` / `game-ci` (`6000.6.8f1`) e upload de artefatos de PR.
- [ ] `F1-T6` **Pendente** — Gerar governança declarativa da `main` (`.github/governance/apply-branch-protection.sh` e `Documentation/Governance.md`) e tentar consulta/aplicação via `gh` (registrando pendência administrativa caso sem autenticação/permissão).
- [ ] `F1-T7` **Pendente** — Atualizar `README.md`, `Documentation/GettingStarted.md` e `Documentation/BuildAndValidation.md` para Linux x64 e Windows x64, `pwsh`/`bash`, módulos Unity e secrets necessários.

---

## Fase 2 — Versionamento (Release Please) e Releases Automatizadas (`build/release-please-semver`)

- [ ] `F2-T1` **Pendente** — Documentar decisão SemVer (`0.2.0.7` -> `0.2.7` baseline -> `0.3.0`, rejeitando `0.0.1` e preservando `Documentation/Releases.md`) em `Documentation/ReleaseProcess.md`.
- [ ] `F2-T2` **Pendente** — Configurar `release-please-config.json`, `.release-please-manifest.json` (`0.2.7`), `extra-files` com `x-release-please-version` (`ControllerContract.cs`, `ProjectSettings.asset`, `Test-ReleaseAssemblies.ps1`) e `CHANGELOG.md` preservando histórico; atualizar `$rootFiles` em `Test-Repository.ps1` e `verify_repo.py`.
- [ ] `F2-T3` **Pendente** — Unificar leitura dinâmica da versão a partir de `ControllerContract.cs` nos scripts `Scripts/CI/*.ps1` e `Scripts/Linux/tests/peers.py`.
- [ ] `F2-T4` **Pendente** — Criar `.github/workflows/release-please.yml` com `googleapis/release-please-action`, trigger encadeado pós-`release_created` para build oficial Windows/Linux + `SHA256SUMS.txt` + `gh release upload` e documentação de `RELEASE_PLEASE_TOKEN`.

---

## Fase 3 — Multiplayer Online pela Internet e Cross-OS (`feat/private-internet-multiplayer`, Marco 2)

- [ ] `F3-T1` **Pendente** — Criar `SessionConfig.cs` (`Loopback` vs `PrivateInternet`, `server-config.json`, `-config`, flags CLI `-host`/`-server`/`-connect`/`-port`/`-token`/`-allowInternet`/`-maxPlayers`/`-sessionName`, DNS seguro, hash de token sem vazar segredo).
- [ ] `F3-T2` **Pendente** — Atualizar `ControllerContract.cs` (`LabDenial` com `InvalidToken`, `ServerFull`; `LabAdmission` com prova de token) e `LocalLabAuthenticator.cs` (comparação em tempo constante, limite de vagas, preservação de `Loopback`/`LocalOnly` e `Permits(IPAddress)`).
- [ ] `F3-T3` **Pendente** — Atualizar `LabSessionBootstrap.cs` (overrides em runtime preservando `ControllerContractValidator.ValidateLab()`, boot explícito sem auto-start no cliente GUI interativo, banner estruturado e encerramento limpo `SIGTERM`/`SIGINT` no servidor dedicado).
- [ ] `F3-T4` **Pendente** — Atualizar `SessionOverlay.cs`, `TrainingHud.uxml` e `TrainingHud.uss` (painel Host/Entrar/Lab Local, mensagens acionáveis para porta ocupada, DNS, timeout UDP, rejeições e queda, botão Reconectar, mantendo `TrainingHudAuthoring.Validate()` verde) + `ProjectSettings.asset` (`1280x720`, janela redimensionável, `productName: CapsuleLab`).
- [ ] `F3-T5` **Pendente** — Criar `server-config.example.json`, suíte Edit Mode `SessionNetworkChecks.cs` (registrada em `ControllerBuild.RunChecksBatch` e `Invoke-ControllerVerification.ps1`) e `Documentation/Guia-Sessao-Privada.md`.
- [ ] `F3-T6` **Pendente** — Auditar compatibilidade cross-OS Windows ↔ Linux (`Fingerprint`, `CombatContract.Identity`, `Protocol`, `UDPTransport`, Mono) e registrar validação em 2 redes distintas.

---

## Fase 4 — Diagnóstico O0–O9, Telemetria S4-a, Smoke de Release e Consolidação (`feat/o0-o9-diagnostics-and-s4a`)

- [ ] `F4-T1` **Pendente** — Implementar correlação O0–O9 enxuta sob `CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS` (`PredictionManager.InputDiagnostics.cs`, hooks em `PredictionManager.cs`, `InputPipelineJournal.cs`, `CombatInputCapture.cs`, `CombatCommandDelivery.cs`, `CapsuleMotor.cs`, `AbilitySimulation.cs`, `SmokeMonotonicClock.cs`), registrando `"etapa desconhecida"` sem evidência física de rede.
- [ ] `F4-T2` **Pendente** — Atualizar `Test-ReleaseAssemblies.ps1` com novos tipos diagnósticos em `$forbidden` e garantir exclusão em builds `release`.
- [ ] `F4-T3` **Pendente** — Aprimorar métricas em `SessionOverlay.cs` e JSONs (distinção `RTT` vs `ação -> resultado visível`, frame time, server forward p99, CPU/RAM livre piso 768 MiB, `starvationJumpsTotal`, ausentes/atrasados/rejeitados/duplicados, cabeçalho de execução).
- [ ] `F4-T4` **Pendente** — Criar smoke test de executabilidade real dos pacotes `release` finais (`Scripts/CI/Invoke-ReleasePackageSmoke.ps1` + `Scripts/Linux/tests/release_package_smoke.py` sem exigir `CapsuleSmokeAgent` no release).
- [ ] `F4-T5` **Pendente** — Especificar e preparar experimento controlado S4-a (`Documentation/S4-a-Controlled-Experiment.md` + `Scripts/CI/Invoke-S4aExperiment.ps1`), mantendo constantes PurrDiction intactas até execução em `60 FPS`.
- [ ] `F4-T6` **Pendente** — Documentar lacunas e roadmap do Marco 3 em `Documentation/Marco3-PublicService-Gaps.md`.
- [ ] `F4-T7` **Pendente** — Gerar `Documentation/PR-Plan.md`, executar todas as verificações locais viáveis após a última edição e consolidar o relatório final neste documento.

---

## Registro Cronológico de Verificações Executadas

*(Atualizado em tempo real a cada fase.)*
