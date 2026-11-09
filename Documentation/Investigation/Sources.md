# Registro de fontes

Consulta realizada em 2026-11-09. As referências locais abaixo são índices de auditoria, não dependências necessárias para clonar ou executar o jogo.

## Arquivos e evidências

| ID | Fonte | Uso e limite |
| --- | --- | --- |
| F01 | [Manifesto do legado](Inventory/legacy-files.csv) | 1.007 arquivos com SHA-256 e correspondências; sete subárvores adiadas |
| F02 | [Mapa dos documentos](Inventory/document-map.csv) | 41 documentos antigos com destino atual; existência não comprova equivalência semântica |
| F03 | [Migração](../Migration.md) e [recibo](../Evidence/GitMigration-2026-11-09/validation.json) | Base Git e condições históricas de validação; nenhum teste foi repetido neste ciclo |
| F04 | [Requisitos iniciais](../History/InitialStudy/01-Requirements.md) e [decisões](../History/InitialStudy/11-Decision-Log.md) | Separação original entre pedidos, valores propostos e dúvidas |
| F05 | [Repasse V0.2.0.7](../History/HandoffV0.2.0.7.md) | Continuidade de uma sessão anterior; caminhos, PIDs e estado do Editor são históricos |
| F06 | [Validação V0.2.0.7](../Input-Fix-ValidationV0.2.0.7.md), [índice](../Evidence/V0.2.0.7/README.md) e input-fix-validation.zip | Primeiro ciclo: identidade do ZIP, 1.884 entradas e recibo Final/console-gate.json. Segundo ciclo: entradas selecionadas em F12 |
| F07 | Game/GameFolder/TestResults/InputFix/publication-receipt.json | Recibo local: published=true, changeset=12, fullyQualified=false; pending=1 descreve o instante do recibo |
| F08 | Game/GameFolder/TestResults/InputFix/console-gate.json | Recibo local consultado e comparado em campos com o arquivado: startup sem erros/avisos nos dois papéis, observação de 60 s |
| F09 | [Decisão do SDK](../Decisions/0001-PatchedPurrDiction.md) e [explicação do patch](../PurrDiction-Clock-PatchV0.2.0.7.md) | Patch já integrado; ferramentas antigas de instalação não são procedimento atual |
| F10 | [Catálogo por arquivo](Inventory/tool-catalog.csv) e [resumo](Inventory/tool-catalog-summary.json) | Segundo ciclo: triagem estática dos 173 conteúdos, parser dos 71 scripts e leitura dirigida de 18 arquivos; níveis de revisão explícitos |
| F11 | [Fontes históricas preservadas](../Evidence/LegacyTools-2026-11-09/README.md) | Novo ZIP de 173 fontes mais manifesto; cada conteúdo conferido por tamanho e SHA-256; fontes originais intactas |
| F12 | [Reexame de 30 clientes](ThirtyClientEvidence.md) e [recibo derivado](Inventory/thirty-client-ledger-review.json) | Segundo ciclo: comparação retrospectiva de 36 entradas selecionadas do ZIP F06, com identidades por entrada; dez requisições sem recibo no sanitizador |
| F13 | [Estudo do código](CodeWritingStudy.md) e [mapa de invariantes](Invariants.md) | Fontes oficiais C01–C09 consultadas e amostra crítica da implementação instalada; nenhuma refatoração ou execução de runtime |
| F14 | [Comparação do clone](Inventory/clone-comparison.json) | Junctions de Assets/ProjectSettings identificadas; 467 fontes de Packages correspondentes por caminho e SHA-256; 27 desktop.ini locais observados no encerramento, separados da comparação de fonte |
| F15 | [Revisão dos ZIPs](Inventory/archive-integrity-review.json) | Encerramento: sete identidades globais, 9.194 entradas lidas e 2.602 hashes comparados com os dois manifestos disponíveis |
| F16 | [Plano de observação](InputLossInvestigationPlan.md) | Funções do SDK instalado e campos dos observers atuais examinados; plano sem implementação |
| F17 | [Registro de destinações](Inventory/final-dispositions.csv) e [encerramento](Completion.md) | 1.007 caminhos classificados e conclusões ligadas ao guia de continuidade |

## Conversas recuperadas

Os identificadores são os das sessões locais. As linhas apontam para registros JSONL da origem. O conteúdo foi lido como evidência histórica; nenhuma autorização antiga de publicação, infraestrutura ou execução foi reaplicada.

