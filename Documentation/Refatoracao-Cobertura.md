# Refatoração Clean Code / Clean Architecture: cobertura e método

Estado em 2026-12-02. Relatório da Fase 4 do [Backlog](Backlog.md): o que foi revisado, o que foi refatorado, **como cada passo foi provado** e o que ficou de fora.

## Como uma refatoração é provada

O comportamento não pode mudar. Em vez de confiar em revisão de código, cada passo precisa passar por provas mecânicas:

| Prova | O que garante | Comando |
| --- | --- | --- |
| **Golden master** do núcleo determinístico | O estado de cada tick é idêntico bit a bit: `AbilitySimulation` (8 sementes × 8.000 ticks, ~180 ativações e todas as fases por semente, mais um cenário roteirizado) e `CapsuleSimulation` com física real (cenários de caminhada e de queda). Também fixa o esquema de rede de cada struct, `Fingerprint`, `Identity`, `Protocol` e a alocação do caminho quente | `python3 -B Scripts/capsule.py golden` |
| **Suítes de regressão** | 1.836 casos em 10 suítes | `capsule.py verify --checks-only` |
| **Ponta a ponta** | Autoridade hostil, combate com perda de rede, matrizes de modificadores e tempo de entrada, em jogo real | `capsule.py verify --full` |
| **Mutação** | Os próprios testes pegam erros: introduz-se de propósito um defeito pequeno (limite `>=` vs `>`, duração, contador, alocação) e exige-se que o golden falhe | feito manualmente em cada passo (ver abaixo) |

Regras do golden master:
- Os valores de referência **nascem do código ainda não refatorado**. Quando o gerador de testes é reforçado, o código original é restaurado temporariamente para gerar o novo baseline, e só depois o refatorado é comparado.
- A regravação (`golden --update`) exige o argumento explícito `-capsuleGoldenUpdate`; uma variável de ambiente herdada nunca regrava.
- O golden **hasheia nomes e ordem de campos**: renomear um campo de estado muda o golden mesmo sem mudar comportamento. É de propósito (esses nomes e essa ordem formam o protocolo), e a mudança aparece como um diff revisável.
- Os goldens valem por plataforma e versão da Unity (a física não é garantida bit a bit entre Linux e Windows). Rodar os mesmos no Windows pode revelar uma divergência que já existe.

## Revisão (Fase 2a): três relatórios

| Escopo | Relatório | Achados | Possíveis defeitos |
| --- | --- | --- | --- |
| `Runtime` (13 arquivos) | [Revisao-CleanCode-Runtime.md](Revisao-CleanCode-Runtime.md) | 132 (35 de risco alto) | 6 |
| `Runtime/Combat` (29 arquivos) | [Revisao-CleanCode-Combat.md](Revisao-CleanCode-Combat.md) | 173 | 9 |
| `Editor` (27 arquivos) | [Revisao-CleanCode-Editor.md](Revisao-CleanCode-Editor.md) | 210 | 16 |

A revisão foi feita por leitura (subagentes Haiku, esforço máximo) e **não foi reexecutada linha a linha por mim**: os passos refatorados abaixo foram lidos e provados, o restante é apontamento a confirmar antes de agir.

## Refatorado e provado

| Passo | Antes → depois | Prova |
| --- | --- | --- |
| Camada de sessão | `SessionConfig` (616 linhas) → 6 arquivos coesos; `LabSessionBootstrap` e `SessionOverlay` sem validação, textos e status misturados | 31 casos de sessão (eram 17), `verify --full` |
| `CapsuleSimulation.Step` | 1 método de ~100 linhas → 8 fases nomeadas e limiares nomeados | golden de movimento idêntico; mutação nas fases novas detectada |
| `IsFreshAction` | regra de janela de sequência duplicada em dois lugares → uma | tabela de fronteira no golden (`motor.freshAction`) com fórmula independente |
| `CapsuleInputReader` | módulo de tick, contexto de combate e teclado repetidos → 3 helpers | `verify --full` |
| `AbilitySimulation.Begin` | 1 método de ~135 linhas → 8 fases | golden idêntico; 9 mutantes detectados, incluindo o detalhe de cancelar canalização com o `input` **antes** do `Sanitize` |
| Relatório das suítes do Editor | 7 cópias do escritor de XML → `RegressionReport` | 10 suítes, 1.836 casos: nomes, ordem e contagem idênticos; uma falha ainda reprova o lote |

## Ficou de fora (pendente)

- **`CombatWorld.Step`** (292 linhas, HIGH): o golden ainda **não cobre** o mundo de combate (projéteis, áreas, consultas). Antes de refatorar é preciso um golden do `CombatWorld`. É a maior lacuna do método.
- Constantes nomeadas e helpers de janela de tempo nos demais arquivos de `Combat` (passos 1 e 2 do relatório de Combat); `CombatPhaseProbe.cs` (código morto, remoção a confirmar).
- `SessionOverlay` ainda tem 654 linhas de interface (verificação só visual).
- `Editor`: `CombatChecks` e `CapsuleMotorChecks` (relatório com propriedades e detalhes, escritor ainda próprio), `ControllerBuild.Build` (161 linhas, HIGH), `LabNames`, migrações sem chamador.
- **Defeitos apontados pelas revisões, nenhum corrigido** (mudam comportamento, exigem sua decisão): P1 `CombatTraceHub.Equivalent` ignora `targetShape` (diagnóstico); PD-1, PD-4 e PD-7 (referência nula, `Substring` sem checagem e `Get` sem limite, latentes); D2 e D3 (sondas do Editor sem timeout); D5 (`ControllerSceneBuilder` grava sem checar). Detalhes e linhas nos três relatórios.
