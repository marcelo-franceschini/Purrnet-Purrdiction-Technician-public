# Migração do fluxo com três assinaturas

**Execução posterior ao plano:** consultar primeiro o [handoff atual](AIWorkflow/CurrentTask.md) e o [guia operacional](AIWorkflow/OperatingGuide.md). A configuração local, memória e quadro já existem; a demonstração continua sem aceite. Estados anteriores das fases abaixo são históricos e não autorizam repetir chamadas, campanhas do jogo ou publicações.

Revisão: 2026-11-13, America/Sao_Paulo. **Migração em andamento; operação diária ainda não aceita.** Instalações e sessões ACP já foram verificadas; UI, continuidade, memória comum, quadro e delegação ainda têm critérios pendentes. O [estado conferido](AIWorkflow/MigrationStatus.md) registra evidência e autorizações; a [validação do jogo](ValidationStatus.md) preserva o trabalho anterior.

## Objetivo e limites vigentes

ChatGPT/Codex e Claude serão arquitetos; Gemini Flash, através de Antigravity CLI, será executor. Cada fornecedor usa seu próprio login de assinatura. Zed é o console; GitHub Projects privado acompanha entregas; documentação revisada conserva decisões/contexto. VS Code e Unity continuam disponíveis para engenharia e depuração.

O usuário exige proposta/aprovação antes de instalações ou alterações. Foram aprovadas a limpeza dos oito documentos, a preparação local e, depois, staging dos 23 caminhos, dois commits e push como kenzorxuauj para a branch privada existente. O primeiro commit de evidência e seus dois objetos LFS já foram publicados/recuperados e conferidos; este plano integra o segundo commit. PR 2 permanece draft. Isso não autoriza merge/deploy, conta/licença, configurações Zed, instruções na raiz, scripts, prompts ou testes Unity. Propor cada próxima fase antes da alteração.

Identidades obrigatórias: GitHub **kenzorxuauj**; Unity vinculado ao Google **joaocolitti**. Verificar identidade e parar em divergência/expiração. Não prometer login permanente nem trocar de conta automaticamente.

## Arquitetura e responsabilidades

| Camada | Responsabilidade | Limite |
| --- | --- | --- |
| Codex + login ChatGPT | Arquiteto/revisor pela assinatura OpenAI | Não compartilha automaticamente a memória de Claude/Google |
| Claude Code + login Claude Pro | Arquiteto/revisor pela assinatura Anthropic | Modelo e permissões precisam de conferência por sessão |
| Antigravity CLI + login Google | Executor usando Flash explicitamente | Claude dentro de Antigravity usa o caminho Google, não Claude Pro |
| Zed + ACP | Sessões, atividade e revisão visual | Três conexões não constituem delegação automática |
| GitHub privado | Issues, prioridade, fase, responsável e links | Quadro não prova execução ou qualidade |
| Documentação + Git | Regras, decisões, handoff e revisões | Sem tokens, conversas brutas, memória privada ou logs de licença |
| Unity + scripts mantidos | Editor correto, gates e recibos | Resposta de modelo não é aceite de gameplay |

~~~mermaid
flowchart TD
    A[Inventário e documentos reconciliados] --> B[Checkpoint com evidência e publicação verificada]
    B --> C[Identidades e permissões demonstradas]
    C --> D[Zed e continuidade da conversa]
    D --> E[Memória comum e quadro privado]
    E --> F[Delegação limitada e recuperação testadas]
    F --> G[Retomar diagnóstico de capacidade]
~~~

## Fase 1 — Reconciliar o estado e preservar o trabalho

**Situação:** limpeza dos oito documentos concluída e verificada. Inventário, digest da fonte, leitura de recibos, privacidade do repositório e identidades CLI conferidos; o recibo de checks está no estado da migração. As fases seguintes permanecem propostas.