| ID | Sessão e localização | Conteúdo selecionado |
| --- | --- | --- |
| M01 | 01a181b1-3510-79f1-bdc8-3c7c2299f4a1; sessions/2026/10/28/rollout-2026-10-28T05-47-16-01a181b1-3510-79f1-bdc8-3c7c2299f4a1.jsonl; pedidos nas linhas 41, 4969, 4986, 5030, 5057, 5233, 5448 e 6495 | Visão, custos e protótipo anterior; pedido direto posterior de Nakama/PostgreSQL e preferência por CLI/guia. Respostas do assistente nas linhas 5371, 5721 e 6488 relatam experiências daquele projeto, sem revalidação atual |
| M02 | 01a1b194-8c57-7ec1-8d42-dc462562c472; sessions/2026/11/06/rollout-2026-11-06T12-57-44-01a1b194-8c57-7ec1-8d42-dc462562c472.jsonl | Pedidos diretos: controlador (13), autoridade (148, 474), câmera (973, 1178), combate sem animação (3609), UI e spawn (7418), escudo (9088), dano visual (9151), modificadores (9601), capacidade/autoridade (10955) |
| M03 | 01a1be71-2df3-7572-848d-0165847e9a4c; sessions/2026/11/09/rollout-2026-11-09T00-54-10-01a1be71-2df3-7572-848d-0165847e9a4c.jsonl; linhas 17–309 | Repositório pequeno e compreensível, documentação versionada, colaboração profissional e portabilidade para outro PC |
| M04 | 01a1bea0-e1bc-7162-a7e2-bf4c9086feb9; sessions/2026/11/09/rollout-2026-11-09T01-46-17-01a1bea0-e1bc-7162-a7e2-bf4c9086feb9.jsonl; linhas 17 e 57 | Usuário relaciona o controlador ao jogo maior e menciona mapas gerados; a resposta antiga do assistente serviu de pista para localizar M01 |
| M05 | Conversa atual, 2026-11-09 | Pedido de investigação organizada, continuidade no repositório limpo e comunicação em português técnico claro; ampliação explícita para estudo de escrita/manutenção do código antes de propor mudanças |

As origens estão sob o diretório local de dados do Codex. Os caminhos relativos acima evitam transformar o nome do usuário do Windows em requisito do projeto. As conversas brutas não foram copiadas para a documentação versionável.

## Descoberta e acesso às memórias

1. Procuraram-se arquivos de memória e diretórios de memórias nas localizações usuais; esses diretórios não existiam nesta máquina.
2. Identificaram-se o índice de sessões e os bancos locais de memória e estado. Não foram lidos arquivos de autenticação.
3. A consulta SQLite direta falhou ao acessar o banco original. Foram usadas cópias locais sob `.verification/knowledge-local`, incluindo o WAL quando presente. Os originais permaneceram sem alteração.
4. As cópias consultadas passaram em `PRAGMA quick_check`. Elas são fotografias locais; isso não garante que uma aplicação concorrente já tenha gravado todos os eventos.
5. A tabela consultada de resumos de memória tinha zero registros. Isso não implica ausência de conversas: as sessões de origem foram localizadas pelo índice e pelos metadados.
6. Selecionaram-se sessões pelo caminho do projeto e por títulos relacionados. Da conversa de recuperação, seguiram-se as referências para os arquivos de outubro. M01 forneceu o pedido direto que sustentou a visão do produto.
7. Um arquivo relacionado de 2026-10-30 também foi pesquisado por termos do produto, sem acrescentar pedido direto pertinente à síntese. Conversas de automação de aprovação e revisões automáticas não foram usadas como requisitos de gameplay.

A extração privilegiou mensagens do usuário e respostas finais pertinentes. Não houve análise integral de cada chamada de ferramenta, conversa pessoal ou saída bruta de testes. Os registros de ambiente e interrupção foram distinguidos dos pedidos reais.

## Limites de reprodução

O inventário pode ser refeito com a ferramenta incluída. A consulta de conversas depende dos arquivos locais; seus identificadores e localizadores permitem auditoria nesta máquina. Não se presume acesso futuro a todo o histórico do ChatGPT ou de outro dispositivo.

Os ZIPs originais tiveram identidade comparada. No segundo ciclo, o índice das 9.194 entradas dos sete arquivos foi pesquisado por tamanho; 80 candidatos foram comparados por hash para localizar cópias exatas das ferramentas. No encerramento, todas as 9.194 entradas foram lidas por streaming para cálculo de hash e 2.602 foram confrontadas com valores esperados dos dois manifestos disponíveis. Os cinco outros ZIPs não oferecem esse manifesto de conteúdo na raiz. Para o arquivo novo F11, os 173 conteúdos de fonte foram verificados integralmente. Para F12, registraram-se os hashes das 36 entradas selecionadas.

Os extratores locais fizeram leitura de texto, parsing e análise de dados arquivados. Nenhum script histórico foi executado. Os recibos de publicação e teste antigos não publicam este estudo nem validam uma alteração nova.

No encerramento, as seis cópias temporárias SQLite/WAL/SHM usadas para a descoberta foram removidas de .verification/knowledge-local. Os bancos originais não foram alterados pelo procedimento. Permanecem os localizadores das fontes e as extrações pertinentes ao projeto no diretório local ignorado.
