# Plano de observação das perdas de entrada

Estado: plano concluído para revisão. Não foi implementado ou executado neste estudo.

## Pergunta e evidência de partida

Em uma nova reprodução da carga, qual é a última etapa observada e qual decisão explícita interrompe a progressão de uma identidade de comando que não chega ao sanitizador?

O [reexame histórico](ThirtyClientEvidence.md) identificou dez requisições sem aceitação e sem recibo no sanitizador. As trilhas dessa execução não permitem responder à pergunta acima. Ela deve orientar um novo experimento, separado da recuperação do legado.

O objetivo não é produzir os mesmos IDs nem obrigar uma nova execução a perder dez comandos. É obter observação suficiente quando uma perda ocorrer. Se nenhuma ocorrer no perfil limitado, o resultado será “não reproduzido nas condições registradas”, sem declarar correção.

## Base que deve ser preservada

- Raiz atual e revisão exata do Git, Unity 6000.6.8f1 e dependências instaladas.
- Patch do relógio e comportamento de captura da base V0.2.0.7.
- Identidade, vida, aim e tick originais dos comandos; prazo de seis ticks e capacidade de quatro entradas.
- Validação do servidor, regras de posse, limites de janela, recursos, cooldowns e deduplicação.
- Piso de RAM de 768 MiB do runner e resultados inteiros, incluindo tentativas interrompidas.

Não aumentar prazo, tornar envio confiável ou remover uma guarda para facilitar o diagnóstico. Essas seriam intervenções diferentes, que exigiriam outra hipótese e verificação.

## Etapas a observar

As funções abaixo foram localizadas no pacote instalado e nas fontes do jogo. Os nomes são localizadores, não um patch pronto para aplicação.

| ID | Etapa | Local de referência | O que a observação estabelece |
| --- | --- | --- | --- |
| O0 | Intenção produzida | CombatLoadScenario.Press ou CombatInputCapture | O gerador/leitor produziu a intenção; não prova envio |
| O1 | Entrada entregue ao pipeline de tick | CapsuleInputReader.Read, CombatLoadScenario.Read e GetFinalInput | A identidade integrou a amostra de entrada daquele tick externo |
| O2 | Conteúdo serializado | PredictionManager.FinalizeInputOnClient e RecordUploadedInputs | A identidade aparece no bloco serializado e em qual tick externo |
| O3 | Submissão da janela | FinalizeInputOnClient e ResendCachedInput | A janela foi submetida ao mecanismo de envio, incluindo reenvio e variante fragmentada |
| O4 | Recepção e seleção inicial | PredictionManager.ReceivedInput | O callback recebeu a janela e aplicou guardas de tamanho, overflow e necessidade de ticks |
| O5 | Expansão/decodificação | ReceivedInput, antes da avaliação tooOld/tooFar | O bloco foi expandido; registrar falhas e retornos aplicáveis |
| O6 | Decisão da fila | ReceivedInput e InputQueue.byTick | Distinguir inserção nova, entrada já existente, tick antigo e tick distante |
| O7 | Consumo ou descarte | PrepareInputs, HandleIncomingInput e PruneStaleInputs | Distinguir remoção para consumo de remoção por obsolescência |
| O8 | Sanitizador da aplicação | CapsuleMotor.SanitizeInput e AuthorityIngressAudit | A identidade alcançou a fronteira de gameplay observada |
| O9 | Rejeição ou ativação | AbilitySimulation e AuthorityAcceptanceAudit | Resultado de domínio, após observar suas pré-condições |

No código atual, ReceivedInput pode retornar quando nenhuma posição da janela é necessária, antes de expandir seus blocos. A fila também distingue ticks antigos/distantes e entradas já existentes. Essas são hipóteses observáveis a discriminar; não são causas atribuídas às dez perdas antigas.

## Contrato dos registros

Cada evento deve conter `runId`, processo/papel, owner observado, ID do ator e vida, sequência do comando quando disponível, tick original, tick externo, etapa, decisão e um contador monotônico local de eventos. Registrar a associação entre conexão/owner e ator, inclusive mudança de vida ou sessão.

Para eventos de janela, registrar primeiro tick, quantidade, caminho normal/fragmentado/cache e estado relevante da fila. Não fabricar uma identidade de comando antes de o conteúdo ter sido decodificado. Vincular comandos e janelas somente quando os dados permitem.

Uma janela com o mesmo cabeçalho pode aparecer mais de uma vez. Um ID local de evento de envio não é um nonce transmitido. Sem um identificador de transporte observável nas duas pontas, a associação de janelas repetidas permanece ambígua como identidade de pacote físico. O relatório deve conservar essa limitação.

QPC/frequência e seus limites de coleta só podem ser comparados entre processos sob as condições comprovadas da mesma máquina. Em máquinas distintas, priorizar relações de protocolo e de ticks; qualquer comparação de relógios exige sincronização e erro documentados.

