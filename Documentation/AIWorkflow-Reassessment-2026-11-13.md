# Reavaliação do fluxo com ChatGPT, Claude e Gemini por assinatura

Data da consulta e correção: 2026-11-13, America/Sao_Paulo. **Migração parcialmente executada:** Zed, autenticação e sessões ACP verificados; resposta de modelos, UI completa, memória comum, quadro e delegação ainda não demonstrados.

Continuação: [plano vigente](AIWorkflow-ImplementationPlan.md), [estado conferido](AIWorkflow/MigrationStatus.md) e [validação do jogo](ValidationStatus.md). Esses documentos distinguem proposta, execução e critérios pendentes.

## Pedido e limites

O usuário definiu ChatGPT/Codex e Claude como arquitetos e Gemini Flash como executor, todos por assinatura; quer operação simples, acompanhamento visual e memória comum. Escolheu GitHub Projects privado e exige proposta/aprovação antes de instalações ou mudanças. As autorizações posteriores permitiram ferramentas/conexões já registradas; esta revisão autoriza somente oito documentos. Não estender essas autorizações a publicação, conta/licença, prompts ou testes Unity.

A avaliação consultou documentação dos fornecedores e, para PAL, partes do código de inicialização e das configurações. Não constitui auditoria completa de segurança, parecer jurídico ou teste de compatibilidade de contas. Uma ferramenta aparecer no GitHub ou em um registro não comprova sua segurança. Capacidade anunciada e capacidade executada são categorias diferentes neste documento.

## Resultado e correção da proposta anterior

