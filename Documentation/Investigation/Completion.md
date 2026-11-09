# Encerramento da investigação do legado

Data: 2026-11-09. Estado: **concluída no escopo de recuperação de conhecimento, diagnóstico estático e planejamento**. O ponto de entrada para o próximo trabalho é [ProjectContext.md](../ProjectContext.md).

## Resultado principal

O contexto necessário para continuar na raiz limpa foi consolidado. A visão do jogo, os pedidos diretos, as interpretações implementadas, as evidências anteriores, os limites conhecidos e os critérios de manutenção têm fontes identificadas. A investigação não depende de manter uma conversa inteira carregada no agente.

Não foram implementadas refatorações de gameplay, novos serviços de backend ou observers de rede. Os problemas técnicos do produto que exigem novas execuções estão separados dos resultados desta recuperação.

## Critérios de conclusão

| Pergunta ou entrega | Resultado e evidência |
| --- | --- |
| Qual jogo está sendo construído? | Visão PvPvE, hubs, expedições, extração e instâncias recuperadas de pedidos diretos; hipóteses e decisões complementares em ProductVision |
| Quais requisitos e decisões devem orientar o laboratório? | Tabela de decisões com localizadores M01/M02/M03/M05 e mapa de invariantes, código e gates |
| O que havia na pasta antiga? | 1.007 arquivos inventariados e classificados no registro final; sete subárvores geradas/locais mantidas fora do inventário recursivo, com limites declarados |
| Há fonte única no clone antigo? | Assets e ProjectSettings são junctions para o original; 467 fontes de Packages comparadas por SHA-256, sem diferenças; 27 arquivos locais de ícone desktop.ini registrados separadamente |
| O que preservar, adaptar ou excluir do código mantido? | Todos os 1.007 caminhos têm destinação e referência no registro final; 173 ferramentas preservadas em ZIP, sem importação em Assets/Scripts |
| As evidências foram mantidas e podem ser lidas? | Sete ZIPs iguais à fotografia inicial; 9.194 entradas lidas por streaming e hashes calculados; 2.602 identidades internas conferidas contra os dois manifestos disponíveis |
| O que se sabe das dez perdas? | 7.876 emissões e 7.866 aceitações reconciliadas; dez IDs sem recibo no sanitizador. Plano de observação concluído para localizar o estágio numa futura reprodução |
| Como o código deve ser avaliado? | Nove fontes oficiais, versões instaladas confrontadas com amostra crítica, distinção entre correção/recomendação/estilo e propostas com custo/alternativa/validação |
| Como continuar sem reconstruir a conversa? | Guia consolidado, instruções documentais, referências no README/CONTRIBUTING e pedido reutilizável |

O [registro final por arquivo](Inventory/final-dispositions.csv) fecha a classificação do inventário original. O [recibo dos arquivos ZIP](Inventory/archive-integrity-review.json) e a [comparação do clone](Inventory/clone-comparison.json) registram as verificações adicionais.

## Distribuição das destinações

| Decisão | Quantidade |
| --- | --- |
| Fonte atual com correspondência automática | 768 |
| Documento preservado no destino atual/histórico apropriado | 41 |
| Fonte de ferramenta histórica | 165 |
| Ferramenta candidata a adaptação sob demanda, com fonte arquivada | 5 |
| Ferramenta já copiada para o código mantido, também arquivada | 3 |
| Preservar a versão migrada com diferença registrada | 10 |
| Equivalência textual conferida separadamente | 4 |
| Configuração local/IDE/UVCS fora da fonte de desenvolvimento | 11 |
| **Total** | **1.007** |

“Fora da fonte de desenvolvimento” não significa apagar o original. Todos os arquivos antigos permaneceram intactos. As cinco candidatas não foram promovidas automaticamente a dependências do projeto.

## Correções de contexto importantes

