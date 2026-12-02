# Run autônoma: Base Multiplayer (Purrnet), entrega em PR único

Você executa a run completa até a entrega final, sem interrupções. Não faça perguntas e não termine o turno pedindo confirmação. Quando houver dúvida, escolha a opção mais reversível e de menor risco, e registre a escolha no diário (seção 2). Continue até o fim.

Fontes: `Documentation/Prompt-Execucao-Base-Multiplayer.md` (escopo, regras, invariantes, fases e critérios da seção 9) e `Documentation/Status-Execucao-Base-Multiplayer.md` (IDs, estados e evidências).

## 0. Leitura inicial (faça uma vez)
1. `Documentation/AGENTS.md` e `Documentation/ProjectContext.md`.
2. No Prompt: "Regras de execução autônoma" (1–8) e as seções 1, 4, 5, 6, 7, 8 e 9.
3. O Status.

Depois disso, trabalhe pelo diário e pelo Status. Não releia o Prompt inteiro a cada passo: copie para o diário a lista de IDs e critérios.

## 1. Estado de partida (2026-12-02)
- HEAD: `feat/o0-o9-diagnostics-and-s4a` (`8ba8b6f`). A pilha local (`feat/infra-crossplatform-ci` → `build/release-please-semver` → `feat/private-internet-multiplayer` → `feat/o0-o9-diagnostics-and-s4a`) contém todas as fases. Nenhuma branch está no remoto.
- Remoto alvo: `upstream` = `kenzorxuauj/Purrnet-Purrdiction-Technician`. `main` remota em `2f12951`. A conta `gh` tem push, mas não admin.
- PRs existentes no alvo que não são deste trabalho: **#2** e **#5**. Não os feche, edite nem faça force push.
- Não há template de PR no repositório.
- Unity `6000.6.8f1` em `~/Unity/Hub/Editor/6000.6.8f1/Editor/Unity`. `Library/` ainda não existe.
- `pwsh` e `appimagetool` ausentes. `gh` autenticado.
- A árvore de trabalho começa limpa, exceto por este arquivo (`Documentation/Prompt-Continuacao-Autonoma.md`), que é o prompt da run. Commite-o junto com o diário, na primeira entrega.

## 2. Diário de execução (obrigatório)
- Primeira entrega da run: criar `Documentation/Diario-Execucao-Base-Multiplayer.md`. Ele é o acompanhamento que o usuário lê.
- Conteúdo:
  - cabeçalho: início, branch, HEAD, PR (quando existir) e link para o Status;
  - quadro de IDs com estado atual (estados da seção 1, regra 5 do Prompt);
  - decisões: o que foi decidido, por quê e qual alternativa foi descartada;
  - subagentes: tarefa, modelo, esforço, worktree/branch e resultado; ou "inline" quando não usou;
  - entregas em ordem cronológica, cada uma com horário (`date -Iseconds`), comando, resultado resumido e SHA;
  - bloqueios e o que foi feito com cada um;
  - próximos passos.
- Atualize o diário após cada entrega, commit, push, subagente concluído e bloqueio. Não faça atualização em lote.
- Commite o diário junto com as entregas, na branch de integração. Não inclua segredos, tokens, logs de licença ou caminhos pessoais novos.
- Se o contexto for compactado, retome pelo diário e pelo Status. Não reabra o Prompt inteiro.

