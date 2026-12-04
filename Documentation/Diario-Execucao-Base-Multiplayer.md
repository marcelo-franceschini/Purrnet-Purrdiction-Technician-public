# Diário de Execução — Base Multiplayer (PR único)

- **Início:** 2026-12-02T01:27:43-03:00
- **Branch de integração:** `feat/base-multiplayer` (criada a partir de `feat/o0-o9-diagnostics-and-s4a`, `8ba8b6f`)
- **PR:** [PR 1 em Purrnet-Purrdiction-Technician-public](https://github.com/marcelo-franceschini/Purrnet-Purrdiction-Technician-public/pull/1) (aberto, não mesclado). Repositório público não-fork do mantenedor; o PR 6 em `kenzorxuauj` foi fechado pelo usuário e o PR 1 do fork privado ficou sem uso.
- **Status detalhado:** [Status-Execucao-Base-Multiplayer.md](Status-Execucao-Base-Multiplayer.md)
- **Prompt da run:** [Prompt-Continuacao-Autonoma.md](Prompt-Continuacao-Autonoma.md)

## Quadro de IDs

| ID | Estado | Observação |
| --- | --- | --- |
| F0-T1..T3 | Concluída | Já comprovadas no Status |
| F1-T1 | Validação externa pendente | Exige `pwsh` + Unity |
| F1-T2 | Validação externa pendente | Exige Unity + módulos |
| F1-T3 | Validação externa pendente | Exige `pwsh` |
| F1-T4 | Validação externa pendente | Exige `appimagetool` + builds |
| F1-T5 | Validação externa pendente | Exige CI real |
| F1-T6 | A verificar | `gh api` sem permissão admin |
| F1-T7 | Concluída | |
| F2-T1 | Concluída | |
| F2-T2..T4 | Validação externa pendente | |
| F3-T1..T6 | Validação externa pendente | |
| F4-T1..T5 | Validação externa pendente | |
| F4-T6, F4-T7 | Concluída | |

## Decisões

1. **PR único a partir de `feat/base-multiplayer`.** Alternativa descartada: PRs empilhados (exigiriam branches no remoto e revisão em cadeia). O roteiro empilhado fica em `PR-Plan.md` como histórico.
2. **Subagentes:** a maior parte do trabalho é verificação curta e dependente do contexto; a run começa inline. Delegação só se houver saída grande (logs de Unity) e com `model: haiku`, `effort: xhigh`.
3. **Remoto de push:** `upstream` (`kenzorxuauj/...`), conforme o prompt. `origin` aponta para outro fork e não é usado.

## Subagentes

Nenhum até o momento (inline).

## Ambiente observado (2026-12-02)

- `gh` autenticado (`marcelo-franceschini`), permissões no alvo: `admin=false`, `push=true`.
- Estado inicial: `pwsh`, `appimagetool`, `actionlint` ausentes; `PlaybackEngines/` só com `LinuxStandaloneSupport` (sem variações `server`). Corrigido na run (ver entregas). `actionlint` continua ausente.
- PRs abertos no alvo não deste trabalho: #2 e #5 (drafts), intocados.

## Entregas (cronológico)

- 2026-12-02T01:27:43-03:00 — `git branch feat/base-multiplayer feat/o0-o9-diagnostics-and-s4a` + checkout. HEAD `8ba8b6f6b88a63fa0212b4a79b3a316710fa6a3f`.

- 2026-12-02T01:27:54-03:00 — Passo B (offline): `verify_repo.py` -> `passed: true, assetEntries 144, assetGuids 144`; `check_workflows.py` -> PASS; `check_formatting.py --base main` -> `PASS ... 91 file(s)`; `bash -n` exit 0; `git diff --check` exit 0; 5 títulos `main..HEAD` em Conventional Commits.
- 2026-12-02T01:28:20-03:00 — Passo C: `pwsh` 7.7.0 instalado em `~/.local/opt/powershell` (sha256 `c89d9c68...a0cb` == `hashes.sha256` oficial). `appimagetool` build 370 em `~/.local/bin` (sha256 `e8c1169c...3b03` == digest publicado pela API de releases do GitHub; o projeto não publica arquivo de checksum).
- 2026-12-02T01:28:31-03:00 — Passo D: `pwsh Scripts/Tests/Test-VerificationTools.ps1` -> `PASS 56 verifier controls`. `Test-Repository.ps1` -> `passed True, 144/144, gitIndexChecked True`. AST de 22 `.ps1` -> `bad=0`.
- 2026-12-02T01:28:45-03:00 — `Test-Environment.ps1 -Target Linux|Windows` falha: faltam `linux64_server_*` e `WindowsStandaloneSupport`. Tentando instalar módulos via `unityhub --headless install-modules` (espaço do usuário, sem sudo).
- 2026-12-02T01:39:48-03:00 — Módulos instalados via `unityhub --headless install-modules` (`linux-server`, `windows-server`, `windows-mono`, sem sudo): `All Tasks Completed Successfully`. `Test-Environment.ps1 -Target Linux` -> `passed True`; `-Target Windows` -> `passed True`. Agora `PlaybackEngines/` tem Linux e Windows.
- 2026-12-02T01:40:10-03:00 — Passo G (parcial): `PR-Plan.md` reescrito com a decisão de PR único (roteiro empilhado mantido como histórico).
- 2026-12-02T01:40:20-03:00 — Passo H: `gh api repos/kenzorxuauj/Purrnet-Purrdiction-Technician --jq .permissions` -> `{"admin":false,"maintain":false,"pull":true,"push":true,"triage":true}`; `GET branches/main/protection` -> HTTP 404. `F1-T6` = **Bloqueada por permissão externa** (não aplicado).
- 2026-12-02T01:40:33-03:00 — Passo E, 1ª tentativa: `Invoke-ControllerVerification.ps1 -ChecksOnly -Target Linux` -> `Scripts have compiler errors`. Log do Editor: `LabSessionBootstrap.cs(540,69): error CS0246: DenialKind` (3 ocorrências do mesmo erro). Causa: faltava `using PurrNet.Authentication;`. **Achado real que a checagem sintática com Roslyn não pegou** (referências Unity/PurrNet ausentes). SHA do fix: `d1e663e` (`fix(multiplayer): import PurrNet.Authentication ...`).
- 2026-12-02T01:40:47-03:00 — O Unity reescreveu `Packages/manifest.json` (formato) e `packages-lock.json`, **só adicionando** `com.unity.sdk.linux-arm64`, `com.unity.sdk.linux-x86_64` e `com.unity.toolchain.linux-x86_64-linux` `1.1.1` (conferido por comparação semântica: removidos `{}`, alterados `{}`). Decisão: commitar esse ponto fixo (`d4e67bc`, `build(deps)`), pois o manifesto entra no `SourceDigest` e a verificação falharia com `Source changed during verification`. Alternativa descartada: descartar a mudança (reapareceria a cada abertura do Editor no Linux).
- 2026-12-02T01:41:10-03:00 — Passo E, 2ª tentativa iniciada (`-ChecksOnly -Target Linux`).
- 2026-12-02T01:41:45-03:00 — 2ª tentativa: `error CS1061: 'UDPTransport' does not contain a definition for 'timeoutInSeconds'` (`LabSessionBootstrap.cs:214`; o campo `_timeoutInSeconds` é privado no PurrNet fixado). Decisão: não escrever no transporte (sem reflexão em dependência fixada); `TimeoutSeconds` segue limitando a tentativa de conexão. SHA `2c146f5`.
- 2026-12-02T01:42:10-03:00 — 3ª tentativa: compilou; `SessionNetworkChecks.cs:186` falhou: *occupied UDP port is detected synchronously*. Causa: em Linux/Mono o `UdpClient` de sondagem faz bind mesmo com porta ocupada (reuso de endereço). Fix: `Socket` com `ReuseAddress=false` em `TryCheckUdpPortAvailable`. SHA `46e26b3`.
- 2026-12-02T01:43:00-03:00 — 4ª tentativa falhou antes do Unity em `Test-Repository.ps1:154`: o Unity removeu o comentário `# x-release-please-version` de `ProjectSettings.asset` (reserialização). O updater `yaml` do Release Please 17.11.2 testado localmente também não analisa o asset (`changed false`). Decisão: manter a paridade de versão, **não exigir marcador** no asset e tirá-lo de `extra-files` (SHA `e16ba1d`); sync manual documentado em `ReleaseProcess.md`. Alternativa descartada: marcador dentro de campo textual do asset (gambiarra). `check_workflows.py` passou a ignorar `.vscode`/`.idea` (`3d9c298`); newline final no prompt (`168242e`).
- 2026-12-02T01:44:09-03:00 — **`Invoke-ControllerVerification.ps1 -ChecksOnly -Target Linux` -> `status PASS`, `sourceCommit 168242e`**. Casos por suíte (todas `failures=0`): motor 103, combat 101, training 41, shield 31, modifier 304, authority 913, input-timing 173, input-clock-sdk 100, session-network 17 (total 1.783). `F3-T1`, `F3-T2`, `F3-T5` agora comprovados nesta máquina (compilação + `SessionNetworkChecks`).
- 2026-12-02T01:47:19-03:00 — `Invoke-ControllerVerification.ps1 -Target Linux` (completo) -> `status PASS`, scope `regression-build-smoke`, `sourceCommit 14b1ce9`. Inclui `Test-ReleaseAssemblies` (`PASS ordinary Linux client/server`, assemblySHA256 `3507a060...` / `1f5543b2...`), smoke standalone (movimento, salto/dash, `reject-protocol|config|content`, rejoin) e smoke de combate (6 accepts exactly-once por cliente, shield30).
- 2026-12-02T01:47:36-03:00 — `Package-Builds.ps1 -Target Linux` -> `Dist/` com client/server `.tar.gz` (37,7 MB / 34,6 MB) e `.AppImage` (35,0 MB / 32,1 MB) via `appimagetool` build 370.
- 2026-12-02T01:48:31-03:00 — `release_package_smoke.py --dist Dist`: 1ª execução falhou no AppImage (`Missing clean shutdown marker`, exit -15): o runtime em `--appimage-extract-and-run` não repassa SIGTERM e deixou processos órfãos (3 PIDs do teste, encerrados por mim). Fix: extrair com `--appimage-extract` e executar o `AppRun` (usa `exec`). Reexecução -> `passed: true`; `targz` exit 0, `appimage` exit 0, `secretLeak false`, `InvalidToken` observado. `F1-T4` (Linux) e `F4-T4` (Linux) comprovados.
- 2026-12-02T01:51:00-03:00 — `Invoke-ControllerVerification.ps1 -Target Windows`: builds Windows (cross, no Linux) compilaram e `Test-ReleaseAssemblies` -> `PASS ordinary Windows client/server` (assemblySHA256 `f59bbb0f...` / `60015b56...`). Falhou em `Invoke-StandaloneSmoke.ps1:155` ao tentar executar `CapsuleLab.exe` no Linux: **esperado**, execução do `.exe` exige host Windows -> pendência. `Package-Builds.ps1 -Target Windows` gerou os dois `.zip` (41,5 MB / 40,4 MB) com `.bat`, `build-manifest.json`, `server-config.example.json`.
- 2026-12-02T01:52:00-03:00 — Experimento S4-a (`Invoke-S4aExperiment.ps1 -Target Linux -Quick`: 2 clientes, 30 s por célula) iniciado em segundo plano. É escala reduzida; não decide mudança em PurrDiction.
- 2026-12-02T02:13:00-03:00 — S4-a `-Quick`, 1ª execução (`exit=0`): 16/18 células `passed`, mas **todas as métricas `None`** e diretórios de célula vazios. Causa: `Invoke-S4aExperiment.ps1` procurava `TestResults/Linux/Load-smoke-*`, enquanto `load.py` grava em `TestResults/Linux/Load-smoke/<runId>`. As 2 células `fps15-severe` retornaram `status FAIL` de `load.py` (`reliability: 18/20 accepted`), o que abortava a coleta. Resultado dessa execução **descartado como evidência**. Fix `fix(test): harvest S4-a ...` (commit logo após `d1b...` na branch; ver `git log`): coleta sempre o relatório e só depois sinaliza a falha. 2ª execução iniciada às 02:14.
- 2026-12-02T02:12:00-03:00 — Pergunta do usuário sobre o MD de acompanhamento: este diário já existia e está commitado (não aparece em "git changes").
- 2026-12-02T02:15:00-03:00 — S4-a `-Quick` 2ª execução (`exit=0`, 18 células coletadas). Piso de RAM: mínimo livre 49.621 MiB. Perdas só em `fps15-severe` (18/19 e 18/20). Ajuste final da chave `minimumFreeMiB` no script (commit `fix(test): accept the Linux minimumFreeMiB key ...`). Overhead do observador: CPU ~2% absoluto, deltas -3,6%..+18,5% = ruído. Orquestrador não analisa O0–O9 no caminho Linux; analisei manualmente: `Analyze-InputPipeline.ps1` em `Load-smoke/73bf8015...` -> `cohort 21`, `accepted 21`, `etapaDesconhecida 0`, `faults 0`.
- 2026-12-02T02:36:00-03:00 — Status atualizado (`docs(status)`); `git push -u upstream feat/base-multiplayer` -> branch nova criada. Offline: `verify_repo` 144/144, `check_workflows` PASS, `check_formatting` PASS 95, `git diff --check` ok.
- 2026-12-02T02:38:00-03:00 — PR #6 aberto (`gh pr create`, base `main`). `ControllerLab.unity` sem diff contra `main`.
- 2026-12-02T02:40:00-03:00 — CI: `Format and Lint` pass (7 s), `Static Analysis and Verifier Tests` pass (18 s), `PR Unity Verification` **skipped** (`vars.UNITY_EXECUTION_MODE` não definida), `PR Title` **não disparou**: usa `pull_request_target`, que só executa a versão do workflow já presente em `main`. Nenhuma falha causada pelo código.
- 2026-12-02T02:50:00-03:00 — **Correção de destino:** o usuário informou que o PR deve ser único e no fork dele (`origin`, `marcelo-franceschini/...`), não em `kenzorxuauj`. O prompt mandava `upstream`; o PR #6 em `kenzorxuauj` foi aberto por esse motivo e **não foi fechado nem apagado** (ação em repo de terceiro, aguarda decisão do usuário). Branch enviada ao `origin` e PR único aberto lá (ver cabeçalho).
- 2026-12-02T02:49:00-03:00 — Decisão do usuário: Unity no CI roda na máquina dele (self-hosted, sem secrets). Runner `boss-cachyos-unity` (actions/runner 2.338.2, sha256 `baebf204...` conferido) registrado no fork, label `unity-6000.6.8f1`; variável `UNITY_EXECUTION_MODE=self-hosted`. Windows self-hosted virou opt-in (`UNITY_SELF_HOSTED_WINDOWS=true`) para não ficar na fila sem runner Windows.
- 2026-12-02T02:55:00-03:00 — 1º run Unity no CI falhou: **3 SHAs de actions fixados não existiam** (`actions/cache`, `actions/download-artifact`, `game-ci/unity-builder`); `check_workflows.py` só valida o formato. Corrigidos para os commits reais das tags (`d4323d4d...`, `d3f86a10...`, `4423ee75...`) e conferidos por `gh api`. SHA `b8644a0`.
- 2026-12-02T03:00:00-03:00 — 2º run falhou em "checkout limpo": `?? .vscode/`, gerado pelo Unity (`ide.visualstudio`). `.vscode/` no `.gitignore` (`86b88dd`).
- 2026-12-02T03:06:00-03:00 — 3º run: `unity-ci / Unity Self-Hosted (Linux)` **pass (4m6s)**, `Format and Lint` pass, `Static Analysis` pass.
- 2026-12-02T03:17:00-03:00 — Mudança de destino (decisão do usuário): fork privado não pode ser público e o plano gratuito não oferece proteção de branch em repositório privado. Criado `marcelo-franceschini/Purrnet-Purrdiction-Technician-public` (não-fork), inicialmente **privado**. Varredura do histórico antes de publicar: 107 commits, 0 segredos, sem caminhos pessoais relevantes; e-mails de autores (kenzorx e Marcelo) publicados com ciência e OK do usuário; 9 ZIPs LFS de evidência histórica (89 MB) mantidos (não usados por código/CI).
- 2026-12-02T03:19:00-03:00 — Remotos: `origin` = repositório público, `private` = fork privado, `upstream` = kenzorx (leitura). Push de `main` e `feat/base-multiplayer` com 9 objetos LFS. Runner `boss-cachyos-unity` movido do fork para o repositório novo (token de remoção/registro por `gh api`); `UNITY_EXECUTION_MODE=self-hosted`. Um `pkill` casou com a própria linha de comando e interrompeu o shell; sem efeito colateral.
- 2026-12-02T03:25:00-03:00 — PR 1 aberto no repositório novo: `Format and Lint` pass (8 s), `Static Analysis` pass (14 s), `Unity Self-Hosted (Linux)` pass (4m4s).
- 2026-12-02T03:29:00-03:00 — Repositório tornado **público**; imediatamente: limite de interação `collaborators_only` (expira **2027-06-02**, renovar), aprovação de workflows de fork `all_external_contributors`. Proteção da `main` aplicada e conferida por `gh api`: checks obrigatórios (`Format and Lint`, `Static Analysis and Verifier Tests`, `unity-ci / Unity Self-Hosted (Linux)`), `strict true`, `enforce_admins true`, 0 aprovações, histórico linear, sem force push, sem exclusão; squash only e auto-delete de branch.

## Subagentes (final)
Nenhum usado (inline). Worktrees e branches `task/*`: nenhum criado.

## Bloqueios

- `F1-T6`: sem admin (comando para o administrador no PR).
- Smoke do `.exe` Windows: exige host Windows.
- CI Unity: sem `UNITY_EXECUTION_MODE`/runner; `PR Title` só após o workflow estar em `main`.
- Nenhum comando foi barrado por hook ou classificador. Dois processos de teste órfãos (AppImage) foram encerrados por PID.

## Próximos passos

Run concluída. Retomada pelas pendências do PR #6: Windows, duas redes, proteção da `main`, variáveis do CI Unity, S4-a em escala real.


## PR 2 (empilhado sobre o PR 1): ferramentas 100% Python e refatoração da camada de sessão

- 2026-12-02T04:00 a 07:10 — Branch `refactor/clean-architecture` (base `feat/base-multiplayer`).
- **Python-only:** pacote `Scripts/capsule/` (stdlib, 3.10+), entrada única `python3 -B Scripts/capsule.py <comando>`. Todos os `.ps1` e `.sh` removidos; regra no `repo_checks` impede a volta. O hash da fonte em Python é idêntico ao do C#/PowerShell. A inspeção de assemblies usa leitor ECMA-335 próprio (validado contra Mono.Cecil: 82 tipos e as constantes).
- **Subagentes Haiku (effort max):** 10 lançamentos (environment, packaging, checkout+qualification, analysis, governance+launch, smoke, authority, input timing, load, package smoke+S4-a) mais testes e documentação. A conta bateu o limite de 5 h no meio da 1ª leva (HTTP 429, reset 6h); retomei por SendMessage e eles terminaram. Revisei cada relatório; integrei os contratos de `load` (assinatura de `combat_load`, diretório de evidência no `.result` da exceção, bytes privados via `process_private_mib`).
- **Verificações pelo Python (Linux, Unity real):** `verify` completo PASS (9 suítes; `SessionNetworkContract` 31 casos); `verify --full` PASS (autoridade 30 casos, combate com 80±20 ms e 2%, matrizes de modificadores, matriz de tempo); `package` + `package-smoke` PASS (tar.gz e AppImage); `unittest` 59 testes (56 controles do verificador + 3). Windows e Python 3.10 não executados (só gramática).
- **Refatoração (Fase 1):** `SessionConfig` (616 linhas) dividido em modelos, argumentos, token, endpoint e leitor de arquivo; `LabSessionBootstrap` com métodos curtos, memória da última sessão e textos extraídos; `SessionOverlay` sem validação de formulário, status e textos de falha. Defeito achado pelos testes de caracterização: `:5000` era aceito como host. Testes de sessão: 17 -> 31.
- **Achados:** o `-Full` do PowerShell escolhia `docker0` (172.17.0.1) e falhava; o Python usa o endereço da rota padrão. Três SHAs de ações inexistentes foram corrigidos no PR 1.
- **Pendente (PR 2):** Windows e Python 3.10 nunca executados; Fases 2 e 3 da refatoração (rede/predição e Editor); itens 2, 5, 7 e 8 do backlog.
