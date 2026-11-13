# Tarefa atual e retomada

Atualizado em 13/11/2026 pela revisão Claude Opus High no Zed. **O handoff real Flash → Claude ainda não funcionou.** Os logs locais indicam a causa provável dos timeouts, sem prova por execução. O runner foi corrigido localmente. O ensaio 04 (13/11, 15:01) **falhou por timeout**, mas pela primeira vez a requisição chegou ao modelo. **Nenhuma nova chamada de modelo está autorizada.** O commit local sem push foi autorizado.

## Identidade e limites

- Raiz `Purrnet-Purrdiction-Technician`, branch `fix/readiness-hardening`, checkpoint publicado `04e0acc7a989e502ecfd0bc3c7f7d86f916ee5d8`; workflow local sem commit/push. PR #2 draft.
- GitHub **kenzorxuauj**: [quadro privado](https://github.com/users/kenzorxuauj/projects/1), [issue #3 migração](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/3), [issue #4 capacidade](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/4).
- [Contexto do jogo](../ProjectContext.md), [validação](../ValidationStatus.md), [guia](OperatingGuide.md), [histórico e diagnóstico](RunHistory-2026-11-13.md).
- Aprovação vigente: revisar e corrigir somente o workflow local (Scripts/AIWorkflow, AGENTS.md, configs de projeto, Documentation/AIWorkflow, recibos em Artifacts). Exclui instalações, mudanças globais/perfil, chamadas de modelo, Unity, gameplay, commit/push, contas e faturamento.

## Memória do jogo

Aceite funcional registrado para o candidato histórico `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61` (Bind/ConeBreath/Blizzard/Grenade/armas/lifecycle). Prontidão global **INCOMPLETE**: no diagnóstico de 30 clientes, 7.198 ações legais tentadas, 7.111 aceitas e **87 ausentes**, não vistas no sanitizador; CPU steady **98,834%** (>85%). Causa não determinada. Matriz e soak **NOT RUN**. Scripts alterados mudam o digest corrente; nenhum PASS histórico se transfere. Próximo trabalho de jogo proposto: análise offline das 87 identidades, com aprovação própria.

## Modelos e cobrança

Somente franquia das assinaturas; sem créditos extras, overages, auto-reload, compras, resets, API ou fallback. Arquitetos GPT-6.1 Sol High e Claude Opus High; executor Gemini 3.8 Flash High. UI conferida em 13/11: ChatGPT Plus créditos 0 e reload desligado; Claude Pro créditos US$ 0 e toggle desligado; Antigravity recebe `useG1Credits:false`. Quota Google informada pelo usuário em 13/11, pela página web: cerca de 0% na janela de 5 h e 2% na semanal.

## Diagnóstico dos ensaios 01–03

Contagem: **5 invocações Google** (quatro headless com timeout, uma interativa interrompida) e **0 Claude no pipeline**. Esta conversa Claude no Zed é consulta separada pedida pelo usuário, não sucesso do pipeline.

Evidência dos logs locais da CLI Google, lidos só em linhas de erro/MCP e com redação: nos três ensaios o modelo foi resolvido e a conversa criada; depois `unity-mcp` ficou "still connecting" a cada 30 s até o `print timeout`, sem resposta impressa; em 02/03, `Failed to append MCP servers from specs` e fechamento de uma instância `unity`. `unity-mcp` continua ativo no arquivo legado `~/.gemini/settings.json`, que a desativação aprovada não alterou; `unity` com `disabled:true` também iniciou.

Hipótese principal, **não comprovada**: o turno headless espera o startup MCP e nunca chega à inferência. Tamanho do prompt, schema ou versão não foram demonstrados como causa; a quota informada torna a quota improvável.

## Ensaio 04

Executado pelo usuário pela tarefa Zed depois da remoção dos MCPs Unity. No log, já não aparece "still connecting". Após 10 s, a CLI enviou `streamGenerateContent` e recebeu um ResponseID, com `num_turns: 1`, mas a resposta não terminou antes do `print timeout` de 80 s. Envelope com tokens 0, Claude não chamado e `integrity.json` com `changed: []`. **Conclusão:** a remoção dos MCPs destravou a chegada à inferência. Resta uma geração Flash High que excedeu cerca de 72 s. Não se sabe se ela progredia ou estava travada; a interação anterior de uma palavra já tinha levado 20,1 s pensando.

## Correções locais desta revisão

O preflight agora verifica as três fontes MCP conhecidas e bloqueia qualquer definição, inclusive disabled, antes de chamar modelos. Com a configuração atual ele bloqueia, como esperado. Também: UTF-8 correto, lock órfão/etapa incerta informados sem apagar nada, limite de linha de comando checado antes de consumir a tentativa e modelo reportado marcado como verificado ou não. Checks: **23/23 testes PASS**, Test-Repository PASS 155/155, `git diff --check` limpo; desde o run 03 só `workflow.mjs` e `workflow.test.mjs` mudaram.

## Próximos passos com aprovação separada

1. **Feito em 13/11 com aprovação do usuário:** backup e recibo em `Artifacts/AIWorkflow/settings-backups/*-20261113-mcp-removal.json`; `unity`/`unity-mcp` removidos dos dois arquivos Google, demais chaves preservadas. Check MCP do runner agora passa. Um Unity MCP correto, se desejado, exige nova configuração aprovada.
2. Sem prompt: `node Scripts/AIWorkflow/workflow.mjs preflight` (`claude auth status`, `agy models`).
3. **Feito:** ensaio 04, com falha descrita acima. O runner agora também remove do processo filho a identidade da sessão Claude que o iniciou.
4. **Proposta, não aprovada:** ensaio 05 com `--output-format stream-json` para registrar progresso com horário e um deadline maior (ex.: 300 s). Se houver eventos de progresso, era lentidão; se não houver, é travamento. Se falhar sem sinal MCP, aí sim usar o prompt mínimo com `stream-json`.

`node Scripts/AIWorkflow/workflow.mjs status` e `Artifacts/AIWorkflow/CurrentRun.md` não chamam modelos. Etapas concluídas ou incertas nunca se repetem automaticamente.
