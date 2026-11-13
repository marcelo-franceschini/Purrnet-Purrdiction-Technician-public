# Estado atual da validação e próxima retomada

Síntese conferida em 2026-11-13, America/Sao_Paulo, a partir do [relatório acumulado](TestRun-AbilityCorrections-2026-11-10.md) e de artefatos locais. **Prontidão global: INCOMPLETE.** Não houve nova execução Unity nesta revisão. O [estado da migração](AIWorkflow/MigrationStatus.md) governa a troca de ferramentas e aprovações.

**Atualização da automação:** a primeira versão local do workflow adicionou Scripts/AIWorkflow e ampliou o classificador para as instruções/configurações comuns. Isso muda o digest corrente mesmo sem editar gameplay. Os PASS abaixo conservam o candidato histórico `17ca184…`; os checks locais da automação não são um novo gate do jogo. Ver [handoff atual](AIWorkflow/CurrentTask.md).

## Identidade e cobertura

- Candidato: **17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61**. O digest recalculado nesta revisão corresponde ao gate registrado.
- HEAD local/remoto na auditoria: 6a8b760cc68ba248ea81b9b8475ee71f8b2a6e40. Relato posterior e oito fixtures ainda não estavam commitados nessa linha de base.
- Unity 6000.6.8f1; Windows x64 Mono; cliente/servidor dedicado; protocolo 12; conteúdo ability-examples-26-v3, 26 definições/seis opções de modificador.
- Ambiente de cada recibo: laboratório local e papéis/endpoints observados. Não extrapolar para outro PC, interação manual em build comum ou serviço público.

A identidade do gate inclui Assets, todo Scripts, ProjectSettings, SDK PurrDiction embutido e manifests de Packages. Alterar automação ou o classificador de raiz muda o digest mesmo sem alterar gameplay. Registrar a identidade e validar o escopo afetado antes de atribuir resultados antigos a um novo candidato.

## Onde o trabalho anterior chegou

| Grupo | Estado registrado | Evidência/limite |
| --- | --- | --- |
| Gate integrado | PASS: 2.258 checks, 11 suites, quatro builds/manifests, inspeção release e smoke | [Recibo e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json), lido nesta auditoria; fonte correspondente |
| Cargas curtas/observação | PASS: mixed 78/78, mixed com trace 75/75, burst impaired 525/525; overhead 1,681% < 5% | Histórico do relatório; não prova capacidade de 30 clientes |
| Bind | Interações 8/8 nos dois papéis; prazo/reaplicação/respawn registrados como PASS | Preservar limites de injeção e evidência de input de cada caso |
| Blizzard | Móvel/Release 2/2, negativos 6/6 e morte/limpeza/reconciliação 2/2 registrados como PASS | Recibos de lifecycle host/client lidos e PASS na mesma fonte |
| ConeBreath | Voo/cadência/Release 2/2 e contato/deduplicação 2/2 registrados como PASS | Tentativas anteriores com input/analisador incompletos permanecem históricas |
| Grenade | Preview/voo/impacto/cobertura nos dois papéis registrados como PASS | Falha inicial de coleta distribuída preservada; correlação corrigida nos recibos posteriores |
| Cinco armas e troca durante carga | Apresentação ativa nos dois papéis e cancelamento ao trocar ChargedSlash 2/2 registrados como aprovados | Não significa animações finais; cena usa cápsulas sem Animator |
| Aceite funcional | Checklist local encerrada no relatório de 11/11 | Síntese anterior; esta revisão não é auditoria integral de cada trace nem nova campanha |
| Progressão 2/8/16 | PASS nos ledgers anteriores à etapa 30 | Cada execução conserva seus números/identidade |
| Etapa/diagnóstico 30 | FAIL/INCOMPLETE conforme tentativa | Não é capacidade aprovada |
| Matriz longa e soak | NOT RUN | 12 repetições de 600 s e soak de 7.200 s continuam requeridos |
| Outro PC/build comum manual | Não qualificados por estes recibos | Qualificações distintas do laboratório local |

A seção “Checklist funcional fechada e início da qualificação longa” do relatório substitui a antiga lista de próximos testes Cone/Bind/Blizzard. Não repetir grupos aprovados porque um handoff histórico ainda os chama de pendentes.

## Observação manual do usuário em 13/11

Durante a preparação do checkpoint, o usuário relatou que o jogo está visualmente funcionando, experimentou algumas armas e viu sua apresentação também no jogo do host. Considera o estado utilizável, sem afirmar funcionamento completo ou perfeito. Registrar como observação manual exploratória, separada dos recibos automatizados.

Não foram identificados por esse relato todas as armas, cenários, papéis, revisão/build ou modalidade Editor versus release. Portanto ele não encerra a qualificação de capacidade, não converte os casos pendentes em PASS e não qualifica por si só a interação manual em build comum. Não foi solicitada nem executada nova campanha de testes para registrar essa observação.

## Falhas de capacidade que precisam atravessar a migração

| Tentativa | Resultado registrado | Interpretação permitida |
| --- | --- | --- |
| Runner 1, a271025f3bac472c8a8d6219a6c6de0f | 2/8/16 PASS; etapa 30 parou abaixo de 768 MiB. Load INCOMPLETE; ledger externo FAIL | Limite de recurso; não reclassificar como falha de gameplay nem PASS |
| Runner 2, 8ffa3b14b5d249c6a0194525b5edd1d3 | 2/8/16 PASS; etapa 30 interrompida por ownership/population mismatch client17 | Snapshot sobrescrito no cleanup; causa não atribuível com segurança |
| Diagnóstico 30, a8442b7500204e6680d11ec4fe381ec7 | Janela de 120 s concluída e 31º cliente negado; confiabilidade FAIL | Roster manteve 30 na observação independente; falha anterior não reproduzida |

