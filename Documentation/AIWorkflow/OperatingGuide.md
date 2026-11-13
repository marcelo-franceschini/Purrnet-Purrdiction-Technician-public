# Operação das assinaturas e memória comum

Estado inicial: primeira versão local em implementação em 13/11/2026. Não representa aceite de operação diária ou de gameplay.

## Superfícies e responsabilidades

| Superfície | Uso |
| --- | --- |
| Zed, conversa principal | Um arquiteto Codex ou Claude define a tarefa e recebe a entrega |
| Zed, terminal da tarefa | Progresso real do runner e erro/cancelamento visíveis |
| Zed, `Artifacts/AIWorkflow/CurrentRun.md` | Situação, fontes, modelos, resultados e próxima ação |
| GitHub Projects privado | Cartões de entregas ligados a issues e PR; não é telemetria contínua |
| `AGENTS.md` | Instruções curtas comuns e ponto de entrada |
| `CurrentTask.md` | Handoff durável, limites aprovados e situação atual |
| Contexto/validação/decisões existentes | Autoridade técnica, evidência histórica e decisões revisadas |

Fluxo comum: arquiteto → tarefa delimitada → Flash → arquiteto. Chamar o segundo arquiteto quando uma revisão independente justificar o custo. A primeira demonstração inclui Claude para comprovar as três participações.

As conversas ACP no Zed são independentes. O runner usa as CLIs oficiais por processos locais; as chamadas aparecem no terminal/status, não como mensagens mágicas em três chats ACP. O arquiteto desta migração é a conversa Codex atual. A nova conversa Codex aberta no Zed ainda não importou esse histórico; ela recupera contexto pelos arquivos.

## Uso local

Executar com o Node já instalado, a partir da raiz:

```text
node Scripts/AIWorkflow/workflow.mjs prepare
node Scripts/AIWorkflow/workflow.mjs preflight
node Scripts/AIWorkflow/workflow.mjs run
node Scripts/AIWorkflow/workflow.mjs status
node Scripts/AIWorkflow/workflow.mjs cancel
node --test Scripts/AIWorkflow/workflow.test.mjs
```

`prepare` cria apenas o pacote fixo da demonstração autorizada. Se ele já existe, não cria outro nem amplia a autorização. `run` consome esse pacote uma única vez. `status` e reabrir o Markdown nunca usam modelos. `cancel` solicita parada local do run em andamento. As tarefas Zed usam a mesma raiz e não salvam buffers de gameplay.

## Limites e verificação

- Autenticação: ChatGPT no Codex; `claude.ai`/firstParty/Pro no Claude; login Google no Antigravity. Chaves/overrides de API são removidos somente do ambiente dos processos filhos. O runner não copia credenciais.
- Padrões pedidos pelo usuário: GPT-6.1 Sol High e Claude Opus High para arquitetura; Gemini Flash High para o executor. Extra High exige pedido explícito. Rotinas mecânicas devem usar scripts; qualquer ajuste de esforço deve constar na tarefa, sem escalonamento automático. Nenhum fallback de modelo/provedor.
- Antigravity recebe `useG1Credits:false` por sessão, preset strict, raiz aprovada em `trustedWorkspaces` e deny explícito de arquivos, comandos, URLs e MCP. Slash commands ficam desativados; não combinar `--mode plan` com essa opção, pois a CLI informou que plan não tem efeito nessa combinação. O piloto não depende de sandbox OS indisponível no Windows.
- A consulta headless exige **nenhuma definição MCP** nas fontes Google: `~/.gemini/config/mcp_config.json`, o legado `~/.gemini/settings.json` e `.gemini/settings.json` do projeto. Marcar `disabled` não bastou: nos logs dos ensaios 02/03, `unity-mcp` (ativo no arquivo legado) ficou "still connecting" até o timeout e uma instância `unity` disabled também iniciou. O preflight bloqueia antes de qualquer chamada. Deny de tool calls não impede startup de servidores. Não reativar nem controlar Unity antes de aprovar a configuração correta do Editor/projeto.
- Após timeout Google, inspecionar primeiro o log local da execução em `~/.gemini/antigravity-cli/log/` somente por linhas de erro/MCP/timeout, com redação de e-mails e tokens, antes de propor nova chamada. Não publicar o log.
- Claude recebe zero ferramentas, MCP vazio, modo de permissão manual e customizações desativadas; o pacote comum entra explicitamente no prompt. Não usar `--bare`, que exclui OAuth, nem bypass de permissões.
- Uma invocação pode conter várias requisições internas do fornecedor. O limite de invocações/timeout/tamanho não é um teto financeiro nem uma conversão entre quotas. Guardar tokens reportados sem tratá-los como cobrança de assinatura.
- Limites do piloto: duas invocações auxiliares no máximo, uma por etapa, sem retry do runner; contexto e saída limitados e timeout por processo. Falta de quota/auth interrompe o fluxo. Não comprar/resetar quota ou ativar API automaticamente.
- Conferir entrada e executáveis antes de cada etapa. Alteração de arquivos de contexto invalida o pacote. Saída incompleta, tool call, negativa de permissão, falha de processo, timeout ou revisão que exige alterações não são PASS.
- Os arquivos de gameplay são inventariados antes/depois. A criação de Scripts/AIWorkflow e a atualização do classificador mudam o digest corrente; os PASS antigos mantêm o digest histórico. Só executar checks estáticos/locais da automação nesta aprovação.

## Retomada e publicação

Cada run possui ID, lock exclusivo, manifesto, eventos, prompts, saídas e recibos em `Artifacts/AIWorkflow/`. `active-task.json` só seleciona um novo run após autorização explícita com escopo de consulta. Uma etapa que já começou não pode ser cobrada novamente por um segundo clique. Se o processo morrer, o próximo `run` recusa a repetição e exige inspeção/decisão; não repete automaticamente. `status` e `cancel` informam lock órfão e etapa incerta, sem apagar o lock nem reescrever o manifesto. As três tentativas headless falharam no timeout e estão preservadas; cada tentativa adicional recebeu aprovação separada. Não há nova repetição autorizada. Ver [histórico](RunHistory-2026-11-13.md).

No encerramento, o arquiteto revisa a entrega e atualiza o handoff e a issue com resumo/evidência/limite. Não publicar transcrições brutas nem logs privados. Implementação e documentos ficam sem commit/push até autorização específica. Futuras tarefas necessitam de escopo e pacote próprios; o piloto não é um agendador autônomo.

## Fontes consultadas

- [Codex não interativo](https://learn.chatgpt.com/docs/non-interactive-mode).
- [Claude com assinatura](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan), [memória comum](https://code.claude.com/docs/en/memory).
- [Antigravity headless](https://antigravity.google/docs/cli/headless/), [permissões](https://antigravity.google/docs/permissions/), [créditos](https://antigravity.google/docs/cli/credits/).
- [Zed ACP](https://zed.dev/docs/ai/external-agents), [tarefas](https://zed.dev/docs/tasks).
- [GitHub Projects](https://docs.github.com/en/issues/planning-and-tracking-with-projects/learning-about-projects/about-projects).
