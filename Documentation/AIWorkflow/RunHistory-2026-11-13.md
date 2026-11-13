# Histórico das tentativas de configuração em 13/11/2026

Este arquivo preserva o handoff anterior ao ensaio 03. Afirmações de pergunta pendente e contagens abaixo são históricas, não instruções atuais. A situação vigente está em [CurrentTask.md](CurrentTask.md).

## Ensaio 05 — primeiro handoff completo (13/11, 15:10)

Aprovado pelo usuário com "fix flash" e iniciado por ele na tarefa Zed, após as correções do prompt (`finish`) e do deadline de 240 s. Flash concluiu em 27,1 s (uso CLI: 15.750 de entrada, 2.745 de raciocínio, 3.456 de saída). Claude Opus concluiu em 19,0 s, com `claude-opus-5-5` verificado, 0 buscas/fetch web, 0 negações de permissão e 2 turnos. Ambos reconheceram o mesmo `context_sha256`. Status final `needs_review` (`revise`); integridade com `changed: []`. Totais: 6 invocações Google e 1 Claude no pipeline. O conteúdo das respostas está em `run.json` deste run; o resumo da revisão está no [CurrentTask](CurrentTask.md).

## Ensaio 04 — após remover os MCPs Unity (13/11, 15:01)

Aprovado pelo usuário e iniciado por ele pela tarefa Zed. Log `cli-20261113_150110`, lido com redação: `promptLength=21089`; nenhuma linha MCP "still connecting"; `streamGenerateContent` às 15:01:20 com ResponseID; `print timeout` de 1m20s às 15:02:32 (`printed=1`). Envelope com `num_turns: 1`, tokens 0, exit 3; Claude não chamado; integridade sem alteração. Recibos em `Artifacts/AIWorkflow/runs/checkpoint-20261113-04/`. Total Google: 5 invocações.

Diagnóstico posterior, sem chamada de modelo: o registro local da conversa `ecaa5af1…` tem 2 passos e 1 `gen_metadata`. Do passo de resposta foram lidos só estrutura, horários, contadores e o trecho final do raciocínio. Contadores: cerca de 15.258 de entrada, 11.203 de raciocínio e 1.318 de saída. Os 13.322 caracteres de raciocínio tinham 113 frases únicas em 114 e terminavam deliberando se o JSON devia ser enviado pela ferramenta `finish`, já que o prompt proibia ferramentas. A string da CLI confirma que, com schema, o resultado é entregue por `finish`. Causa do 04: contradição do prompt do runner somada a um deadline curto para Flash High. Correções no [CurrentTask](CurrentTask.md).

## Revisão Claude no Zed — diagnóstico posterior (13/11)

Consulta separada pedida pelo usuário: Claude Opus High no Zed, sem chamadas Flash/Codex/Claude headless e sem alterar os registros abaixo. Contagem mantida: 4 invocações Google, 0 Claude no pipeline.

Evidência lida em modo somente leitura, sem publicar conteúdo bruto: logs locais da CLI Google de cada ensaio (`cli-20261113_134718`, `_140237` e `_142733` em `~/.gemini/antigravity-cli/log/`), filtrados por erro/MCP/timeout com redação.

- Ensaio 01: `promptLength=20035`; `unity-mcp` "still connecting" de 30 s a 3m0s; timeout 3m30s; fechamento da instância `unity`.
- Ensaio 02: `promptLength=21172`; "still connecting" em 30 s e 1m0s; timeout 1m20s; `Failed to append MCP servers from specs: context canceled`; fechamento de `unity`.
- Ensaio 03: `promptLength=21788`; mesmo padrão do 02.
- Em todos: modelo resolvido, conversa criada, nenhuma geração registrada. Os arquivos de status do servidor `unity` foram regravados às 14:27, durante o ensaio 03, apesar de `disabled:true`.
- `~/.gemini/settings.json` (25/10) ainda define `unity-mcp` sem `disabled`. A desativação aprovada às 14:01 alterou apenas `config/mcp_config.json`, e o preflight anterior inspecionava só esse arquivo.

Interpretação: o turno headless espera o startup MCP, provavelmente sem Unity Editor disponível, e não chega à inferência. Isso é hipótese forte, não prova; o registro anterior "nenhuma causa comprovada" continua correto até um ensaio sem definições MCP. A inspeção estática dos textos do binário 1.5.5, sem executá-lo, confirmou que existem `stream-json` e as respostas locais `-p "/quota"`; ambos não foram usados.

Correções locais e checks estão resumidos em [CurrentTask.md](CurrentTask.md). Flags do estágio Claude, nunca executado, foram conferidas por `claude --help` (2.1.322, sem chamada de modelo).