No diagnóstico final:

| Medida | Valor conferido | Critério/estado |
| --- | --- | --- |
| Ações legais | 7.198 tentadas; 7.111 aceitas; **87 ausentes** | Lossless não satisfeito; 98,791% não é PASS |
| Sanitizador | 87 ausentes não observadas nessa fronteira | Último estágio anterior alcançado ainda precisa ser determinado |
| CPU da máquina | **98,834%**, média das 1.178 linhas steady | FAIL contra 85%; CSV tem 2.185 linhas no total |
| RAM disponível | mínimo **3.028,461 MiB** em steady | PASS contra piso de 768 MiB nessa tentativa |
| Forward p99 | **9,310 ms** | Abaixo de <16,667 ms; não elimina as falhas de entrega/CPU |
| metrics.json consolidado | Não produzido | Runner abortou; não preencher como se tivesse sido emitido |

A confiabilidade foi lida no JSON; CPU/RAM foram recalculadas das linhas steady, separadas de ramp/settle. Forward p99 foi conferido em server.performance.json. CPU alta e perda coexistem; causalidade e correção não foram estabelecidas.

Recibos locais: [ledger 1](../TestResults/CapacityQualification/a271025f3bac472c8a8d6219a6c6de0f/ledger.json), [ledger 2](../TestResults/CapacityQualification/8ffa3b14b5d249c6a0194525b5edd1d3/ledger.json), [resultado final](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/result.json), [confiabilidade](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/action-reliability.json), [ações ausentes](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/unaccepted-requests.csv), [timeseries](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/timeseries.csv), [roster independente](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7.json), [performance](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/server.performance.json), [lifecycle host](../TestResults/BlizzardDeath/0445923b506540e6bc98a66258f2487c/host-result.json), [lifecycle cliente](../TestResults/BlizzardDeath/eec9dc124c9545fcb97fc7b932e4e59a/client-result.json).

## Integridade e publicação da evidência

A seleção de evidência foi publicada no commit **1ae3978b9283773d6c3cc56f9e5bd485dd7e1601**. O [checkpoint incremental](Evidence/MigrationCheckpoint-2026-11-13/README.md) e a base anterior foram baixados do GitHub para cache novo e conferidos por tamanho/SHA-256 antes deste handoff. A auditoria inicial encontrou 31/32 referências novas na raiz; a contraparte da captura restante foi preservada sob clone_2, sem sobrescrever o caminho principal.

O caminho principal TestResults/AbilityAcceptance/weapon-spin-client.png permanece ausente. A captura de mesmo nome encontrada no clone_2 foi inspecionada e arquivada sob essa origem. O relato já a classificava como fora da fase ativa e insuficiente para aprovar aquele visual. Não declarar identidade com um original host ausente nem usar a contraparte para aprovação retroativa. A apresentação ativa posterior continua uma declaração separada, com seus próprios artefatos.

O manifest/SHA-256 confere 3.459 entradas do complemento e 786 selecionadas da base. A conferência histórica achou fonte exata para 26/34 referências fixtureSha256; oito referências a cinco hashes continuam sem fonte localizada. Ver [proveniência](Evidence/MigrationCheckpoint-2026-11-13/fixture-provenance.json). Os recibos originais permanecem intactos. A recuperação dos dois objetos LFS foi comprovada remotamente; isso não elimina lacunas de fonte, não é backup integral e não constitui nova execução ou aprovação de gameplay/capacidade.

## Próximo trabalho proposto para o jogo

1. Concluir preservação de evidência e migração com identidade, permissões e contexto corretos.
2. Analisar offline as 87 identidades ausentes contra os diários existentes. Reusar o [plano de perdas](Investigation/InputLossInvestigationPlan.md) e instrumentação mantida. As dez perdas antigas são outra execução, não substituem estes 87 casos.
3. Examinar o harness: snapshots sobrescritos no cleanup, ausência de metrics.json após falha e classificação recurso INCOMPLETE versus falha funcional. Propor correção/controles offline antes de reprodução cara.
4. Se dados forem insuficientes, definir reprodução limitada com orçamento de observação e critério de saída. Não aumentar prazo, alterar confiabilidade, reduzir coorte ou afrouxar budgets para aprovar.
5. Retomar capacidade somente depois de resolver o bloqueio e comprovar recursos/endpoints correspondentes. Matriz/soak são etapas dependentes, não um loop da configuração de IA.

A tarefa ativa é migração; as etapas de jogo são propostas para autorização futura. Não entrar em Play, compilar, reconstruir players ou lançar carga pela leitura deste documento.

## Estado de execução e regras de parada

Em 13/11, a consulta nativa para a raiz principal retornou STATUS_NO_INSTANCES. Processos chamados Unity eram auxiliares CLI/Hub, não prova de Editor conectado. Confirmar projeto, versão, instância e modo antes de controlar; a intenção de reabrir Editors no relato de 11/11 não é observação atual.

Usar a conta Windows desktop licenciada, conferir login esperado e manter um controlador. Preservar GUIDs/cenas/assets; não salvar cenários temporários. Usar os [gates mantidos](BuildAndValidation.md), não Test Runner genérico.

FAIL/INCOMPLETE interrompe etapas dependentes. Preservar recibos e limites, sem misturar candidatos ou converter falta de métrica em aprovação. PASS anteriores conservam seu escopo/fonte. Prontidão global continua INCOMPLETE, sem merge, deploy ou aprovação de produção.
