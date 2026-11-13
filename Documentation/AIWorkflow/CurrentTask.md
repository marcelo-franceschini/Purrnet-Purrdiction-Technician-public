# Tarefa atual e retomada

Atualizado em 13/11/2026 pela revisão Claude Opus High no Zed. **O ensaio `checkpoint-20261113-05` completou o handoff real Flash → Claude pela primeira vez.** Status `needs_review`: Claude pediu revisão da recomendação do Flash. **Nenhuma nova chamada de modelo ou análise de jogo está autorizada.**

## Identidade e limites

- Raiz `Purrnet-Purrdiction-Technician`, branch `fix/readiness-hardening`; commits locais sem push a partir de `04e0acc`. PR #2 draft.
- GitHub **kenzorxuauj**: [quadro privado](https://github.com/users/kenzorxuauj/projects/1), [issue #3 migração](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/3), [issue #4 capacidade](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/issues/4).
- [Contexto do jogo](../ProjectContext.md), [validação](../ValidationStatus.md), [guia](OperatingGuide.md), [histórico e diagnóstico](RunHistory-2026-11-13.md).
- Aprovação vigente: só o workflow local. Exclui novas chamadas de modelo, instalações, outras mudanças globais, Unity, gameplay, push, contas e faturamento.

## Memória do jogo

Aceite funcional registrado para o candidato histórico `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61` (Bind/ConeBreath/Blizzard/Grenade/armas/lifecycle). Prontidão global **INCOMPLETE**: no diagnóstico de 30 clientes, 7.198 ações legais tentadas, 7.111 aceitas e **87 ausentes**, não vistas no sanitizador; CPU steady **98,834%** (>85%). Causa não determinada. Matriz e soak **NOT RUN**. Scripts alterados mudam o digest corrente; nenhum PASS histórico se transfere.

## Modelos e cobrança

Somente franquia das assinaturas; sem créditos extras, overages, auto-reload, compras, resets, API ou fallback. Arquitetos GPT-6.1 Sol High e Claude Opus High; executor Gemini 3.8 Flash High. UI conferida em 13/11: ChatGPT Plus créditos 0 e reload desligado; Claude Pro créditos US$ 0 e toggle desligado; Antigravity com `useG1Credits:false`. Quota Google informada pelo usuário: cerca de 0% em 5 h e 2% na semana. Contadores zerados em timeout não significam consumo zero.

## Workflow: causas e correções

- Ensaios 01–03: o turno headless esperava o MCP `unity-mcp`, ativo no legado `~/.gemini/settings.json`. Os MCPs Unity foram removidos com backup e aprovação; o preflight bloqueia qualquer definição MCP Google.
- Ensaio 04: chegou ao modelo, mas o Flash gastou cerca de 11k tokens de raciocínio deliberando se podia usar `finish`, que `--json-schema` exige, porque o prompt proibia ferramentas. Agora o prompt manda usar `finish` uma vez; deadline Google de 240 s.
- Outras correções: a identidade da sessão Claude-mãe não passa ao filho, UTF-8, lock órfão, limite de linha de comando e modelo verificado ou não. Testes 26/26 PASS.
- Contagem: 6 invocações Google e 1 Claude no pipeline.

## Ensaio 05 (13/11, 15:10, iniciado pelo usuário no Zed)

Flash respondeu em 27 s (cerca de 15,8k de entrada, 2,7k de raciocínio, 3,5k de saída; o modelo não é informado pela CLI). Opus respondeu em 19 s (modelo `claude-opus-5-5` verificado, 0 buscas web, 0 negações). Ambos reconheceram o mesmo pacote; `integrity.json` com `changed: []`. Recibos em `Artifacts/AIWorkflow/runs/checkpoint-20261113-05/`.

Revisão Claude (`revise`): a direção offline está correta, mas correlacionar as perdas "com picos de CPU" presume causalidade não comprovada. "Server logs" e a ausência de traces de transporte não constam dos recibos. A análise de jogo exige aprovação própria.

## Próximo passo proposto, a aprovar separadamente

Análise somente leitura do Diagnostic-30 `a8442b75…`, seguindo `Documentation/Investigation/InputLossInvestigationPlan.md`. Para cada uma das 87 identidades, localizar o último estágio alcançado antes do sanitizador e tabular por cliente, ação, fase e tempo. CPU e RAM entram como covariáveis, comparadas com uma amostra de ações aceitas no mesmo período. Manter separadas as 10 perdas antigas e listar como achados à parte os defeitos do harness (snapshots e `metrics.json`). Se os dados não isolarem o estágio, parar e propor uma reprodução limitada. Sem Unity, sem afrouxar budgets e sem repetir campanhas aceitas.

`node Scripts/AIWorkflow/workflow.mjs status` e `Artifacts/AIWorkflow/CurrentRun.md` não chamam modelos. Etapas concluídas ou incertas nunca se repetem automaticamente.
