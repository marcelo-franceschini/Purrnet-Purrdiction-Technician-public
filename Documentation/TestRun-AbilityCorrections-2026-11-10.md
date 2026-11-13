# Test report: ability corrections

## Preparação do aceite e reforço dos testes — 2026-11-10

Pedido: preparar o necessário para verificar as correções, selecionar os testes e deixar a execução/acompanhamento e o relatório de aceite para Luna após troca manual de modelo. A preparação foi concluída. **Não há execução desta tarefa ainda ativa.**

`AbilityNextChecks` passou de 55 para **183 checks**: caminho real de consulta das cinco armas por toda a janela ativa, repetição/deduplicação, parede, replay do estado de entrada, Bind pelo motor, pulsos/Release/identidade do ConeBreath e sequência/replay/encerramento da área sustentada. Foi adicionado `AbilityAcceptanceEvidence`, observador somente leitura em Editor, limitado a 120 s/2.400 amostras, para coletar estado/posição/vida e transientes durante os casos restantes. Sua compilação foi verificada; **Begin/Capture/End em Play ainda não foram executados**. Nenhuma fonte de gameplay foi alterada nesta tarefa.

A execução intermediária `5d28eb69b8ed45b491d45751db007931` aprovou 2.247 checks com digest `705479e8eca54c1961e74c982fc989bf4349ca39239ff422e7bff4eb91029c26`. Depois de acrescentar o observador, o gate foi repetido para compilar e validar a fonte final:

- Comando: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ChecksOnly -ProjectPath .`, na conta Windows licenciada.
- Recibo final: [7161faadb01c4d3ebc058b4d6ba41f95](../TestResults/Verification/7161faadb01c4d3ebc058b4d6ba41f95.json), concluído em `2026-11-10T19:51:18.6717318Z` (16:51 em São Paulo), `completed` / **PASS**, escopo `regression`, código de saída 0, sem falha.
- Fonte: commit base `847fb7aa9de92c23bd3cff465222384e617ea28f`, árvore modificada; digest final `2b1b32268f501a6729f3c60769eefc15826b39e711e94c634c032291a12533c7`, conservado pelo gate.
- **11 suites, 2.247 checks, zero falhas:** motor 103; combate 101; treinamento 41; escudo 31; modificadores 328; autoridade 912; input-timing 179; input-clock-sdk 100; tooling 4; ability-example 265; ability-next 183.
- Controles das ferramentas: **51/51 PASS**. Integridade: 154 entradas de assets e 154 GUIDs. CLI `1.0.0-beta.17` confirmada como a mais recente; Editor mantido em `6000.6.8f1`.
- O [log de Editor](../TestResults/Verification/7161faadb01c4d3ebc058b4d6ba41f95.editor.log) terminou com `Exiting batchmode successfully` / retorno 0. Também contém mensagens de encerramento Mono `abort_threads` e `debugger-agent: Unable to listen on 4516`; foram preservadas, sem convertê-las em erro de gameplay ou afirmar Console limpo em Play.

| Etapa desta tarefa | Estado |
| --- | --- |
| Compilação e regressões reforçadas | **PASS**, conforme o recibo final acima |
| Novo aceite visual/rede e observador em Play | **NOT RUN**; os probes básicos de Luna na seção histórica continuam limitados aos critérios que efetivamente observaram |
| Builds novos, gate integrado e três cargas curtas | **NOT RUN**, dependem do aceite específico |
| Capacidade, matriz longa, soak e segundo PC | **NOT RUN nesta tarefa**, continuam separados/adiados |

Próxima sessão: [handoff atualizado para Luna](Luna-AcceptanceHandoff-2026-11-10.md). Ele usa `clone_2`, define procedimentos por critério e papel, coleta por janela e os limites do observador. Não repetir o gate rápido com a mesma fonte. Primeiro completar o aceite específico, depois gerar quatro players e seguir a observação pareada e burst impaired curtos. Nenhuma evidência desta revisão resolve as perdas históricas ou qualifica produção.

## Registros anteriores à preparação do aceite

## RevisÃ£o da cobertura e prÃ³ximo ensaio â€” 2026-11-10

Os 11 XML e o recibo final foram reconferidos: 2.119 checks, zero falhas; o digest atual permanece `5b07014a8b1ae473b0303d80beb6e4904759f0951145940700dd3194e56e28e2`. NÃ£o foi executado novo teste de gameplay nesta revisÃ£o. Os quatro manifests publicados ainda usam a fonte anterior `eaede5eaaac89341deb1904fc2f50a4cec3e669de8276ddc0011be6feda27a16`.

**Mais testes sÃ£o necessÃ¡rios:** comportamento renderizado e host/cliente das correÃ§Ãµes, gate padrÃ£o com novos players, par de observaÃ§Ã£o sem/com trace e uma reproduÃ§Ã£o curta burst impaired. O [guia para Luna](Luna-TestGuide-AbilityCorrections-2026-11-10.md) contÃ©m ordem, comandos, critÃ©rios de parada e modelo de relato. NÃ£o repetir isoladamente o gate rÃ¡pido com fonte igual; matriz completa, 30 clientes e soak continuam adiados. A execuÃ§Ã£o abaixo jÃ¡ terminou e nÃ£o deve ser tratada como processo ativo.

## CorreÃ§Ã£o do diagnÃ³stico e retomada â€” Sol, 2026-11-10

O diagnÃ³stico de cliente de licenÃ§a travado abaixo foi superado pela comparaÃ§Ã£o entre contas Windows. Os comandos anteriores rodavam como `DESKTOP-D4IUI6S\CodexSandboxOffline`; o cliente de licenÃ§a existente pertence Ã  sessÃ£o do usuÃ¡rio `DESKTOP-D4IUI6S\PC`. Na conta normal, `unity license status` confirmou licenÃ§a Personal ativa. NÃ£o foi necessÃ¡rio reiniciar, encerrar ou reativar o cliente de licenÃ§a.

A correÃ§Ã£o operacional foi iniciar `Invoke-ControllerVerification.ps1 -ChecksOnly` fora do sandbox, na conta normal, com a autorizaÃ§Ã£o de execuÃ§Ã£o correspondente. A execuÃ§Ã£o `046adbabbc5b4f7ba460aa739aae30fe` compilou e aprovou 103 checks de motor, mas terminou em FAIL com 100/101 checks de combate. O caso `delivery queue enforces four edges` reutilizava uma fila que agora retÃ©m corretamente comandos apÃ³s rollback. Sol atualizou `CombatChecks` para verificar a entrega no tick original e limpar a fila antes do caso de capacidade; gameplay permaneceu intacto.

A segunda execuÃ§Ã£o, `6120fae9b34b4b6ababc3174c16ab0ba`, aprovou motor (103), combate (101), treinamento (41), escudo (31) e modificadores (328). Parou no teste de autoridade, que ainda considerava o valor 5 invÃ¡lido apesar de agora representar Bind. Sol atualizou a faixa invÃ¡lida desse teste para 6â€“255.

A terceira execuÃ§Ã£o, `f007d77aa5b7464db8e4782f000507cf`, comeÃ§ou em `2026-11-10T18:55:45Z`, com digest `5b07014a8b1ae473b0303d80beb6e4904759f0951145940700dd3194e56e28e2`. O recibo final registrou `completed` / `PASS`, sem falha, no escopo `regression`. Os 11 relatÃ³rios XML foram atualizados entre `18:56:01Z` e `18:56:05Z` e confirmam zero falhas:

- Motor: 103; combate: 101; treinamento: 41; escudo passivo: 31.
- Modificadores: 328; autoridade: 912; temporizaÃ§Ã£o de input: 179; SDK do relÃ³gio de input: 100.
- Ferramentas do Editor: 4; exemplos de habilidades: 265; prÃ³ximas habilidades: 55.

Total: **2.119 checks aprovados**. O recibo confirma o mesmo digest de origem e commit `847fb7aa9de92c23bd3cff465222384e617ea28f`. O log do Editor encerra com `Exiting batchmode successfully` e cÃ³digo 0. Os 51 controles de ferramentas tambÃ©m passaram. Este foi apenas o gate rÃ¡pido `ChecksOnly`: nÃ£o qualifica capacidade, interaÃ§Ã£o de liberaÃ§Ã£o comum nem segundo PC fÃ­sico, e nÃ£o inclui matriz longa ou soak. Nenhum cÃ³digo de gameplay foi alterado durante o acompanhamento.

[ContinuaÃ§Ã£o para Luna](UnityRunner-LunaHandoff-2026-11-10.md).

Os resultados e hipÃ³teses abaixo descrevem a tentativa anterior, realizada no sandbox.

Date: 2026-11-10. Source commit: `847fb7aa9de92c23bd3cff465222384e617ea28f`. Source digest before and after the attempt: `99ebb7eb8054e3f7eaf7472f4ea4c0f5f442ad68bf95272c665a68ba6656e7f5` (unchanged).

## Result

**Runtime regression checks: NOT RUN.** The Unity 6000.6.8f1 batch Editor exited with code `-1` while initializing its license service, before any game check suite produced a fresh report. The runner records phase `unity-regression-and-build`, result `FAIL`, and 11 suites as `NOT RUN` in [the run receipt](../TestResults/Verification/b861164e9ba44e0ca13041e437458d6c.json).

Unity CLI preflight (`unity license status`) reported no active license. The runner then launched Unity `6000.6.8f1` in batch mode (Editor PID `30124`, start `2026-11-10T18:33:41Z`). The Editor log records this sequence:

1. Initial connection to IPC channel `LicenseClient-PC` was refused (`editor.log:6-8`).
2. Unity launched Licensing Client PID `20916`, but initialization failed to acquire `Unity-LicenseClient-PC`; the log says another `Unity.Licensing.Client` instance was already running. Licensing initialization timed out after 60 seconds (`editor.log:17, 83-90`).
3. Reconnection was refused. Unity relaunched the client as PIDs `30572` and `5156`; each hit the same global-mutex conflict and IPC refusal (`editor.log:157-178`). The log also records a Windows BIOS-serial query denied with `Access denied` (`editor.log:86-89, 167-170`).
4. Unity reported `com.unity.editor.headless` was not found (`editor.log:174`), then the verification runner exited with `Unity batch verification failed: -1` (receipt `failure`).

The log's `com.unity.editor.headless` message may be a consequence of failed licensing startup; this run does not establish it as the primary fault. The strongest evidence points to a stuck/unreachable Licensing Client IPC endpoint combined with a competing process holding its global mutex. The cause of that competing process was not determined. The batch Editor started for this run was stopped after retries produced no test reports. No other Unity or licensing process was stopped.

## Checks that did complete

- Repository check passed: 153 asset entries and 153 metadata GUIDs.
- Verification tool controls passed: **51/51**. These exercise report and verifier validation, not gameplay.
- No fresh XML reports were written for `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing`, `input-clock-sdk`, `tooling`, `ability-example`, or `ability-next`.
- A separate `dotnet build CapsuleGame.Editor.csproj --no-restore` attempt stopped before compilation with `NETSDK1004`: `Temp/obj/CapsuleGame.Editor/project.assets.json` is absent. No restore was run.
- The runner's source digest matches the digest after the attempt. No game-code edits were made for this report.

## Not covered

No Unity compilation, gameplay checks, build, host/clone probe, rendered manual check, input-trace comparison, capacity test, matrix, or soak completed. This report provides no evidence that the implementation passes or that the earlier long-test failures are fixed.

## Handoff for diagnosis

The next model should fix the local Unity test-launch environment, not change gameplay code to work around an editor startup failure. Start by inspecting the saved Editor log and the Unity Hub/Editor/Licensing Client process and service state. Determine which process owns `Unity-LicenseClient-PC`, whether that client is healthy, and why its channel refuses the batch Editor. Check Unity Hub's licensing state and the installed `6000.6.8f1` modules, including whether the headless message remains after Licensing Client IPC is healthy. Do not kill an unidentified licensing process or alter project code to bypass licensing.

Once the licensing client is healthy, rerun only the quick gate first:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ChecksOnly
```

Confirm the receipt has fresh passing results for all 11 suites and the source digest is recorded. Then follow the short matching-endpoint probes in [the handoff notes](AbilityCorrections-2026-11-10.md). Keep the long matrix and soak deferred until the quick gate passes and the user explicitly asks to start the long run. Do not spend time on a long run while Unity fails during initialization.

## Sessao curta Luna: bloqueio de endpoint â€” 2026-11-10

**Resultado naquele ponto do preflight: NOT RUN.** Nenhum teste havia sido iniciado ainda. A checagem inicial identificou um endpoint cliente inadequado; a retomada registrada abaixo prosseguiu com clone ParrelSync verificado.

- Fonte principal: commit `847fb7aa9de92c23bd3cff465222384e617ea28f`; digest `5b07014a8b1ae473b0303d80beb6e4904759f0951145940700dd3194e56e28e2`, igual ao candidato aprovado no recibo `f007d77aa5b7464db8e4782f000507cf`. O gate `ChecksOnly` nao foi repetido, conforme o guia.
- Ambiente: Unity CLI `1.0.0-beta.17`; Editor `6000.6.8f1` instalado com modulo Windows Server; licenca Unity Personal ativa na conta Windows licenciada. `unity editors running` reportou zero Editors. A consulta por comandos de Editor tambem nao encontrou Pipeline neste checkout.
- Endpoint indicado pelo guia: `C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician_clone_0`. A pasta existe e usa Editor `6000.6.8f1`, mas nao contem `.git` nem `Scripts/CI/Verification.Common.ps1`; `ProjectSettings.asset` a identifica como `GameFolder` / `DefaultCompany`. Portanto nao foi possivel verificar ou garantir que corresponda ao digest, protocolo 12 e conteudo `ability-examples-26-v3`. Ela nao foi aberta nem alterada.

| Etapa curta | Estado | Resultado / motivo |
| --- | --- | --- |
| Probes Play host/cliente e inspecao visual | **NOT RUN** | Sem clone correspondente verificavel. Nenhum caso visual ou de rede foi exercitado. |
| Gate padrao e quatro novos builds | **NOT RUN** | O guia exige concluir e aprovar os probes antes do build. Nenhum novo recibo ou manifest foi criado. |
| Par curto sem/com `InputTrace` e comparacao | **NOT RUN** | Depende do gate e dos builds correspondentes. Aceitacoes, ausencias/rejeicoes, duplicacoes, p99, RAM, drops e faults: nao coletados. |
| Burst impaired curto | **NOT RUN** | Depende da comparacao aprovada. Coorte, perdas e metricas: nao coletadas. |
| Gate rapido `ChecksOnly` | **PASS historico; nao repetido** | O recibo `f007d77aa5b7464db8e4782f000507cf` continua aplicavel ao digest atual: 11 suites, 2.119 checks, zero falhas. Nao valida os itens curtos acima. |

Instrucao de retomada registrada antes da execucao. O resultado efetivo e as pendencias estao na secao `Retomada de 10/11` abaixo. Matriz completa, runs de 600 s, carga de 30 clientes e soak de 7.200 s seguem adiados.

## Retomada de 10/11: probes curtos executados, sequencia parcial

Esta retomada **substitui o estado NOT RUN do preflight acima**. A pasta `clone_0` era um projeto legado sem fonte verificavel. Para manter seus dados intactos, usei o clone ParrelSync `Purrnet-Purrdiction-Technician_clone_2`, criado pelo host. O clone compartilha `Assets` e `ProjectSettings` via junction e abriu como cliente. O clone temporario de copia simples `clone_1` nao foi usado e foi removido depois de fechar seu Editor.

- Fonte antes e depois: commit `847fb7aa9de92c23bd3cff465222384e617ea28f`, digest `5b07014a8b1ae473b0303d80beb6e4904759f0951145940700dd3194e56e28e2` (igual ao candidato aprovado). Unity `6000.6.8f1`; CLI `1.0.0-beta.17`. Durante a sessao, Unity mudou `ProjectSettings/VersionControlSettings.asset` de `Visible Meta Files` para `Unity Version Control`, fazendo o digest variar temporariamente. A alteracao, ausente antes da sessao, foi restaurada; digest e diff voltaram ao estado inicial. Nenhuma alteracao de gameplay foi feita.
- Sessao `7e58df19818c4580ab67bc38cf1c74bc`: host PID `3744`, cliente PID `9328`; Play iniciou em `2026-11-10T19:23:50Z`. Identidade: donos distintos `001` (host) e `002` (cliente), server true/false, protocolo 12, conteudo `ability-examples-26-v3`, fingerprint `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`. Ambos foram parados e fechados normalmente; nao restaram Editors.

| Etapa / estado | Resultado observado |
| --- | --- |
| Combat probe `Slash` â€” host e cliente: **PASS** | Uma ativacao e um cast autoritativo por lado; 20 de dano; pose convergiu (erro 0.0000 / 0.0005). |
| Probes `ChargedSlash`, `Thrust`, `LungeThrust`, `WeaponSpin`, `ConeBreath`, `Grenade`, `SustainedBlizzard` â€” host e cliente: **PASS, 14/14** | Dano autoritativo exato no harness: ChargedSlash 40, Thrust 18, LungeThrust 20, WeaponSpin 2, ConeBreath 18 em 2 pulsos, Grenade 25, SustainedBlizzard 24 em 6 pulsos. Cast local/servidor correspondeu e erro de pose ficou entre 0.0000 e 0.0005. |
| `NetworkTrainingUiProbe` â€” host e cliente: **PASS, 2/2** | Selecao dropdown sem tiro, drag UI sem cast, Bolt 15, captura da ajuda sem movimento/ataque, RMB inerte, escudo passivo, cancelamento ao trocar carga, um HUD e equipamento/pose autoritativos estabilizados. A primeira tentativa do host terminou com `FAIL fresh target health required` porque os alvos ja tinham recebido dano nos probes. Foi preservada; sai de Play nos dois peers, confirmei alvos com 100 HP, reiniciei e repeti. A repeticao passou nos dois papeis. |
| Captura / revisao visual: **PASS limitado** | Capturas mostram a cena de treino, HUD e painel de habilidades nos dois papeis. Isso confirma presenca/apresentacao geral; nao valida animacao, trajetoria ou oclusao. Ver [host](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/host-gameview.png) e [cliente](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/client-gameview.png). |
| Gate integrado com builds/manifests: **NOT RUN** | A matriz de aceite da etapa manual ainda esta incompleta; o guia exige aprovar essa etapa antes dos builds. Nao ha novo receipt de build nem manifests novos. |
| Par `InputTrace` desligado/ligado e comparacao: **NOT RUN** | Bloqueado pelo gate/build nao executado. Coorte, aceitacoes/ausencias/rejeicoes, duplicacoes, p99, RAM, drops e faults: **nao coletados**. |
| Burst impaired 2 clientes / 120 s: **NOT RUN** | Bloqueado pela comparacao nao executada. Coorte, perdas e metricas: **nao coletados**. |

Evidencia bruta: [ledger dos probes](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/targeted-probes.jsonl), [identidade dos endpoints](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/endpoint-identity.json), [recibos autoritativos de rede](../TestResults/NetworkProbes/), [Console host](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/host-console.json) e [Console cliente](../TestResults/LunaAbilityFollowup-7e58df19818c4580ab67bc38cf1c74bc/client-console.json). No buffer do host: zero errors e warnings. No cliente houve uma excecao do Unity SearchDatabase (`ArgumentOutOfRangeException`, 19:23:53Z) e tres warnings `Input starvation` (19:23:57Z e dois em 19:25:06Z), todos antes dos probes direcionados, iniciados em 19:27:17Z. Nao houve novos warnings/errors no buffer durante os probes posteriores. Compilacao nao reportou falhas.

**Ainda nao aprovado para o proximo gate.** Faltam: percorrer as 26 opcoes da roda nos dois sentidos e seis modificadores/atalhos; observar trajetorias e deduplicacao das cinco armas, bloqueio por parede e soltura de carga; conferir 3 orbs por pulso/angulo/limites e Release em ConeBreath; comparar preview/voo/explosao da Grenade com cobertura; medir seguimento e validacao espacial do SustainedBlizzard; validar prazo/restricoes/reaplicacao/morte de Bind; exercitar morte, troca de vida, reconciliacao e ausencia de transientes orfaos; e observar cada caso visualmente. O harness generico confirmou cast/dano, mas nao esses criterios. Portanto o gate de builds e as duas cargas curtas permanecem **NOT RUN** ate completar essa etapa. Matriz completa, clientes 2/8/16/30, runs de 600 s e soak de 7.200 s continuam adiados.


## Tentativa de retomada — 10/11/2026

**Resultado: INCOMPLETE.** Esta sessão não coletou aceite novo. O digest calculado com `Get-VerificationSourceDigest` foi `2b1b32268f501a6729f3c60769eefc15826b39e711e94c634c032291a12533c7`, igual ao recibo aprovado `7161faadb01c4d3ebc058b4d6ba41f95`; por isso `-ChecksOnly` não foi repetido. Unity CLI `1.0.0-beta.17`. O recibo permanece evidência do gate rápido anterior, não destes critérios manuais.

O CLI retornou zero Editors em `unity editors running --format json` e `unity status` não encontrou instâncias conectadas. `Get-Process unity` mostrou sete processos Unity (PIDs 6076, 12256, 17640, 18532, 19620, 20572 e 25368); a consulta WMI posterior identificou todos como processos `unity mcp` apontados para o projeto legado `C:\Users\PC\Documents\agents\Purrnet Purrdiction Technician\Game\GameFolder`, não como os Editors alvo. A sessão confirmada era `DESKTOP-D4IUI6S\PC`, mas `unity license status --format json` retornou `active: false`, `signedIn: false`, `authMode: none`, com `LICENSE_NOT_ACTIVE`. Não iniciei Editor sem a licença exigida nem encerrei processos existentes. Nenhum RunId ou recibo novo foi gerado.