- Corrigir afirmações de integração não iniciada e substituir Gemini CLI por Antigravity nas recomendações vigentes, preservando a explicação do erro anterior.
- Atualizar ProjectContext, guia de validação e cabeçalho do antigo handoff. Ordens históricas para a próxima Luna não são o próximo trabalho desta migração.
- Separar situação do ambiente e qualidade do jogo. Distinguir PASS histórico, falha, incompletude, não execução e falta de evidência.
- Preservar integralmente o relatório local e oito fixtures; comparar hashes antes/depois da limpeza.

**Saída:** documentos concordam sobre candidato, resultados, pendências, autorização e próxima ação. Esta revisão não constitui nova execução Unity ou publicação.

## Fase 2 — Preparar checkpoint recuperável e publicá-lo após aprovação

**Situação:** [checkpoint de evidência](Evidence/MigrationCheckpoint-2026-11-13/README.md) publicado em 1ae3978; os dois objetos LFS foram recuperados de GitHub para cache novo e conferidos. Complemento de 62,96 MiB; 4.245 entradas selecionadas verificadas entre complemento/base. O [plano de dois commits](Evidence/MigrationCheckpoint-2026-11-13/COMMIT-PLAN.md) foi aprovado; este handoff é o segundo. Cinco hashes históricos sem fonte exata continuam registrados.

**Linha de base:** HEAD local/remoto em 6a8b760; 12 arquivos não commitados antes da limpeza. Das 32 referências novas a TestResults, 31 estavam na raiz principal; a captura restante foi depois localizada como contraparte no clone_2. Nenhuma estava no ZIP publicado anterior. O complemento preserva a origem sem sobrescrever arquivos principais.

1. Inventariar caminhos/SHA-256 antes de commits. Distinguir trabalho anterior de testes/fixtures dos documentos de migração.
2. Preparar nova seleção de evidência com manifest/recibo: resultados, trilhas necessárias, ledgers, desempenho e fontes das fixtures. Conferir dependências dos recibos, não apenas os links do Markdown.
3. Preservar ZIP antigo. Propor novo checkpoint LFS em Documentation/Evidence, sem executáveis, Library, credenciais, logs de licença ou conversas privadas.
4. Registrar a captura ausente; não inventar, regenerar retroativamente ou eliminar o registro que a citava.
5. Apresentar diff, arquivos, tamanhos e organização dos commits. Usar conjuntos explícitos, sem incluir toda a árvore por conveniência.
6. Após aprovação, confirmar kenzorxuauj também no transporte de autenticação Git e criar commits separados para evidência/estado do jogo e migração. Manter branch e PR draft, salvo nova decisão. Sem force-push, merge ou deploy automático.
7. Verificar commit remoto e disponibilidade/integridade LFS. Push do Markdown não prova backup de TestResults ignorados ou configurações de perfil.

**Saída:** fonte, documentos e evidência selecionada são recuperáveis na revisão publicada; exclusões/lacunas estão listadas. Publicação requer autorização separada.

## Fase 3 — Fixar identidade, permissões e consumo

- GitHub: exigir kenzorxuauj, conferir origem privada e branch. Verificar o mecanismo de autenticação do Git: login de gh e autor de commit não são a mesma coisa.
- Unity: conferir CLI, Hub e ativação local separadamente. CLI usa a conta esperada, mas não tem pin por projeto; propor pin documentado quando autorizado. Ele não fixa o login do Hub nem transfere licença.
- Usar a conta Windows desktop com acesso à sessão licenciada; não redefinir licença para contornar isolamento do agente.
- Antes de controlar Editor, exigir caminho principal, versão e instância alcançável. A configuração MCP legada precisa de correção aprovada e prova de destino.
- Conferir permissões efetivas: Claude inicia em Auto; Codex em Agent; Antigravity em Default. Começar em Plan/leitura. Perfis e ferramentas Zed não se aplicam automaticamente ao agente externo.
- Um escritor por checkout e um controlador Unity. Clones ParrelSync compartilham arquivos por junction e não isolam edições concorrentes.
- Definir modelo/esforço por tarefa. Flash explícito; estado atual: Flash High, Codex gpt-6.1-sol/xhigh e Claude default. Default não comprova Opus.
- Conferir quota/consumo adicional antes de prompts. Não alternar para API, comprar créditos, elevar esforço, trocar fornecedor ou repetir chamadas automaticamente. Fallback de créditos Google ainda precisa de prova.