## 3. Decisões sem perguntar
- Não pergunte nada ao usuário. Toda decisão reversível é sua: registre no diário.
- Comando bloqueado por hook, classificador ou regra `deny`: não reformule para contornar. Registre o comando e o bloqueio no diário, e siga por outro caminho seguro ou registre como pendência.
- Nenhuma ação destrutiva nesta run. Se parecer necessária, registre como pendência. Nunca use `rm -rf`. Remoção só com `gio trash`, depois de listar o alvo.
- Proibido sem pedido explícito: `git reset --hard`, `git push --force`, `git clean -f`, `git checkout --` sobre alterações do usuário, `--amend` em commit já enviado.
- Não desligue nem contorne hooks (`guarda-dados`, ai-memory).
- Não mescle PR em `main`. Mesclagem é ato do mantenedor. Registre como pendência, com o comando exato.
- Ferramentas (`pwsh` 7.7.0, `appimagetool`): instale no espaço do usuário, sem sudo, com checksum oficial conferido. Se falhar, registre pendência.
- Unity: se pedir licença ou ativação, registre e não contorne.
- Invariantes (Prompt §1): fronteira asmdef; `.meta` com GUID único para arquivo novo em `Assets/`; valores serializados de `ControllerLab.unity` intactos; `PrivateInternet` aplicado em runtime. Não reescreva `Documentation/Releases.md`, `Documentation/Migration.md`, `Documentation/History/` nem a entrada inicial de `CHANGELOG.md`.
- Segredos não vão para arquivos, commits, logs nem comandos.
- Verificação só conta com os dois valores visíveis na saída.
- Documentos em português brasileiro. Commits e título do PR em Conventional Commits, em inglês.

## 4. Subagentes: quando usar, com economia de tokens
Você decide caso a caso. O objetivo é gastar tokens só onde a delegação compensa.

Modelo e esforço: todo subagente é lançado com `model: "haiku"` (claude-haiku-5-5) e `effort: "xhigh"`.

Delegue quando pelo menos uma destas for verdadeira:
- a tarefa produz saída grande que não precisa estar no seu contexto (logs de Unity, saídas de teste, varreduras de arquivos);
- pode rodar em paralelo com outra tarefa, sem conflito de arquivos;
- é mecânica e bem definida (checagens, formatação, YAML, documentação a partir de fatos já levantados);
- precisa de contexto limpo para não carregar o histórico da run.

Faça você mesmo quando:
- é um comando curto cuja saída cabe em poucas linhas;
- depende do contexto acumulado da run;
- toca C# crítico (rede, autoridade, `ControllerBuild`, O0–O9, PrivateInternet);
- o briefing custaria mais que o próprio trabalho.

Regras de economia:
- Agregue: um subagente cuida de um conjunto de checagens relacionadas, não de cada comando.
- Logs grandes: o subagente filtra (erros, `Error`, `Exception`, contagens) e devolve o resumo com o caminho do log completo.
- Briefing cirúrgico: caminho, símbolo, comando exato, critério de aceite e formato de retorno (arquivos alterados, decisões, trecho relevante da saída). Não cole arquivo inteiro.
- Não confie no relatório do subagente: abra a saída e confira o critério.
- Falha repetida (duas vezes na mesma tarefa): registre pendência e siga.
- Registre cada lançamento no diário.

Worktree:
- Obrigatório para subagente que escreve arquivo ou roda build/teste que gera artefato (Unity, pwsh, python):
  - verificação: `git worktree add --detach ~/worktrees/purrnet/<ID> feat/base-multiplayer`;
  - edição: `git worktree add -b task/<ID> ~/worktrees/purrnet/<ID> feat/base-multiplayer`. O subagente commita só em `task/<ID>`, sem push.
- Subagente só de leitura (grep, `git show`, `git log`) pode usar o checkout principal.
- Integração: você revisa `git log feat/base-multiplayer..task/<ID>` e o diff, traz cada commit com `git cherry-pick` e resolve conflitos. Só você altera `feat/base-multiplayer`.
- Unity roda em série, uma instância, no checkout principal.
- No fim, liste os worktrees e as branches `task/*` no diário e no PR. Não os remova.

## 5. Ordem de trabalho
A. Criar o diário e a branch de integração: `git branch feat/base-multiplayer feat/o0-o9-diagnostics-and-s4a` (sem reescrever histórico). Use essa branch no checkout principal.

B. Verificações offline: `python3 -B Scripts/Tools/verify_repo.py`, `python3 -B Scripts/CI/check_workflows.py .`, `python3 -B Scripts/CI/check_formatting.py --project-path . --base main`, `bash -n Scripts/Tools/*.sh Scripts/Linux/*.sh .github/governance/*.sh`, `git diff --check` e títulos de commit em Conventional Commits (`git log --format=%s main..feat/base-multiplayer`).