Preflight do clone correto `Purrnet-Purrdiction-Technician_clone_2`: `Assets` e `ProjectSettings` são junctions para o projeto principal; ambos os `Packages` tinham 469 arquivos e o hash de `Packages/manifest.json` coincidia (`53266A0BD5A5E8C235D0F55E127540CE2BA40250FF00AF15B79BD03C5048FBC9`). Isso confirma parte da preparação local, mas não a identidade de runtime dos peers. Não houve RunId ou novo recibo de teste nesta tentativa.

| Critério de Play | Host | Cliente | Evidência desta tentativa |
| --- | --- | --- | --- |
| Roda, modificadores e atalhos | **NOT RUN** | **NOT RUN** | Sem Editors controláveis; sem entrada ou captura |
| Cinco armas: dano único, parede, movimento e carga | **NOT RUN** | **NOT RUN** | Sem observação visual/autoritativa |
| ConeBreath: emissões, ângulo, intervalo, Release e orbs | **NOT RUN** | **NOT RUN** | Sem observação visual/autoritativa |
| Grenade: preview, voo, impacto e cobertura | **NOT RUN** | **NOT RUN** | Sem observação visual/autoritativa |
| SustainedBlizzard: cursor, alcance, solo, cobertura e Release | **NOT RUN** | **NOT RUN** | Sem amostras de Play |
| Bind: prazo, movimento, reaplicação e respawn | **NOT RUN** | **NOT RUN** | Sem observação de estado autoritativo |
| Morte/vida, limpeza, projéteis/áreas e reconciliação | **NOT RUN** | **NOT RUN** | Sem evento de reconciliação observado |
| Exercício Begin/Capture/End do observador | **NOT RUN** | **NOT RUN** | Não executado em Play |

| Etapa dependente | Estado | Evidência/limite |
| --- | --- | --- |
| Gate integrado, quatro builds/manifests, inspeção release e smoke | **NOT RUN** | O aceite Play exigido como pré-condição continua incompleto; nenhum comando de build foi iniciado |
| CombatLoad 2 clientes/120 s, mixed Qualification sem `-InputTrace` | **NOT RUN** | Gate/build não executado; métricas não coletadas |
| CombatLoad 2 clientes/120 s, mixed Qualification com `-InputTrace` | **NOT RUN** | Gate/build não executado; métricas não coletadas |
| `Compare-InputObservation.ps1` | **NOT RUN** | Não há dois resultados novos para comparar |
| Burst impaired 2 clientes/120 s, 80/20 ms, 2%, com trace | **NOT RUN** | Comparação anterior à etapa não executada; métricas não coletadas |

Não foi observado defeito funcional; a ausência de cobertura decorreu de zero Editors controláveis e `LICENSE_NOT_ACTIVE` na sessão Windows `PC`. A sequência parou antes de builds e rede, conforme os gates do handoff. Capacidade, matriz longa e soak continuam adiados.

## Retomada operacional após o bloqueio de Luna — 10/11/2026

O usuário pediu avaliar o que faltava após a tentativa INCOMPLETE. Uma nova consulta fora do sandbox confirmou `DESKTOP-D4IUI6S\PC` e `unity license status` retornou licença **Unity Personal ativa**, sessão autenticada. Isso descreve o estado desta consulta e não invalida a resposta observada pela sessão anterior. Não foram alteradas credenciais, licença, SDK ou fontes de gameplay; não foi necessário encerrar processos de licença.

Foram abertos explicitamente o projeto principal e `clone_2` com `unity open <projeto> --editor-version 6000.6.8f1 --until-ready --timeout 45`. O CLI retornou `ready` para ambos, em 14 s e 18 s, respectivamente. A descoberta de comandos do host e o eval dos dois endpoints responderam normalmente.

Estado observado em `2026-11-10T20:04:10Z`–`20:04:13Z` (17:04 em São Paulo):

| Endpoint | Identidade desta abertura | Estado observado |
| --- | --- | --- |
| Projeto principal | PID 21296; porta 7800 | Pipeline acessível; Unity 6000.6.8f1; ControllerLab; AbilityExamples; protocolo 12; conteúdo ability-examples-26-v3; cena salva; fora de Play; sem compilação ativa |
| clone_2 | PID 8880; porta 7801 | Mesma versão/cena/catálogo/protocolo/conteúdo; Pipeline acessível; cena salva; fora de Play; sem compilação ativa |

`console status` retornou `compilationFailed: false`, zero erros e zero warnings em ambos os Editors nessa janela. Os Consoles não foram limpos para produzir esse resultado. As instâncias foram deixadas abertas para a próxima sessão; conferir caminhos/PIDs novamente antes de reutilizar, porque não são estado permanente.

**Preparação operacional: PASS. Aceite de gameplay: continua INCOMPLETE.** Nenhum Play, build, carga ou novo gate rápido foi executado nesta retomada. O observador ainda precisa ser exercitado em Play. Retomar a etapa 1 do [handoff](Luna-AcceptanceHandoff-2026-11-10.md), reutilizando os Editors se continuarem acessíveis, e depois completar os critérios específicos nos dois papéis. Não confundir abertura bem-sucedida com aprovação de gameplay ou rede.



## Retomada com Editors disponíveis — 10/11/2026

O pedido foi retomar usando os Editors abertos. Na sessão `DESKTOP-D4IUI6S\PC`, `unity status` confirmou host PID `21296`, porta `7800`, projeto `Purrnet-Purrdiction-Technician`, e cliente PID `8880`, porta `7801`, projeto `Purrnet-Purrdiction-Technician_clone_2`, ambos Unity `6000.6.8f1`, `ready`, cena `ControllerLab`. `unity license status` retornou Unity Personal ativa. Digests antes/depois: `2b1b32268f501a6729f3c60769eefc15826b39e711e94c634c032291a12533c7`; os `Packages` mantiveram 469 arquivos e `manifest.json` SHA-256 `53266A0BD5A5E8C235D0F55E127540CE2BA40250FF00AF15B79BD03C5048FBC9` em ambos. Protocolo 12, conteúdo `ability-examples-26-v3`, fingerprint compartilhado `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`; donos distintos `001` host e `002` cliente. Os Editors estão agora fora de Play Mode e permanecem abertos.

O observador limitado passou o exercício Begin/Capture/End nos dois peers: host 170 amostras e cliente 167, header/footer íntegros, conteúdo/protocolo corretos e nenhum `observation-error` ou `assembly-reload`. Isso valida a coleta básica, sem atribuir verdict de gameplay. O probe focado de UI com ponteiro/teclado também passou para host e cliente: dropdown sem cast, drag sem cast, LMB Bolt com 15 de dano, captura do painel de ajuda, RMB inerte, escudo passivo e cancelamento da carga ao trocar seleção. Evidências: [probe host](../TestResults/NetworkProbes/ce5508f14150412ba27ec934a3e8399b.result.json) e [probe cliente](../TestResults/NetworkProbes/f1177796d49a45878f9460bf00e21903.result.json).

| Critério | Host | Cliente | Resultado/evidência |
| --- | --- | --- | --- |
| Roda: 26 escolhas em cada sentido, retorno ao início e nenhuma ativação | **PASS** | **FAIL** | Host completou 26 passos para frente e 26 para trás, voltou ao índice 0; cada índice combinou com a definição autoritativa e casts ficaram em 2. No cliente, os índices 0–15 passaram após 15 passos para frente; ao tentar o índice 16 (`ReturningBlade`), a UI permaneceu no índice 15 (`RicochetBolt`) e o servidor incrementou casts de 2 para 3. A janela foi encerrada sem retry, conforme a regra de preservar a primeira falha. Ver [ledger host](../TestResults/AbilityAcceptance/wheel-host-429b1447e1e54323a11e45277038de8f.tsv), [ledger cliente](../TestResults/AbilityAcceptance/wheel-client-867f83f6c8be433a9ebfd07070119bcc.tsv), [captura host](../TestResults/AbilityAcceptance/wheel-client-first-failure-host.png) e [captura cliente](../../Purrnet-Purrdiction-Technician_clone_2/TestResults/AbilityAcceptance/wheel-client-first-failure-client.png). |
| Seis modificadores, atalhos 1–6 e IDs 40/41 ausentes | **NOT RUN** | **NOT RUN** | A sequência parou na primeira falha do cliente. |
| Cinco armas: dano único, parede, movimento visual, carga e troca durante a carga | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |
| ConeBreath: emissões, ângulo, intervalo, Release, identidade e limite dos orbs | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |
| Grenade: preview/voo/explosão, cobertura e limites | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |
| SustainedBlizzard: cursor, limites espaciais, velocidade e Release | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |
| Bind: 120 ticks, bloqueio de movimento, reaplicação e respawn | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |
| Vida, limpeza de área/projétil, reconciliação e ausência de duplicatas | **NOT RUN** | **NOT RUN** | Não avançado após a falha. |

O recibo servidor da falha (`1124fec0bb7f476ab3e9ab654604dd52`) identifica `owner=002`, `casts=3`, `equippedDefinition=RicochetBolt`, `phase=Ready` e dano total observado de 15, correspondente ao estado do probe anterior. O erro demonstra que a tentativa de seleção do popup não foi aprovada e coincidiu com uma ativação adicional; a causa precisa entre interação e apresentação do popup não foi determinada. A captura mostra o menu ainda aberto, com `RicochetBolt` selecionado. Não houve repetição nem outra tentativa funcional.

Warnings/errors desta janela: o host reteve um erro de preflight meu, `scene get_active` não é um comando disponível; não é erro do gameplay. O cliente registrou um warning `Input starvation` em `2026-11-10T20:22:27.044Z` (`prediction head 51627`, servidor em `51620`); preservado, sem inferência de causa. Os Consoles não foram limpos. Os erros de compilação dos comandos `script eval` que tentaram ler campos inexistentes/strings foram respostas do avaliador; `compilationFailed` do Editor permaneceu falso.

**Parada no primeiro FAIL funcional de aceite.** Gate integrado/quatro builds, inspeção release/smoke, duas cargas Qualification, comparação `InputTrace` e burst impaired: **NOT RUN**, todos dependem do aceite manual aprovado. Capacidade, matriz longa e soak permanecem adiados. Não foi iniciado runner de build ou carga nesta retomada.

## Diagnóstico da seleção e reprodução controlada — 10/11/2026

O relato anterior motivou investigação dirigida. A falha original e seus artefatos foram preservados. A revisão de `TestResults/AbilityAcceptance/AbilityWheelTraversal.cs` encontrou dois problemas concretos de procedimento:

1. O script nunca preenchia `MouseState.scroll`: abria o dropdown e clicava linhas calculadas por `246.5 + índice * 14.8`. Portanto o PASS histórico do host demonstrava seleção por ponteiro, não funcionamento da roda.
2. As fases avançavam por `EditorApplication.update`, sem esperar avanço de `Time.frameCount`, confirmar abertura do popup ou consultar os bounds da linha. Callbacks de Editor não garantem um novo frame de input/UITK. O script podia emitir o clique seguinte sem comprovar que o menu pretendido estava pronto.

O cast extra do cliente é um evento real. Esses achados não demonstram qual evento físico/UI o causou, porque a tentativa original não registrou os frames, abertura do popup ou hit-test de cada clique. A captura cliente mostra RicochetBolt selecionado com popup aberto, mas foi obtida após a falha. Não há evidência de defeito específico de ReturningBlade nem motivo estabelecido para alterar gameplay.

Foi acrescentado o probe mantido [NetworkAbilitySelectionProbe.cs](../Assets/Game/Editor/NetworkAbilitySelectionProbe.cs), exclusivo de Editor. `Begin(false)` injeta scroll real, sem LMB; `Begin(true)` usa cliques, espera frames e presença do popup, calcula o ponto pelos bounds atuais e exige captura pela UI antes de clicar. Os dois modos verificam equipamento local, índice UI, definição no servidor e número de casts. Timeout, perda de foco, Play encerrado ou reload não viram PASS. O ledger registra frame, fase, coordenadas, popup e gate de UI. A configuração inicial usa RequestDefinition para ir ao índice zero; os **52 passos medidos** usam somente o input correspondente ao modo.

### Regressões da ferramenta

A primeira compilação, recibo `eaec601f856249e494a02ce7b6076c3f`, terminou em FAIL por ambiguidade de `MouseButton` no novo probe. O símbolo foi qualificado como `UnityEngine.InputSystem.LowLevel.MouseButton`. Não era uma falha do jogo. A execução seguinte [a538ee2f970e4dd1bfd3e2a16a9adcda](../TestResults/Verification/a538ee2f970e4dd1bfd3e2a16a9adcda.json) aprovou as 11 suites / 2.247 checks, com digest `be0fde9a021b98321473e587be451a36d7032871aa177393548d60450648930b`.

### Quatro execuções curtas de seleção

Host e clone foram reabertos, iniciados em Play nessa ordem e identificados: donos `001`/`002`, server true/false, protocolo 12, conteúdo `ability-examples-26-v3`, configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`, alvos inicialmente com 100 HP. Cada probe foi iniciado por eval e acompanhado por `Result` até seu resultado terminal, sequencialmente. Não foram usados os cliques de coordenadas fixas da tentativa anterior.

| Caso | Resultado e ledger | Recibo autoritativo |
| --- | --- | --- |
| Scroll real / host | **PASS**, 26 passos em cada sentido, 52 retornos UI/local/servidor concordantes, casts 0: [ledger](../TestResults/AbilityAcceptance/scroll-ce7ef2ff3d6349ada709060982fed09f.tsv) | [owner 001](../TestResults/NetworkProbes/e9e3698c4d7a4adfb206da1d662e4099.result.json) |
| Scroll real / cliente | **PASS**, mesmos 52 passos e casts 0: [ledger](../TestResults/AbilityAcceptance/scroll-601226692d684146b6e46a3930d6fec3.tsv) | [owner 002](../TestResults/NetworkProbes/a146bd9dc502475e81138162bda9c838.result.json) |
| Dropdown / cliente | **PASS**, 52 seleções por ponteiro, inclusive ReturningBlade nos dois sentidos, casts 0: [ledger](../TestResults/AbilityAcceptance/dropdown-378388f189fe4b49bd4903f115044bae.tsv) | [owner 002](../TestResults/NetworkProbes/aeb681ead65e4c099703b8165a6d942e.result.json) |
| Dropdown / host | **PASS**, mesmos 52 passos e casts 0: [ledger](../TestResults/AbilityAcceptance/dropdown-01bf45aaef2343c689c0c5489aae1670.tsv) | [owner 001](../TestResults/NetworkProbes/3a79a7bc74cd4700b420998b2cb00a0b.result.json) |

Os ledgers foram reconferidos: **208 passos aprovados**, todos com contador autoritativo zero. Antes de parar Play, `console status` retornou `compilationFailed: false`, zero erros e zero warnings em ambos os peers (`20:35:33Z`–`20:35:34Z`). Os Consoles não foram limpos. Não houve alteração de gameplay nem relaxamento das expectativas para obter esses resultados. Não foi reproduzido cast extra nos novos procedimentos; o mecanismo preciso do evento histórico permanece indeterminado.

### Fonte final e encerramento

Durante a sessão o Editor deixou `VersionControlSettings.asset` em `Unity Version Control`, diferença restrita ao campo `m_Mode` em relação a `Visible Meta Files`. A preferência anterior foi restaurada pela API de Editor nos dois peers, sem editar YAML. Depois foram parados clone/host e fechados ambos com o guard de trabalho não salvo; nenhuma cena foi salva ou descartada. A fonte dos quatro probes acima é `be0fde...`; a única diferença subsequente de fonte/settings é essa restauração de VCS, sem mudança nas fontes de runtime ou no probe.

Foi executado novamente `Invoke-ControllerVerification.ps1 -ChecksOnly -ProjectPath .` para o estado final: [010a3deb41ef405bbd96ece2a65dcb30](../TestResults/Verification/010a3deb41ef405bbd96ece2a65dcb30.json), `completed` / **PASS**, 11 suites, **2.247 checks**, zero falhas, 51/51 controles das ferramentas; digest `3dd9ddbb379100b1923f94b70174a77ef02306116349e09147e2bc46fc0e6fd6`, concluído em `2026-11-10T20:37:20.6372651Z` (17:37 em São Paulo). Integridade: 155 assets/GUIDs. O digest é diferente do candidato anterior porque há um novo probe de Editor; players novos continuam necessários antes de standalone.

**Seleção: aprovada no procedimento corrigido. Aceite geral: INCOMPLETE.** Observador e probe focado UI mantêm seus resultados anteriores. Modificadores/atalhos, armas, ConeBreath, Grenade, SustainedBlizzard, Bind e vida/reconciliação continuam NOT RUN nesta tarefa. Builds e as três cargas curtas não foram iniciados. Matriz longa/capacidade/soak continuam adiados. Ao encerrar, não há Editor ou teste desta tarefa ativo. A próxima Luna deve abrir os endpoints na conta licenciada, conferir fonte/identidade e continuar pelos critérios restantes do [handoff](Luna-AcceptanceHandoff-2026-11-10.md).

## Retomada de aceite Play — 10/11/2026, 21:05–21:13Z

Fonte observada: digest `3dd9ddbb379100b1923f94b70174a77ef02306116349e09147e2bc46fc0e6fd6`; Unity `6000.6.8f1`, protocolo 12, conteúdo `ability-examples-26-v3`, configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`. Editors verificados nos caminhos `Purrnet-Purrdiction-Technician` (PID 32428, owner 001, host) e `Purrnet-Purrdiction-Technician_clone_2` (PID 26808, owner 002, cliente). Os dois foram parados normalmente ao fim; nenhum cenário foi salvo.

### Modificadores, atalhos e combate básico

- **Modificadores / cliente: PASS** — seleção por ponteiro de None, Slow, Stun, Silence, DamageOverTime e Bind com Slash equipado e zero casts: [ledger](../TestResults/AbilityAcceptance/modifiers-client-a99c5ff35fbf47c5ba92b5a7cea84423.tsv), [recibo autoritativo](../TestResults/NetworkProbes/07af11dce81343a3a56799620842e5a2.result.json). A travessia anterior `modifiers-client-b886...` fica preservada como tentativa de hit-test inválido em Bind.
- **Atalhos 1–6: PASS** — famílias Strike, Bolt, Ray, GroundBox, Channel e Charge, nos dois papéis; os ledgers detalhados estão em [host](../TestResults/AbilityAcceptance/shortcuts-host-c1c7995b275a4e748a16dc174f4fc19d.tsv) e [cliente](../TestResults/AbilityAcceptance/shortcuts-client-0d2e4c16bd4f4d658e5cd17468dea331.tsv). Cada mudança selecionou a definição esperada e manteve casts em zero. IDs 40/41 são aposentados e não aparecem no enum `AbilityDefinitionId` em `Assets/Game/Runtime/Combat/AbilityDefinitions.cs`; não foi um teste de entrada em runtime.
- **Combate Slash / host: PASS básico** — uma ativação autoritativa, dano 20, alvo Near Target A de 100 para 80 HP: [recibo](../TestResults/NetworkProbes/7c9afdc808814f8eb02af44f074fe095.result.json).
- **Combate Thrust / host: PASS básico** — ativação seguinte, dano 18: [recibo](../TestResults/NetworkProbes/dbb481b99bb94d74a68c82f97abca027.result.json). Outro Thrust do probe sequencial foi aprovado com dano 18 em [recibo](../TestResults/NetworkProbes/092eaec3fe894e3581349275508981a5.result.json), mas foi executado após o erro do harness abaixo e não expande o aceite.
- **LungeThrust / host: PASS básico** — uma ativação, dano 20: [recibo](../TestResults/NetworkProbes/396a4c21bfe2498cbe47732bd3cbaf1d.result.json). O batch temporário escreveu linhas duplicadas/associou linhas ao índice errado; seu [ledger](../TestResults/AbilityAcceptance/weapon-probes-host.tsv) não é evidência válida de sequência.
- **ChargedSlash, carga mínima: FAIL do ensaio / resultado inconclusivo** — o probe registrou cast 1, dano 0 e fase Ready: [recibo preservado](../TestResults/NetworkProbes/27d2c65014454be595f1b208d6d3458e.result.json). A posição autoritativa do atacante ficou a aproximadamente 2,1 unidades do alvo, além do alcance definido para a arma; portanto a tentativa não isola a aceitação de carga mínima. Não atribuir esse resultado a defeito de gameplay nem repeti-lo sem corrigir a condição espacial.

O batch temporário também tentou iniciar o probe seguinte antes de o `NetworkProbeScope` anterior ser liberado, gerando `InvalidOperationException: Another keyboard probe is active` no Console host em `21:12:44Z`. Esse erro de harness está preservado no Console e explica as linhas repetidas; não é erro de compilação. A janela de console ao encerrar registrou host 1 erro/0 warnings e clone 0 erros/1 warning. O warning do clone é `Input starvation` com timestamp `20:55:52Z`, anterior a esta janela de aceite. Ambos tinham `compilationFailed: false`.

### Critérios restantes e gate dependente

