# Auditoria das ferramentas do kenzorx (PowerShell e bash)

**Atualização de 4 de dezembro de 2026:** foram adicionados `editor-combat-probe`, `bot`, `capacity-ramp` e `sync-delay` ao CLI Python. A rampa executou etapas diagnósticas com dois clientes e até 98 bots. A sonda de Editor e o bot de prática têm testes isolados, mas ainda não foram validados em um Editor interativo e no build `owner`, respectivamente. A comparação individual das correções posteriores das outras 12 ferramentas continua pendente. As tabelas abaixo conservam o resultado da auditoria original.

Escopo: os 23 arquivos `.ps1` e `.sh` que `upstream/main` do kenzorx (`899f3af`) tem em `Scripts/` e que esta integração não trouxe, mais os 5 `.py` de `Scripts/Linux/tests/` e um `.pyc` versionado por engano. Lista obtida com `git diff --name-status upstream/main feat/upstream-abilities-sync -- Scripts`.

Método: o equivalente Python foi conferido no código (subcomando registrado no CLI ou módulo existente). **Isto não prova equivalência de comportamento.** Nenhuma ferramenta antiga foi executada contra a nova. O assunto de cada commit foi resumido a partir de `git log`.

## 1. Ferramentas alteradas pelo kenzorx (12)

Existiam na base comum `2f12951` e mudaram no `upstream/main`. A coluna de commits traz o assunto dos commits do kenzorx que as tocaram, resumido.

| Ferramenta | Mudança no kenzorx (+/−) | Assuntos dos commits do kenzorx | Equivalente Python |
| --- | --- | --- | --- |
| `Scripts/CI/Analyze-InputTiming.ps1` | +120 −25 | controles IPC completos; rejeitar evidência incompleta | `analyze-timing` |
| `Scripts/CI/Invoke-AuthoritySmoke.ps1` | +9 −3 | controles IPC completos; rejeitar evidência incompleta | `authority-smoke` |
| `Scripts/CI/Invoke-CombatLoad.ps1` | +89 −14 | controles IPC; logs por execução; orçamentos fixos de capacidade; evidência do pipeline de entrada | `combat-load` |
| `Scripts/CI/Invoke-CombatSmoke.ps1` | +11 −4 | correções de habilidade; rejeitar evidência incompleta | `combat-smoke` |
| `Scripts/CI/Invoke-ControllerVerification.ps1` | +89 −6 | correções de habilidade; controles IPC; rejeição local não-loopback no verify completo; logs por execução | `verify` |
| `Scripts/CI/Invoke-InputTimingMatrix.ps1` | +33 −3 | controles IPC; tentativas da matriz; rejeitar evidência incompleta | `input-timing-matrix` |
| `Scripts/CI/Invoke-InputTimingProbe.ps1` | +12 −2 | controles IPC; rejeitar evidência incompleta | `input-timing-probe` |
| `Scripts/CI/Invoke-StandaloneSmoke.ps1` | +16 −2 | rejeitar evidência incompleta | `standalone-smoke` |
| `Scripts/CI/Measure-LoadReliability.ps1` | +51 −13 | controles IPC; pipeline de entrada e staging de build bloqueado; rejeitar evidência incompleta | `measure-reliability` |
| `Scripts/CI/Test-ReleaseAssemblies.ps1` | +6 −2 | controles IPC; pipeline de entrada e staging; rejeitar evidência incompleta | `release-assemblies` |
| `Scripts/Tools/Test-Environment.ps1` | +3 −0 | checkouts curtos para o CI Windows | `environment` |
| `Scripts/Tools/Test-Repository.ps1` | +9 −4 | piloto de workflow de assinatura (sem relação com a validação); rejeitar evidência incompleta | `check` |

**Ponto de atenção.** Vários assuntos aparecem em mais de uma ferramenta. Isso não permite afirmar que o Python tem cada correção. O corpo do #2 registra paridade com o PowerShell **do nosso lado** (`feat/base-multiplayer`), que também divergiu de `2f12951` por edições próprias (por exemplo, `Invoke-CombatLoad.ps1`: +423 −136 contra `2f12951`). Não há no repositório evidência de que as correções posteriores do kenzorx tenham sido portadas. Essa conferência, correção a correção, continua pendente.

## 2. Ferramentas novas do kenzorx (8 `.ps1` e 3 `.sh`)

| Ferramenta | Equivalente Python | Situação |
| --- | --- | --- |
| `Scripts/CI/Analyze-InputPipeline.ps1` | `analyze-pipeline` | mapeada |
| `Scripts/CI/Compare-InputObservation.ps1` | `compare-observation` | mapeada |
| `Scripts/CI/Invoke-CapacityQualification.ps1` | `capacity-qualification` | mapeada. O perfil é de 30 clientes; o build `LAB_CAPACITY_100` não é chamado por nenhum código Python |
| `Scripts/CI/New-VerificationCheckout.ps1` | `checkout` | mapeada |
| `Scripts/CI/Test-LoadQualification.ps1` | `load-qualification` | mapeada |
| `Scripts/CI/Verification.Common.ps1` (helper) | `Scripts/capsule/common.py` | mapeada |
| `Scripts/Tests/Test-VerificationTools.ps1` | `Scripts/tests/test_controls.py` (unittest) | portada |
| `Scripts/Tools/Invoke-EditorCombatProbe.ps1` | `editor-combat-probe` (`editor_probe.py`) | portada (seção 5) |
| `Scripts/Linux/launch.sh` | `launch` (`Scripts/capsule/launch.py`) | mapeada |
| `Scripts/Linux/bot.sh` | `bot` (`bot.py`) | portada (seção 5) |
| `Scripts/Linux/tests/ramp.sh` | `capacity-ramp` (`capacity_ramp.py`) | portada (seção 5) |