**Saída:** conta errada, licença indisponível, raiz incorreta, quota encerrada ou permissão inadequada interrompem a ação com motivo claro. Sem bypass global de aprovação/sandbox.

## Fase 4 — Finalizar Zed e demonstrar continuidade

- Concluir onboarding com preferências propostas. A tela observada ainda é Welcome; Claude/Codex mostram checkmarks. Antigravity precisa ser visto no seletor.
- Selecionar entradas com os executáveis/adaptadores aprovados; conferir UI, modelo, modo, pasta, cancelamento e diffs. Handshake externo não substitui essa prova.
- Esta conversa é sessão local Codex/VS Code com cwd GamesFolder. ACP a lista nessa pasta, não em Purrnet-Purrdiction-Technician.
- Usar importação documentada no contexto GamesFolder e abrir a conversa correspondente. A importação pode acrescentar outras sessões arquivadas; isso não autoriza retomá-las ou executar tarefas antigas.
- Registrar handoff final antes da troca; manter uma interface escrevendo nesta conversa. Importação/retomada na UI ainda não ocorreram.
- Novas sessões do jogo começam na raiz principal. Não editar banco/rollout/cwd privados para forçar correspondência.
- Claude/Flash recebem contexto por arquivos/tarefas; não herdam automaticamente o histórico privado desta conversa.

**Saída:** usuário encontra a conversa e reconhece o último estado sem duas interfaces atuando ao mesmo tempo. VS Code permanece disponível para recuperação/depuração.

## Fase 5 — Memória comum e acompanhamento visível

| Informação | Autoridade |
| --- | --- |
| Intenção e invariantes | ProjectContext, ProductVision, Architecture e decisões |
| Validação observada | ValidationStatus + recibos da fonte identificada |
| Migração e aprovações | AIWorkflow/MigrationStatus |
| Regras obrigatórias curtas | AGENTS.md comum, com carga nativa demonstrada |
| Prioridade/tarefa/responsável | Issue/Project escolhido; ainda não conectado |
| Execução em andamento | Recibo local; estado remoto com última sincronização |
| Memória privada de agente | Auxílio de recuperação, sujeito às autoridades acima |

- Instrução inicial curta e leitura sob demanda; não enviar o relatório inteiro em cada tarefa.
- Claude e Antigravity documentam AGENTS.md; conferir carga nas versões instaladas. Importadores finos somente se necessários, sem três cópias divergentes.
- AGENTS.md comum na raiz ainda não existe. Versioná-lo exige ajuste explícito do classificador em Test-Repository.ps1.
- **Impacto na evidência:** todo Scripts integra o digest. Mudar o classificador ou adicionar Scripts/AI muda a identidade. Planejar checks/endpoints correspondentes; não atribuir o recibo antigo ao digest novo.
- Pedir escopo GitHub Projects na conta correta quando autorizado. Consulta atual falha por ausência de read:project; isso não prova ausência de quadro.
- Inspecionar antes de criar; Project privado ligado ao repositório privado. Verificar as duas visibilidades.
- Vistas: atual, precisa do usuário, roadmap. Fases: Backlog, Ready, Planning, Working, Review, Validating, Done, Blocked. Campos: prioridade, área, arquiteto, executor, bloqueio, evidência.
- Lista de sessões mostra atividade; quadro mostra entregas. Encerrar processo/PR não aprova produto automaticamente.

**Saída:** três sessões novas recuperam raiz, identidades, validação e próximo passo corretos; uma tarefa é compreensível sem conversas antigas.

## Fase 6 — Delegação limitada e operação diária