**INCOMPLETE** — não foi produzida captura visual examinada durante movimento/carga/impacto. Ficam **NOT RUN**: repetição inerte na mesma janela e bloqueio por parede para cada arma; animação/traçado visual e carga máxima/troca durante carga; ConeBreath (contagem/ângulo/intervalo, Release e vida/identidade dos orbs); Grenade (preview, trajetória, explosão e cobertura); SustainedBlizzard (cursor, limite 3 unidades/s, cobertura e Release); Bind (120 ticks, ações bloqueadas e permitidas, reaplicação e morte); transientes após morte/respawn e reconciliação observável sem duplicações. As verificações determinísticas existentes não substituem essas evidências de apresentação, entrega de entrada ou rede.

Por isso o **gate integrado/build e as três medições curtas de rede: NOT RUN**, conforme a dependência explícita do handoff de aceite anterior aprovado. Não há RunId, players novos nem métricas de carga desta retomada. Capacidade e soak seguem adiados. O resultado geral permanece **INCOMPLETE**; a primeira tentativa ChargedSlash e a exceção do harness foram preservadas, sem relaxar critérios.

## Correção do harness de combate e ChargedSlash controlado — 10/11/2026

A leitura do batch temporário `WeaponProbeBatch.cs` confirmou que cada callback que encontrava um resultado terminal agendava outro `Next` sem limpar o estado ou remover o callback. Por isso ele podia agendar várias transições, escrever linhas duplicadas, atribuir o resultado de LungeThrust a WeaponSpin e terminar com END/PASS apesar de uma falha anterior. O arquivo e seus registros permanecem preservados, mas não qualificam a sequência e não devem ser reutilizados.

Havia também uma expectativa incorreta no probe genérico: ele usava dano máximo da definição mesmo quando `holdSeconds` pedia carga curta. **0,18 s é inferior ao mínimo nominal de 12 ticks/0,20 s.** Uma ativação é registrada ao iniciar a carga; isso não prova soltura válida ou dano devido. O recibo antigo não contém os ticks novos de telemetria, portanto não se afirma retrospectivamente seu tempo exato de carga. Alcance inadequado e expectativa de carga incorreta impediam atribuir a tentativa a defeito do gameplay.

### Mudança e verificação

Foram alteradas somente ferramentas de Editor e scripts de teste:

- `NetworkCombatProbe` agora espera equipamento, cooldown e alcance seguro confirmado pelas posições local/autoritativa antes de atacar; não usa mais aproximação com prazo fixo e distância de 1,9 unidades. Falta de aproximação termina INCOMPLETE sem enviar ataque.
- `NetworkProbeScope` registra tick, início da carga, prazo da fase/cooldown, dano preparado e falha. O probe calcula dano esperado pelos ticks observados no servidor e confere o payload; não presume que o tempo nominal de parede corresponda ao mesmo número de ticks.
- O [runner mantido](../Scripts/Tools/Invoke-EditorCombatProbe.ps1) executa um caso por chamada, verifica Busy, acompanha o mesmo RunId, espera o scope terminar e confere identidade/resultado do recibo autoritativo. Cada chamada grava um resumo exclusivo. Nenhuma transição é agendada por callbacks de batch.
- `ToolingChecks` passou de quatro para oito controles: abaixo de 12 ticks → 0; 12 → 10; 36 → 25; 60 ou mais → 40. Não houve mudança nas fontes de gameplay.

O gate inicial [9e29ab4d80cc4abb87623774fee29920](../TestResults/Verification/9e29ab4d80cc4abb87623774fee29920.json) aprovou **2.251 checks**, 11 suites, zero falhas; digest `361d3c0a60f88bf263465e1d01dcc78868d00eed383e45b707aaff7a19b20f85`.

### Casos live, um por vez

Os endpoints foram identificados por caminho e papel: original como servidor/host, **owner 002**; `clone_2` como cliente, **owner 001**. Não se pressupôs numeração fixa de dono. Unity 6000.6.8f1, protocolo 12, conteúdo `ability-examples-26-v3` e configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7` corresponderam. Os alvos começaram com 100 HP; cada tentativa conferiu novamente posição e estado antes do ataque. Usou-se `Invoke-EditorCombatProbe.ps1 -Definition ChargedSlash -HoldSeconds <valor>`, com `-ProjectPath` do papel correspondente.

| Papel / hold nominal | Carga medida | Dano esperado / observado | Distância inicial | Recibo |
| --- | --- | --- | --- | --- |
| Host / 0,18 s | 11 ticks | 0 / 0, cancelamento correto | 0,921 | [30eaf7069aa84538832c316a317a11e6](../TestResults/NetworkProbes/30eaf7069aa84538832c316a317a11e6.result.json) |
| Host / 0,20 s | 11 ticks | 0 / 0; **não demonstra limite exato de 12** | 0,921 | [252f7297b807417d87a29864fbf586d6](../TestResults/NetworkProbes/252f7297b807417d87a29864fbf586d6.result.json) |
| Host / 0,21 s | 13 ticks | 11 / 11 | 0,921 | [62c09f6673714615979ce6f417879f69](../TestResults/NetworkProbes/62c09f6673714615979ce6f417879f69.result.json) |
| Host / 1,10 s | 66 ticks | 40 / 40 | 0,921 | [c047277075664633861585069b266e39](../TestResults/NetworkProbes/c047277075664633861585069b266e39.result.json) |
| Cliente / 0,18 s | 11 ticks | 0 / 0, cancelamento correto | 0,695 | [863ade6bafa0489a8624120b8ce23758](../TestResults/NetworkProbes/863ade6bafa0489a8624120b8ce23758.result.json) |
| Cliente / 0,21 s | 13 ticks | 11 / 11 | 0,695 | [b89633c42c2c4a93aa67d7c98a784c05](../TestResults/NetworkProbes/b89633c42c2c4a93aa67d7c98a784c05.result.json) |
| Cliente / 1,10 s | 66 ticks | 40 / 40 | 0,695 | [3917041e71624ab6a1f059994b1cfd69](../TestResults/NetworkProbes/3917041e71624ab6a1f059994b1cfd69.result.json) |

**Sete execuções aprovadas**, cada uma com uma ativação, um RunId e um recibo, sem sobreposição nem registros duplicados. A divergência máxima de pose informada foi 0,0001. O caso exato de 12 ticks passou no controle rápido; os casos de hardware não o demonstram nos dois papéis. A observação visual do movimento/impacto, parede e troca durante carga permanece pendente.

No fim de Play (`21:25:35Z`), host: zero erros/warnings; cliente: zero erros e um warning. O buffer cliente preservou `Input starvation` em `21:22:35.038Z`, salto de head para 1793 com servidor em 1786; não foi atribuída causa nem declarado Console limpo. Ambos tinham `compilationFailed: false`. Os Consoles não foram limpos.

### Encerramento e fonte final

O Editor voltou a alterar a preferência de VCS. O host restaurou `Visible Meta Files` pela API. A tentativa redundante de salvar pelo clone expirou; posteriormente o Console mostrou o bloqueio de save do ParrelSync em `ProjectSettings/VersionControlSettings.asset`. O clone compartilha essa pasta; futuras restaurações devem ser feitas pelo host, sem salvar no clone.

Após esse timeout, o agente iniciou indevidamente o batch antes de confirmar o fechamento dos Editors. O recibo [5815cc9bcac74e99ab0094b7b4dad393](../TestResults/Verification/5815cc9bcac74e99ab0094b7b4dad393.json) ficou **FAIL** por projeto já aberto; não executou regressões novas. A tentativa foi preservada. Depois os dois Editors foram fechados normalmente, aguardou-se o fim real dos processos identificados e confirmou-se zero instâncias antes de repetir.

O gate final [2d0de392df984f90a4d09d2a95258930](../TestResults/Verification/2d0de392df984f90a4d09d2a95258930.json) terminou `completed` / **PASS**, em `2026-11-10T21:27:57.6537375Z` (18:27 em São Paulo): **2.251 checks**, 11 suites, zero falhas; 51/51 controles das ferramentas; 155 assets/GUIDs. Digest final `9f0d3811ede1038c92279e8bc9ffa83c981ed70ab0167076c72c035bad36335b`. A diferença em relação ao digest dos probes live é a restauração de VCS; fontes de gameplay e harness permaneceram iguais.

**Harness corrigido; casos básicos de ChargedSlash aprovados; aceite geral INCOMPLETE.** Modificadores do cliente e atalhos anteriores mantêm seus resultados. Conferir modificadores no host se faltar evidência; depois apresentação/parede das armas, troca durante carga, ConeBreath, Grenade, SustainedBlizzard, Bind e reconciliação. Gate integrado, builds e três cargas curtas: NOT RUN. Capacidade/soak continuam adiados. Nenhum Editor ou teste desta tarefa permanece ativo. Seguir o [handoff atualizado](Luna-AcceptanceHandoff-2026-11-10.md) e não reutilizar o batch temporário.

## Retomada Luna: modificadores, combate e critérios restantes — 10/11/2026

Execução sequencial pelo runner mantido `Scripts/Tools/Invoke-EditorCombatProbe.ps1`, uma definição por chamada. **`WeaponProbeBatch.cs` não foi usado nesta retomada.** Os comandos `unity status` desta conta não conseguem ler o descritor protegido do Editor (STATUS_DESCRIPTOR_UNREADABLE); por isso não afirmo que as janelas do Editor fecharam. O runner não está ativo: suas chamadas terminaram e deixaram recibos finais. Play foi parado pelos comandos do Editor; nenhuma cena foi salva.

### Fonte e checks

O probe de Editor `NetworkCombatProbe` recebeu uma guarda contra amostra de servidor nula, após uma exceção NRE real ser capturada e preservada. A alteração está restrita à ferramenta de probe; gameplay não mudou. O primeiro `ChecksOnly` foi bloqueado porque os Editors estavam abertos; essa tentativa foi preservada. Após executar com os Editors fora do caminho batch, [ff52cd47b58845bdb5b4ba906d758061](../TestResults/Verification/ff52cd47b58845bdb5b4ba906d758061.json) concluiu `completed` / **PASS**: 11 suites, **2.251 checks**, zero falhas, digest `19d69c0d529cd138d3f1749a99845919df6bdfc29d38450369a5576d0becd71c`. Esse é um gate de checks, não o build integrado.

### Modificadores, atalhos e ataques básicos

- **Modificadores: PASS em host e cliente.** O ledger do host desta sessão percorreu None, Slow, Stun, Silence, DamageOverTime e Bind sem cast: [host](../TestResults/AbilityAcceptance/modifiers-host-7451f6b4093446eea692cfb70088eb44.tsv). O ledger do cliente da sessão anterior permanece como [evidência de cliente](../TestResults/AbilityAcceptance/modifiers-client-eeed43989a1b43a9996398e513986db4.tsv); a travessia antiga `modifiers-client-a99c...` também consta acima. **Atalhos 1–6: PASS nos dois papéis**, sem cast adicional, nos [ledgers de host e cliente](../TestResults/AbilityAcceptance/shortcuts-host-c1c7995b275a4e748a16dc174f4fc19d.tsv) e [cliente](../TestResults/AbilityAcceptance/shortcuts-client-0d2e4c16bd4f4d658e5cd17468dea331.tsv). IDs 40/41 estão aposentados e ausentes de `AbilityDefinitionId`; não se afirma teste de entrada runtime para IDs inexistentes.
- **Combate básico: PASS nos dois papéis** para Slash, Thrust, LungeThrust, WeaponSpin e ConeBreath pelo runner mantido. Para Slash/Thrust/LungeThrust/WeaponSpin, os recibos registrados na retomada anterior incluem host [Slash](../TestResults/NetworkProbes/fe4849e5de934878a9e5e33dcfa2128d.result.json), [Thrust](../TestResults/NetworkProbes/6f4974dfdd954f17b2f03f8a659e8bc8.result.json), [LungeThrust](../TestResults/NetworkProbes/5af2d11126b24632b4ddbbacdf7a397a.result.json), [WeaponSpin](../TestResults/NetworkProbes/68b944dfceb049949c0d855e99360479.result.json) e cliente [Slash](../TestResults/NetworkProbes/909a13ca577048a0b8dd368800f1cb69.result.json), [Thrust](../TestResults/NetworkProbes/65b2ba1500cc4b99aa2f4f489dd01365.result.json), [LungeThrust](../TestResults/NetworkProbes/a3ed923d44a14c3895229ee98899e6e7.result.json), [WeaponSpin](../TestResults/NetworkProbes/7bd564ffddf74062ba55c07bcbfa5682.result.json). Danos foram 18–22 conforme a definição e o estado do alvo. O Lunge cliente anterior à guarda também teve a exceção NRE preservada; o resultado positivo acima veio após a correção. ConeBreath básico causou 18 de dano em dois pulsos, host [recibo](../TestResults/NetworkProbes/099f5235ebf5469690c026173f52d212.result.json), cliente [recibo](../TestResults/NetworkProbes/62c9090cd294421983fe577e820ec425.result.json). Os alvos de alguns casos já tinham pouco HP; os resultados não ampliam os critérios de apresentação.
- **ChargedSlash básico: PASS nos dois papéis**, já documentado acima: 11 ticks/0 dano, 13 ticks/11 e 66 ticks/40. A captura [charged slash host](../TestResults/AbilityAcceptance/visual-chargedslash-host.png) mostra arcos/partículas em um frame durante a carga máxima; não demonstra progressão temporal nem troca durante carga.
- **Bind entregue em combate: evidência positiva limitada.** Após selecionar Bind, um Slash do cliente deixou `Near Target B` bound em ambos os observadores por 39/40 amostras, life 2, `bindUntil=48470`, tick inicial 48350/48351: [observador host](../TestResults/AbilityAcceptance/b30a50bb7eff410c892874e50ee70c55.jsonl) e [cliente](../TestResults/AbilityAcceptance/edf83ca89c04449e8d46216e2f19912c.jsonl). Isso demonstra estado replicado no dummy e duração observada aproximada; não verifica restrição de movimento de jogador, reaplicação ou limpeza por morte.

### Bloqueio por parede e falhas preservadas

As paredes foram criadas temporariamente, alinhadas atravessando os caminhos caster/alvo em ambos os Editors, e removidas sem salvar cenas. Para cada arma foram observados cast único e **zero dano** atrás da parede, host e cliente. O runner genérico reporta FAIL nesses casos porque exige dano positivo; nesse subcritério de aceitação a observação zero é o resultado esperado. Recibos: host Slash `4259137d129b4a7db49897ca8fcbff96`, Thrust `d65f486d15fd43d1bde61dab0a2cc8eb`, LungeThrust `1b3968d3be084d5289338b1f79f51ada`, ChargedSlash `77f498d395974823954d5900c2071c36`, WeaponSpin `226dabd73304468b92065d32a41c9b48`; cliente Slash `77c798144fe240729819ad31d59696a9`, Thrust `18e6ffc3bc534606a84af486cb027e04`, LungeThrust `763b1a14bea640cab14fc82e453c9600`, ChargedSlash `ff507cbb46104e59932f51cea73c4967`, WeaponSpin `a748dc242e9149f2a82ae6d08042c12e`. A tentativa inicial com parede lateralmente desalinhada (`add266f2813f48e9af6980b73b6b5f6e`) acertou o alvo e fica preservada como fixture inválida; o NRE antigo de Lunge cliente `8c2b788348ba4ea79699e5cb141bde39` também permanece preservado.

**Grenade: FAIL funcional preservado.** No cliente, com alvo visível a 5,852 unidades (dentro do limite de 12), o probe terminou com zero casts/dano, fase Ready, equipada Grenade e sem falha registrada pelo servidor: [recibo autoritativo](../TestResults/NetworkProbes/f3c7dc6299eb45dca02af904dedcfb7b.result.json), [resumo do runner](../TestResults/EditorCombatProbe/4f84858911fd4e14ba5c4602717cab5b/result.json), [captura](../TestResults/AbilityAcceptance/visual-grenade-client.png). Não foi repetido; o resultado não localiza causa, mas é uma falha de entrada/ataque demonstrada pelo critério. Uma tentativa host anterior acertou com dano 25 ([recibo](../TestResults/NetworkProbes/ed740167952a43aebf0117071c670dab.result.json)); outra cliente muito próxima acertou dano 2 em alvo com 2 HP ([recibo](../TestResults/NetworkProbes/355a252c62264bbbbae0ca86f5c7b474.result.json)). Esses sucessos parciais não anulam o FAIL nem validam preview/voo/explosão.

### Estado dos critérios e parada do gate

- **PASS limitado:** modificadores, atalhos 1–6, ataques básicos, ChargedSlash básico, zero dano através de parede para as cinco armas nos dois papéis, entrega de Bind ao dummy.
- **FAIL:** Grenade cliente sem cast/dano a 5,852 unidades.
- **INCOMPLETE / NOT RUN:** animação/movimento visual e impactos das armas em ambos os papéis; repetição inerte no mesmo intervalo; troca de arma durante carga e ausência de cast residual; limites visuais e temporais dos projéteis; critérios completos de ConeBreath; preview/voo/ponto de explosão e cobertura da Grenade; cursor/limite espacial/velocidade/Release da SustainedBlizzard; bloqueio de movimento/ações permitidas/reaplicação/limpeza por morte para Bind; reconciliação de projétil/área durante morte e respawn. ConeBreath teve dois pulsos genéricos e dano, mas os observadores [host](../TestResults/AbilityAcceptance/d805fa438dbe4797a3c605221e20d703.jsonl) e [cliente](../TestResults/AbilityAcceptance/086dca91e2534ed7be3de354dd882197.jsonl) não capturaram projéteis; portanto não demonstram três emissões, ângulo de 70°, intervalo de 18 ticks, Release ou vida/identidade dos orbs. SustainedBlizzard teve seis pulsos/24 dano host [recibo](../TestResults/NetworkProbes/99208dbea53048b38ffa5bb5ab0e9100.result.json) e cliente [recibo](../TestResults/NetworkProbes/101cab901fee45aca473d429f08526d7.result.json), o que não cobre o ensaio de cursor/limites/Release. A captura [Slash](../TestResults/AbilityAcceptance/visual-slash-host.png) e [Thrust](../TestResults/AbilityAcceptance/visual-thrust-host.png) foi examinada, mas não mostra um traço de ataque discernível; imagens estáticas não aprovam movimento.
- **Build integrado e três testes curtos de rede: NOT RUN.** O handoff condiciona essa etapa à conclusão aprovada dos critérios de Play e manda parar no FAIL/INCOMPLETE; Grenade falhou e vários critérios continuam sem evidência. Não foram iniciados builds integrados nem cargas dependentes, preservando a ordem do gate.
- **Capacidade e soak: adiados**, conforme pedido. Nenhum teste de capacidade, matriz longa ou soak foi iniciado.

O resultado geral permanece **INCOMPLETE, com um FAIL funcional preservado**. O Unity CLI não conseguiu confirmar o estado das janelas por restrição de leitura do descritor; não confundir essa limitação de observabilidade com encerramento confirmado. Não salvar cenas de teste nem usar `WeaponProbeBatch.cs` na retomada seguinte.

## Diagnóstico de Grenade: pulso sintético e trace de entrada — 10/11/2026

Pedido do usuário: continuar resolvendo e preparar Luna para testar depois. A inspeção confirmou uma falha concreta no agendamento do probe: LMB era calculado somente por `elapsed >= 0.5 && elapsed < 0.62` para Grenade. Um callback que chegasse antes e depois desse intervalo não emitia Press. Além disso, a espera antecipada por amostra de servidor podia impedir a alimentação do mouse durante o intervalo. O recibo antigo `f3c7dc...` não registra esses eventos; portanto essa falha possível do harness **não prova retroativamente a causa daquele FAIL**.

### Alteração preparada e controles

- O probe agora inicia um único pulso mesmo se o callback chegar tarde. Só solta depois de a captura local confirmar a criação de Press e terminar a duração. Ausência de captura em um segundo termina INCOMPLETE, com trace, sem retry ou segunda ativação automática. Após preparar posição/equipamento, a alimentação de input não depende de uma amostra de servidor estar fresca naquele callback.
- Contadores sob `UNITY_EDITOR` em `CombatInputCapture`/`CapsuleInputReader` observam frames, LMB, bloqueios, gesto, Press criado e leituras contendo Press. Não entram no estado previsto nem no protocolo; nenhuma decisão de gameplay foi alterada. Não foi alterado o SDK.
- `NetworkProbeScope` inclui sequência consumida/rejeições na amostra autoritativa. `NetworkCombatProbe` grava sidecar limitado a 2.048 amostras mais footer em `<RunId>.input.jsonl`. Campos sem amostra de servidor ficam marcados `serverFresh: false`; zeros nesses campos não são evidência de ausência.
- O runner mantido grava o caminho do sidecar no resumo e exige identidade, footer terminal, resultado correspondente e zero drops antes de aceitar PASS.
- Cinco controles novos exercitam salto de callback `0.4 → 0.9`, espera por confirmação da captura, soltura única, ausência de novo pulso por polling tardio e timeout sem captura. `ToolingChecks` passou a 13 casos.

O gate [a300ec0af6f24edf8141e1866c07a208](../TestResults/Verification/a300ec0af6f24edf8141e1866c07a208.json) aprovou **2.256 checks**, 11 suites, zero falhas, além de 51/51 controles das ferramentas. Digest `d3d77ccb4f8e698e2bb107744022c3f81ea4924e24e2bc2aab347383b721f9b3`; esse mesmo digest foi reconferido depois dos probes abaixo. O escopo permanece `regression`, não build integrado/capacidade.

### Preservação das cenas anteriores

As duas cenas recebidas estavam marcadas dirty. O host produziu uma cópia nativa de recuperação em [host-e7f53...unity](../TestResults/SceneRecovery/host-e7f53ad189394e0f95873128ba1c6964.unity), conferida como idêntica em bytes à ControllerLab salva. O clone recusou salvar uma cópia de cena pela proteção ParrelSync, que não foi desativada. Foi preservado um [snapshot serializado de 219 objetos](../TestResults/SceneRecovery/clone-objects-ad943f734a384f74a4fc51b2d7cacd64.objects), incluindo GameObjects, componentes, filhos inativos e RenderSettings, acompanhado de [metadados](../TestResults/SceneRecovery/clone-objects-ad943f734a384f74a4fc51b2d7cacd64.objects.json). Esse `.objects` é uma exportação de recuperação, **não uma cena nativa completa**; os backups nativos anteriores também foram copiados para `TestResults/SceneRecovery`.

Somente depois dessa preservação foram fechados os estados temporários com descarte em memória, sem substituir ControllerLab. Os Editors foram reabertos com a cena salva para o teste controlado. A preferência VCS já modificada na entrada foi mantida; não se redefiniu configuração do usuário para o estado do Git. As cópias de recuperação ficam fora de Assets e do conteúdo compartilhado.

### Confirmação dirigida no cliente e controle host

Unity 6000.6.8f1, protocolo 12, conteúdo `ability-examples-26-v3`, configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`. Caminhos e papéis verificados: original servidor/host owner `002`, `clone_2` cliente owner `001`. Consultas de identidade antecipadas, antes do peão existir, retornaram NRE do avaliador; foram substituídas por consulta null-safe e não são erros de compilação ou do gameplay. Os probes só começaram com peões conectados e alvos com 100 HP.