## 3. Testes Linux do kenzorx (`Scripts/Linux/tests/`)

| Arquivo | Equivalente Python | Situação |
| --- | --- | --- |
| `combat_smoke.py` | `combat-smoke` | mapeado |
| `load.py` | `Scripts/capsule/load.py` | mapeado |
| `peers.py` | `Scripts/capsule/peers.py` | mapeado |
| `standalone_smoke.py` | `standalone-smoke` | mapeado |
| `sync_delay.py` | `sync-delay` (`sync_delay.py`) | portado (seção 5) |
| `__pycache__/peers.cpython-314.pyc` | não se aplica | binário versionado por engano; descartável |

## 4. Resumo

- Dos 23 `.ps1` e `.sh`: 20 têm equivalente Python por função. As três exceções também estão portadas (seção 5).
- Dos 5 `.py` de teste: 4 têm equivalente. `sync_delay.py` também está portado (seção 5).
- As 12 ferramentas alteradas pelo kenzorx têm equivalente por função. As correções posteriores a `2f12951` precisam de conferência caso a caso (seção 1).
- O item de backlog que pedia para portar `Invoke-CapacityQualification`, `Test-LoadQualification`, `Analyze-InputPipeline`, `Compare-InputObservation`, `New-VerificationCheckout` e `launch.sh` estava errado: todos já têm equivalente Python. Os não portados estão listados em `Documentation/Backlog.md`.

## 5. Atualização de 4 de dezembro de 2026

As seções 2 e 4 foram escritas antes de quatro portes. Os comandos existem hoje em `Scripts/capsule/` e têm testes em `Scripts/tests/`:

- `Invoke-EditorCombatProbe.ps1` → `editor-combat-probe` (`editor_probe.py`, `test_editor_probe.py`).
- `bot.sh` → `bot` (`bot.py`, `test_bot.py`).
- `ramp.sh` → `capacity-ramp` (`capacity_ramp.py`, `test_capacity.py` e `test_capacity_bots.py`).
- `sync_delay.py` → `sync-delay` (`sync_delay.py`, `test_sync_delay.py`).

Isso não confirma as correções posteriores do kenzorx nesses portes. Essa conferência continua pendente, caso a caso (seção 1), e o critério está em `Documentation/Backlog.md`.

## 6. Conferência caso a caso das correções (4 de dezembro de 2026)

Desde a base comum `2f12951`, dez commits do `upstream/main` alteraram as 12 ferramentas da seção 1. Cada um foi procurado no Python por palavra-chave e pelo teste correspondente. Isso mostra presença do comportamento, não equivalência de saída.

| Commit | Assunto | Situação no Python |
| --- | --- | --- |
| `b71d837` | rejeita evidência incompleta de qualificação; verifica a proveniência do player | presente em `qualification.py`; proveniência em `common.py`, testada em `test_artifacts.py` |
| `8914249` | evidência do pipeline de entrada limitada; staging de build bloqueado | presente em `analysis/pipeline.py`; cobertura parcial do staging bloqueado, sem teste dedicado |
| `e283c1c` | orçamentos fixos de capacidade; controles do observador validados | presente em `load/combat.py` (orçamento de memória do observador), `test_capacity.py` e `test_observer.py` |
| `21d55f7` | logs por execução; journals completos de cliente | presente em `load/reliability.py`; testado em `test_load.py` e `test_pipeline.py` |
| `72c0e6b` | rejeição local não-loopback obrigatória no verify completo | presente em `authority_smoke.py` e `verification.py`; testado em `test_verification_receipt.py` |
| `ef9509f` | tentativas da matriz de timing preservadas; procedimentos de qualificação | recibos INCOMPLETE/PASS/FAIL em `input_timing.py`; testados em `test_verification_receipt.py` e `test_timing.py` |
| `8a66797` | controles IPC completos; qualificação ligada às suas ferramentas | presente; testado em `test_controls.py` e `test_capacity.py` |
| `6a8b760` | matriz de 39 casos e 42 casts | presente em `smoke.py` (36 pares e 3 sobreposições); `test_smoke_matrix.py` confere os valores com `ModifierSmokeScenario.cs` |
| `e32668a` | Test-Repository: GUID único, meta órfão e lista de arquivos raiz | presente em `repo_checks.py`; testado em `test_repository.py`. A lista de `AGENTS.md`, `.codex/config.toml` e `.claude/settings.json` não se aplica: o repositório não tem esses arquivos |
| `99ce82e` | checkouts curtos para o CI Windows (limite de 97 caracteres no caminho) | não aplicável: Windows está fora do escopo do Linux |

Os scripts PowerShell de Windows (`Test-Environment`, `Stop-Process`, `New-VerificationCheckout`) não têm porte. Para `8914249`, a conferência do staging bloqueado é parcial e continua aberta.