- Um arquiteto lidera; o outro revisa quando justifica o custo. Flash recebe entrega pequena, arquivos permitidos, invariantes, aceite e limite de tentativas.
- Começar por consulta somente de leitura verificável. Aprovar prompts/limite de consumo antes; nenhum prompt foi enviado nas provas de conexão.
- Usar interfaces oficiais das CLIs/logins. Zed/ACP não entregam tarefas automaticamente entre fornecedores.
- Se faltar padronização, propor launcher pequeno: ID, executáveis conhecidos, raiz, revisão, timeout, cancelamento e saída estruturada. Scripts/AI continuam proposta.
- Distinguir em andamento, concluída, falha, cancelada e desconhecida. Se GitHub falhar, guardar recibo e repetir só sincronização, não trabalho.
- Testar duplicação, segunda escrita, caminho indevido, timeout, erro, saída inválida e cancelamento com processos controlados; não consumir modelos para simular toda falha.
- Demonstrar parar, reabrir e retomar sem duplicar execução, perder decisão, repetir efeito ou declarar PASS sem evidência.

**Saída:** uma tarefa passa por planejamento, Flash, revisão e verificação; nova sessão recupera o estado. Sem merge/deploy automático, escalonador permanente, banco adicional ou UI própria aprovados.

## Fase 7 — Retomar o jogo no ponto correto

A [síntese de validação](ValidationStatus.md) governa a retomada. Aceite funcional foi registrado como concluído; capacidade global continua INCOMPLETE. Não repetir Bind/Cone/Blizzard/Grenade, gate ou builds aprovados sem mudança de fonte, escopo ou problema novo que justifique.

Próximo trabalho proposto: examinar os 87 comandos ausentes no diagnóstico de 30 clientes; distinguir saturação, fronteiras de entrada observadas e falhas de coleta. Corrigir preservação de snapshots/métricas do harness antes de nova reprodução, se necessário. CPU alta e perda coexistem; causalidade não foi estabelecida.

Progressão 30, matriz de 12 repetições de 600 s e soak de 7.200 s mantêm perfil/budgets/piso de 768 MiB. Não iniciar etapas dependentes após FAIL/INCOMPLETE nem reduzir critérios para PASS. Outro PC e interação manual em build comum são qualificações distintas. Esta migração não autoriza execução.

## Aceite final e recuperação

Concluir somente após: checkpoint remoto/LFS verificável; lacunas/exclusões registradas; contas corretas nas superfícies necessárias; Zed e conversa utilizáveis; memória comum demonstrada; quadro visível; delegação/cancelamento/recuperação comprovados; handoff fiel do jogo.

Falha registra causa/último estado confirmado. Preservar configuração anterior para reversão aprovada, checkout, histórico e VS Code. Não desinstalar ferramentas, apagar sessões, mover pastas, trocar políticas globais ou modificar licença como efeito da limpeza.

## Fontes e evidência

- [Estado conferido](AIWorkflow/MigrationStatus.md), [validação](ValidationStatus.md), [reavaliação corrigida](AIWorkflow-Reassessment-2026-11-13.md).
- [OpenAI/auth](https://learn.chatgpt.com/docs/auth), [execução não interativa](https://learn.chatgpt.com/docs/non-interactive-mode), [memória](https://learn.chatgpt.com/docs/customization/memories).
- [Anthropic/assinatura](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan), [memória/AGENTS.md](https://code.claude.com/docs/en/memory).
- [Google/depreciação](https://developers.google.com/gemini-code-assist/docs/deprecations/code-assist-individuals), [Antigravity ACP](https://antigravity.google/docs/cli/acp/), [regras](https://antigravity.google/docs/rules/), [créditos](https://antigravity.google/docs/cli/credits/).
- [Zed/agentes/importação](https://zed.dev/docs/ai/external-agents), [sessões](https://zed.dev/docs/ai/parallel-agents), [GitHub Projects/escopos](https://cli.github.com/manual/gh_project), [privacidade Project](https://docs.github.com/en/issues/planning-and-tracking-with-projects/managing-your-project/managing-visibility-of-your-projects), [Unity/licenças](https://docs.unity.com/en-us/hub/manage-license).

Capacidades de fornecedores são documentação consultada; sequência/controles são propostas para este workspace; resultados locais têm limites no estado conferido. Suporte atual não garante disponibilidade ou termos futuros.