| Caso | Resultado | Fluxo observado | Evidência |
| --- | --- | --- | --- |
| Grenade cliente, spawn original, 5,852 unidades | **PASS básico**, 1 cast, 25 de dano, pose 0,0000 | Press criado 1; leituras com Press 5; última sequência Press 2 = consumida 2; zero rejeições; aim válido | [recibo](../TestResults/NetworkProbes/1a4524bc38e54950beba0093b815fc64.result.json), [trace](../TestResults/NetworkProbes/1a4524bc38e54950beba0093b815fc64.input.jsonl), [runner](../TestResults/EditorCombatProbe/6634f90600d14daab75492294031f7dd/result.json) |
| Grenade host, 3,202 unidades | **PASS básico**, 1 cast, 25 de dano, pose 0,0000 | Press criado 1; leituras com Press 7; última sequência Press 3 = consumida 3; zero rejeições; aim válido | [recibo](../TestResults/NetworkProbes/2757b78cb0f84d78a80a715ec7646fe4.result.json), [trace](../TestResults/NetworkProbes/2757b78cb0f84d78a80a715ec7646fe4.input.jsonl), [runner](../TestResults/EditorCombatProbe/b8de7a7331484847999dbd80f1ba529e/result.json) |

Os sidecars terminaram íntegros, com 348/342 amostras e zero drops. Leituras repetidas do mesmo Press são reenvios locais; não foram tratadas como novos cliques ou casts. O número de sequência e o cast autoritativo permitem acompanhar o comando da captura ao processamento, sem inferir identidade de pacote nativo. O teste cliente repetiu a distância inicial da falha histórica; não foi necessário aproximá-lo para esconder a condição.

Às `22:40:02Z`–`22:40:03Z` (19:40 em São Paulo), `console status` retornou zero erros/warnings e `compilationFailed: false` nos dois Editors da sessão nova. Os Consoles não foram limpos. Play foi parado normalmente; ambas as cenas ficaram salvas/limpas e os Editors foram deixados abertos para Luna: host PID 27296/porta 7800, clone PID 9480/porta 7801. Nenhum runner está ativo. Os PIDs são apenas o retrato dessa consulta; confirmar novamente antes de operar.

### Parecer e próxima execução

**Falha de janela do probe corrigida; Grenade básica PASS no procedimento novo; causa histórica ainda indeterminada; aceite geral INCOMPLETE.** Luna deve fazer confirmação independente do cliente e examinar o trace, depois completar preview/voo/explosão/cobertura e os demais critérios visuais/temporais, troca durante carga, ConeBreath, SustainedBlizzard, Bind e reconciliação. Seleção, modificadores, atalhos e evidências de parede anteriores permanecem no seu escopo; não reiniciar a checklist do zero.

Build integrado e três medições curtas: NOT RUN nesta tarefa, ainda dependentes do aceite específico. Capacidade/matriz longa/soak continuam adiados. Essa confirmação também não resolve as perdas históricas de 30 clientes. Usar o [handoff atualizado](Luna-AcceptanceHandoff-2026-11-10.md); não modificar expectativas ou ignorar trace incompleto para produzir PASS.

## Continuação Luna: Grenade, ConeBreath, Blizzard e observação visual — 10/11/2026

Foram reutilizados os dois Editors depois de verificar caminhos, papéis, versão e conexão: host `Purrnet-Purrdiction-Technician`, Unity 6000.6.8f1, porta 7800; cliente `Purrnet-Purrdiction-Technician_clone_2`, porta 7801. Durante esta sessão o host local foi owner `001` e o clone owner `002`; os recibos registram os owners autoritativos de cada caso. Protocolo 12, conteúdo `ability-examples-26-v3`, configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`.

### Input trace e confirmação independente de Grenade

Revisei o trace cliente anterior [1a4524bc…](../TestResults/NetworkProbes/1a4524bc38e54950beba0093b815fc64.input.jsonl): footer terminal e íntegro, 348 amostras, zero drops, foco mantido, `lastAimValid=true`, um Press criado, cinco leituras com Press, sequência 2 consumida, zero rejeições e o recibo correspondente registra um cast/25 dano a 5,852 unidades. As amostras iniciais com `serverFresh=false` foram tratadas como ausência de amostra, não como zero autoritativo. O host [2757b78c…](../TestResults/NetworkProbes/2757b78cb0f84d78a80a715ec7646fe4.input.jsonl) também teve footer íntegro/zero drops, um Press, sete leituras, sequência 3 consumida, zero rejeições e 25 dano.

O cliente recebeu duas confirmações independentes novas na mesma distância inicial e ambas passaram pelo runner mantido:

| RunId | Resultado | Input/autoridade | Evidência |
| --- | --- | --- | --- |
| `3dd0a95fca2148f6be82e0d2daa75acc` | PASS, um cast, 25 dano, distância 5,852 | Press único, sete leituras, sequência 2 consumida, zero rejeições, aim válido, trace sem drops | [recibo](../TestResults/NetworkProbes/3dd0a95fca2148f6be82e0d2daa75acc.result.json), [trace](../TestResults/NetworkProbes/3dd0a95fca2148f6be82e0d2daa75acc.input.jsonl), [runner](../TestResults/EditorCombatProbe/ef1bef0db4f84256bf3bfe03fa845394/result.json) |
| `b6470c548f3e4cf98f70b1f9e9c282f9` | PASS, um cast novo, 25 dano, distância 5,852 | Press único, sete leituras, sequência 3 consumida, zero rejeições, aim válido, trace sem drops | [recibo](../TestResults/NetworkProbes/b6470c548f3e4cf98f70b1f9e9c282f9.result.json), [trace](../TestResults/NetworkProbes/b6470c548f3e4cf98f70b1f9e9c282f9.input.jsonl), [runner](../TestResults/EditorCombatProbe/b92e394390be4875a9dee29663431336/result.json) |

Em um caso adicional com distância 3,493, os observadores host/cliente viram o mesmo projétil Grenade, ID 17, avançar de cerca de 0,12/0,35 m a 3,87 m, com vida restante caindo de 35/33 para 2 ticks; o recibo terminou com um cast e 25 dano: [host](../TestResults/AbilityAcceptance/910598f2a6974edb8fc83e4a016c1428.jsonl), [cliente](../TestResults/AbilityAcceptance/40358ffcbef84fb8bd3f54b7a102d946.jsonl), [recibo](../TestResults/NetworkProbes/68159897d30447b68b7db0a4eabfdd7e.result.json). A imagem [grenade-flight-client-a](../../Purrnet-Purrdiction-Technician_clone_2/TestResults/AbilityAcceptance/grenade-flight-client-a.png) foi capturada no impacto: mostra arco amarelo, anel de alvo e marcador de 25. A captura seguinte [grenade-flight-client-b](../../Purrnet-Purrdiction-Technician_clone_2/TestResults/AbilityAcceptance/grenade-flight-client-b.png) já não mostra o projétil. Isso comprova observação parcial de voo e impacto; não compara o preview antes do disparo com a trajetória toda nem confirma concordância do ponto de explosão em cenários distintos.

As tentativas de cobertura foram preservadas separadamente. Com parede de 5 m, [6bfd7a69…](../TestResults/NetworkProbes/6bfd7a6974cb44e59624e48446affafc.result.json) registrou Press capturado/lido, um comando consumido, `lastFailure=Placement` (11), zero casts e zero dano; o cursor tinha sido interceptado acima do chão pela fixture alta. Depois, com cobertura de 1,5 m, [47787036…](../TestResults/NetworkProbes/477870366afd450db2312a25ce509a3f.result.json) registrou aim válido no chão atrás da parede, um Press consumido, uma rejeição `Placement`, zero casts/dano e nenhum projétil nos [observadores](../TestResults/AbilityAcceptance/8c0282eae8a742da9805e67a487eb3c4.jsonl) / [cliente](../TestResults/AbilityAcceptance/4260e322fd624ac3ae81fdb1199b642f.jsonl). O subcritério de dano através da cobertura teve resultado zero esperado, mas **o caso de cobertura não valida uma granada em voo/explodindo junto à parede**: o servidor rejeitou a colocação por linha de visão. O runner positivo marcou FAIL por esperar dano; essa tentativa permanece preservada, sem ser chamada de teste positivo aprovado.

### Distância do probe ConeBreath e novo ChecksOnly

O primeiro ensaio ConeBreath aproximou o atacante a 0,928 m e a amostragem de 50 ms perdia o voo. Alterei somente a ferramenta de Editor `NetworkCombatProbe`: a distância segura de aproximação do ConeBreath agora é 4 m, com as distâncias anteriores mantidas para as outras definições. Dois controles foram adicionados em `ToolingChecks`; gameplay, protocolo e expectativas de dano não mudaram. A primeira tentativa `ChecksOnly` [36e49673397144e1934610728390109f](../TestResults/Verification/36e49673397144e1934610728390109f.json) falhou na compilação dos checks por falta de `using CapsuleGame.Combat` em `ToolingChecks.cs`; nenhum suite foi executado. Após corrigir o namespace, [d6d3356a1bb444baa2b172db9fb2dbdb](../TestResults/Verification/d6d3356a1bb444baa2b172db9fb2dbdb.json) concluiu **PASS**: 2.258 checks, 11 suites, zero falhas, 51 controles do verificador, digest `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. É `scope=regression`, não o gate integrado.

Com o atacante cliente a 3,493 m, ConeBreath passou no probe genérico: um cast, dois pulsos, 6 dano e zero rejeições, RunId [38a70682…](../TestResults/NetworkProbes/38a70682c9a5477a843ba0827995990a.result.json). Host e cliente observaram seis IDs (11–16): três emissões em cada um dos pulsos 1 e 2; os azimutes medidos diferem 35° entre vizinhas e 70° entre extremas. Um impacto central por pulso causou 6 dano total. Os tiros laterais percorreram até 6 m/terminaram com vida zero; o centro colidiu com o alvo. Não surgiu um terceiro pulso depois do Release. Os observadores íntegros são [host](../TestResults/AbilityAcceptance/8dff842bebc94053a60a9dbd333c9957.jsonl) e [cliente](../TestResults/AbilityAcceptance/7751a6e050e54c40b6813c8de3ac0da7.jsonl). A primeira amostra de cada pulso ficou separada por 20 ticks, mas a coleta de 50 ms pode saltar ticks; não atribuo precisão de 18 ticks a essa amostra. O intervalo de 18 ticks, a abertura e os limites exatos permanecem sustentados pelos checks determinísticos já aprovados, não por um trace de servidor por tick. As capturas Game View foram examinadas e não mostram orbs com clareza; apresentação visual continua incompleta.

### SustainedBlizzard

Com a duração padrão de 3,8 s do runner, os dois papéis passaram: cliente [78e09d72…](../TestResults/NetworkProbes/78e09d7295c54fe8a912d2f9cf657b4a.result.json), host [4c0a3b60…](../TestResults/NetworkProbes/4c0a3b6040434971b1ca0ef54db66289.result.json). Cada um teve um cast, seis pulsos, 24 dano e zero rejeições. Os observadores viram a mesma área no host/clone, mantida na posição estacionária `(1.0395, 0, -9.9683)` durante a execução; depois do Release, ela desapareceu dos snapshots. Dados: [cliente host](../TestResults/AbilityAcceptance/4acdea6d5de74c68b87ea62cd09180ce.jsonl), [cliente clone](../TestResults/AbilityAcceptance/a584f64354584defa356d24027b93e1f.jsonl), [host host](../TestResults/AbilityAcceptance/9f92b71c41314605911862bbcea2867c.jsonl), [host clone](../TestResults/AbilityAcceptance/d9660aeba440456aa43c8570ef39a1ea.jsonl). A imagem [blizzard-client-area](../../Purrnet-Purrdiction-Technician_clone_2/TestResults/AbilityAcceptance/blizzard-client-area.png) foi examinada, mas não mostra área discernível. **INCOMPLETE:** não medi cursor em movimento, 3 unidades/s, dois updates no mesmo tick, fora de alcance/solo, cobertura nem imagem clara da área.

Uma tentativa de chamada com `-HoldSeconds 3.8` foi rejeitada pelo próprio runner antes de criar RunId porque seu parâmetro aceita no máximo 2; o caso válido subsequente usou a duração padrão 3,8 s. Esse erro de validação de comando não é resultado de gameplay.

### Bind, captura visual e estado do gate

O Bind por combate no dummy continua com a evidência replicada limitada registrada acima. Tentei uma fixture temporária de servidor no player remoto owner `002`, life 1, definindo prazo `start=18645`, `bindUntil=18765`. O clone chegou a observar esse valor; antes de W ser amostrado o estado foi reconciliado para `bindUntil=0`, e a posição moveu de `(-4.50, 0.04, -12.00)` para `(1.22, 0.04, -6.28)`. Logo a injeção direta no estado previsto **não foi um fixture autoritativo persistente** e este ensaio é `INCOMPLETE`, sem conclusão sobre movimento bloqueado/permitido. Não é falha de gameplay. Os observadores são [host](../TestResults/AbilityAcceptance/0b272eeeb8004648bae222506f4280b6.jsonl) e [cliente](../TestResults/AbilityAcceptance/09f391b602a640aa834229c91aa745cf.jsonl). Uma tentativa anterior do script eval foi rejeitada por sintaxe/nome de tipo; a forma corrigida conseguiu aplicar o estado temporário, mas a reconciliação o removeu. Nada foi acrescentado a Assets para essa fixture.

As capturas host [Slash](../TestResults/AbilityAcceptance/slash-host-synced.png) e [WeaponSpin](../TestResults/AbilityAcceptance/spin-host-synced.png) foram feitas na janela do runner e examinadas: mostram HUD/arena, sem movimento de arma/traço discernível. Os recibos associados ainda registram ataques básicos válidos, Slash [dano 20](../TestResults/NetworkProbes/d23e6bf763a44f4383806e6749d92173.result.json) e WeaponSpin [dano 22](../TestResults/NetworkProbes/46b455a1140944cf95dd6c24a5c5f733.result.json). A captura cliente [ChargedSlash](../../Purrnet-Purrdiction-Technician_clone_2/TestResults/AbilityAcceptance/charged-client-synced.png) foi feita durante a carga e mostra o HUD de carga com brilho azul discreto; o recibo [26cc8d07…](../TestResults/NetworkProbes/26cc8d07d1584a80abb1736e1e76a353.result.json) mediu 67 ticks/40 dano. Isso e a captura host anterior são evidência visual limitada, sem progressão completa da trajetória. O probe UI anterior já cobriu troca/cancelamento durante carga nos dois papéis; não repeti a checklist já aprovada.

**Aceite geral: INCOMPLETE.** Permanecem sem evidência suficiente: preview versus trajetória/ponto de explosão da Grenade e voo/explosão sob cobertura; movimentos visuais discerníveis de Slash, Thrust, LungeThrust, WeaponSpin em ambos os papéis; cursor/limites móveis da SustainedBlizzard; Bind persistente no player, duração exata, ações permitidas, reaplicação e morte; reconciliação real de área/projétil após morte/respawn. Os controles determinísticos cobrem regras de código, mas não substituem esses cenários live.

**Build integrado e três testes curtos de rede: NOT RUN** porque o gate depende de aceite Play completo e os critérios acima continuam incompletos. Capacidade, matriz longa e soak seguem adiados. O `WeaponProbeBatch.cs` não foi usado.

### Encerramento

Os Editors foram parados em Play e deixados abertos em Edit Mode: host PID `16756`/porta 7800 e clone PID `27748`/porta 7801; não há runner ativo. `gameobject find LunaGrenadeCover` retornou zero nos dois peers. Nenhuma cena foi salva; o SHA-256 da `ControllerLab.unity` no disco (`5292A921…C71562`) coincide com [snapshot de recuperação](../TestResults/SceneRecovery/host-e7f53ad189394e0f95873128ba1c6964.unity). `compilationFailed=false`, contagens atuais do Console do Editor zero; o buffer retém um erro de ferramenta nosso, `No command named 'gameobject list'` (usei um comando inexistente ao verificar limpeza das fixtures). O buffer não foi limpo; não há warning atual.

## Revisão da sequência e início do gate integrado — 10/11/2026

O usuário perguntou se o trabalho estava próximo de encerrar. A revisão identificou uma barreira criada pelo roteiro: aprovação completa dos critérios Play era pré-condição documental de todos os builds/cargas, embora o runner integrado não dependa desse recibo manual. Essa ordem estava impedindo evidência independente dos players enquanto fixtures específicas ainda eram preparadas.

**Decisão:** executar build/smoke agora e, somente se aprovado, o par de observação/comparação e burst curtos. O aceite visual/funcional específico permanece INCOMPLETE e continua exigido para encerrar o ciclo. Nenhuma expectativa, coorte, orçamento de RAM/p99, verificação de autoridade ou gate de integridade foi reduzido. Capacidade, matriz longa e soak continuam adiados. A ordem revisada está no [handoff](Luna-AcceptanceHandoff-2026-11-10.md).

O próximo trabalho de fixture foi delimitado: Bind precisa ser aplicado em combate ou dentro da simulação autoritativa, pois a injeção externa foi reconciliada; Blizzard precisa de uma trajetória de cursor controlada, não do aim fixo do probe genérico; vida/reconciliação precisa de eventos e identidades verificáveis. Novas confirmações do cast básico de Grenade não substituem esses casos nem são necessárias sem mudança relevante.

### Preparação e preservação

Na conta Windows `PC`, licença Personal ativa, foram verificados paths/versão e o digest `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`, correspondente ao ChecksOnly de **2.258 checks PASS**. As cenas estavam dirty apesar do encerramento anterior. Foram preservadas uma [cópia nativa do host](../TestResults/SceneRecovery/host-c08d1600324e4904b141c927068d3aff.unity) e uma [exportação dos 219 objetos do clone](../TestResults/SceneRecovery/clone-objects-e8750c08fd0345be931b39049fe24fba.objects), com as mesmas limitações de recuperação já registradas acima; essa exportação não é uma cena nativa completa. Nenhuma cópia substituiu ControllerLab. Só depois foram fechados os estados temporários e aguardado o fim real dos PIDs 16756/27748. O CLI confirmou zero Editors antes do batch.

### Execução iniciada