**Correção crítica sobre Google:** o acesso de contas de consumidor a Gemini CLI encerrou em 18/06/2026. A tentativa local confirmou a recusa. O caminho verificado aqui é Antigravity CLI (agy), com login Google e Gemini Flash. A instalação anterior de Gemini CLI foi desnecessária; sua remoção ainda exige aprovação. [Aviso oficial](https://developers.google.com/gemini-code-assist/docs/deprecations/code-assist-individuals), [ACP oficial Antigravity](https://antigravity.google/docs/cli/acp/).

**Evidência posterior à proposta inicial:** Zed 1.28.1, Codex ACP 2.6.0, Claude ACP 0.106.0 e agy 1.5.5 criaram sessões autenticadas sem prompts. A UI ainda está em onboarding; não declarar a migração pronta. Claude inicia em Auto, o Project não pôde ser consultado por escopo ausente e a evidência nova do jogo ainda precisa de checkpoint. Ver o estado conferido.

A proposta anterior colocou um coordenador próprio em PowerShell como peça central cedo demais. Existem produtos mantidos que já apresentam várias sessões de agentes, progresso e revisão de alterações. Não é necessário começar construindo essa interface.

**Recomendação para experimentar com as três assinaturas:** Zed como console de agentes, seus agentes externos por ACP, GitHub Projects como registro de tarefas e documentação revisada no repositório como conhecimento compartilhado. Preservar VS Code e Unity para a edição e depuração que já funcionam. Isso adiciona um console; não exige migrar toda a engenharia do jogo para Zed.

**Limitação decisiva:** conectar três agentes à mesma interface não faz os agentes delegarem trabalho automaticamente entre si, nem sincroniza as memórias privadas. Delegação pode começar com chamadas limitadas às CLIs oficiais a partir das ferramentas de terminal do arquiteto. Um pequeno adaptador de tarefa pode depois padronizar identificação, limites, resultado e atualização do quadro. Um coordenador autônomo completo não é pré-requisito para provar esse caminho.

JetBrains Rider com Air é uma alternativa especialmente pertinente para Unity se houver licença adequada. Entretanto, a documentação atual de Air limita o uso da assinatura Claude à interface de terminal. Não deve ser anunciado como três chats estruturados equivalentes por assinatura.

Não foi verificado um produto único que satisfaça simultaneamente todas as condições: três assinaturas, delegação automática entre fornecedores, acompanhamento integral dos executores, memória compartilhada e Unity local, sem configuração adicional.

## Separar as responsabilidades

| Camada | Responsabilidade | O que ela não resolve sozinha |
| --- | --- | --- |
| Assinaturas e agentes oficiais | Autenticação e execução em Codex, Claude Code e Antigravity CLI/Flash | Memória compartilhada e coordenação entre empresas |
| Zed com ACP | Interface para iniciar, acompanhar e revisar sessões dos agentes | Delegação autônoma entre sessões |
| Chamadas limitadas às CLIs | Arquiteto consulta o outro arquiteto ou entrega tarefa ao Flash | Recuperação completa de tarefas e atualização automática de todos os estados |
| GitHub Projects e Issues | Prioridade, responsável, fase, bloqueios e links para resultados | Execução de modelos e prova de correção |
| Documentação e Git | Conhecimento revisado, decisões e histórico de alterações | Garantia de que um agente leu corretamente os documentos |
| Unity e scripts do projeto | Compilação, verificações, execução e evidência | Aceite de produto baseado somente no relato de um modelo |

ACP é o protocolo entre um aplicativo cliente e o processo de um agente. MCP fornece ferramentas e recursos para os agentes. Nenhum dos dois é uma assinatura, banco de memória ou escalonador completo por si só. [Visão oficial de ACP](https://agentclientprotocol.com/protocol/v1/overview).

```mermaid
flowchart TD
    U[Usuário] --> Z[Zed: console visual]
    Z --> C[Codex: assinatura ChatGPT]
    Z --> A[Claude Code: assinatura Claude]
    Z --> G[Antigravity CLI: assinatura Google / Flash]
    C -. chamadas limitadas por CLI .-> G
    C -. consulta / revisão por CLI .-> A
    A -. chamadas limitadas por CLI .-> G
    M[Documentos revisados do projeto] --- C
    M --- A
    M --- G
    T[GitHub Projects / Issues] --- C
    T --- A
    G --> V[Unity e verificações existentes]
    V --> R[Revisão e recibo da tarefa]
    R --> T
```

As setas de delegação e atualização representam a integração proposta. Não são uma alegação de que Zed cria esse fluxo automaticamente. Um processo filho iniciado por terminal também não deve ser presumido como uma sessão ACP visível independente.

## Comparação dos candidatos

| Candidato | Evidência relevante | Implicação para este pedido |
| --- | --- | --- |
| **Zed / agentes externos** | Integrações documentadas de Codex/Claude; Google documenta agy ACP; sessões locais criadas | Console instalado; falta prova pela UI, leitura do jogo e delegação |
| **Rider / JetBrains Air** | Produto JetBrains para múltiplas sessões e ferramentas de IDE; aceita agentes locais | Boa alternativa para Unity; assinatura Claude somente na superfície de terminal; licença do Rider deve ser adequada |
| **VS Code / extensões oficiais** | OpenAI e Anthropic fornecem integrações próprias | Menor mudança no ambiente existente. Não foi comprovado um painel oficial único equivalente para toda a equipe pedida |
| **PAL / clink** | Ponte explícita entre as três CLIs; implementação e padrões inspecionados | Funcionalidade próxima da delegação desejada, mas não recomendar os padrões atuais nem chamar de solução pronta sem API |
| **Maestro** | Comparação inicial tratava Gemini CLI; Antigravity não foi qualificado nesta investigação | Não usar a avaliação do cliente antigo como prova de suporte ou incompatibilidade com agy |
| **Emdash Classic** | Comparação inicial procurava Gemini CLI, antes da correção para Antigravity | A conclusão anterior não qualifica compatibilidade com agy; troca de console não foi testada nem aprovada |
| **Paradev, antes Superset** | Site atual informa desktop macOS, Linux experimental e ausência de Windows | Não é candidato nativo imediato para este PC |
| **Vibe Kanban** | Empresa anunciou encerramento e manutenção comunitária | Não usar como recomendação principal de continuidade do fornecedor |
| **Serena** | Ferramentas semânticas, memórias Markdown e dashboard | Complemento possível; não conecta assinaturas nem substitui quadro de tarefas |
| **Beads** | Rastreador de tarefas/memória com Dolt e integração com GitHub Issues | Adiciona armazenamento, migrações e sincronização. Não é necessário para começar com GitHub Projects já escolhido |

Fontes dos candidatos: [Zed](https://zed.dev/docs/ai/external-agents), [Air](https://www.jetbrains.com/help/air/air-in-ides-overview.html), [OpenAI no IDE](https://learn.chatgpt.com/docs/ide), [Claude no VS Code](https://code.claude.com/docs/en/vs-code), [Maestro](https://github.com/RunMaestro/Maestro), [Emdash Providers](https://emdash.com/docs/providers), [Paradev](https://paradev.com/), [encerramento da Bloop](https://www.vibekanban.com/blog/shutdown), [Serena](https://oraios.github.io/serena/01-about/025_features.html), [Beads](https://github.com/gastownhall/beads).

## Autenticação: o que as fontes estabelecem

### OpenAI

Codex documenta execução em scripts com `codex exec` e reutilização da autenticação salva. Isso permite investigar tarefas locais usando a própria conta sem tratar o plano como uma API genérica. [Execução não interativa](https://learn.chatgpt.com/docs/non-interactive-mode).

### Anthropic

O suporte da Anthropic informa, na atualização de 7 de outubro de 2026, que Agent SDK e `claude -p` continuam consumindo os limites da assinatura quando o usuário está conectado com seu plano. Créditos de API e uso por chave são caminhos diferentes. Essa informação corrige uma leitura excessivamente ampla de que toda integração de SDK exigiria cobrança de API. [Artigo da Anthropic](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan).

As restrições à coleta/intermediação de credenciais e ao oferecimento de login Claude por aplicativos de terceiros continuam relevantes. A proposta mantém o login no agente oficial e não coleta tokens. [Regras de autenticação](https://code.claude.com/docs/en/legal-and-compliance).

### Google

Para contas de consumidor, Google descontinuou o login do Gemini CLI e orienta migração para Antigravity. O teste local do cliente legado foi recusado; agy criou sessão autenticada e listou Gemini 3.8 Flash. Usar a CLI oficial com seu próprio login, sem exportar tokens ou chamar backends por imitação de cliente. [Depreciação](https://developers.google.com/gemini-code-assist/docs/deprecations/code-assist-individuals), [ACP Antigravity](https://antigravity.google/docs/cli/acp/).

O próprio Google documenta agy acp e a configuração custom no Zed, reutilizando credenciais do agente. O caminho local foi testado em Windows; não depender de instruções antigas de Gemini CLI ainda visíveis em páginas de terceiros ou do console. [Guia atual](https://antigravity.google/docs/cli/acp/).

Na implantação, conferir variáveis de chave por presença, sem imprimir valores. Elas podem selecionar cobrança de API em vez do login pretendido. Não usar `claude --bare` como receita de assinatura: a documentação diz que esse modo não lê o login OAuth. Fixar Flash explicitamente e verificar o modelo efetivamente executado; selecionar Google ou Auto não prova uso de Flash.

## Achados críticos sobre produtos

### Zed: conexão real, sem promessa de equipe automática

Zed hospeda agentes externos com autenticação/configuração próprias; o Google documenta a integração Antigravity por ACP. As conexões instaladas não exigem modelo hospedado do Zed. Isso não demonstra, por si só, recuperação de contexto ou coordenação entre fornecedores. [Agentes externos](https://zed.dev/docs/ai/external-agents), [Google/Zed](https://antigravity.google/docs/ide/extensions/zed/).

A lista visual permite sessões independentes. Importação depende do suporte do agente: o adaptador Codex instalado lista esta conversa na cwd GamesFolder; com filtro da raiz filha, não a encontrou. A importação/retomada ainda não foi executada. A limitação histórica publicada sobre Gemini CLI não estabelece o comportamento de Antigravity. [Sessões paralelas](https://zed.dev/docs/ai/parallel-agents), [importação](https://zed.dev/docs/ai/external-agents#importing-threads).

Para este jogo, não prometer equivalência com uma IDE Unity completa. A própria página de C# informa que depuração nativa de C# ainda não está disponível. Portanto o primeiro experimento usa Zed como console e preserva o fluxo de depuração atual. [C# no Zed](https://zed.dev/languages/csharp).

### JetBrains Air: a forma de autenticar muda a interface disponível

Air em IDEs documenta sessões locais, ACP, presets, diffs e ferramentas do Rider. A página de autorização determina que assinatura Claude não autoriza Claude Agent na superfície de chat; para a assinatura, é necessário Claude Code na superfície de terminal. Isso deve ser explicado antes de apresentar uma interface uniforme. [Autorização](https://www.jetbrains.com/help/air/air-in-ides-authorization.html), [uso da assinatura Claude](https://www.jetbrains.com/help/air/air-in-ides-claude-subscription.html).

Air não exige licença própria para o plugin, mas não remove o licenciamento da IDE. Rider exige licença comercial quando o produto é planejado para benefício comercial. Não assumir que a licença gratuita cobre o jogo. [Licenciamento do Rider](https://www.jetbrains.com/help/rider/Register.html).

### PAL / clink: análise do caminho relevante

A inspeção abaixo registra o caminho Gemini CLI da pesquisa inicial; não foi refeita para Antigravity e não qualifica uma ponte agy. Nenhum PAL foi instalado/executado. A correção do Google impede tratar essa análise como integração atual pronta.

O projeto descreve exatamente a ponte entre Codex, Claude Code e Gemini CLI. Porém a configuração Gemini inspecionada inclui `--yolo`, a de Codex inclui `--dangerously-bypass-approvals-and-sandbox`, e a de Claude usa `acceptEdits`. O próprio documento clink adverte sobre esses padrões. [Documentação clink](https://github.com/BeehiveInnovations/pal-mcp-server/blob/main/docs/tools/clink.md).

Na cópia de `main` consultada, `server.py` chama `configure_providers()` durante a inicialização, e essa função rejeita ausência de configuração de API ou endpoint local. Logo, a presença de clink não prova um servidor pronto para três assinaturas sem API/configuração adicional. Essa é uma conclusão por leitura do código, não um teste de execução. [Inicialização](https://github.com/BeehiveInnovations/pal-mcp-server/blob/main/server.py).

Os padrões separados de Gemini e Codex foram inspecionados diretamente: [Gemini](https://github.com/BeehiveInnovations/pal-mcp-server/blob/main/conf/cli_clients/gemini.json), [Codex](https://github.com/BeehiveInnovations/pal-mcp-server/blob/main/conf/cli_clients/codex.json). As referências usam uma branch móvel; uma eventual adoção precisaria de versão/revisão fixada e nova revisão. Não foram executados instaladores nem processos PAL.

Também é necessário separar suas ferramentas que chamam provedores por API de clink, que chama CLIs. Não tratar `consensus`, por exemplo, como automaticamente coberto pelas assinaturas. Não usar credenciais fictícias para contornar a inicialização.

### Serena e Beads: não confundir funções

Serena armazena memórias legíveis em Markdown e oferece acesso progressivo e ferramentas semânticas. Não fornece por si só a equipe pedida. Seu backend C# atual acrescenta requisitos de .NET e PowerShell e pode baixar dependências. Avaliar ganho real antes de instalar. [Memórias](https://oraios.github.io/serena/02-usage/045_memories.html), [configuração C#](https://oraios.github.io/serena/02-usage/050_configuration.html).

Beads utiliza Dolt, pode modificar instruções e instalar integrações, e possui seu próprio estado de tarefas. Sua sincronização de GitHub Issues não deve ser presumida como sincronização completa dos campos de GitHub Projects. Adotá-lo agora criaria mais um sistema de registro a manter. [Documentação do projeto](https://github.com/gastownhall/beads).

## Memória compartilhada recomendada

Cada tipo de informação terá uma autoridade clara:

| Informação | Autoridade proposta |
| --- | --- |
| Prioridade, fase e responsável atual | GitHub Projects / Issue da tarefa |
| Implementação efetiva | Arquivos do jogo e revisão Git identificada |
| Decisões duráveis e motivo | Documentos atuais e registros de decisão revisados |
| Regras obrigatórias do projeto | Instrução comum curta, carregada pelos três agentes |
| Resultado de teste | Recibo, logs e identificação do código/configuração testados |
| Memória automática privada e conversa | Auxílio de recuperação; conferir contra as autoridades acima |

Reutilizar [ProjectContext](ProjectContext.md), [Architecture](Architecture.md), [ProductVision](ProductVision.md) e [BuildAndValidation](BuildAndValidation.md). Evitar criar outra cópia completa dessas informações em um novo banco de memória. Decisões antigas permanecem históricas; atualizações indicam explicitamente o que substituem.

Codex recomenda orientação obrigatória em documentação versionada. Claude e Antigravity documentam AGENTS.md; conferir a carga nas versões instaladas antes de adotar um arquivo comum. Importadores separados só entram se necessários. A raiz ainda não tem essas regras comuns. [Memória Codex](https://learn.chatgpt.com/docs/customization/memories), [memória Claude](https://code.claude.com/docs/en/memory), [regras Antigravity](https://antigravity.google/docs/rules/).

Antes de trocar de agente ou reiniciar uma sessão, registrar: objetivo e tarefa; revisão de partida; arquivos alterados; decisões; checks executados e seus recibos; bloqueio; próximo passo. Não armazenar conversas brutas, raciocínio privado ou credenciais nos documentos compartilhados.

## Acompanhamento visual e contrato da tarefa

GitHub Projects permanece o quadro escolhido, com Issues para requisitos e links para alterações. O CLI oficial permite manipular projetos. Isso não significa que os agentes já estejam conectados ao quadro. [GitHub Projects](https://docs.github.com/en/issues/planning-and-tracking-with-projects/learning-about-projects/about-projects), [GitHub CLI](https://cli.github.com/manual/gh_project).

Fases propostas: `Backlog → Ready → Planning → Working → Review → Validating → Done`, com `Blocked` e motivo quando necessário. Começar com poucos campos: prioridade, área, arquiteto responsável, executor, bloqueio e link do resultado. Os agentes não precisam de contas GitHub próprias para que seus papéis apareçam nos campos.

Cada tarefa deve declarar resultado observável, limite de arquivos, invariantes, dependências e checks exigidos. O relatório de término contém diff, revisão, resultado de checks e pendências. A transição para Done exige evidência e revisão; um processo terminar com código zero não basta para qualificar comportamento do jogo.

Separar dois visuais: lista de sessões para atividade dos agentes e quadro para estado de entrega. Se um executor for lançado como subprocesso, mostrar sua execução no relatório da tarefa; não inventar uma sessão visível que o aplicativo não gerencia.

## Adequação ao workspace observado

- Projeto principal: `Purrnet-Purrdiction-Technician`, Unity 6000.6.8f1, com Pipeline 0.10.0-exp.1 no manifesto.
- Foram observados Codex CLI 0.167.0, Claude Code 2.1.322, Unity CLI 1.0.0-beta.17 e GitHub CLI 2.103.3. Isso identifica instalações, não autenticação ativa nem compatibilidade de todas as contas.
- Há extensões OpenAI/Anthropic no VS Code; Antigravity está instalado. O caminho verificado no Zed usa agy 1.5.5, enquanto outra instalação registra 1.5.7. Gemini CLI 0.68.0 foi instalado antes de encontrar o aviso de descontinuação e teve login recusado. Não trocar PATH, atualizar ou remover cópias sem aprovação.
- A chamada de versão de `claude.ps1` encontrou restrição de execução do PowerShell. O comando oficial `claude.cmd --version` funcionou. Não foi alterada a política global.
- Assets dos clones ParrelSync observados são junctions. Não são worktrees independentes para edição simultânea. Usar um escritor por checkout e uma sessão por vez controlando o Editor.
- A consulta mais recente, no usuário Windows desktop, retornou STATUS_NO_INSTANCES para a raiz principal; os processos de nome Unity inspecionados eram auxiliares CLI/Hub. Não afirmar Editor pronto sem comprovar instância. A configuração MCP anteriormente observada aponta para raiz legada e requer correção aprovada.
- Existem alterações de usuário não commitadas e fixtures locais. Não foram incluídas, descartadas nem reinterpretadas como trabalho desta investigação.
- `Test-Repository.ps1` permite apenas uma lista de arquivos na raiz. Adicionar `AGENTS.md` ou diretórios de configuração versionados nessa raiz exigirá ajustar conscientemente essa regra. Não inserir configurações que façam o gate rejeitar a organização do repositório.
- As verificações Unity são próprias do projeto e não equivalem automaticamente a uma execução genérica de Unity Test Runner. Manter os scripts e as condições documentadas; não repetir campanhas caras sem mudança que justifique a repetição.

## Prova de conceito antes de adotar a integração

Os critérios abaixo continuam como referência de aceite; parte de instalação/autenticação/ACP foi executada, sem prompts. Consultar o plano/estado atuais antes de executar qualquer item. UI, tarefa de modelo, memória, delegação e recuperação continuam pendentes:

1. Instalar somente a distribuição do console obtida pelo canal oficial e conferir versão/procedência. Registrar separadamente as versões dos agentes/adaptadores.
2. Autenticar cada agente pelo fluxo do fornecedor e confirmar, sem revelar segredos, que usa a assinatura pretendida. Não pressupor que a presença de credenciais em disco prove isso.
3. Abrir uma tarefa somente de leitura com cada agente. Confirmar projeto correto e modelo efetivo; Gemini precisa registrar Flash.
4. Iniciar uma tarefa pequena pelo arquiteto, consultar o outro arquiteto e entregar uma subtarefa ao Antigravity CLI com Flash explícito. Conferir resultado, timeout, erro e cancelamento. Não construir um sistema completo antes de provar a travessia entre as CLIs.
5. Verificar que todos recuperam as mesmas regras e decisões em sessões novas, a partir dos arquivos comuns. Uma recuperação falha invalida a promessa de memória compartilhada.
6. Validar visibilidade: fase, agente responsável, processo realmente ativo e resultado. Ausência de informação aparece como desconhecida; não como atividade fictícia ou PASS.
7. Fazer uma alteração reversível em ramo/check-out apropriado, revisar diff e executar somente os checks pertinentes. Respeitar alterações anteriores do usuário.
8. Confirmar que a instância Unity correta responde antes de qualquer modificação de cena ou asset. Usar o Editor vivo e preservar GUIDs/metadados.
9. Simular falha e reinício do adaptador sem relançar a mesma tarefa em duplicidade. Preservar checkpoints e não repetir automaticamente ações destrutivas.
10. Confirmar limites de permissão e a existência de somente um escritor/controlador do Editor. Instruções de papel não substituem controles efetivos.
11. Atualizar a Issue e os documentos com resultado observado. Reabrir o contexto em nova sessão e demonstrar continuação sem recorrer à conversa antiga inteira.

Se a etapa de delegação exigir código, limitar o primeiro adaptador a executar comandos conhecidos, capturar saídas estruturadas, associar ID/revisão, aplicar timeout/cancelamento e produzir um recibo. Login continua pertencendo às CLIs. Não incluir roteamento por API, extração de tokens, UI própria, vetor de memória ou escalonador permanente sem necessidade demonstrada.

## Trabalho executado nesta investigação

A elaboração inicial fez pesquisa e inspeção sem instalar ferramentas. Depois, mediante aprovações específicas, foram instalados Gemini CLI legado, Zed e adaptadores ACP; Claude foi autenticado, agy existente foi reaproveitado e três sessões de protocolo foram criadas sem prompts. Nesta correção foram autorizados oito documentos. Não foram criados Project/Issue, feitos commits/pushes, alteradas licenças ou executados testes Unity; a evidência do jogo foi lida e métricas existentes recalculadas. A validação documental não constitui validação de runtime da integração.

Na preparação posterior autorizada, foi criado um checkpoint incremental com 3.459 entradas novas/alteradas e 786 selecionadas da base verificadas. A contraparte de uma captura foi localizada em clone_2; cinco hashes históricos de fixture continuam sem fonte exata. Depois, o usuário aprovou dois commits e push dos 23 caminhos. O commit de evidência 1ae3978 foi publicado e ambos os ZIPs necessários foram baixados do GitHub para cache novo, com tamanho/SHA-256 conferidos. Este documento integra o segundo commit de handoff; UI, memória comum, quadro e delegação continuam etapas separadas.