1. **Backend:** a sugestão inicial de terceiro foi seguida por um pedido direto de Nakama/PostgreSQL no protótipo de outubro. A síntese foi corrigida. Os relatos de execução desse protótipo não foram atribuídos ao laboratório atual; a pasta antiga não estava disponível para conferência local.
2. **Console:** a redação diferente no handoff não provou falha. O recibo selecionado registra zero erros/avisos naquela inicialização; isso não elimina o problema distinto de mensagens do IDE após reiniciar.
3. **Capacidade:** passar no gate histórico de 99% não equivale a entrega sem perdas nem à qualificação de 20–50 jogadores. O reexame preservou o denominador e os dez IDs ausentes.
4. **Ferramentas:** nem todo .cs é um componente. O catálogo distingue trechos de avaliação, fontes declarativas e scripts, com seu nível real de revisão.
5. **Cobertura analítica:** Review-InputTiming pode omitir requisições fora das amostras enquanto exige cobertura apenas das aceitas. A condição a exigir numa adaptação foi incorporada ao plano.

## Limites aceitos no encerramento

- A revisão funcional integral das 173 ferramentas e de todos os métodos do SDK não foi realizada. Cada ferramenta tem um nível de revisão explícito; a decisão de retenção não afirma que ela funciona na base atual.
- A leitura em streaming dos ZIPs verifica identidade/readabilidade no escopo declarado. Nos cinco arquivos sem manifesto de conteúdo na raiz não há um hash esperado independente para cada entrada. Nenhum log bruto foi impresso ou republicado.
- A causa exata das dez perdas não existe nos registros observados. O plano declara as etapas, identidades, controles, cobertura, overhead e critérios necessários para obtê-la em outro experimento.
- História completa do servidor UVCS, conversas de outros dispositivos e fontes indisponíveis do protótipo anterior não foram importadas. A síntese distingue o que foi localizado do que permanece apenas relatado.
- Teste em segundo PC, WAN, hosting público, autenticação de produção e capacidade comercial são trabalhos do produto, não condições ocultas para concluir esta recuperação.

## Plano priorizado após o estudo

| ID | Prioridade | Trabalho futuro | Resultado e verificação necessários |
| --- | --- | --- | --- |
| E01 | P1 | Observação das perdas conforme InputLossInvestigationPlan | Coorte integral, owners declarados, buffers sem falhas e conclusão por identidade; sem alterar validade para obter um resultado |
| E02 | P2 | Reproduzir ambiente em segundo PC físico | Checkout independente, ambiente correto, gates mantidos e limites documentados |
| E03 | P2 | Melhorar legibilidade em escopo separado | Diff que preserve ordem e representação; gates adequados à mudança |
| E04 | P2 | Adaptar uma análise candidata quando necessária | Entradas/saídas explícitas, cobertura de toda a coorte e resultado conferido em dados conhecidos |
| E05 | Conforme próxima funcionalidade | Especificar backend, extração, persistência e balanceamento | Decisão atual com requisitos, benefício, custo e critério de aceitação; sem assumir herança do outro protótipo |

## Organização das instruções

O guia curto foi ligado ao README e ao CONTRIBUTING. Documentation/AGENTS.md fornece instruções para essa documentação; Investigation/AGENTS.md mantém as regras específicas. Optou-se por esse arranjo compatível com a fronteira atual, sem modificar scripts de validação apenas para introduzir um AGENTS.md na raiz. A tarefa futura pode receber o pedido reutilizável do guia.

## Verificações finais

O [recibo de encerramento](Inventory/completion-validation.json) registra as contagens e identidades finais verificadas: classificação, preservação, relatórios derivados, links e fronteira do repositório. Os resultados históricos de runtime permanecem nos seus documentos originais; não foram reapresentados como uma nova execução.

Este recibo encerra a investigação anterior à publicação. A integração dos arquivos é registrada separadamente pelo histórico Git e pelo pull request; o campo de publicação no recibo JSON descreve o estado daquele encerramento. A organização para compartilhamento está na [revisão do repositório](../RepositoryContentReview.md). A publicação documental não altera a versão do jogo.