- Comando: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath .` — escopo padrão integrado, sem ChecksOnly/Full.
- RunId: **40c782034fca4b989178a5369d95fa01**; [recibo](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.json), [log de Editor](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.editor.log).
- Editor batch iniciado em `2026-11-10T23:32:49.3455390Z` (20:32 em São Paulo), PID 28232; PowerShell runner PID 20960; sessão de ferramenta 67762.
- Fonte inicial: `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`, commit base `847fb7aa9de92c23bd3cff465222384e617ea28f`, árvore local modificada.
- A preparação/integridade passou: 155 assets/GUIDs e 51/51 controles das ferramentas.
- Último progresso observado: cliente smoke publicado com manifest `completed`, fonte/configuração/RunId correspondentes; servidor smoke em `building`. Isso é progresso de build, **não PASS do gate completo**. Outros players, inspeção release e smoke ainda precisam de seus resultados finais.

**Estado deste registro: execução ativa / INCOMPLETE.** O recibo inicial pode não conter `phase`/`scope` até o runner finalizar. Conferir os processos e o log, acompanhar esta mesma execução, não iniciar outra nem editar a fonte. Só com `completed`/PASS, `scope: regression-build-smoke`, saída 0 e quatro manifests correspondentes avançar às medições dependentes. Um PASS integrado futuro não encerrará automaticamente o aceite específico ainda pendente.

### Conclusão da mesma execução: PASS

O snapshot de execução ativa acima foi superado pelo término normal do runner, saída **0**. O [recibo final](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.json), gravado em `2026-11-10T23:38:46.2093995Z` (20:38 em São Paulo), registra **PASS**, `phase: completed`, `scope: regression-build-smoke`, sem falha. Fonte final igual à inicial: `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`.

| Verificação integrada | Resultado |
| --- | --- |
| Regressões | **PASS**, 2.258 checks / 11 suites |
| Quatro players smoke/release, cliente/servidor | **PASS**; manifests schema 2, todos `completed`, mesma fonte/configuração e RunId `40c782034fca4b989178a5369d95fa01` |
| Inspeção dos dois assemblies release | **PASS**; gameplay/capacidade presentes, hooks de teste e Pipeline de runtime ausentes |
| Movimento/admissão standalone | **PASS**; dois donos distintos mesmo em spawn coincidente, movimento/salto/dash/grounding e poses; protocolo/configuração/conteúdo divergentes recusados sem pawn; limpeza e pawn novo após reconexão |
| Combate standalone | **PASS**; seis aceitações autoritativas exatamente uma vez por cliente, dano, pulsos de canal, escudo passivo 30 e poses estabilizadas; sem erros runtime ou overflow dos budgets de consulta/efeitos verificados |

Evidência de movimento/admissão: [result.json](../TestResults/Standalone/d6190f5503204f37af7e12f944b0d329/result.json). Evidência de combate: [result.json](../TestResults/CombatStandalone/1e2db4b67c5742ad91b3054311b80f83/result.json). Os quatro manifests estão em `Build/V0.2.0.7/{smoke,release}/{client,server}/build-manifest.json`.

**Estado atual:** gate integrado concluído, sem runner integrado ativo. As três cargas curtas continuam **NOT RUN**, agora desbloqueadas e próximas na sequência das etapas 4–5 do [guia](Luna-TestGuide-AbilityCorrections-2026-11-10.md); não repetir o integrado com fonte igual. O aceite específico de visuais/cobertura, limites móveis, Bind persistente e vida/reconciliação permanece **INCOMPLETE**. Os flags `capacityQualified`, `ordinaryReleaseInteractionQualified` e `secondPhysicalPcQualified` continuam `false`. Capacidade, matriz longa e soak permanecem adiados. Este PASS não declara o ciclo de habilidades nem o produto completos.

## Retomada das três cargas curtas — 10/11/2026

O handoff atualizado liberou estas cargas apesar do aceite visual ainda INCOMPLETE. Reutilizei os quatro players já aprovados no gate `40c782034fca4b989178a5369d95fa01`, sem rebuild. Antes da execução, o digest atual e o digest integrado/manifests conferiam em `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`; Assets/ProjectSettings do clone são junctions para o host, Packages manifest conferia por hash, nenhum processo anterior estava ativo e havia 7.424 MiB livres. Ambas as cargas usaram configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`, dois clientes, 120 s, mixed, Qualification, FPS 15, ramp 10 s, amostragem 2 s.

1. **Mixed sem InputTrace — PASS.** Diretório [Luna-20261110-mixed-no-trace-01](../TestResults/CombatLoad/Luna-20261110-mixed-no-trace-01); resultado [result.json](../TestResults/CombatLoad/Luna-20261110-mixed-no-trace-01/result.json). 82/82 ações únicas aceitas (41 por cliente), zero rejeições/ausentes/duplicações. Tick médio 60,0007/s; p99 de forward do servidor 0,917 ms; RTT p99 67,398 ms; mínimo de RAM livre 5.414 MiB; 55 amostras steady cobrindo 109,53 s. Cada cliente registrou um starvation jump e um lead pause. Input trace está desabilitado nesta condição; fault/drop do coletor de trace não se aplica.
2. **Mixed com InputTrace — FAIL no coletor/analisador.** Diretório [Luna-20261110-mixed-input-trace-02](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02); [result.json](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02/result.json), [eventos](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02/events.json). Os peers encerraram controladamente com código 0. Reliability isolada passou: 78/78 ações aceitas (38 + 40), zero rejeições/ausentes/duplicações. Tick médio 59,9999/s; forward p99 0,897 ms; RTT p99 67,474 ms; mínimo de RAM livre 6.052 MiB; 55 amostras/109,54 s. Cada cliente teve um starvation jump e um lead pause. Os recibos de InputTrace registram zero drops, faults e falhas de callback nativo. Contudo `Analyze-InputPipeline.ps1` rejeitou `client1.input-pipeline.csv`: o cabeçalho entregue contém a coluna final `definition` (22 campos), enquanto o analisador exige o schema anterior de 21 campos. Por isso a análise ficou `INCOMPLETE`, e a execução geral terminou FAIL apesar da coleta declarada sem drops.
3. **Comparação — FAIL.** [observer-comparison.json](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02/observer-comparison.json) preserva `Completed control-off and observer-on runs required.` A condição observada não terminou PASS, então o gate de comparação não foi satisfeito.
4. **Burst impairment — NOT RUN.** A comparação PASS é pré-condição expressa para o burst; não iniciei essa carga após a falha da etapa com trace/comparação. Nenhum processo de carga permanece ativo. Capacidade, matriz longa e soak continuam adiados.

A falha aponta incompatibilidade de schema entre CSV e analisador, sem demonstrar perda de comandos nem defeito de gameplay. Preservar todos os diretórios acima; nenhuma evidência foi apagada ou substituída. O aceite Play específico continua INCOMPLETE, independente do PASS da primeira carga.

## Correção do analisador de InputTrace — 11/11/2026

Corrigi `Scripts/CI/Analyze-InputPipeline.ps1` para validar o schema efetivamente emitido por `InputPipelineJournal`: 22 campos, incluindo `definition`. Essa definição agora também participa da verificação de que o comando congelado não muda entre observações. Nenhum gameplay, expectativa, gate ou dado do runner foi relaxado.

Validei a correção reanalisando a coleta preservada [Luna-20261110-mixed-input-trace-02](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02). A análise terminou com `analysisCompleted=true`: coorte 78, aceitos 78, três journals (client1 11.358 linhas, client2 11.348, server 24.323), zero observações de comando fora da coorte. O JSON `INCOMPLETE` pré-correção foi preservado em [input-pipeline-analysis-pre-fix.json](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02/input-pipeline-analysis-pre-fix.json); o [result.json original](../TestResults/CombatLoad/Luna-20261110-mixed-input-trace-02/result.json), o evento de schema mismatch e o FAIL da comparação também continuam inalterados. Essa reanálise pós-correção comprova o parser contra os dados existentes; não converte o resultado de execução anterior em PASS.

A mudança em `Scripts/CI` está incluída na função de digest do projeto. Digest atual: `ae164442903e6eb33929a11b9778a10055f320611834aa1dab39bba4913ef4f8`; os builds aprovados e os dois resultados mixed anteriores usam `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. Logo o runner mantido não permite usar esses builds/resultados como par do candidato com a correção sem violar a identidade de fonte; a carga com trace solicitada e a comparação nova ficaram **NOT RUN**. A nova baseline sem trace e o gate/build também ficaram **NOT RUN**, pois expandiriam o escopo indicado como somente trace + comparação com a referência aprovada. Burst segue **NOT RUN**. Para continuar sem bypass de proveniência, é preciso autorizar novo gate/build e novo par mixed; então burst só se a comparação atualizada passar. Capacidade, matriz longa e soak continuam adiados.

## Gate atualizado e cargas pareadas após corrigir o analisador — 11/11/2026

A primeira tentativa do gate após a alteração do analisador parou na suíte de ferramentas porque o fixture `valid pipeline` ainda tinha 21 campos; o resultado foi preservado em [VerificationTools/0e470c…](../TestResults/VerificationTools/0e470c6cab2842b18088b3ffd71c4b5c). Atualizei o fixture para o schema emitido de 22 campos e mantive os casos negativos. Os 51 controles passaram, inclusive falta de captura, drop e alteração de payload congelado.

O gate integrado subsequente **PASS** no recibo [e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json): 11 suites/2.258 verificações, quatro alvos (smoke/release cliente/servidor), inspeção release, smoke standalone e combat smoke. RunId e digest dos quatro manifests: `e77397fd3bdf4b6d99c48a2aec659f8d` / `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`. A fonte permaneceu igual após o gate/cargas. O log do Editor contém 12 avisos ILPP de hint paths duplicados do Unity; não há erro de compilação, e o gate terminou PASS.

As três medições foram sequenciais, Qualification, 2 clientes/120 s, FPS 15, ramp 10 s, amostragem 2 s, 55 amostras steady (cerca de 109,5 s); todos os recibos apontam o mesmo digest/configuração:

| Etapa | Resultado e coorte | RTT p99; forward p99 | RAM livre mínima; trace/journal |
| --- | --- | --- | --- |
| Mixed sem trace, [diretório](../TestResults/CombatLoad/Luna-20261111-mixed-no-trace-01) | PASS; 78/78 aceitas, 0 não aceitas/rejeições | 67,081 ms; 0,937 ms | 4.810 MiB; trace desligado |
| Mixed com trace, [diretório](../TestResults/CombatLoad/Luna-20261111-mixed-input-trace-02) | PASS; 75/75 aceitas, 0 não aceitas/rejeições; análise completa, coorte 75, 0 observações fora dela | 67,142 ms; 0,937 ms | 4.637 MiB; 0 drops/faults/callback failures no coletor e 0 drops no journal autoritativo |
| Burst 80/20/2%, [diretório](../TestResults/CombatLoad/Luna-20261111-burst-impaired-trace-03) | PASS; 525/525 aceitas, 0 não aceitas/rejeições; análise completa, coorte 525, 0 observações fora dela | 334,305 ms agregado; 1,091 ms | 4.365 MiB; 0 drops/faults/callback failures e 0 drops do journal autoritativo |

Cada client teve um starvation jump em todas as três medições; houve lead pause em ambos os clients nas condições mixed e no client2 no burst. Esses contadores foram preservados nos `metrics.json`. No burst, RTT p99 individual foi 868,019 ms no client1 e 333,988 ms no client2; o p99 agregado reportado é 334,305 ms. O impairment configurado foi 80 ms/20 ms/2%; o estado observado variou de 60 a 100 ms. O resultado é local e com geradores co-localizados, não uma qualificação de WAN/capacidade.

A [comparação pareada](../TestResults/CombatLoad/Luna-20261111-mixed-input-trace-02/observer-comparison.json) passou com overhead médio de forward de 1,681%, sob o orçamento fixo de 5%. O burst foi executado somente depois desse PASS. O FAIL original de schema de `Luna-20261110-mixed-input-trace-02` permanece intacto; a coleta antiga reanalisada, o primeiro gate com fixture desatualizado e todos os recibos novos também foram preservados.

**Conclusão desta sequência curta: PASS** para gate/build, duas condições mixed pareadas, comparação e burst de 2 clientes/120 s. Isso não fecha os critérios de Play ainda INCOMPLETE nem qualifica capacidade, segundo PC, matriz longa ou soak; estes seguem pendentes/adiados conforme o handoff.

## Aceite Play por critério e papel — retomada Luna, 11/11/2026

Digest conferido antes e depois da observação: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`, igual ao recibo aprovado. Reutilizei o gate integrado e as três cargas curtas PASS já registradas; não repeti build/carga. Nenhuma fonte foi modificada. Host `Purrnet-Purrdiction-Technician` (PID 27188) e cliente `clone_2` (PID 9816) estavam conectados com donos distintos. Ambos foram devolvidos a Edit Mode sem salvar cenas.

O helper somente leitura deixou evidência sincronizada em ambos. Registros da fixture Bind desta retomada: [host 8383548f](../TestResults/AbilityAcceptance/8383548fdbba4e40bbea3e6365bcec39.jsonl) e [cliente 49b59d67](../TestResults/AbilityAcceptance/49b59d6792eb4633aff6c978fd91eb53.jsonl). Os observadores terminaram normalmente por limite de observação. O callback de tick servidor executou uma vez, mas `bindUntil` permaneceu zero no estado amostrado do jogador local e remoto. A fixture não provou aplicação replicada; isso é **INCOMPLETE de fixture**, não FAIL de gameplay. As janelas anteriores de Bind, [host f66c7b1d](../TestResults/AbilityAcceptance/f66c7b1d88b846fcaa3f880f859ba945.jsonl) e [cliente 6412f6d3](../TestResults/AbilityAcceptance/6412f6d3ec3d475b8090840f4d4ac5ee.jsonl), também foram preservadas.

| Critério | Host | Cliente | Evidência / limite |
| --- | --- | --- | --- |
| Bind: movimento bloqueado (W/Space/Ctrl/lunge) | INCOMPLETE | INCOMPLETE | Fixture não aplicou estado observável. |
| Bind: ataques e magia permitidos | INCOMPLETE | INCOMPLETE | Não exercitado sob Bind ativo. |
| Bind: duração exata de 120 ticks | INCOMPLETE | INCOMPLETE | `bindUntil` permaneceu 0; nenhuma duração medida. |
| Bind: reaplicação estende sem empilhar | INCOMPLETE | INCOMPLETE | Não exercitado. |
| Bind: morte/respawn limpa estado | INCOMPLETE | INCOMPLETE | Não exercitado. |
| SustainedBlizzard: cursor móvel/seguimento | INCOMPLETE | INCOMPLETE | Os seis pulsos/24 dano históricos são evidência de cast básico, não de seguimento. |
| SustainedBlizzard: teto 3 unidades/s | INCOMPLETE | INCOMPLETE | Sem posições/ticks de mira móvel válidos. |
| SustainedBlizzard: alcance, solo e cobertura | INCOMPLETE | INCOMPLETE | Sem fixture e medidas espaciais para estes negativos. |
| SustainedBlizzard: Release encerra emissão/área | INCOMPLETE | INCOMPLETE | Sem Release observado em Play. |
| Reconciliação observável | INCOMPLETE | INCOMPLETE | Nenhuma correção de estado/tick/vida observada. |
| Identidades de área/projétil e limpeza na troca de vida | INCOMPLETE | INCOMPLETE | Sem sequência controlada de criação, morte e expiração. |
| Deduplicação de dano | INCOMPLETE | INCOMPLETE | Os checks determinísticos anteriores não são entrega/reconciliação em rede. |
| ConeBreath: cadência exata e Release | INCOMPLETE | INCOMPLETE | Evidência histórica parcial: emissões triplas e dano; amostragem não prova intervalo de 18 ticks nem parada após Release. |
| Grenade: preview comparado a voo/impacto e cobertura de parede | INCOMPLETE | INCOMPLETE | Confirmações históricas isoladas de cast/dano e voo não comparam preview e explosão sob cobertura. |
| Animações: Slash | INCOMPLETE | INCOMPLETE | Sem captura examinada durante movimento/impacto nesta retomada. |
| Animações: ChargedSlash | INCOMPLETE | INCOMPLETE | Sem captura; carga mínima histórica fora do alcance foi preservada como FAIL do ensaio/inconclusiva. |
| Animações: Thrust | INCOMPLETE | INCOMPLETE | Sem captura examinada. |
| Animações: LungeThrust | INCOMPLETE | INCOMPLETE | Sem captura examinada. |
| Animações: WeaponSpin | INCOMPLETE | INCOMPLETE | Sem captura examinada. |
| Trocar seleção durante carga, sem cast residual | INCOMPLETE | INCOMPLETE | Não exercitado. |

Não ocorreu FAIL funcional novo nesta retomada; não converti falta de fixture em aprovação ou defeito. As evidências e falhas anteriores permanecem intactas. Houve erros de comando/eval no buffer de ferramentas durante a inspeção; a contagem do console real do Editor era zero e não foi limpa para ocultar o histórico.

**Resultado Play desta retomada: INCOMPLETE.** Para avançar, a próxima sessão precisa de fixture autoritativa específica para Bind que exponha estado ao host e cliente e de casos Play controlados para Blizzard, reconciliação, Cone/Grenade e animações. Gate integrado e três cargas curtas ficam reutilizados como PASS no digest acima. Capacidade, matriz longa e soak continuam adiados.

## Fixture autoritativa de Bind corrigida e validada — 11/11/2026 UTC

A investigação posterior preparou uma [fixture externa e runner](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md) carregados por eval, fora de Assets, sem alterar cenas no disco ou código do candidato. A aplicação ocorre no `PredictionManager.onAfterPhysicsPass` do servidor, dentro da simulação e antes do late pass, em vez de depender de uma escrita externa ou callback posterior de TickManager. O código chama `ModifierEffects.Apply`; a coleta de ambos os peers registra contexto de tick/replay, vida e prazo, incluindo `CapsuleMotor.verifiedState` no cliente. A primeira confirmação observou prazo 7023 tanto no servidor quanto no snapshot verificado do cliente: [registros iniciais](../TestResults/BindFixture/2cab500912874914868dd12bdda61af9/). Isso demonstra um ponto de aplicação funcional; não prova retrospectivamente o mecanismo exato que anulou a tentativa anterior.

**Escopo:** injeção de efeito identificada, não entrega por ataque. No plano respawn, dano letal também é aplicado explicitamente por `CombatEffects.Apply`. A aplicação no tick T acontece depois do movimento; o prazo T+121 cobre os **120 ticks de movimento seguintes**, T+1 a T+120, e limpa em T+121. Cada recorder é limitado a 12 s/8.192 linhas, tem footer e remove callbacks ao terminar/sair de Play/recarregar assemblies; o runner rejeita término incompleto, overflow ou erro.

### Resultados executados

| Vítima / plano | Resultado | Medida autoritativa e confirmação |
| --- | --- | --- |
| Host 001 / prazo | [PASS](../TestResults/BindFixture/cd1c272b4e5148949cba5afe307454c6/result.json) | Aplicação 20193, prazo 20314; todos os 120 ticks seguintes registrados uma vez; limpeza no prazo e confirmação do cliente. |
| Cliente 002 / prazo | [PASS](../TestResults/BindFixture/7ca2250e4f2c4005bed37de4eea719f3/result.json) | Aplicação 22012, prazo 22133; mesma verificação completa de 120 ticks e confirmação. |
| Host 001 / reaplicação | [PASS](../TestResults/BindFixture/02f38c38062e4fb4b47ae5c5c6256bac/result.json) | Prazo inicial 23049; reaplicação no tick 23018 estende para 23139, sem somar durações; cliente confirma os dois prazos e expiração. |
| Cliente 002 / reaplicação | [PASS](../TestResults/BindFixture/4273b6d6ceba451eb0626cc89f57c235/result.json) | Prazo inicial 23974; reaplicação no tick 23943 estende para 24064, com confirmação e expiração. |
| Host 001 / morte e respawn | [PASS](../TestResults/BindFixture/12aa6cc3dc3448f59d92c5d5f54f34d6/result.json) | Morte injetada em 24859 limpa Bind imediatamente; vida 1 → 2, 100 HP e prazo zero, confirmados pelo cliente. |
| Cliente 002 / morte e respawn | [PASS](../TestResults/BindFixture/fc89b6ee382d4414ad42ba3670c51c2c/result.json) | Morte injetada em 25786; mesma limpeza e nova vida confirmada, sem herdar Bind. |

Cada diretório contém `server.tsv`, `client.tsv`, recibos de início e resultado separado; o resultado fixa o SHA-256 da fixture e do runner. Nos seis PASS: fixture `187cb48582cfe6a484a0f0366bc2014d8c41e3b6ffabe779da61f53c245c162c`, runner `d81110402ca1ac83af4a1ca53c2265c5fab63c44afa45768899ac04def8c109c`. A fonte do candidato permaneceu `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; gate integrado e três cargas aprovados não foram repetidos.

### Erros do novo harness preservados

O dry-run inicial revelou nome contextual `record` e tipo incorreto do delegate de assembly reload; foram corrigidos antes de executar aquela versão. Três tentativas do monitor ficaram INCOMPLETE: [39fc19…](../TestResults/BindFixture/39fc19e7532b47c2a5a92515aaec4bf5/result.json), leitura do arquivo aberto sem compartilhamento de escrita; [23e62e…](../TestResults/BindFixture/23e62e0297844065b5bfb3b8926c98a7/result.json), alias `ulong` inválido no PowerShell 5.1; [cd677a…](../TestResults/BindFixture/cd677a179e6d4d1489021e865b365c00/result.json), alias `uint` igualmente inválido. Os dados e resultados originais permanecem intactos. O monitor usa leitura compartilhada e tipos `uint64`/`uint32`; os seis casos subsequentes terminaram com saída 0/PASS. Esses erros não são falhas de gameplay nem foram convertidos retroativamente em PASS.

### Limites e encerramento

**Bind agora tem PASS limitado** para aplicação replicada, duração, extensão e limpeza nos dois papéis. W/Space/Ctrl/lunge, ataque/magia durante o efeito continuam **INCOMPLETE**, pois nenhum driver de entrada desses casos foi exercitado nesta tarefa. Blizzard móvel, vida/reconciliação dos transientes e critérios visuais/temporais de ConeBreath/Grenade/armas mantêm suas pendências. Replays no journal do cliente não aprovam deduplicação de dano ou cleanup de áreas/projéteis.

Antes de sair de Play, `console status` registrou `compilationFailed=false` e zero erros/warnings no Console real nos dois peers; o buffer conserva os erros históricos de ferramentas (host 2, clone 1), sem limpeza. Ambos saíram de Play normalmente, sem salvar cenas. Os recorders e o runner terminaram. Capacidade, matriz longa e soak continuam adiados.

## Preparação de entradas Bind e Blizzard — execução reservada a Luna

O usuário pediu foco na prontidão das funcionalidades existentes e reiterou que **Luna deve executar, acompanhar e relatar os testes**. Confirmou manter capacidade, matrizes longas e soak adiados. Nesta preparação foram lidas as regras de movimento/combate, os caminhos reais de captura e os helpers existentes; não foi demonstrado um novo defeito funcional que justificasse alterar gameplay.

Foram preparados [novos drivers e runners externos](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md), fora de Assets:

- `BindInputDriver.cs`: dispositivos temporários isolados, seleção confirmada, uma entrada dentro da janela Bind e diagnóstico de Press; modos movement, melee, lunge e spell.
- `BindFixture.cs`: amplia o TSV com sequências de jump/dash consumidas, vetor de movimento, sequência de combate, definição/fase e rejeições. O arquivo validado anteriormente foi preservado em `BindFixture-v1.cs`, com SHA-256 igual ao dos seis PASS anteriores.
- `Invoke-BindFixture.ps1`: opção Interaction, oito casos planejados nos dois papéis, conferência de captura/consumo antes da expectativa funcional, deslocamento limitado e distinção entre FAIL funcional e INCOMPLETE de ensaio.
- `ScenarioRecorder.cs`, `BlizzardInputDriver.cs` e `Invoke-BlizzardScenario.ps1`: captura por passo de simulação com identidades de áreas/projéteis e snapshots confirmados; entrada normal com dois destinos válidos/visíveis escolhidos em preflight, cursor alterado e Release antes da duração natural. Análise preparada para trajetória consecutiva, limite de 3 unidades/s, identidade única e remoção após o próximo late pass.

**Estado dos dez casos novos: NOT RUN.** Conferências executadas nesta preparação: parser PowerShell 5.1 dos dois runners, sem erros sintáticos; `git diff --check`; hash do arquivo v1 preservado e digest do candidato ainda `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Os arquivos C# novos não foram compilados/executados no Editor nesta preparação: Luna começa pelo dry-run descrito no README. A consulta inicial de status viu os dois Editors prontos nos caminhos esperados; nenhum comando de Play, build ou teste foi enviado nesta tarefa.

