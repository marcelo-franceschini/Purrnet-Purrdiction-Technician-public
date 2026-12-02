# Experimento Controlado S4-a — Correlação FPS, Rede e Overhead do Observador O0–O9

Este documento formaliza o desenho experimental **S4-a** exigido antes de qualquer ajuste nas constantes de relógio ou buffer do PurrDiction (`VerifyFirst`). **Nenhuma constante interna de `PredictionManager` foi alterada nesta entrega** — a alteração de buffers fica explicitamente condicionada aos resultados medidos pela bateria completa incluindo `60 FPS`.

---

## 1. Fatores Controlados da Matriz Experimental

| Fator | Níveis Testados | Justificativa Técnica |
| --- | --- | --- |
| **`clientFrameRate`** | **`15 FPS`**, **`60 FPS`**, **`120 FPS`** | Avalia o acoplamento entre cadência de render/captura (`60 Hz` fixo de simulação vs captura irregular abaixo/igual/acima do tick rate). `60 FPS` serve como linha de comparação obrigatória para gameplay desktop real. |
| **Perfil de Rede** | `Baseline` (`0 ms`, `0%`), `Moderado` (`80±20 ms`, `2%`), `Severo` (`150±50 ms`, `5%`) | Simula desde LAN saudável até conexões residenciais internacionais / Wi-Fi instável via `UDPTransport.networkSimulation`. |
| **Observador O0–O9 (`-capsuleInputTrace`)** | **`OFF` (`0`)** vs **`ON` (`1`)** | Mede diretamente o custo de CPU/memória/latência introduzido por `InputPipelineDiagnostics` + `InputPipelineJournal`. |

Orquestrador automatizado: [Invoke-S4aExperiment.ps1](../Scripts/CI/Invoke-S4aExperiment.ps1).

---

## 2. Hipóteses Falsificáveis

- **H1 (Efeito do `clientFrameRate` em starvation / relógio):** a `15 FPS` ocorre maior agrupamento de ticks e maior incidência de `starvationJumpsTotal` / `inputClockSkippedTicksTotal` do que a `60 FPS` e `120 FPS`; a `60 FPS` e `120 FPS` com rede limpa, aceitação legal permanece em `100%` com zero perda não localizada.
- **H2 (Separação conceitual `RTT` vs `ação -> resultado visível`):** em condições `80±20 ms` e `150±50 ms`, a diferença entre `Transport RTT` e `localEmissionToServerAcceptanceMs` (`O0` -> `O9`) cresce proporcionalmente à cadência de captura e janela de buffering, demonstrando que medir apenas `TickManager.rtt` subestima o atraso percebido no jogo.
- **H3 (Correlação causal honesta sob perda/jitter `5%`):** quando comandos expiram ou chegam atrasados, os estágios `O0`–`O9` classificam explicitamente fila atrasada/podada (`decision=4`), futura (`decision=5`) ou rejeição de gameplay (`O9`), e registram **`"etapa desconhecida"`** sempre que um pacote desaparece entre `O3` (envio cliente) e `O4`/`O5` (recebimento servidor) sem captura física externa de rede.
- **H4 (Overhead máximo permitido do observador O0–O9):** habilitar `-capsuleInputTrace 1` mantém delta de latência `p95`, CPU média e `serverForward.p99` dentro de **`<= 5%`** frente à mesma célula com observador `OFF`, sem estouro do piso de **RAM livre física >= `768 MiB`** e com **`dropped == 0`**, **`faults == 0`** e **`nativeCallbackFailures == 0`**.

---

## 3. Métricas Coletadas por Célula

Cada execução grava em `TestResults/S4a/<celula>/`:
- **Cabeçalho de execução:** `release`, `protocol`, `commit`, `targetPlatform`, `clientFrameRate`, `latency/jitter/loss`, `observerTrace`.
- **Latências separadas:** `Transport RTT` médio, `localEmissionToServerAcceptanceMs` (`p50`, `p95`, `p99`, `max`), tempo de frame cliente.
- **Saúde de servidor/processo:** `serverForward.p99`, `serverTickRateMean`, `machineCpuPercentMean`, `minimumFreePhysicalMiB` (piso `768 MiB`), `serverManagedGrowthMiB`, `serverNativeGrowthMiB`.
- **Contadores de pipeline/simulação:** `starvationJumpsTotal`, `inputClockSkippedTicksTotal`, `inputClockRecoveredTicksTotal`, comandos emitidos (`attemptedUnique`), aceitos (`acceptedUnique`), ausentes/atrasados/rejeitados/duplicados e `etapaDesconhecida`.

---

## 4. Critério de Decisão Pós-Execução (`60 FPS` Obrigatório)

1. Se **`H4` falhar** (`overhead > 5%` ou `dropped > 0`): otimizar coleta O0–O9 antes de qualquer uso em campo.
2. Somente se **`60 FPS`** sob rede moderada (`80±20 ms, 2%`) ou severa (`150±50 ms, 5%`) evidenciar descartes evitáveis em `O6`/`O7` (`old/pruned` ou `tooFar`) ou starvation recorrente **sem** gargalo de frame cliente, abrir investigação separada para calibrar `MaxInputWindow` / redundância em [PredictionManager.InputClock.cs](../Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs).
