# Estado conferido da migração

Data: 2026-11-13, America/Sao_Paulo. **Migração incompleta.** Este documento é a síntese operacional; o [plano](../AIWorkflow-ImplementationPlan.md) define as fases e a [validação](../ValidationStatus.md) conserva o ponto do jogo. Não é um recibo de nova execução Unity.

## Atualização operacional posterior ao checkpoint

O [handoff atual](CurrentTask.md) governa a retomada; o [guia operacional](OperatingGuide.md) descreve a primeira versão local. Zed está aberto na raiz correta, no monitor horizontal, com preview real do status e tarefas Status/Run/Cancel. [GitHub Projects 1](https://github.com/users/kenzorxuauj/projects/1) é privado, ligado ao repositório, com cinco colunas, Area/Blocked, issues 3/4 e PR 2 ainda draft. Instruções comuns e configurações de modelo foram adicionadas; nada desta implementação foi commitado/pushado.

Defaults pedidos e conferidos por metadados novos: GPT-6.1 Sol High, Claude Opus High; Flash High fixo no runner e conexão Google. Extra High é exceção explícita desta conversa de migração. UI de faturamento: ChatGPT Plus com 0 créditos/automatic reload off; Claude Pro com US$ 0 de créditos de uso/toggle off. CLI Google identificou Google AI Pro. `useG1Credits:false` é passado explicitamente por sessão. São estados observados, não promessa de que configurações futuras nunca mudarão.

Três ensaios headless Flash terminaram em timeout (210 s, 80 s e 80 s), sem resposta e sem chamar Claude. A remoção de startup MCP foi aprovada: os dois servidores Unity herdados no Google foram desativados preservando definições/backup. Isso não resolveu sozinho o bloqueio. A CLI interativa revelou confiança de projeto pendente; a revisão automática rejeitou a concessão mais ampla, o usuário a aprovou explicitamente e ela foi aceita. A inspeção de `/usage` foi interpretada como mensagem de modelo e cancelada. O usuário aprovou separadamente o terceiro ensaio real mesmo sem painel de quota verificado; ele também falhou no timeout. Total: quatro invocações Google, zero Claude. Run 03 registra nenhuma alteração em fontes protegidas; zero tokens reportados pela CLI não prova consumo financeiro zero. Causa ainda não determinada; nenhum retry posterior foi feito. Não declarar demonstração, memória recuperada pelos workers ou operação diária aprovadas. Ver [histórico](RunHistory-2026-11-13.md). Chamadas estão paradas; diagnóstico mínimo é proposta futura.

Checks locais: 19 testes da automação PASS; Test-Repository PASS, 155 entradas/155 GUIDs. A comparação com o inventário inicial não encontrou alterações de gameplay; o único arquivo-fonte anterior editado é Scripts/Tools/Test-Repository.ps1, além de três fontes novas em Scripts/AIWorkflow. O digest corrente mudou com essas adições; não reaplicar recibos do candidato histórico. Nenhum Editor, build ou teste Unity foi executado.

As seções de inventário abaixo preservam a auditoria anterior à implementação; seus estados Welcome, modelos default e falta de quadro não são a situação operacional mais recente.

## Pedido e autorização vigente

ChatGPT/Codex e Claude serão arquitetos; Gemini Flash, por Antigravity CLI, será executor. O usuário exige três assinaturas próprias, visualização do trabalho, memória comum e procedência verificável. Exige proposta/aprovação antes de instalações ou mudanças. Identidades requeridas: GitHub **kenzorxuauj**; Unity vinculado ao Google **joaocolitti**.

Autorizações em 13/11: limpeza dos oito documentos, preparação local do checkpoint e, por último, aprovação explícita para staging dos 23 caminhos, dois commits e push como kenzorxuauj na branch fix/readiness-hardening, incluindo 62,96 MiB de LFS. O primeiro commit já foi publicado e sua evidência remota verificada; este estado integra o segundo commit autorizado. Manter PR 2 em draft. Sem force-push, merge, deploy, conta/licença, configuração Zed, instruções na raiz, scripts mantidos, prompts ou testes Unity. Autorizações históricas Luna não ampliam o escopo.

## Resumo verificável

| Item | Estado observado | Critério ainda pendente |
| --- | --- | --- |
| Fonte do jogo | Digest recalculado igual a 17ca184… | Preservar identidade e escopo ao reutilizar recibos |
| GitHub | Evidência publicada em 1ae3978; ambos os ZIPs LFS recuperados do GitHub e conferidos | A entrega operacional inclui este handoff no segundo commit da mesma branch; PR permanece draft |
| Codex | Login ChatGPT; ACP initialize/session-new passaram | Leitura/modelo pela UI e permissões adequadas |
| Claude | Login oficial concluído; Claude Pro/claude.ai/firstParty; ACP passou | Auto é o modo observado; modelo default não identificado |
| Antigravity | Google autenticado; ACP passou; Flash High atual | UI, limites de crédito e modo de trabalho |
| Zed | Instalado e janela visível | Welcome/Onboarding ainda aberto; seletor completo não conferido |
| Conversa atual | Sessão local VS Code; listada em GamesFolder | Importação/retomada na UI não executadas |
| Memória comum | Documentação já existe | AGENTS.md comum e carga nos três agentes não demonstrados |
| Quadro GitHub | Consulta recusada por falta de read:project | Existência e privacidade do Project desconhecidas |
| Unity CLI | Login fresco esperado; sem override de service account | Sem pin por projeto; Hub/ativação exigem conferência própria |
| Editor do jogo | STATUS_NO_INSTANCES para a raiz principal | Comprovar instância correta quando autorizado |
| Delegação | Nenhum prompt de modelo enviado nas provas | Travessia arquiteto/Flash, cancelamento e recuperação |

## Ferramentas e conexões

| Componente | Versão/caminho observado |
| --- | --- |
| Zed Stable | 1.28.1; checksum conferido pelo winget; assinatura Zed Industries Inc válida |
| Codex CLI | 0.167.0; %LOCALAPPDATA%/Programs/OpenAI/Codex/bin/codex.exe |
| Claude Code | 2.1.322; shim claude.cmd e binário nativo em %APPDATA%/npm |
| Antigravity usado no Zed | 1.5.5; %LOCALAPPDATA%/agy/bin/agy.exe |
| Outra instalação Antigravity | 1.5.7 registrada sob %USERPROFILE%/.gemini/bin; não selecionada/alterada |
| Codex ACP | @agentclientprotocol/codex-acp 2.6.0 |
| Claude ACP | @agentclientprotocol/claude-agent-acp 0.106.0 |
| Adaptadores | %LOCALAPPDATA%/Zed/subscription-agents; lockfile; instalação npm com scripts desativados |
| Zed settings | %APPDATA%/Zed/settings.json; entradas custom Antigravity, Codex e Claude |
| Unity CLI | 1.0.0-beta.17; Editor do projeto permanece 6000.6.8f1 |
| Gemini CLI legado | 0.68.0 instalado antes da correção; login recusado; limpeza não autorizada |

Os adaptadores pertencem ao registro ACP indicado pelo Zed. Os nomes antigos @zed-industries não são o caminho instalado; a referência atual é @agentclientprotocol. Não instalar substitutos ou atualizar versões como parte de recuperação sem revisão.

Os comandos apontam para executáveis existentes. Nas conexões custom, variáveis de chave foram deixadas vazias para privilegiar os logins verificados; isso não altera configurações globais nem prova ausência de consumo adicional nas contas. O auto-update do processo Antigravity foi desativado nesse lançamento. Nenhuma credencial foi copiada para o repositório.

As três conexões responderam a initialize e session/new. **Zero prompts de modelo foram enviados nestas provas.** Elas demonstram protocolo e criação de sessão, não resposta de modelo, leitura do jogo, delegação ou UI completa.

| Agente | Modo | Modelo/esforço reportado |
| --- | --- | --- |
| Codex | Agent | gpt-6.1-sol, xhigh, fast off |
| Claude | Auto | default; esforço default, fast off |
| Antigravity | Default | gemini-3.8-flash-high; pensamento high |

## Git e risco de perda

- Raiz principal: Purrnet-Purrdiction-Technician dentro de GamesFolder. Clones ParrelSync são peers com junctions; não são worktrees independentes.
- Branch: fix/readiness-hardening. HEAD local e consulta remota: **6a8b760cc68ba248ea81b9b8475ee71f8b2a6e40**.
- Repositório privado kenzorxuauj/Purrnet-Purrdiction-Technician. [PR 2](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/pull/2) aberto e draft, base main. Branch publicada não significa PR mergeado.
- Linha de base anterior à limpeza: 12 arquivos não commitados. A limpeza acrescenta/modifica outros caminhos; 12 não é a futura contagem de git status.

| Grupo da linha de base | Arquivos |
| --- | --- |
| Migração, 3 | Documentation/README.md; AIWorkflow-ImplementationPlan.md; AIWorkflow-Reassessment-2026-11-13.md |
| Trabalho anterior, 9 | TestRun-AbilityCorrections-2026-11-10.md e oito fixtures |

Fixtures em Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11: BlizzardDeathOwnerFixture.cs, BlizzardDeathServerFixture.cs, BlizzardOcclusionServerFixture.cs, BlizzardSpatialFixture.cs, GrenadeCoverFixture.cs, GrenadeCoverServerFixture.cs, GrenadeCoverServerRecorder.cs e WeaponSwitchFixture.cs. Seus hashes e o hash do relatório foram capturados antes da limpeza para comparação posterior; os arquivos permanecem fora do escopo de edição.

A auditoria das 32 referências novas a TestResults na seção de continuação encontrou 31 arquivos locais e **zero correspondências** no evidence.zip publicado de AbilityAcceptance-2026-11-11, que contém 1.774 entradas. TestResults/AbilityAcceptance/weapon-spin-client.png não foi localizado. O inventário não afirma que as 32 referências sejam todas as dependências dos recibos.

O ZIP antigo foi preservado. O [checkpoint incremental](../Evidence/MigrationCheckpoint-2026-11-13/README.md) foi publicado no commit **1ae3978b9283773d6c3cc56f9e5bd485dd7e1601**. O complemento de 66.016.111 bytes (62,958 MiB), SHA-256 5185f074579f967994f782321a7ce0e31f8abc01cbe00c629d74a9949074cf25, contém 3.459 entradas; 786 da base também foram verificadas. As 32 referências novas têm origem preservada, sendo uma apenas como contraparte clone_2; o caminho host permanece ausente.

## Publicação da evidência conferida antes do handoff

Em 13/11, a branch remota apontou para [1ae3978](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/commit/1ae3978b9283773d6c3cc56f9e5bd485dd7e1601) depois do push. A verificação usou kenzorxuauj e um cache LFS novo em Artifacts, sem reutilizar cópias existentes: complemento de 66.016.111 bytes e base de 18.686.914 bytes foram baixados de GitHub e seus SHA-256 conferidos contra os manifests. A disponibilidade remota desses dois objetos deixou de ser uma suposição. Não houve alteração persistente de configuração Git/conta ou execução Unity.

O recibo técnico local fica em Artifacts/AIWorkflow/Checkpoint-2026-11-13/remote-evidence-verification.json, ignorado. Os dados duráveis acima e a revisão pública do repositório privado identificam a evidência; recuperação não depende desse arquivo local. Este handoff é o segundo commit autorizado; confirmar a revisão remota final ao consumir ambos. Os recibos de preparação continuam registros históricos de LOCAL_ONLY no instante da coleta.

## Lacunas de fonte histórica e observação do usuário

A busca de fonte exata por fixtureSha256 encontrou 34 referências: 26 com fonte preservada e oito referências a cinco hashes sem correspondência. Uma versão antiga de Bind foi recuperada de Before-InputTimingCorrections; doze fontes históricas foram acrescentadas ao ZIP. A busca limitada leu 737 arquivos-fonte locais; as cinco versões restantes não foram fabricadas. Ver [proveniência](../Evidence/MigrationCheckpoint-2026-11-13/fixture-provenance.json). Integridade do arquivo não elimina essa limitação de reprodução.

O usuário relatou em 13/11 que o jogo parece utilizável, experimentou algumas armas e viu sua apresentação também no host, sem afirmar perfeição ou completude. A síntese de validação registra isso como observação manual exploratória, sem converter qualificações pendentes em PASS.

## Identidades e licenciamento

GitHub: gh api user confirmou **kenzorxuauj**. A consulta ao Project falhou por escopo ausente; não renovar autorização nem criar quadro sem aprovação. Antes do push, conferir também o credential helper do Git; autor de commit não substitui identidade autenticada.

Unity CLI: loggedIn true, sessionState fresh, mode oauth, origem keyring; e-mail correspondente ao login joaocolitti informado pelo usuário. Nenhuma variável de service account estava presente. auth default mostrou ausência de pin; a conta é resolvida globalmente. Um pin futuro vale para a CLI, não para o Hub.

Hub e CLI mantêm sessões separadas. A licença do Editor pode ter ativação local baseada na conta/entitlement; isso não é uma licença atribuída à pasta deste jogo. Identidade do Hub, tipo/validade de licença e ativação não foram confirmados nesta auditoria. Não ativar, devolver ou redefinir licenças, nem copiar arquivos de licença para outro usuário Windows.

A consulta para a raiz principal retornou STATUS_NO_INSTANCES. Os três processos de nome Unity apontavam para auxiliares CLI/Hub, sem projectPath; não comprovam Editor aberto. A configuração MCP anteriormente observada usa raiz legada e continua pendente de correção aprovada.

## Continuidade desta conversa

A conversa atual tem metadados locais Codex, origem codex_vscode e cwd GamesFolder. O adaptador Codex listou a sessão nessa pasta; o filtro absoluto Purrnet-Purrdiction-Technician retornou zero sessões ao percorrer todas as páginas disponíveis. Importar ou retomar não foi executado.

Na troca: registrar último handoff, abrir contexto compatível, usar importação oficial, identificar a conversa e manter uma interface ativa para escrever nela. Não editar banco, rollout ou cwd internos para forçar correspondência. Novas sessões do jogo devem usar a raiz principal e regras comuns. Claude/Flash não herdam este histórico privado.

## Recibo da limpeza documental

Os oito documentos autorizados foram atualizados/criados. Test-Repository.ps1 passou com 155 entradas de assets, 155 GUIDs e inspeção do índice Git. A conferência dos oito documentos resolveu 154 links relativos, sem destinos ausentes; git diff --check não encontrou erros de whitespace nas alterações rastreadas.

O SHA-256 do relatório de testes e das oito fixtures anteriores permaneceu idêntico ao inventário capturado antes da edição. O digest da fonte foi recalculado depois da limpeza e continua 17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61. Os checks verificam documentação/integridade; não representam novo teste Unity, publicação ou aceite das fases seguintes.

## Próximas autorizações

1. Conferir se o HEAD remoto inclui o checkpoint 1ae3978 e estes oito documentos de handoff, mantendo PR 2 em draft. Se ambos já estão publicados, não repetir staging/commit/push: seguir para a próxima etapa. Publicação não autoriza instalação/configuração.
2. Demonstrar identidade/permissão, conta Hub/ativação e destino Unity; propor pin CLI.
3. Concluir Zed, conferir três entradas visualmente e provar retomada da conversa.
4. Implantar regras comuns e verificar recuperação em sessões novas. Mudanças no classificador/Scripts alteram a identidade de validação.
5. Autorizar GitHub Projects e inspecionar/criar quadro privado.
6. Aprovar prova pequena de delegação, consumo e recuperação.
7. Retomar o diagnóstico de 30 clientes conforme ValidationStatus, preservando PASS e limites.

Nenhuma fase fica concluída pela existência de um plano. Atualizar este estado com observação, procedimento, limite e autorização correspondentes.

## Referências

[Plano](../AIWorkflow-ImplementationPlan.md), [contexto](../ProjectContext.md), [validação](../ValidationStatus.md), [agentes/importação Zed](https://zed.dev/docs/ai/external-agents), [registro ACP](https://agentclientprotocol.com/registry), [migração Google](https://developers.google.com/gemini-code-assist/docs/deprecations/code-assist-individuals), [Unity Hub/licenças](https://docs.unity.com/en-us/hub/manage-license).