Esses scripts registram digest do candidato e SHA-256 separados para a instrumentação externa; os PASS antigos não aprovam as versões novas do harness. Os dez casos cobrem somente os escopos declarados. Negativos de Blizzard (alcance/solo/cobertura), reconciliação/vida dos transientes e os critérios restantes de ConeBreath/Grenade/armas continuam pendentes. Resultado final de prontidão funcional continua INCOMPLETE até executar e aprovar todos os critérios pertinentes.

## Dry-run e primeira interação Bind/Blizzard — 11/11/2026

Digest candidato antes/depois: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Reutilizados o gate/build e as três cargas curtas PASS existentes; nenhuma build/rede foi repetida. Manifest e packages-lock do host/clone conferem byte a byte. Host PID 27188 é servidor/owner 001; clone PID 9816 é cliente/owner 002. Antes da execução, ambos os jogadores estavam vivos (100 HP, vida 1, Bind zero); os recorders/drivers não estavam ativos.

Os quatro evals pedidos compilaram com `--dry-run` e `success=true`, sem diagnóstico e sem executar corpo: `BindFixture.cs`, `BindInputDriver.cs`, `ScenarioRecorder.cs` e `BlizzardInputDriver.cs`. O primeiro lançamento do runner sem elevação foi **INCOMPLETE** porque a subchamada Unity não encontrou o Pipeline do clone (`EDITOR_NOT_RUNNING`); resultado preservado em [152fce54](../TestResults/BindFixture/152fce54c33245b294557c565a339845/result.json). Repeti com o contexto Unity autorizado.

| Sequência/caso | Resultado | Evidência |
| --- | --- | --- |
| Bind movement, owner 001 | **INCOMPLETE — harness/observação**, sem FAIL funcional demonstrado | [resultado](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/result.json), [servidor](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/server.tsv), [cliente](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/client.tsv), [entrada](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/input.tsv). Servidor aplicou no tick 5988 (prazo 6109) e completou 228 registros. A entrada ficou focada e sem bloqueio (104/104), com gesto de movimento em 48 observações. Sob Bind, o servidor consumiu jump/dash novos e vetor diagonal não zero; jumps/dashes ficaram zero e a posição permaneceu `(-4.5,-12)`. O recorder do clone encerrou `record-limit-INCOMPLETE` com 8.192 registros, antes de confirmar replicação; o runner saiu com código 1 e preservou INCOMPLETE. |
| Bind movement, owner 002 | **NOT RUN** | Sequência parada no caso bloqueador acima. |
| Bind melee, owner 001/002 | **NOT RUN** | Aguardam correção e repetição do caso bloqueador. |
| Bind lunge, owner 001/002 | **NOT RUN** | Aguardam correção e repetição do caso bloqueador. |
| Bind spell, owner 001/002 | **NOT RUN** | Aguardam correção e repetição do caso bloqueador. |
| Blizzard móvel/Release, owner 001 e 002 | **NOT RUN** | Dependem da conclusão dos oito casos Bind conforme o README. |

**Correção de harness necessária:** `BindFixture.cs` grava `writeSample("sample")` para cada `onAfterPhysicsPass` (linha 107) e conta cada replay no limite fixo de 8.192 (linha 67). No cliente, o callback observou replay suficiente para esgotar o limite em poucos segundos, antes que o verified tick alcançasse a aplicação no tick 5988. Não houve erro de compilação no eval; é um limite de coleta em runtime do harness. Ajustar a coleta para controlar replay/volume sem remover a verificação autoritativa por tick, preservar este resultado e executar novamente os quatro dry-runs antes de retomar. Não afrouxar qualquer expectativa funcional. Os casos seguintes não foram iniciados.

O primeiro diretório 152fce54, o INCOMPLETE 253d1ef0 e todos os TSVs permanecem preservados. O runner tentou cancelamento ao detectar a coleta incompleta; eval de verificação confirmou campos `active`/`inputActive` vazios nos dois peers. Ambos os Editors saíram de Play sem salvar cenas. Console real: zero erros/warnings e `compilationFailed=false`; erros anteriores permanecem no buffer. Capacidade, matrizes longas e soak seguem adiados.

## Correção da coleta após overflow — preparação, sem execução Unity

A leitura do TSV preservado `253d1ef0/client.tsv` confirmou **8.109 passes de replay, 83 passes normais e 112 valores distintos de tick confirmado**, com faixa de tick verificado 5853–5973. A aplicação do servidor ocorreu em 5988, portanto o limite encerrou a coleta antes de o relógio confirmado chegar à aplicação. Esse fato explica a insuficiência da evidência daquele cliente; não demonstra falha de replicação do efeito nem transforma a tentativa em PASS.

A [versão que sofreu overflow](Evidence/AbilityAcceptanceFixtures-2026-11-11/BindFixture-replay-overflow.cs) foi arquivada sem alterar os bytes: SHA-256 `b7c9e436eebde286d58eec27ea140994cc3f0a8552d914de8022fcbf4400d0a6`, igual ao recibo da tentativa. A versão atual da fixture agora:

- Mantém todos os ticks normais autoritativos do servidor, com asserções existentes de continuidade, entrada consumida e prazo.
- No cliente, observa o `verifiedState` em Editor update e grava somente mudanças da combinação tick confirmado/vida/saúde/prazo/consumo/ativações. As linhas são identificadas como `verified-snapshot`; a transformação visual observada é explicitamente distinta do estado confirmado.
- Conta passes de replay e observações duplicadas no footer, sem consumir linhas do orçamento com estados intermediários repetidos. O limite de 8.192 não foi aumentado. Falta de confirmação ainda impede PASS.

O recorder de cenários recebeu a mesma prevenção: servidor por tick normal, cliente por alteração de snapshot confirmado, com contadores no footer e indicação explícita de que objetos vistos no cliente são objetos previstos observados naquele instante. O limite de 12.000 permanece. O runner Blizzard exige a nova origem da coleta do cliente. Essa coleta não é um diário completo de replay e não aprova reconciliação de dano/transientes.

Também foi corrigida uma restrição documental excessiva: os casos Blizzard não dependem do efeito Bind injetado. Podem rodar como sequência independente depois de cleanup/preflight, mesmo se Bind terminar INCOMPLETE por coleta. Falha funcional interrompe a sequência afetada; todos os critérios continuam necessários para o aceite final.

**Validação desta alteração:** parser PowerShell 5.1 dos dois runners sem erros; `git diff --check`; hash do arquivo arquivado e digest do candidato conferidos. Fonte do jogo continua `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Nenhum comando Unity, Play, build ou teste foi executado nesta correção pelo modelo de implementação. **Novos recorders: NOT RUN.** Luna deve repetir os quatro dry-runs e o caso Bind movement / 001 com os novos hashes, conferir o footer e a confirmação do prazo e, se aprovado, continuar os outros sete casos. Usar o [README atualizado](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md). Gate/build/cargas anteriores permanecem aproveitáveis; capacidade, matrizes longas e soak continuam adiados.

## Retomada após limitar replay e ampliar aceite Bind/Blizzard — 11/11/2026

Os quatro evals atualizados passaram `--dry-run` no host, `success=true`, sem diagnósticos e sem executar seus corpos: `BindFixture.cs`, `BindInputDriver.cs`, `ScenarioRecorder.cs`, `BlizzardInputDriver.cs`. Fonte do candidato antes/depois: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; gate/build e três resultados de rede curtos aprovados foram reutilizados, sem rebuild/reexecução. Host PID 27188/owner 001 e clone PID 9816/owner 002. Os checks antes e depois confirmaram ambos vivos com 100 HP, Bind zero e flags de callbacks vazias. Ambos terminaram em Edit Mode sem salvar cena.

| Caso Bind (expiry/injeção identificada) | Resultado | Resultado e evidência |
| --- | --- | --- |
| movement / owner 001 | **PASS** | [recibo](../TestResults/BindFixture/a5e0a8c8efd84b68a92ee853d650bc16/result.json); servidor aplicou no tick 2342/prazo 2463, registrou input de movimento/jump/dash consumido sob Bind, nenhum jump/dash ativado e deslocamento horizontal máximo 0. Cliente confirmou prazo, vida e expiração. Footers normais; replay agregado 4.100 passes e 2.065 snapshots duplicados suprimidos. |
| movement / owner 002 | **INCOMPLETE** | Uma tentativa anterior [62baf634](../TestResults/BindFixture/62baf634c3e148a7b32337ebfd76c161/result.json) ocorreu com clone sem jogador local e foi preservada. Após reconectar, [tentativa final](../TestResults/BindFixture/b17fd08315c747778eeebe6a19956cd0/result.json): entrada local focada, mas servidor não confirmou sequências novas/vetor durante Bind. A posição ficou constante enquanto bound. Após expiração no tick 3199, o servidor registrou um jump no tick 3205 (dash ativado 0); a coleta não vincula inequivocamente esse evento ao gesto e não permite PASS. Requer investigação da entrega tardia; não classificado como FAIL funcional pelo runner. |
| melee / owner 001 | **PASS** | [recibo](../TestResults/BindFixture/096a1ae7a517419c94c46456eb47e875/result.json); Press capturado/consumido, Slash aceito uma vez sob Bind, confirmação/expiração completas. |
| melee / owner 002 | **PASS** | [recibo](../TestResults/BindFixture/cb193d90ceb44ca4a7311b0424d2ecf9/result.json); Press capturado/consumido, Slash aceito uma vez sob Bind, confirmação/expiração completas. |
| lunge / owner 001 | **PASS** | [recibo](../TestResults/BindFixture/2e68e4639be74636ada3104ba246bb44/result.json); LungeThrust aceito sob Bind, deslocamento horizontal máximo 0, confirmação/expiração completas. |
| lunge / owner 002 | **PASS** | [recibo](../TestResults/BindFixture/f95623626789484b8166cfb1384e5399/result.json); LungeThrust aceito sob Bind, deslocamento horizontal máximo 0, confirmação/expiração completas. |
| spell / owner 001 | **PASS** | [recibo](../TestResults/BindFixture/bcf77810c8a64756a99aa63d681e4edf/result.json); ArcaneBolt aceito uma vez sob Bind, confirmação/expiração completas. |
| spell / owner 002 | **PASS** | [recibo](../TestResults/BindFixture/238bcc0183fc4ba7b9787c09e1d084ca/result.json); ArcaneBolt aceito uma vez sob Bind, confirmação/expiração completas. |

O primeiro bloqueador passou e os sete casos distintos restantes foram executados. Seis passaram; owner 002 movement permaneceu incompleto. Também foi preservada a tentativa antiga com overflow de replay [253d1ef0](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/result.json) e o erro de conexão da tentativa sem elevação [152fce54](../TestResults/BindFixture/152fce54c33245b294557c565a339845/result.json). A nova fixture manteve o limite e completou os recorders nos sete casos PASS.

### SustainedBlizzard independente

| Dono | Resultado | Evidência |
| --- | --- | --- |
| owner 001 / host | **INCOMPLETE** | [grupo 12926a05](../TestResults/AbilityScenarios/12926a05f62c43538f96f38d1428eb09/result.json): server/client terminaram `actor-ended-INCOMPLETE` após 7/5 amostras; input terminou com zero amostras. Nenhum cast/canal observado. A sessão perdeu os atores depois da inicialização do recorder; não é resultado funcional. |
| owner 002 / cliente | **INCOMPLETE** | [grupo b240b84a](../TestResults/AbilityScenarios/b240b84a9b1541ac9261005e518b1eb1/result.json), [server](../TestResults/AbilityScenarios/b240b84a9b1541ac9261005e518b1eb1/server.jsonl), [input](../TestResults/AbilityScenarios/b240b84a9b1541ac9261005e518b1eb1/input.jsonl). Press capturado; uma ativação/canal autoritativo e uma área começaram, mas houve só 12 ticks Channel (runner exige >30). O servidor registrou `lastFailure=Cancelled` no tick 3104, enquanto o driver só anotou seu Release planejado no tick 3192. Portanto não há PASS para cursor/velocidade/Release; a diferença pode ser falha de manutenção do input no driver ou cancelamento antecipado do sistema e precisa de correção/observabilidade antes de reexecutar. O caso ficou INCOMPLETE pelo runner; não alterar a expectativa. |

A primeira sessão Blizzard owner 001 perdeu os atores; foi preservada e limpa. Reiniciei host e clone, confirmei novamente conexão/donos/HP/flags vazias e então executei owner 002. Após os dois casos, flags Bind/Input/Scenario/driver estavam vazias e os jogadores vivos; ambos os Editors saíram de Play. Não houve FAIL formal de gameplay, mas o cancelamento antecipado de SustainedBlizzard e o input tardio do movement owner 002 ficam destacados para investigação do harness/entrega. Os casos de escopo restante (negativos espaciais, visuais, reconciliação de projéteis/áreas e animações) não foram cobertos por estes runners.

**Estado:** 7/8 casos Bind PASS, 1/8 INCOMPLETE; Blizzard host/cliente INCOMPLETE. Fonte/digest aprovado intacto. Não executar build nem cargas novamente. Capacidade, matrizes longas e soak continuam adiados.

## Preparação após os sete PASS — timing de input e identidade da sessão

O modelo de implementação leu os três casos incompletos, sem executar Unity. Em `b17fd083/input.tsv`, os dois registros que solicitaram movimento ficaram separados por **1,651 s** (02:43:00.4881930Z → 02:43:02.1388435Z). O servidor aplicou Bind em 3078 com prazo 3199 e só registrou jump/dash consumidos em 3205, depois do prazo. Isso não associa retrospectivamente o jump a um momento inequívoco de captura; uma linha `moveHeld=true` não demonstra amostragem contínua.

No Blizzard cliente `b240b84a`, houve gap de **1,688 s** entre os registros locais 3092 e 3093, ainda com `held=true`. O servidor observou Channel de 3092 a 3103 e Cancelled em 3104; o Release planejado foi registrado apenas em 3192. O código instalado cancela manutenção ausente após seis ticks (`HoldGrace=6`, 100 ms) ou amostra explícita sem channelHeld, entre outros motivos. O log antigo não contém todos esses campos, portanto não permite concluir qual caminho causou o cancelamento nem por que o Editor ficou sem amostrar. No host `12926a05`, a sessão perdeu os atores antes do cast; a origem dessa perda também não foi demonstrada.

### Correções e observabilidade preparadas

Os seis scripts anteriores foram preservados em `Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Before-InputTimingCorrections/`, mantendo seus bytes para comparação com os recibos.

- Ambos os drivers aquecem entrada neutra e exigem 12 capturas efetivas e 0,5 s estável antes do gesto. A confirmação considera o contador de captura que avançou, sem exigir que a propriedade FreshCaptureReady esteja verdadeira fora do ponto de captura do PlayerLoop.
- Bind espera um token fresco do dono (grupo, owner, modo, timestamp), observado fora do tick de simulação. O driver confere margem de prazo contra tick local e tick observado do servidor; movimento dura 0,35 s de tempo real, sem estender Bind ou repetir o gesto.
- Gaps de input acima dos seis ticks de tolerância durante o gesto encerram o ensaio como INCOMPLETE e registram a maior lacuna. Esse é um critério de validade da entrada sintetizada, não um novo orçamento de gameplay ou aprovação do sistema sob travamento.
- A coleta registra `CapsuleMotor.currentInput` sem modificá-lo. No servidor mostra hasSample, jump/dash e vetor efetivamente simulados; no recorder de cenários mostra também channelHeld, comandos, ticks de input ausente, stun e silence. Os valores equivalentes no cliente são observações locais, não confirmação de consumo remoto.
- O recorder Blizzard aquece previamente contratos de serialização de arrays não vazios de área/projétil. Seu driver aquece a forma do próprio trace antes de Press. Todos os writers usam buffering e flush periódico fora do hook de simulação, com fechamento/flush final no footer. Essas alterações retiram trabalho frio e I/O por linha da janela ativa, mas seu efeito real ainda precisa ser medido na retomada.
- Os runners conferem conexão, papéis e ID/vida compartilhados antes de anexar a instrumentação. Blizzard reconfere a sessão após carregar os recorders. Footers de perda de ator incluem horário e estado de conexão para separar encerramento/substituição de sessão de comportamento da habilidade.

**Validação desta preparação:** parser PowerShell 5.1 dos dois runners sem erro sintático e `git diff --check`; digest candidato ainda `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Nenhum source de gameplay, prazo de Bind/HoldGrace, gate de builds/cargas ou expectativa de dano foi alterado. **Scripts novos NOT RUN**: os quatro dry-runs e a execução permanecem reservados a Luna.

Próxima rodada: somente movement / 002 e Blizzard / 001 e 002, um caso por chamada, conforme o [README atualizado](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md). Preservar os sete PASS como evidência do mesmo candidato; não confundi-los com aprovação das novas versões de instrumentação. Se persistir gap, cancelamento precoce ou perda de ator, relatar o input efetivo/contexto acrescentados antes de propor mudança no gameplay. Os outros critérios de habilidades continuam pendentes; capacidade, matrizes longas e soak continuam adiados.

## Retomada focal: Bind owner 002 e Blizzard nos dois papéis — 11/11/2026

Segui a instrução focal do handoff e do README: somente estes três casos; os sete PASS Bind anteriores foram reutilizados. Os quatro evals atuais passaram dry-run no Editor host, com `success=true` e sem diagnósticos: BindFixture, BindInputDriver, ScenarioRecorder e BlizzardInputDriver. Digest antes/depois `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; gate/build/cargas aprovados reutilizados. Host 27188/owner 001 e clone 9816/owner 002; ambos saudáveis, 100 HP, vida 1, flags vazias. Ao final callbacks vazios, Play encerrado sem salvar cenas.

| Caso | Resultado | Evidência |
| --- | --- | --- |
| Bind movement / owner 002 | **PASS** | [recibo](../TestResults/BindFixture/a181cb4097944b1c97ec8f13ba1963b3/result.json). Prazo 120 ticks confirmado pelo servidor e cliente. Servidor consumiu jump/dash 1/1 e vetor não zero sob Bind, sem ativações nem deslocamento (máximo horizontal 0); limite expira e cliente confirma. Driver focado; `freshCaptureReady=true`, `localHasSample=true`, gap máximo de frame 19,855 ms. Recorders encerraram normalmente; cliente agregou 2.331 replays e suprimiu 2.684 snapshots duplicados. |
| Blizzard moving cursor/Release / owner 001 | **PASS** | [recibo](../TestResults/AbilityScenarios/afd6da2ea8ec4c8e9087f36dbcca1d12/result.json), [server](../TestResults/AbilityScenarios/afd6da2ea8ec4c8e9087f36dbcca1d12/server.jsonl), [input](../TestResults/AbilityScenarios/afd6da2ea8ec4c8e9087f36dbcca1d12/input.jsonl). Uma ativação; cursor autoritativo 3,606 unidades; área única percorreu 3,000 unidades, velocidade máxima 3,000013 (dentro da tolerância fixa 3,006); 76/76 ticks Channel tiveram `channelHeld=true`, `hasInputSample=true`, `missingInputTicks` máximo 0. Gap de frame máximo 37,154 ms. Release encerrou antes da duração natural e área sumiu após late pass; client confirmou área/cast; conexão válida nos footers. |
| Blizzard moving cursor/Release / owner 002 | **PASS** | [recibo](../TestResults/AbilityScenarios/673f35b5a74f45f0bd2ab675697e1047/result.json), [server](../TestResults/AbilityScenarios/673f35b5a74f45f0bd2ab675697e1047/server.jsonl), [input](../TestResults/AbilityScenarios/673f35b5a74f45f0bd2ab675697e1047/input.jsonl). Uma ativação; cursor autoritativo 3,606 unidades; área única percorreu 3,000 unidades, velocidade máxima 3,000016 (dentro da tolerância); Release e limpeza aprovados, client confirmou. Nos ticks de canal: 50/76 amostras indicam `channelHeld` e `hasInputSample`; maior sequência `missingInputTicks` foi 6, igual ao limite de HoldGrace do procedimento. Gap máximo de frame 43,241 ms. Portanto o resultado passou os gates declarados, mas as amostras não sustentam a frase “held sem interrupção”; o limite observado ficou no teto configurado e é mantido visível aqui. Conexão válida nos footers. |

Nenhum dos três casos ficou INCOMPLETE nesta retomada; assim não foi necessário aplicar a ramificação de análise de falha. Os artefatos ainda permitem auditar gaps, held e missing-input por tick. Os dois antigos Blizzard INCOMPLETE e o primeiro movement INCOMPLETE permanecem preservados sem alteração, associados aos hashes antigos; estes PASS usam as versões atuais do recorder/driver/runner e hashes registrados em cada recibo.

Não foram repetidos os sete PASS Bind, builds, cargas nem gates. Critérios externos a estes casos (cursor inválido/fora do alcance/sem solo/cobertura, visuais e reconciliação de outros projéteis/áreas, ConeBreath, Grenade e animações) permanecem separados e não são aprovados por estes resultados. Capacidade, matrizes longas e soak continuam adiados.

## Consolidação do aceite e preparação ConeBreath — sem nova execução

Foram conferidos os três recibos finais: `a181cb40`, `afd6da2e` e `673f35b5` estão PASS na fonte `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Na transição final dos dois Blizzard, os ticks 6087 e 9467 têm `hasInputSample=true`, `channelHeld=false` e `missingInputTicks=0`. Isso confirma o caminho de soltura explícita na evidência existente; não transforma as lacunas intermediárias do cliente em input contínuo. Bind interação 8/8 e Blizzard positivo 2/2 ficam encerrados nesses escopos, sem repetir os casos aprovados.