C. Ferramentas: `pwsh` 7.7.0 e `appimagetool` (seção 3). Verifique se `WindowsStandaloneSupport` existe em `~/Unity/Hub/Editor/6000.6.8f1/Editor/Data/PlaybackEngines/`.

D. pwsh: `F1-T1`, `F1-T3`, `F1-T5`, conforme a linha "Pendente (validação externa)" de cada ID no Status.

E. Unity 6000.6.8f1 (em série): builds e suítes de `F1-T2`, `F3-T1`–`F3-T5` e `F4-T1`–`F4-T3`.

F. Pacotes e smoke: `F1-T4`, `F4-T2`, `F4-T4` e `F4-T5` (S4-a). Registre o que foi medido e o que não foi.

G. Documentação: revisar `README.md`, `Documentation/GettingStarted.md`, `Documentation/BuildAndValidation.md`, `Documentation/Guia-Sessao-Privada.md`, `Documentation/ReleaseProcess.md`, `Documentation/Governance.md` e `Documentation/PR-Plan.md` contra a seção 9, item 7 do Prompt. Atualize `PR-Plan.md` com a decisão de PR único, mantendo o roteiro empilhado como histórico.

H. Governança (`F1-T6`): confirme a permissão de admin com `gh api`. Sem admin, registre "Bloqueada por permissão externa" com o comando exato para o administrador. Não aplique a proteção.

I. Commits em Conventional Commits, em grupos lógicos (por fase ou por entrega). Confira com `git status` antes de cada commit que só entram arquivos da entrega.

J. Push: `git push -u upstream feat/base-multiplayer`.

K. PR: abra quando a integração estiver pronta, com `gh pr create --repo kenzorxuauj/Purrnet-Purrdiction-Technician --base main --head feat/base-multiplayer --title "feat(multiplayer): add cross-platform CI, releases, private sessions and O0-O9 diagnostics" --body-file ~/worktrees/purrnet/pr-body.md`. O corpo inicial pode ser provisório; o final é gravado no passo M.

L. CI: acompanhe com `gh pr checks` e `gh run view --log-failed`. Corrija falhas causadas pelo código, com commit novo na integração e push normal. Falhas por secret, runner ou licença ficam como pendência, com o job e a causa.

M. Corpo final do PR: só depois que o CI estiver resolvido e o diário estiver fechado, reescreva o corpo com `gh pr edit --body-file ~/worktrees/purrnet/pr-body.md`.

## 6. Corpo do PR (completo, escrito no fim)
1. **Resumo:** o que o PR entrega, por fase (F0–F4), com links de blob na branch `feat/base-multiplayer`.
2. **Mapa de IDs:** ID, estado, evidência (comando e resultado) e arquivos.
3. **Critérios da seção 9:** cada um com `[x]` comprovado ou `[ ]` e o motivo.
4. **Verificações:** comando, ambiente e resultado com os valores visíveis.
5. **Pendências:** ID, o que falta, ambiente ou permissão, comando exato, critério de aprovação, evidência a arquivar e quem age.
6. **Decisões e premissas:** PR único; não mesclado; remoto `upstream`; branches empilhadas mantidas locais; uso de subagentes e worktrees; PRs #2 e #5 intocados.
7. **Riscos e pontos de atenção:** CI com Unity sem secrets, Windows não validado, cross-OS não validado, S4-a sem medição real.
8. **Acompanhamento:** links para `Documentation/Diario-Execucao-Base-Multiplayer.md` e `Documentation/Status-Execucao-Base-Multiplayer.md`.
9. **Checklist do revisor.**

## 7. Conclusão
A run termina quando:
- o diário e o Status estão atualizados e batem entre si;
- cada ID tem `[x]` com evidência ou pendência registrada;
- o PR está aberto com corpo final completo.

A mensagem final no chat traz: URL do PR, caminho do diário, lista de worktrees e branches `task/*`, e as pendências, uma por linha.