## Ensaio 03 — resultado posterior

O usuário aprovou explicitamente uma tentativa real após a inspeção interrompida, mesmo sem verificar o painel de quota Google: uma Flash High, deadline externo de 90 s, seguida de Opus High somente se Flash passasse. Execução iniciada pelo controle Run no Zed às 14:27 de São Paulo; timeout nativo após 80 s, exit 3, resposta vazia, `DEADLINE_EXCEEDED/print_timeout`. Claude não foi chamado. Nenhuma repetição posterior foi executada.

Recibo local `Artifacts/AIWorkflow/runs/checkpoint-20261113-03/integrity.json`: nenhuma mudança em fontes protegidas durante a consulta. CLI reportou zero tokens/turnos, sem comprovação independente de consumo financeiro zero. Inspeção somente de metadados do banco exato desta tentativa: um passo e zero registros gen_metadata; causa não determinada. Confiança nativa registrada e MCPs desativados não resolveram o timeout.

Total final desta configuração: quatro invocações Google (três ensaios headless, uma inspeção de quota interrompida), zero Claude. Nenhum fallback de API/modelo, compra, reset, instalação ou teste Unity. Demo completa continua pendente; chamadas estão paradas. Um diagnóstico mínimo com saída streaming é proposta futura, não execução autorizada por este registro.

## Handoff preservado antes do ensaio 03

Atualizado em 13/11/2026. **Primeira versão local configurada; demonstração completa ainda não passou. Chamadas de modelo estão paradas aguardando decisão explícita.**

## Objetivo e limites

Entregar a primeira operação visível das três assinaturas: Codex como arquiteto desta conversa, Gemini Flash como executor e Claude como revisor. Usar um runner local pequeno, contexto compartilhado, saídas preservadas e acompanhamento privado no GitHub. A aprovação do usuário cobre essa implementação e uma demonstração somente de leitura. Não cobre instalações, gameplay, testes Unity, commits/pushes, merge/deploy ou faturamento por API.