Foi preparada a próxima dupla: ConeBreath em voo livre nos dois papéis. O driver de canal já existente aceita o cenário ConeBreath, preservando nome do arquivo e comportamento Blizzard por default; o wrapper usa `-Scenario ConeBreath`. A fonte anterior do driver/wrapper foi preservada em `Before-ConeScenarios/`, no diretório dos fixtures. `Analyze-ConeSamples.ps1` registra hash próprio no recibo.

O preflight escolhe aim fixo visível e trajetórias sem contato ao longo de seis unidades para as três emissões. Após warm-up, emite um único Press e planeja Release após observar 37 ticks de Channel. A análise preparada exige pelo menos dois pulsos; três emissões 0/1/2 por pulso; ângulos 35°/35° (70° total); intervalo 18 ticks; nenhuma emissão nova após Release; orbs já emitidos sobrevivendo; lifetime ativo de 24 ticks consecutivos e percurso observado até seis unidades; amostra de soltura explícita no servidor e confirmação/observação no cliente.

**Novos casos Cone: NOT RUN.** Parser PowerShell dos arquivos novos/alterados e `git diff --check` conferidos; gameplay e digest permanecem inalterados. Nenhum comando Unity, build ou teste foi enviado pelo modelo de implementação. Luna deve fazer os dois dry-runs e executar um caso por vez conforme o [README atual](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md).

Essa dupla não testa contato/dano único por orb, apresentação visual, morte do dono, limpeza física de objetos órfãos ou reconciliação. Esses critérios, negativos espaciais de Blizzard, Grenade preview/voo/impacto/cobertura, visuais das cinco armas e troca durante carga permanecem pendentes. Os checks determinísticos existentes não foram repetidos. Capacidade, matrizes longas e soak continuam adiados.

## ConeBreath free-flight owners 001/002 — 11/11/2026

Digest do candidato conferido antes/depois: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Foram reutilizados o gate/build integrado e as aprovações Bind/Blizzard anteriores. Os dry-runs pedidos de `BlizzardInputDriver.cs` e `ScenarioRecorder.cs` passaram no host (success=true, sem diagnósticos; compilação dry-run, sem carregar/executar). Não houve alteração de gameplay ou da fonte durante esta rodada.

| Caso | Resultado do runner | Evidência e conclusão |
| --- | --- | --- |
| ConeBreath / owner 001 | **INCOMPLETE** | [recibo](../TestResults/AbilityScenarios/e7bce9ed2eea449e942323f3bd2f666b/result.json), [input](../TestResults/AbilityScenarios/e7bce9ed2eea449e942323f3bd2f666b/input.jsonl), [server](../TestResults/AbilityScenarios/e7bce9ed2eea449e942323f3bd2f666b/server.jsonl), [client](../TestResults/AbilityScenarios/e7bce9ed2eea449e942323f3bd2f666b/client.jsonl). Driver encerrou por `input-frame-gap-exceeded-hold-grace-INCOMPLETE`, gap máximo 248,275 ms. O host aceitou um Press e teve 5 ticks de canal (`channelHeld=true`, `hasInputSample=true`, `missingInputTicks=0`), mas nenhum pulso/orb foi registrado antes do cancelamento de cleanup. Footers normais: Play/ator/pawn presentes, sessão Connected. Não classificar como falha de ConeBreath; os critérios funcionais não foram exercitados suficientemente. |
| ConeBreath / owner 002 | **FAIL do runner; geometria recalculada conforme critério** | [recibo original preservado](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/result.json), [input](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/input.jsonl), [server](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/server.jsonl), [client](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/client.jsonl). Todos os gates anteriores ao teste angular passaram: sessão/identidade, observações, Press, canal autoritativo, Release explícito, dois pulsos e três identidades por pulso. O runner falhou em “Orb directions span 70 degrees symmetrically...”. Recalcular os vetores do primeiro pulso em aritmética double deu abertura 69,994298°, lado esquerdo 34,997431°, lado direito 34,997434°, dentro da tolerância fixa de 0,01°. Input teve 242 amostras, Release planejado após 37 ticks, gap máximo 87,999 ms; servidor observou 38 ticks com `channelHeld=true`, `hasInputSample=true`, `missingInputTicks=0`. Sessão permaneceu Connected e atores presentes nos footers. Critério angular tem evidência geométrica compatível com PASS, mas o caso permanece FAIL no recibo: o runner parou nesse ponto, então os critérios posteriores de percurso/lifetime/persistência não foram avaliados. |

**Defeito de código no analisador, não alteração de critério:** `Analyze-ConeSamples.ps1` chama `[Math]::Min(-1, <double>)` e `[Math]::Max(-1, ...)` com literais inteiros. A resolução de sobrecarga no PowerShell converte o cosseno em inteiro; reprodução da expressão do analisador resulta em ângulos incorretos 90°/0°/0°. Tipar os limites como double antes da chamada reproduz 69,994°/34,997°/34,997° acima. Manter intactos os recibos originais; corrigir tipagem de sobrecargas no analisador sem relaxar a tolerância e reanalisar os dados já capturados antes de repetir qualquer caso. A reanálise deve continuar cada gate posterior e não promover o caso completo até todos passarem.

Após os dois casos, ambos os Editors foram devolvidos a Edit Mode sem salvar: host PID 27188/path principal, cliente PID 9816/path `clone_2`; CLI status confirmou os dois prontos nas portas 7800/7801. Builds e network tests não foram repetidos. Capacidade, matrizes longas e soak continuam adiados.

## Correção do cosseno e reanálise completa dos dados disponíveis

O analisador agora tipa o cosseno e ambos os limites de `Math.Min/Max` como double. A tolerância continua 0,01°; nenhum vetor, critério ou dado foi alterado. A versão anterior de analisador/wrapper foi preservada em `Before-ConeAngleFix/`; o hash do analisador antigo confere com o recibo original (`554385ed…`). Driver e recorder anteriores também foram arquivados com hashes iguais aos respectivos campos do recibo.

**Controles offline:** [primeiros sete controles](../TestResults/AnalysisControls/fcf9eb8ee0a042f7ab689b2dea507b59/result.json) e [nove controles finais](../TestResults/AnalysisControls/95fd7a571b20429595957dc53c84584e/result.json) PASS. Cobrem ângulos 0°/60°/90°/120°/180°, invariância por escala, rejeição de direção zero e preservação de IDs numéricos/SDK legados. Foram executados como análise PowerShell de dados, sem Unity.

### Owner 002: geometria corrigida não encerra o caso completo

A [primeira reanálise separada](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/cone-reanalysis-f958ba34f50c4721a0cdcffff096e3a6.json) passou a geometria, mas parou FAIL na expectativa de 24 estados por orb. A investigação mostrou quatro orbs com 24 estados (último left=1, travelled=5,75) e dois com 18 (último left=7, travelled=4,25). Nos ticks seguintes à desaparição dos dois últimos, o instigador ganhou um hit e três de dano em cada evento. O dado agregado não atribui inequivocamente cada contato a um orb ou vítima, mas contradiz a premissa de que a cena estava livre de contatos. O contrato permite terminar projétil por colisão; não é correto classificar todo fim antecipado como falha de lifetime quando essa premissa não foi estabelecida.

A [reanálise final](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/cone-reanalysis-96955930b4ca401a9ff216df498b0e54.json) termina **INCOMPLETE**, com geometria/cadência/Release aprovados até o gate de voo livre, dois hits/seis de dano e os comprimentos dos seis tracks registrados. O analisador agora exige ausência de hits/dano para qualificar o lifetime exato em voo livre; em contaminação registra INCOMPLETE, sem declarar cada término legítimo ou aprovar o caso inteiro. O requisito de 24 ticks continua exigido para os casos sem contato.

O `result.json` original continua FAIL. A primeira reanálise FAIL também permanece intacta. A ferramenta nova `Reanalyse-ConeScenario.ps1` cria nomes exclusivos, fixa hashes do original e dos três JSONLs e conferiu `originalArtifactsUnchanged=true`; a reanálise se aplica ao candidato atual, mas não é nova execução de runtime. Uma primeira invocação da ferramenta parou antes de abrir a análise porque PSScriptRoot ainda estava vazio no default do parâmetro; o default de ProjectPath foi movido para o corpo da ferramenta e dos wrappers. Nenhum artefato original foi substituído.

### Preparação da próxima execução

Foi identificado um segundo defeito de instrumentação: `p.id.objectId`/`a.id.objectId` são structs SDK `PredictedObjectID`, enquanto os objetos de warm-up declaravam uint. O recorder agora faz a conversão numérica explícita, garantindo identidade sem ambiguidade e o mesmo tipo anônimo pré-aquecido; o leitor aceita também os structs legados, testados nos controles. Os campos antigos continham valores recuperáveis, não IDs nulos. Para conferir que isso não invalida a evidência Blizzard existente, foram lidos os IDs reais dos dois runs aprovados: cada trajetória tem exatamente uma área, IDs 11 e 12 respectivamente.

O preflight Cone agora considera o envelope completo de movimento/home/respawn dos dummies, deriva do collider mesmo inativo e observa margem de deslocamento/knock. O instigador precisa estar parado e alinhado com a posição do servidor. A busca cobre mais direções visíveis antes do Press. O recorder acrescenta posições, vida, dano, movimento e home dos alvos. Isso melhora o isolamento e a observabilidade; não demonstra qual mecanismo contaminou a gravação antiga.

**Estado:** owner 001 permanece INCOMPLETE pelo gap anterior; owner 002 tem reanálise INCOMPLETE pelo isolamento insuficiente do voo livre. Scripts C# revisados **NOT RUN**. Luna deve fazer os dois dry-runs e executar novamente somente esses dois casos, com os comandos do [README atualizado](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md). Nesta correção não foi iniciado Unity, Play, build ou teste de rede. Parser dos cinco scripts PowerShell, `git diff --check` e digest foram conferidos; candidato permanece `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Bind/Blizzard positivo e builds/cargas aprovados permanecem aproveitáveis. Capacidade/matrizes longas/soak seguem adiados; demais critérios de habilidades continuam pendentes.

## ConeBreath owners 001/002 após correção do analisador — 11/11/2026

Segui o README atual. `BlizzardInputDriver.cs` e `ScenarioRecorder.cs` passaram dry-run no host (`success=true`, código 0, sem diagnósticos; corpos não carregados/executados). O analisador já contém a correção de sobrecargas double; critérios e tolerância de 0,01° permaneceram iguais. Gate/build integrados, Bind 8/8 e Blizzard positivo 2/2 aprovados foram reutilizados; sem rebuild/rede. Os próprios runners confirmaram digest candidato antes/depois `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`.

Uma chamada inicial owner 001 foi preservada como **INCOMPLETE** antes de qualquer gesto: o host/client estavam em Edit Mode, e o cliente falhou `playing/owner/actor` no preflight. Recibo [3e283d37](../TestResults/AbilityScenarios/3e283d3705b64caba94b0eda7e8280f0/result.json), campos [client-preflight](../TestResults/AbilityScenarios/3e283d3705b64caba94b0eda7e8280f0/client-preflight.json). Iniciei Play nos mesmos Editors, confirmei host 001/servidor e cliente 002/conectado, mesmo ator ID 9/vida 1, e executei cada cenário uma vez em chamada própria:

| Cenário | Resultado | Evidência e medidas |
| --- | --- | --- |
| ConeBreath / owner 001 | **PASS** | [recibo](../TestResults/AbilityScenarios/c3f87c3ddc6c4fc99c0e2dcfd818e188/result.json), [server](../TestResults/AbilityScenarios/c3f87c3ddc6c4fc99c0e2dcfd818e188/server.jsonl), [client](../TestResults/AbilityScenarios/c3f87c3ddc6c4fc99c0e2dcfd818e188/client.jsonl), [input](../TestResults/AbilityScenarios/c3f87c3ddc6c4fc99c0e2dcfd818e188/input.jsonl). 651 checks; sessão/identidade estáveis; 2 pulsos, 6 identidades de orb; abertura e cadência aprovadas; Release explícito e client observou ativação/orbs. O clear-flight preflight aceitou solo visível e envelopes sem contato; janela autoritativa teve 0 hits/0 dano. 144 estados totais (6 × 24), consecutivos e com lifetime decrescendo corretamente; os seis orbs sobreviveram ao Release até expirar; distância máxima 5,75 (≤6). Gap máximo do input 90,970 ms; footer Connected, atores/pawn presentes. |
| ConeBreath / owner 002 | **PASS** | [recibo](../TestResults/AbilityScenarios/96c0f8b4bcbb42bfaf91bcd5305d1ed3/result.json), [server](../TestResults/AbilityScenarios/96c0f8b4bcbb42bfaf91bcd5305d1ed3/server.jsonl), [client](../TestResults/AbilityScenarios/96c0f8b4bcbb42bfaf91bcd5305d1ed3/client.jsonl), [input](../TestResults/AbilityScenarios/96c0f8b4bcbb42bfaf91bcd5305d1ed3/input.jsonl). 651 checks; mesmos 2 pulsos/6 orbs, geometria/cadência/Release/client observation aprovados; 0 hits/0 dano na janela livre; 144 estados de voo consecutivos, seis orbs sobreviveram ao Release e expiraram na vida de 24 ticks; distância máxima 5,75. Gap máximo 45,244 ms; footer Connected, atores/pawn presentes. |

O README usa destino em chão visível e valida clear flight contra as três direções de emissão, trajetórias de até seis unidades e envelope espacial dos dummies; não move atores nem desativa colliders. A evidência de runtime também passou o gate sem hits/dano e observou lifetime completo, então estes dados sustentam a cobertura de voo livre declarada, sem inferir contato/dano único, visuais ou reconciliação. Os recibos incluem hash do analisador corrigido e verificam fonte candidata inalterada.

Após ambas as execuções, host PID 27188 e clone PID 9816 voltaram a Edit Mode, status ready, sem salvar cenas. Nenhum build/carga foi repetido. Capacidade, matrizes longas e soak continuam adiados.

## Continuação autônoma de aceite — 11/11/2026

O usuário autorizou prosseguir sem confirmações rotineiras, inclusive executar a qualificação longa planejada se os pré-requisitos e recursos permitirem. Todos os alvos, durações, limites, critérios e piso de 768 MiB permanecem inalterados. Nenhum resultado desta seção autoriza deploy ou produção.

### Identidade e estado inicial