## Cobertura de owners e memória

O diagnóstico anterior acompanhava apenas owner 001. As perdas históricas reexaminadas pertencem a nove clientes e não incluem client1. Isso justifica projetar cobertura por owner; não prevê quais perderão comandos no futuro.

Começar com dois clientes para validar a trilha. A expansão deve manter uma destas condições explícitas:

- Observação de todos os comandos dos participantes do perfil dentro de um orçamento comprovado.
- Observação de um subconjunto declarado, com conclusões limitadas a esse subconjunto.

Os buffers devem ter capacidade fixa, contador de overflow, contagem de eventos descartados e identificação de sessão. Dimensionar memória a partir de tamanho do registro × capacidade × processos e comparar com a RAM disponível. Não escolher uma capacidade grande sem calcular seu efeito na própria carga.

Evitar I/O em Simulate e no caminho quente observado. Persistir fora desses callbacks, com encerramento controlado e indicação de gravação incompleta. Hooks não devem alterar estado de simulação, caminho de rejeição, clock, ordem de filas ou wire format.

## Validação da observação

Antes de qualquer carga de 30 clientes:

1. Conferir o delta do SDK contra a base e localizar cada hook na versão instalada. Não executar os instaladores antigos por substituição de texto.
2. Usar duas coortes equivalentes, sem e com observação, para medir custo de CPU, alocação e pacing. Registrar os dois digests e manter cada conjunto de peers internamente compatível.
3. Confirmar trilha de um controle positivo e de uma rejeição deliberada num cenário isolado conhecido.
4. Conferir unicidade dos eventos, ligação de owner/ator, prazo original, ausência de overflow, falhas de callback e erros de parsing.
5. Definir o orçamento aceitável de overhead antes da comparação de carga. Não inventar esse limite depois de ver o resultado.
6. Confirmar exclusão dos observers nos assemblies comuns de release.

Uma execução com coleta incompleta, owner incorreto ou erro do observer não pode fundamentar uma conclusão de causa para uma identidade ausente.

## Progressão e critérios de parada

| Etapa | Perfil | Condição para prosseguir |
| --- | --- | --- |
| P0 | Dois clientes e controle positivo | Trilha O0–O9 coerente e resultado de domínio conhecido |
| P1 | Dois clientes com pausa controlada | Observação distingue captura, janela, fila e resultado sem mudar validade |
| P2 | Oito clientes, perfil limitado | Overhead, buffers e memória dentro dos limites previamente definidos |
| P3 | Dezesseis clientes | Mesmas condições; preservar qualquer parada por recurso |
| P4 | Trinta clientes, perfil curto correspondente ao histórico | Recursos suficientes e cobertura de owners declarada; nenhuma qualificação longa implícita |

Não sobrepor perfis, fechar processos alheios ao ensaio ou reduzir o piso de RAM. Se faltarem recursos ou a trilha ficar inválida, encerrar os processos pertencentes à execução e registrar tentativa incompleta. O plano não exige provisionar nuvem ou comprar hardware.

## Regras do relatório e das análises candidatas

- A coorte de requisições deve ser única e integral. Aceitações sem emissão correspondente ou duplicações invalidam a análise.
- Declarar cobertura de aceitas **e** não aceitas. Requisições fora de uma janela amostrada recebem uma categoria explícita, sem descarte silencioso.
- “Presente na fila” não significa “inserido agora”. “Submetido ao RPC” não significa “recebido” ou “aceito”.
- Usar uma decisão de descarte registrada para atribuir aquele descarte. Se houver apenas um intervalo sem observação, classificar como não localizado.
- Preservar falhas, tentativas inválidas e toda a coorte nos denominadores. Separar início/trecho posterior não altera o gate original.
- Gerar um resultado por identidade com última etapa observada, decisão comprovada, lacunas e artefatos de suporte.

Review-InputTiming.ps1 contém `continue` para emissões fora do intervalo das amostras e confere cobertura completa apenas das aceitas. Uma adaptação precisa corrigir esse contrato de cobertura ou reportar explicitamente todas as exclusões antes de comparar grupos de perdas. AnalyzeTracedLoad.ps1 precisa manter seu escopo de owner visível. As outras condições estão no [catálogo](LegacyToolsReview.md).

## Entrega esperada da futura execução

Um recibo com revisão, digests, builds, perfil, processos/owners observados, capacidades, overhead, erros de coleta, coortes completas e resultados por identidade. A conclusão deve distinguir reprodução, ausência de reprodução, evidência de uma decisão específica e tentativa incompleta.

Essa entrega será uma nova tarefa técnica. O estudo atual termina com a especificação revisável, a evidência recuperada e os limites registrados.
