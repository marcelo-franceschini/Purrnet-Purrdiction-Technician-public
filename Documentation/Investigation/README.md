# Recuperação de conhecimento do projeto

Data do primeiro ciclo: 2026-11-09. Base Git: `d2b09e5f320c025f10112cb56b2b9e7eba670147`.

Estado: **investigação concluída** no escopo de recuperação, diagnóstico estático e planejamento. O [contexto consolidado](../ProjectContext.md) é o ponto de entrada para continuar o desenvolvimento; o [relatório de encerramento](Completion.md) registra a cobertura e os limites. Revisão funcional integral, refatoração e nova qualificação de runtime não são resultados deste estudo.

## Ordem de leitura

1. [Contexto consolidado](../ProjectContext.md) e [relatório final](Completion.md).
2. [Visão do jogo e requisitos recuperados](../ProductVision.md).
3. [Protocolo, critérios e comunicação](Protocol.md).
4. [Fontes e limites de acesso](Sources.md).
5. [Achados e decisões de preservação](Findings.md).
6. [Estudo de escrita e manutenção do código](CodeWritingStudy.md).
7. [Mapa de invariantes e verificações](Invariants.md).
8. [Catálogo e triagem das ferramentas](LegacyToolsReview.md).
9. [Reexame dos registros de 30 clientes](ThirtyClientEvidence.md) e [plano de observação](InputLossInvestigationPlan.md).
10. [Inventário original](Inventory/inventory-summary.json), [mapa de documentos](Inventory/document-map.csv), [destinações finais](Inventory/final-dispositions.csv) e [subárvores fora do inventário recursivo](Inventory/deferred-subtrees.csv).

## Cobertura do primeiro ciclo

| Material | Cobertura efetiva |
| --- | --- |
| Pasta antiga Game/GameFolder | 1.007 arquivos inventariados e identificados por SHA-256, fora das sete subárvores adiadas |
| Repositório atual | 869 caminhos rastreados comparados pelo conteúdo local; nenhum caminho rastreado ausente |
| Correspondências automáticas | 321 arquivos idênticos em bytes e 464 equivalentes após normalizar BOM UTF-8 e CRLF |
| Demais arquivos | 222 classificados por grupo nos achados; equivalência automática ausente não significa perda |
| Documentos antigos | 41 destinos existentes; diferenças dos 27 documentos sem correspondência automática examinadas |
| Runtime próprio | 42 arquivos C# idênticos em bytes à cópia antiga |
| Evidências antigas | Sete ZIPs idênticos em bytes; índice do ZIP final V0.2.0.7 e recibo de console selecionado examinados |
| Conversas | Histórico principal do controlador, migração e recuperação da visão; trechos pertinentes das fontes de outubro |
| Ferramentas antigas | 173 inventariadas; três cópias presentes no código mantido; 170 sem correspondência automática, catalogadas no segundo ciclo |

Estas contagens descrevem descoberta e comparação. Não representam uma nova execução das 1.766 assertions nem dos testes multiplayer.

## Cobertura do segundo ciclo

| Material | Cobertura efetiva |
| --- | --- |
| Escrita do código | Nove fontes oficiais registradas, critérios por categoria e diagnóstico de amostra crítica com recomendações e custos |
| Requisitos e verificações | Mapa inicial com contratos, gates e limites; não é auditoria de cobertura integral |
| AgentTools | 173 registros por arquivo: 165 históricos, cinco candidatos sob demanda e três já mantidos |
| Profundidade das ferramentas | 18 leituras dirigidas e 155 triagens estáticas; nenhum helper histórico executado |
| PowerShell histórico | 71 scripts passaram no parser 5.1; isso não comprova funcionamento |
| Preservação | 173 fontes em novo ZIP opcional, conferidas por tamanho e SHA-256 após gravação |
| Evidência de 30 clientes | 36 entradas selecionadas; 7.876 requisições únicas, 7.866 aceitas e dez ausentes do sanitizador, em acordo com o recibo anterior |

O segundo ciclo preparou os relatórios e o arquivo histórico localmente. A publicação é uma etapa posterior, registrada pelo histórico Git e pelo pull request de integração; não constitui nova validação de runtime.

## Verificações deste ciclo

- Catálogo com 173 caminhos e identificadores únicos, finalidade, motivo e nível de revisão preenchidos.
- Manifesto, catálogo, fontes originais e 173 conteúdos arquivados conferidos por tamanho e SHA-256; as três equivalências mantidas foram reconferidas.
- Relatório de perda com dez identidades e 36 entradas de evidência identificadas por hash.
- Validador do repositório aprovado, com 141 entradas e 141 GUIDs de assets.
- 108 links locais conferidos em 12 documentos, sem destino ausente; git diff --check aprovado.
- Nenhuma alteração em Assets, Packages, ProjectSettings ou Scripts na comparação Git; nenhuma suíte de runtime foi executada neste ciclo documental.

## Cobertura do encerramento

- Os 1.007 caminhos originais têm decisão, destino quando aplicável e limite no registro final.
- A decisão histórica de Nakama/PostgreSQL foi localizada e a síntese corrigida; a base atual continua distinta do protótipo de outubro.
- As 467 fontes de Packages do clone correspondem ao original; junctions e os 27 desktop.ini locais observados no encerramento estão registrados separadamente.
- Todas as 9.194 entradas dos sete ZIPs foram lidas por streaming; 2.602 identidades internas foram conferidas com os manifestos disponíveis.
- O plano das dez etapas de observação, controles e relato de perdas foi concluído, sem executar o experimento.
- O guia consolidado foi ligado ao README e ao CONTRIBUTING. Instruções documentais e um pedido reutilizável permitem retomar o trabalho com contexto verificável.

O [relatório final](Completion.md) contém o plano priorizado de evolução do produto e os [resultados da conferência final](Inventory/completion-validation.json). Esses trabalhos futuros não são apresentados como implementações desta investigação.

## Reproduzir o inventário

Execute na raiz do projeto, com PowerShell 5.1 ou superior e Git:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Documentation\Investigation\Get-KnowledgeInventory.ps1
```

O destino padrão é `.verification/knowledge-inventory`. A ferramenta lê o legado e os caminhos rastreados atuais. Não executa os scripts encontrados. O resultado reflete o conteúdo da árvore de trabalho, com o HEAD registrado como contexto; não atesta que todo conteúdo é igual ao commit.

A fotografia versionável deste primeiro ciclo foi produzida com `-OutputPath 'Documentation/Investigation/Inventory'`. Não a sobrescreva apenas porque uma nova execução encontrou alterações: registre a razão e revise as diferenças. Os relatórios de investigação ficam fora da comparação para evitar referências circulares.

Os ciclos realizados preservam gameplay, pacotes, cenas e prefabs. O trabalho inclui documentação, análise estática e preservação histórica; nenhuma validação de runtime nova foi alegada.