- Checkout: commit `6a8b760cc68ba248ea81b9b8475ee71f8b2a6e40`, árvore inicialmente limpa.
- Candidato runtime dos recibos reutilizados: digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`.
- Unity CLI `1.0.0-beta.17`; Editors `6000.6.8f1`, host PID 27188 e clone `clone_2` PID 9816; Pipeline 0.10.0-exp.1.
- Free memory medida: 1.448,4 MiB, acima do piso. Repetir a leitura antes de cada etapa longa.
- A conferência dos artefatos encontrou dois PASS de ConeBreath posteriores ao assessment capturado: owners 001/002, grupos `c3f87c3ddc6c4fc99c0e2dcfd818e188` e `96c0f8b4bcbb42bfaf91bcd5305d1ed3`, ambos com 651 checks no digest acima. Os recibos originais e o assessment anterior foram preservados.
- A primeira consulta na conta isolada não leu o descriptor do Editor nem WMI. A execução foi retomada na conta desktop licenciada pelo procedimento documentado; licença não foi alterada e nenhum processo Unity/licenciamento foi encerrado.
- A sessão descoberta estava em Play, mas o cliente havia desconectado. A tentativa incompleta `3e283d3705b64caba94b0eda7e8280f0` permanece preservada. Ambos os Editors foram parados sem salvar e iniciados de novo; host 001/servidor e cliente 002/conectado foram confirmados antes de retomar.

| Critério restante | Estado nesta continuação |
| --- | --- |
| ConeBreath: cadência, abertura, voo livre, lifetime e Release | **PASS reutilizado por papel**; contato/deduplicação seguem pendentes |
| Blizzard: cursor inválido, fora de alcance, sem chão e coberto | **NOT RUN** |
| Grenade: preview comparado a voo/impacto e cobertura | **NOT RUN** |
| Visuais das cinco armas e troca durante carga sem cast residual | **NOT RUN** |
| Vida, limpeza e reconciliação observável sem duplicação | **NOT RUN** |
| Qualificação longa | **NOT RUN**, depende de aceite funcional completo |

Os erros históricos do analisador, isolamento dos alvos, lacunas de input e desconexão permanecem registrados nos recibos anteriores; nenhum foi apagado nem contado como aprovação retroativa. Gate/build e cargas curtas anteriores só serão reutilizados para o digest e escopo originalmente cobertos.

### Probes incrementais de arma e falha de starvation preservada

Depois do reset dos Editors, a conexão inicial ficou estabelecida, mas a alocação de owner foi invertida pelo startup: host PID 27188 = owner 002/servidor; clone PID 9816 = owner 001/cliente. Os resultados abaixo são anotados por papel e endpoint efetivamente observado, não pela alocação histórica.

| Papel | Caso | Resultado observado |
| --- | --- | --- |
| Host, owner 002 | Slash | PASS: um cast, 20 dano, zero rejeições, pose concordante. Run `3652c76c1e17498780cb9406f78078b0`. |
| Cliente, owner 001 | Slash | PASS: um cast, 20 dano, zero rejeições, pose error 0,0002. Run `cfaa7cf5e84c452a888efb65608b5009`. |
| Host, owner 002 | Thrust | PASS: um cast, 18 dano, zero rejeições. Run `cdf38cdcb30141a7a2771e2cbb2727ae`. |
| Host, owner 002 | LungeThrust | PASS: um cast, 20 dano, zero rejeições. Run `bb63142f3df440bb903578f3dadcbb0e`. |
| Host, owner 002 | WeaponSpin | PASS: um cast, 22 dano, zero rejeições. Run `ea82d4533bf74a6b9900629c1c79d3d1`. |
| Host, owner 002 | ChargedSlash | PASS: 57 ticks, 20 dano, um cast. Run `a2b393647a2c4a4e9ed9ee21c1067264`. |
| Cliente, owner 001 | Thrust | PASS: um cast, 18 dano, zero rejeições. Run `e05bc62c2d514326a7c7b1c0c9833c2f`. |
| Cliente, owner 001 | LungeThrust | PASS: um cast, 20 dano, zero rejeições. Run `abdc3c8602124d4784de8b07c9506dee`. |
| Cliente, owner 001 | WeaponSpin | PASS: um cast, 22 dano, zero rejeições. Run `92e459fe215a422db39db7f3904dfd2c`. |
| Cliente, owner 001 | ChargedSlash | **FAIL preservado / classificado como input starvation do ensaio**: um cast começou, 44 ticks, zero dano; o autoritativo terminou `Cancelled`, `missingInputTicks=7`, `hasInputSample=false`. Evidência: [receipt](../TestResults/NetworkProbes/db91b210e0714c73b4f6def32be789eb.result.json), [input trace](../TestResults/NetworkProbes/db91b210e0714c73b4f6def32be789eb.input.jsonl), [recorder](../TestResults/AbilityScenarios/9c429c490de94f91adf648d99beb471b/server.jsonl). A implementação cancelou a carga após exceder o hold grace; os PASS anteriores de 66 ticks/40 dano em ambos os papéis permanecem evidência válida do caso de carga máxima. |

O runner retornou FAIL no último caso porque esperava conclusão da carga, sem classificar a trilha autoritativa de input ausente. Isso é defeito de classificação/cobertura do harness neste ensaio, não defeito de combate demonstrado. Uma repetição diagnóstica não chegou a enviar input: o cliente já estava desconectado e `NetworkProbeScope` recusou a inicialização. O recorder leu o cliente terminando em `Disconnecting`; callbacks encerraram sem persistir após a saída do Play. O evento e a tentativa incompleta permanecem registrados. A captura de tela de WeaponSpin ([PNG](../TestResults/AbilityAcceptance/weapon-spin-client.png)) documenta o Game view/HUD, mas foi obtida fora da janela Active e **não** aprova a apresentação do movimento de arma. Os Players desta cena são cápsulas sem Animator; a visão de produto prioriza volumes de combate e não requer animações nesta etapa.

O cliente desconectou após a sequência de probes. Nenhuma outra arma foi enviada depois da desconexão. Ainda faltam visualização controlada durante o frame ativo, troca de definição durante carga, casos restantes de Blizzard/Grenade e vida/reconciliação. Fonte de gameplay permanece no digest `17ca184…`; nenhum arquivo de código do runtime foi alterado nesta continuação.

### Aceite adicional: mudança durante carga e Grenade — 11/11/2026

O fixture novo `WeaponSwitchFixture.cs` foi compilado em dry-run nos dois Editors. A tentativa `d685db3def074b318d1014edb08bc809` continua preservada como **INCOMPLETE por falha de serialização do fixture**: Json.NET percorreu `Vector3.normalized` recursivamente antes de qualquer carga/input. Corrigi a coleta para registrar DTO escalar de alvo, mantive a mesma expectativa e repeti uma vez por papel. Os traces de ambos mostram Press normal, carga autoritativa e seleção Slash pedida após 18 ticks. O servidor confirmou Slash/Ready, zero dano posterior e nenhum cast residual: client trace `a6b12bab1e2e4ee98538a745d23fa5d8` (PASS no terminal, mas o fixture não gravou `result.json`, portanto recibo incompleto); host `8979e19a22cb4d7eb1dd394570324aaf` (PASS, recibo completo). Isto aprova o comportamento observado em ambos, com a ressalva de integridade do recibo cliente. SHA-256 do fixture executado: `5337965e28f28d6e86e1cb1e5db87021cccd38a84ed6532d24c9d2e6ae0e4044`.

O probe de Grenade foi executado uma vez por papel, candidato runtime ainda `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`: host PASS (`f73ef1dbf1c34774af008aaaa5a9d361`, 1 cast, 25 dano, alvo a 3,202); client PASS (`086062822d89453ea2d9c7bc73fbe13d`, 1 cast, 25 dano, alvo a 5,852). Estes probes só cobrem lançamento/impacto básico contra alvo válido; não medem preview contra trajetória/impacto nem cobertura atrás de parede. Uma invocação inicial pelo contexto isolado falhou antes de input com `EDITOR_NOT_RUNNING`; a mesma execução autorizada no contexto desktop passou. Nenhuma tentativa inválida foi contada como gameplay.

Ao final, os dois Editors foram parados sem salvar cenas; `EditorApplication.isPlaying=false` em ambos. RAM livre medida: 7.496,8 MiB (piso 768 MiB satisfeito nesta leitura). Restam NOT RUN: negativos espaciais Blizzard, contato/deduplicação Cone, equivalência visual do preview/voo e occlusion da Grenade, cobertura visual durante fase ativa para todas as cinco armas, lifecycle/cleanup/reconciliação sem duplicação e toda a qualificação longa. Como o aceite funcional obrigatório não fechou, a progressão longa prescrita não foi iniciada; nenhum limite ou duração foi alterado. O gate/builds/manifests/smoke e três cargas curtas do digest exato continuam reutilizáveis dentro do escopo original, mas não substituem os critérios Play pendentes. Prontidão permanece **INCOMPLETE**, sem deploy/merge.

### Casos espaciais negativos Blizzard — retomada 11/11/2026

O fixture [BlizzardSpatialFixture.cs](Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardSpatialFixture.cs), fora de `Assets`, passou dry-run sem diagnósticos nos dois Editors. Um Press normal por caso, sem repetir gesto: os seis casos host/client rejeitaram Placement fora de alcance, Aim sem superfície e Placement com linha de posicionamento bloqueada. Em todos: casts incrementais zero, pulsos zero, dano zero e nenhuma área do caster. Cada recibo e trace inclui a fonte `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61` e SHA do fixture executado `debb6eb0…` para as primeiras execuções; a versão final com escopo de digest corrigido tem SHA `debb6eb02e58d26fbe9cd5726e8915b34cfd4d1da5cbfa37f8a2bf99e57c0530` nos casos com recibo completo de out-of-range, e `28225a54ae50ee9590d192b33bdd00b3e34be169dfa8c3907906cefccbe96910` no occluded cliente. O cálculo independente do clone foi conferido igual ao digest do gate.

| Papel/caso | Resultado e evidência |
| --- | --- |
| Host / out-of-range | PASS, [recibo](../TestResults/BlizzardSpatial/791b8bdbf0704720af26ef06dd5a6dad/result.json): `Placement`, zero casts, um rejection, zero áreas. |
| Host / no-ground | PASS, [recibo](../TestResults/BlizzardSpatial/c42c23e8d90a47889f8eb05a9af604e6/result.json): `Aim`, zero casts, rejection incremental, zero áreas. |
| Host / occluded | PASS, [recibo](../TestResults/BlizzardSpatial/b90a34ac0b1f490faf6b9899e59eda49/result.json): `Placement`, zero casts incrementais, zero áreas. |
| Client / out-of-range | PASS, [recibo](../TestResults/BlizzardSpatial/bbfb61a9578b47d7985824a5aeb1dddb/result.json): `Placement`, zero casts incrementais, zero áreas. |
| Client / no-ground | PASS, [recibo](../TestResults/BlizzardSpatial/3d876bf5352f4f0584153af7fcd980ad/result.json): `Aim`, zero casts incrementais, zero áreas. |
| Client / occluded | PASS, [recibo](../TestResults/BlizzardSpatial/302b219fcc56409cbb3955066d57bb48/result.json): `Placement`, zero delta de casts, zero áreas. |

Tentativas incompletas/defeituosas não foram descartadas: host occluded pré-input `65488b3d…` não achou cursor visível após adicionar a parede; geometria foi ajustada e dry-run repetido. Client occluded `7027141d…` revelou que a parede local do cliente não existia na simulação autoritativa (servidor aceitou o cast e depois cancelou canal sem pulsos). Isso foi classificado como defeito da fixture distribuída, não falha de Placement. O companion [BlizzardOcclusionServerFixture.cs](Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardOcclusionServerFixture.cs) instalou a mesma parede em runtime no host e o cliente, e o caso subsequente passou. Também foram preservadas corridas client sem recibo por tentativa de hash em diretório relativo de clone; a versão final calcula o digest a partir da raiz original e grava recibo mesmo se a limpeza do probe falhar. Todas as alterações são documentação/fixtures; fonte de gameplay e candidatos anteriores permanecem intactos.

Atualização: os seis negativos espaciais Blizzard foram aprovados. Ainda pendem contato/deduplicação Cone, comparação preview/voo/impacto e cobertura Grenade, evidência visual consolidada, lifecycle/reconciliação e a qualificação longa. A continuação permanece em andamento; Editors precisam ser limpos/retornados a Edit Mode ao concluir.

### ConeBreath contato/deduplicação, Grenade preview/voo/cobertura e troca de carga — 11/11/2026

Dois probes ConeBreath normais, um por papel, terminaram PASS no digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`: host `3f88b240189247bc8646b14764eb21e8`, client `92ec17d1687645a9a07a366bb5ca9052`. Cada ativação atingiu o mesmo alvo em dois pulsos e produziu 6 de dano total. A inspeção dos registros autoritativos `CombatTraceHub` por ativação/pulso/emissão encontrou, nos dois papéis, uma única entrada de contato e uma única entrada de efeito de 3 dano para o alvo e a emissão central em cada pulso: [resumo host](../TestResults/AbilityAcceptance/summarize-cone-trace.cs), [resumo client](../TestResults/AbilityAcceptance/summarize-cone-trace-client.cs). As outras emissões não atingiram esse alvo. Isso aprova o escopo observado de contato/deduplicação deste arranjo; não afirma que cada uma das três emissões acerta o mesmo alvo.

O novo [GrenadeCoverFixture.cs](Evidence/AbilityAcceptanceFixtures-2026-11-11/GrenadeCoverFixture.cs), o recorder autoritativo de cobertura e companion host passaram dry-run sem diagnósticos nos peers aplicáveis. O host passou em `ac58ef1db10a4a7d96d388d2cee81a5f`: 35 pontos de preview, 51 amostras de voo, desvio máximo reportado 0,0000, um contato de alvo bloqueado no trace server, zero dano, imagem pré-disparo [grenade-preview-host.png](../TestResults/AbilityAcceptance/grenade-preview-host.png). O client teve uma primeira execução **FAIL do analisador** `6ab858ff88914857b5eb64f74e72c490`: trajetória/preview concordantes e dano zero, mas o clone não recebeu o registro autoritativo no trace local. A consulta imediata do host confirmou naquele ensaio a entrada de alvo com falha Placement, mas o recibo original permanece FAIL. Corrigi a fixture para gravar trace no host e correlacioná-lo pelo mesmo group/activation; o rerun client passou em `8fea2169d04744ef936643c7cb45d336`: 35 pontos de preview, 66 amostras, desvio 0,0007 (raio 0,2), zero dano, uma entrada de contato bloqueado, zero efeitos e nenhuma granada remanescente. Evidências: [recibo client](../TestResults/GrenadeCover/8fea2169d04744ef936643c7cb45d336/result.json), [trace host](../TestResults/GrenadeCover/8fea2169d04744ef936643c7cb45d336/server-trace.jsonl), [resultado do recorder](../TestResults/GrenadeCover/8fea2169d04744ef936643c7cb45d336/server-result.json), [imagem client](../TestResults/AbilityAcceptance/grenade-preview-client.png). Source digest confere com o candidato; SHA do fixture executado `1f04838dc6d013a67e3a00e8f59b499b1e3c3f66ccb0545b1bf53f835d8bb6f2`.

A troca durante ChargedSlash agora possui recibos completos em ambos os papéis. Host `8979e19a22cb4d7eb1dd394570324aaf` e client `76e4e58286ec4088a4b993d150319c4f` passaram: após seleção durante carga autoritativa, Slash/Ready confirmado, zero dano residual e nenhuma ativação extra. A correção de digest para o clone evita a perda anterior do recibo client. Fixture SHA executado `e9acdf1e367534fb580194ff2c2a28c47a23e233362d06eb2ed86dceb7babdba`; candidato `17ca184…`.

O conjunto de capturas Play já existente documenta fase ativa de Slash, ChargedSlash, Thrust, LungeThrust e WeaponSpin em host e client; as capturas examinadas mostram os volumes/visuais de combate do projeto. Nenhum Animator existe nos players desta cena e a visão do produto não exige animação de personagem nesta etapa. Acrescentam-se agora previews visíveis de Grenade, cada um antes do Press. Esses arquivos sustentam a apresentação visual coberta; não alteram critérios de gameplay.

Restam lifecycle após morte/respawn e reconciliação observável sem duplicações. Todos os testes acima são probes funcionais direcionados, não builds novos nem qualificação de rede/capacidade. Os eventos anteriores de analisador/fixture continuam preservados e não são contados como gameplay failures quando a evidência autoritativa corrigida passa.

### Lifecycle após morte/respawn, limpeza de área e reconciliação — 11/11/2026

As fixtures `BlizzardDeathOwnerFixture.cs` e `BlizzardDeathServerFixture.cs` passaram dry-run. Cada papel emitiu uma única ativação SustainedBlizzard, esperou uma área autoritativa, aplicou uma morte letal explícita dentro de `onAfterPhysicsPass`, acompanhou a remoção da identidade da área e aguardou respawn/confirmação do snapshot do dono. Recibos PASS: [host / owner 001](../TestResults/BlizzardDeath/0445923b506540e6bc98a66258f2487c/host-result.json), [cliente / owner 002](../TestResults/BlizzardDeath/eec9dc124c9545fcb97fc7b932e4e59a/client-result.json), [resultado autoritativo host](../TestResults/BlizzardDeath/0445923b506540e6bc98a66258f2487c/server-result.json) e [cliente](../TestResults/BlizzardDeath/eec9dc124c9545fcb97fc7b932e4e59a/server-result.json).

| Papel | Ativação e morte | Limpeza/reconciliação | Resultado |
| --- | --- | --- | --- |
| Host / owner 001 | pedido tick 113921; uma ativação no tick 113923, área id 26; morte aplicada no tick 113922 | área removida no tick 113923; respawn tick 114042, vida 2; snapshot local e autoritativo concordaram em Ready/100 HP, nenhuma área antiga, `castsDelta=1`, `damageDelta=0` | **PASS** |
| Cliente / owner 002 | pedido tick 115671; uma ativação no tick 115674, área id 27; morte aplicada no tick 115676 | área removida no tick 115677; respawn tick 115796, vida 2; snapshot local e autoritativo concordaram em Ready/100 HP, nenhuma área antiga, `castsDelta=1`, `damageDelta=0` | **PASS** |

Este escopo confirma remoção da área persistente de dono morto, correção observável após respawn e ausência de duplicação do cast/dano nestes cenários. O voo livre anterior demonstra expiração de orbs após Release; Grenade coberta terminou sem projétil remanescente. A morte foi induzida explicitamente pela fixture, não por uma arma, e a prova não generaliza a limpeza para toda combinação possível de projétil/vida.

### Checklist funcional fechada e início da qualificação longa

Na fonte `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`, os grupos funcionais do handoff ativo estão cobertos por resultados PASS nos dois papéis: Bind interações 8/8; SustainedBlizzard móvel/Release 2/2, restrições negativas 6/6 e limpeza/reconciliação 2/2; ConeBreath voo/cadência/Release 2/2 e contato/deduplicação 2/2; Grenade preview/voo/cobertura em host e cliente; visual ativo das cinco armas nos dois papéis e cancelamento ao trocar durante ChargedSlash 2/2. A evidência por caso consta nas seções imediatamente anteriores. O escopo qualificado é o laboratório local declarado; isso não qualifica outro PC físico, interação manual em build comum ou serviço público.

Preflight em 11/11: digest recalculado igual ao gate; quatro manifests/builds do RunId integrado `e77397fd3bdf4b6d99c48a2aec659f8d` correspondem ao digest; smoke client/server presentes; `Assert-VerificationPeers` aprovado; 2.258 checks em 11 suites, inspeção de release e smoke continuam PASS reutilizados. As três cargas curtas do mesmo digest também continuam PASS (78/78 mixed sem trace, 75/75 mixed com trace, comparação 1,681% abaixo do limite de 5%, e 525/525 burst impaired). Ambos os Editors foram retornados a Edit Mode sem salvar cenas. RAM livre na verificação imediatamente anterior: 6.928,1 MiB (piso requerido 768 MiB).

A qualificação longa segue sem alterar `qualification-profile.json`, pelo runner `Scripts/CI/Invoke-CapacityQualification.ps1`, na ordem prescrita: progressão 2/8/16/30 clientes, quatro perfis (burst/mixed × baseline/impaired), três repetições de 600 s por perfil e soak mixed-baseline de 7.200 s. Resultados e eventuais paradas serão acrescentados conforme o ledger avançar. Esta etapa não autoriza aprovação de produção ou deploy.
#### Tentativa longa 1 — parada por RAM e retomada após recuperação de recursos

Ledger preservado: [tentativa 1](../TestResults/CapacityQualification/a271025f3bac472c8a8d6219a6c6de0f/ledger.json), digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`, SHA do perfil `6d32ce8e885a21c746138deb552bd53223ea780d62d565fa60ade330e510a198`. Progressão 2/8/16: **PASS** (519/519, 2.093/2.093, 4.174/4.174 identidades). O estágio `progression-30` chegou a 30 jogadores e rejeitou o 31º; antes do fim dos 120 s, o guard mediu RAM física abaixo de 768 MiB e encerrou os peers limpos. Seu `result.json` está **INCOMPLETE** por recurso. O ledger externo registra `FAIL` porque o wrapper não diferencia condição de recurso no campo da etapa; isso não é um FAIL de gameplay. Matriz e soak não foram iniciados nesta tentativa.

Para retomar sem enfraquecer o perfil, os dois Editors foram fechados sem salvar cenas e sem processos CapsuleLab restantes. Unity CLI reportou que a janela de importação tirou o canal de encerramento gracioso; o fallback documentado encerrou ambos. RAM livre após fechar: 10.892,7 MiB. A segunda tentativa é um ledger independente e repetirá a sequência prescrita integral, começando de novo em 2/8/16/30, com o mesmo digest, configuração, alvos, durações, guard e arquivo de perfil. A tentativa 1 permanece intacta.
### Qualificação longa: tentativas preservadas e limite de capacidade — 11/11/2026

O perfil fixo SHA-256 `6d32ce8e885a21c746138deb552bd53223ea780d62d565fa60ade330e510a198` e a fonte `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61` foram mantidos em todas as tentativas. Nenhum alvo, duração, threshold, orçamento, coorte ou piso de 768 MiB foi alterado.

| Execução | Resultado | Evidência |
| --- | --- | --- |
| Runner integral 1, `a271025f3bac472c8a8d6219a6c6de0f` | Progressão 2/8/16 **PASS** (519/519, 2.093/2.093, 4.174/4.174). Progressão 30 alcançou 30, negou client31, mas interrompeu durante a medida por RAM física abaixo de 768 MiB; `result.json` do load = **INCOMPLETE**. A camada do wrapper gravou `FAIL` porque não especializa esse recurso. Nenhuma matriz/soak começou. | [ledger](../TestResults/CapacityQualification/a271025f3bac472c8a8d6219a6c6de0f/ledger.json), [resultado 30](../TestResults/CapacityQualification/a271025f3bac472c8a8d6219a6c6de0f/progression-30/result.json) |
| Runner integral 2, `8ffa3b14b5d249c6a0194525b5edd1d3` | Progressão 2/8/16 **PASS** (527/527, 2.076/2.076, 4.150/4.150). Na primeira progressão 30, client31 foi corretamente desconectado; uma asserção interrompeu o run por `Client ownership/population mismatch client17`. A captura final do client17 foi sobrescrita enquanto os peers eram limpos, então essa tentativa não permite distinguir amostra transitória de perda real de roster. Não se conta como PASS nem se atribui a gameplay/analisador. | [ledger](../TestResults/CapacityQualification/8ffa3b14b5d249c6a0194525b5edd1d3/ledger.json), [resultado 30](../TestResults/CapacityQualification/8ffa3b14b5d249c6a0194525b5edd1d3/progression-30/result.json), [eventos](../TestResults/CapacityQualification/8ffa3b14b5d249c6a0194525b5edd1d3/progression-30/events.json) |
| Rerun diagnóstico exato 30 / burst / baseline / 120 s | Fez a negação do 31º client e completou a janela, mas **FAIL de qualificação**: `7.111/7.198` ações legais aceitas (87 sem recibo do sanitizador; zero rejeições autoritativas), aceitação 98,791%. 30 clientes ficaram conectados em 113 amostras de roster do client17 dentro da janela medida; portanto a asserção anterior de roster não foi reproduzida. RAM mínima 3.028,5 MiB (**PASS**, piso 768); server mean 60,007 Hz (**PASS**, mínimo 58,5); forward p99 9,310 ms (**PASS**, máximo <16,667); p95 emissão/aceitação 129,456 ms (**PASS**, teto baseline 200); CPU média da máquina calculada do timeseries = 98,834% (**FAIL**, máximo 85%). Essa violação, junto da perda de ações, impede avançar a sequência fixa. O `metrics.json` consolidado não foi escrito porque o runner abortou ao descobrir a primeira discrepância cliente/server após o cleanup; esses dois valores foram calculados diretamente dos 1.178 registros preservados de `timeseries.csv` e do `server.performance.json`. | [resultado](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/result.json), [confiabilidade](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/action-reliability.json), [ações ausentes](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/unaccepted-requests.csv), [séries](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/timeseries.csv), [captura de roster independente](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7.json), [performance](../TestResults/CapacityQualification/Diagnostic-30-a8442b7500204e6680d11ec4fe381ec7/server.performance.json) |

A primeira fixture externa de observação (`Diagnostic-30-7e3a018412044a1cafe9885197eedf53`) abriu os JSON de status concorrendo com `File.WriteAllText` exclusivo do Player e causou um `.error.txt` de sharing violation. Isso é falha da fixture/observer, não do jogo. O arquivo de observação foi corrigido para ler depois de mudança de timestamp e espera de fechamento; o rerun acima não tem `.error.txt` e o observador ficou fora de Assets e do digest. A primeira tentativa de iniciar esse diagnóstico sob PowerShell sem `ExecutionPolicy Bypass` também foi preservada como erro de invocação antes de iniciar Player; o script seguinte usou a política local documentada sem alterar configurações do usuário.

**Decisão de sequência:** os long-runner ledgers e os artefatos de cada tentativa permanecem preservados. A tentativa 1 provou que manter dois Editors abertos viola o piso RAM no estágio 30; fechá-los sem salvar recuperou memória e os seguintes passaram o piso. A tentativa 2 encontrou perda de entrega e CPU acima do orçamento no alvo fixo de 30. Conforme [BuildAndValidation](BuildAndValidation.md), uma falha/incompletude interrompe a progressão dependente. Por isso as 12 repetições da matriz 30-clientes (burst/mixed × baseline/impaired × 3) e o soak mixed-baseline de 7.200 s são **NOT RUN**; nenhum desses requisitos foi abreviado. Com 30 players já utilizando 98,834% de CPU no único PC e 87 comandos legais sem aceitação, seus recursos/thresholds não são viáveis aqui. Não há um segundo PC disponível nesta sessão. A qualificação de capacidade e a prontidão global permanecem **INCOMPLETE**; não declarei produção pronta nem fiz deploy/merge.

Os peers CapsuleLab e observers terminaram, sem callbacks Play persistentes. Reabrirei os dois projetos no final em Edit Mode; cenas de teste não foram salvas.