- Raiz: este repositório `Purrnet-Purrdiction-Technician`.
- Branch aprovada: `fix/readiness-hardening`; checkpoint publicado `04e0acc7a989e502ecfd0bc3c7f7d86f916ee5d8`.
- GitHub esperado: **kenzorxuauj**. [Projeto privado](https://github.com/users/kenzorxuauj/projects/1).
- [Entrega da migração](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/3), [diagnóstico futuro de capacidade](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/4).
- [Contexto do jogo](../ProjectContext.md), [validação histórica](../ValidationStatus.md), [guia operacional](OperatingGuide.md).
- Os arquivos de implementação atuais são locais e ainda não foram commitados/pushados.

## Memória obrigatória do jogo

O aceite funcional foi registrado para o candidato histórico `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Isso não encerra a capacidade: **prontidão global INCOMPLETE**. No diagnóstico de 30 clientes, 7.198 ações legais foram tentadas, 7.111 aceitas e **87 ausentes**, não vistas no sanitizador. CPU média steady **98,834%**, acima de 85%. Causalidade ainda não determinada. A matriz longa e o soak permanecem **NOT RUN**.

Não repetir Bind/ConeBreath/Blizzard/Grenade/armas nem campanhas já aprovadas pela leitura de handoffs históricos. O próximo trabalho de jogo proposto é análise offline das 87 identidades e da preservação de snapshots/métricas; executar ou corrigir o jogo exige autorização própria.

## Demonstração aprovada

Política refinada pelo usuário: somente a franquia incluída nas assinaturas, sem créditos extras, overages, auto-reload, compras ou resets automáticos. Arquitetos: GPT-6.1 Sol High e Claude Opus High. Extra High somente por pedido explícito, como nesta conversa de migração. Executor: Gemini Flash High; reduzir esforço apenas com justificativa na tarefa. Maior esforço não garante qualidade e não elimina revisão/validação.

Verificação observada na UI em 13/11: Claude Pro com créditos de uso em US$ 0 e toggle desligado; ChatGPT Plus com 0 créditos, automatic reload desligado e sem histórico de consumo de créditos. Antigravity CLI e conexão Zed recebem `useG1Credits:false`; o binário instalado validou esse campo tipado em consulta sem modelo. Nenhuma compra, reset ou mudança de assinatura foi feita. O recibo local em `Artifacts/AIWorkflow/billing-confirmation.json` é pré-requisito do runner. A observação vale para o estado conferido; alterações futuras no faturamento exigem nova conferência.

Pergunta: qual é o próximo passo de validação justificável com o checkpoint salvo?

Plano do arquiteto Codex: Flash deve produzir um procedimento offline curto que compare as 87 identidades com os diários já existentes, indique as fronteiras de entrada observáveis e os dados que faltam, e preserve os PASS anteriores. Claude deve revisar o procedimento, procurar causalidade não comprovada, repetição indevida de testes e ampliação de escopo. A demonstração entrega uma recomendação; não executa o procedimento no jogo.

O runner deve carregar explicitamente este arquivo, `AGENTS.md` e `ValidationStatus.md`, registrar seus hashes e exigir reconhecimento do contexto nos resultados. Usar no máximo **uma invocação Flash e uma Claude**, sem repetição automática. O plano inicial é desta conversa Codex; não é uma nova chamada headless ou uma conversa importada no Zed.

## Retomada

Tentativa `checkpoint-20261113-01`: uma invocação Flash High chegou ao timeout de 210 s, sem resposta; CLI reportou zero tokens, sem confirmação independente de cobrança. Claude não foi chamado. O registro permanece intacto. Foram encontrados dois servidores MCP Unity herdados; startup MCP bloqueante em headless é hipótese de causa, não causalidade demonstrada.

O usuário aprovou separadamente desativar `unity` e `unity-mcp` na configuração global MCP do Google, preservando definições/backup, e uma nova tentativa `checkpoint-20261113-02`. A CLI confirmou ambos disabled. Nenhuma instância Editor, login ou licença Unity foi alterada. O runner agora recusa MCP global ativo antes de modelos, confia somente nesta raiz aprovada por sessão, mantém deny de ferramentas e remove a combinação ineficaz de plan com slash commands desativados. Limites da nova tentativa: uma invocação Flash High com deadline de 90 s; somente em caso de sucesso, uma revisão Opus High. Sem repetição automática. Checks locais da automação: 18 PASS; a demonstração completa ainda precisa de resultado observado.

Resultado da tentativa 02: timeout nativo após 80 s, sem resposta. Claude novamente não foi chamado. O recibo de integridade dessa tentativa registra zero alterações em fontes protegidas. Desativar MCP não resolveu sozinho o bloqueio.

Na inspeção interativa posterior, a CLI apresentou um prompt de confiança do projeto. A revisão automática rejeitou selecionar Yes por conceder confiança persistente de leitura/edição/execução além da inspeção somente de leitura. O usuário então aprovou explicitamente essa confiança e ela foi aceita; a CLI identificou a conta como **Google AI Pro**. Preflight agora verifica que a raiz exata está na lista de confiança nativa. Metadados novos confirmaram **GPT-6.1 Sol / high** e **Claude opus / high**. O Codex vazio aberto no Zed também foi ajustado para High; esta conversa de migração conserva a exceção Extra High pedida pelo usuário.

Durante a tentativa de abrir `/usage` no terminal, o comando foi interpretado como mensagem de modelo `usage`. O agente cancelou ao observar a geração e encerrou a CLI. Contabilizar como uma invocação adicional interrompida; a interface reportou 20,1 s de pensamento e acesso a arquivo negado. O consumo exato não foi medido. **Não** considerar isso consulta de quota bem-sucedida ou demonstração do workflow. Detalhes apenas em `Artifacts/AIWorkflow/interrupted-quota-inspection.json`, sem publicar conversa bruta.

Total até este handoff: **3 invocações auxiliares Google** (duas headless com timeout e uma inspeção interrompida), **0 Claude**. Nenhuma compra/reset/API fallback foi feita. O painel de quota Google ainda não foi verificado. Foi solicitada uma decisão separada para um único ensaio real após a confiança, aceitando parada por erro de quota; não executar pelo simples fato de a aprovação condicional anterior existir. Aguardar resposta explícita a essa pergunta pendente. Checks locais atuais: **19 PASS**.

O [quadro privado](https://github.com/users/kenzorxuauj/projects/1) está configurado com cinco colunas, Area e Blocked, duas issues e PR 2 draft; a issue de migração permanece bloqueada até a demonstração. O status do runner é uma prova de atividade/erro real, não uma simulação de respostas das três empresas. Memória compartilhada está configurada e hasheada; reconhecimento pelos dois workers ainda não foi demonstrado.

Abrir `Artifacts/AIWorkflow/CurrentRun.md` no Zed ou executar `node Scripts/AIWorkflow/workflow.mjs status`. O status local mostra apenas eventos realmente registrados. A falta de processo não transforma uma etapa incerta em concluída. O GitHub acompanha entregas; as saídas detalhadas do run ficam locais até aprovação de publicação.
