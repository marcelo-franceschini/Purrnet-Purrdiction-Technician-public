# Retomada para Luna: aceite das habilidades e relatório

**Registro histórico; síntese vigente em 2026-11-13:** o [estado da validação](ValidationStatus.md) registra aceite funcional concluído no relato posterior e capacidade INCOMPLETE, com 87 ações ausentes e CPU acima do orçamento. Matriz/soak NOT RUN. O [estado da migração](AIWorkflow/MigrationStatus.md) registra publicação do checkpoint de evidência e a aprovação dos dois commits/push; não autoriza repetir esta campanha, alterar conta/licença ou ampliar a configuração do ambiente.

Os rótulos “mais recente”, “atual” e “próxima” abaixo pertencem à campanha histórica. O relatório acumulado preserva seus resultados posteriores; não repetir casos concluídos por seguir uma instrução intermediária. A [retomada vigente](ValidationStatus.md) começa pela preservação de evidência/migração e propõe diagnóstico offline antes de nova carga.

Pedido da campanha histórica: publicar o checkpoint GitHub com o modelo atual; usuário trocará para Luna para concluir autonomamente o aceite funcional, corrigir/revalidar e depois executar a qualificação longa planejada se o ambiente permitir. Esta publicação não representa aprovação visual, de rede ou de produção. A autorização mais recente está na seção seguinte; suspensões de testes longos no histórico foram superadas por ela.

## Autorização histórica da campanha Luna

**Instrução mais recente do usuário:** terminar apenas commit/push agora e deixar a execução restante para Luna. Depois de concluir e aprovar o aceite funcional, **Luna está autorizada a executar os testes longos já planejados, se o ambiente permitir**, sem pedir nova confirmação. Esta autorização substitui a suspensão de capacidade/matrizes longas/soak mencionada no histórico abaixo. Respeitar o [plano de prontidão](ProductionReadinessPlan.md), o [guia de builds/validação](BuildAndValidation.md), recursos disponíveis, piso de RAM de 768 MiB e os mesmos budgets/metas. Não reduzir população, duração, tolerâncias ou coorte para declarar aprovação. Se um requisito de recursos/ambiente impedir uma etapa, registrar NOT RUN/INCOMPLETE e a condição concreta, continuar apenas etapas independentes viáveis e relatar a limitação. Não há autorização para deploy, merge automático ou publicação de serviço público.

O usuário pediu concluir o aceite funcional restante sem confirmações rotineiras ou devoluções intermediárias, para deixar a sessão trabalhar enquanto ele descansa. **Esta instrução substitui as ordens anteriores de encerrar/devolver a tarefa imediatamente após uma falha.** Preservar a tentativa, diagnosticar, corrigir fixture/harness/gameplay dentro das especificações existentes, revalidar o comportamento afetado e continuar os casos independentes. Mudanças de fonte exigem digest e builds/validações correspondentes antes de reutilizar recibos; nenhuma expectativa pode ser afrouxada para obter PASS.

Completar nos dois papéis: negativos espaciais de Blizzard; contato/deduplicação e critérios restantes ConeBreath; Grenade preview/voo/impacto/cobertura; apresentação das cinco armas e cancelamento ao trocar durante carga; vida/limpeza e reconciliação observável sem duplicações. Reutilizar os grupos já aprovados. O foco inicial é a dupla Cone preparada abaixo, mas a sessão não deve terminar só por concluir essa dupla. Preparar os próximos procedimentos/fixtures necessários para a checklist inteira.

Continuar até aprovar todos os critérios funcionais obrigatórios ou encontrar bloqueio externo real que impeça qualquer avanço útil. Com funcionalidade aprovada e fonte/builds correspondentes, avançar à qualificação longa autorizada acima quando viável. Manter o relatório durante a execução e apresentar um relato consolidado final, separando PASS/FAIL/INCOMPLETE/NOT RUN. Encerrar com callbacks/fixtures limpos e Editors em Edit Mode, sem salvar cenas de ensaio. A presente publicação no GitHub é um checkpoint de revisão, não uma aprovação de produção nem autorização de deploy.

## Próxima Luna: ConeBreath após correção do analisador e fixture

O defeito de overload do cosseno foi corrigido com `double`, sem mudar tolerância. **9 controles offline PASS**. A reanálise do owner 002 já foi feita e preservada em [cone-reanalysis-96955930](../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/cone-reanalysis-96955930b4ca401a9ff216df498b0e54.json): **INCOMPLETE**, não aprovação geral. Geometria/cadência/Release passaram até o gate de voo livre; quatro orbs têm 24 estados, dois têm 18 e houve dois hits/seis de dano na janela. Uma colisão pode terminar um orb; a premissa de trajetória livre não ficou demonstrada. O FAIL original e a primeira reanálise FAIL continuam preservados.

O owner 001 continua INCOMPLETE pelo gap de 248,275 ms antes de pulsos. Preparados, sem executar Unity, preflight que exclui envelopes de movimento/respawn dos dummies, instigador parado, IDs numéricos que correspondem ao warm-up e registros dos alvos. Fonte do jogo permanece `17ca184…`; nada mudou em gameplay ou budgets.

**Luna:** dry-run do driver e recorder, depois `Invoke-BlizzardScenario.ps1 -Owner 001 -Scenario ConeBreath` e Owner 002, uma chamada por vez, pelo [README atual](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md). Não repetir a reanálise já concluída ou grupos aprovados. Se o corredor não estiver livre, preparar a posição inicial antes de Press; não remover alvos/colisores. Preservar falhas e diagnóstico de gaps/contatos; aprovar apenas o escopo integralmente coberto. Bind/Blizzard positivo/builds/cargas seguem reutilizáveis. Capacidade/matrizes longas/soak continuam adiados.

## Histórico: preparação anterior de ConeBreath

**Bind: interações 8/8 PASS**, com prazo/reaplicação/respawn anteriores aprovados. **Blizzard positivo: 2/2 PASS** para cursor válido móvel, velocidade e Release. Conferidos os recibos `a181cb40`, `afd6da2e` e `673f35b5`, todos PASS no digest atual `17ca184…`. Também conferida a amostra de saída do canal: nos dois Blizzard, input presente, channelHeld falso e missing zero. O cliente teve lacunas durante o canal; não chamar sua entrada de contínua. Não repetir esses grupos aprovados.

Preparados dois casos **NOT RUN** para ConeBreath em voo livre. Luna faz dry-run do driver de canal (`BlizzardInputDriver.cs`) e `ScenarioRecorder.cs`; depois executa `Invoke-BlizzardScenario.ps1 -Owner 001 -Scenario ConeBreath` e Owner 002, uma chamada por vez, pelo caminho completo do [README atual](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md). O wrapper confere emissões, ângulos, cadência, lifetime/percurso e Release com identidades por pulso. Warm-up e preflight de voo livre antecedem o único gesto. Acompanhar até footer/recibo final; preservar FAIL/INCOMPLETE e parar a sequência afetada para correção, sem retry automático.

Escopo remanescente depois desses dois casos: contato/deduplicação de ConeBreath, negativos espaciais de Blizzard, Grenade preview/voo/impacto/cobertura, apresentação das cinco armas/troca durante carga, vida/limpeza e reconciliação observável. Os recibos determinísticos anteriores continuam evidência de suas próprias regras; não substituem os critérios Play ainda sem cobertura. Gate/build/cargas não precisam ser repetidos com fonte igual. Capacidade, matrizes longas e soak continuam adiados; o modelo de implementação prepara, Luna executa/acompanha.

## Histórico: três casos restantes da rodada anterior

Estado conferido: **sete casos Bind PASS** no candidato `17ca184…`; movement / owner 002 e os dois Blizzard continuam INCOMPLETE. Preservar os sete PASS e todos os recibos incompletos. A análise das duas entradas de cliente encontrou gaps de 1,651 s e 1,688 s; o caso Blizzard host perdeu os atores antes do cast. Não foi demonstrada uma causa única nem uma falha funcional nova.

**Correção/preparação atual, NOT RUN:** warm-up de capturas neutras; handshake fresco antes de aplicar Bind; margem por tick local e observado do servidor; pulso de movimento por tempo real; interrupção explícita se o input perder a continuidade de 100 ms. A coleta mostra input realmente simulado, missingInputTicks/channelHeld/comandos e contexto de sessão; serialização de objetos e do trace é aquecida antes do gesto, com I/O em buffers. Blizzard reconfere a sessão após carregar os recorders. Fonte do jogo, prazos e budgets de gameplay permanecem iguais. Scripts anteriores arquivados em `Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Before-InputTimingCorrections/`.

1. No contexto Windows autorizado, repetir os quatro evals em dry-run. Conferir os dois peers conectados e flags limpas.
2. `Invoke-BindFixture.ps1 -Owner 002 -Plan expiry -Interaction movement` no diretório de fixtures: um único gesto, prova de consumo durante Bind, nenhum jump/dash nem deslocamento. Ver o [README atual](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md) para o comando completo.
3. `Invoke-BlizzardScenario.ps1 -Owner 001` e depois `-Owner 002`, uma chamada por vez, acompanhando cada sessão até o footer. Os casos Blizzard continuam independentes da coleta Bind depois de cleanup/preflight.
4. Se ocorrer gap, perda de ator ou cancelamento antes de Release, preservar os novos diagnósticos; examinar input efetivo e estado da conexão. Voltar para correção se exigir mudança de código, sem afrouxar a expectativa ou reenviar gestos automaticamente.

O modelo de implementação fez somente leitura de evidência, preparação e validação estática. **Nenhum Unity Play, build ou teste novo foi executado por ele.** Não repetir os sete PASS ou gate/cargas com fonte igual. Capacidade/matrizes longas/soak continuam adiados; os demais critérios de aceite de habilidades permanecem no backlog específico, sem aprovação implícita por esta rodada.

## Correção mais recente: volume de replay no recorder

A tentativa [253d1ef0](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/result.json) permanece INCOMPLETE. Conferência dos dados: 8.109/8.192 linhas do cliente eram replay; só 83 eram avanço normal, e o maior tick confirmado (5973) ainda era anterior à aplicação (5988). O servidor observou entrada consumida e movimento bloqueado, mas isso não substitui a confirmação do cliente.

**Correção preparada, ainda não executada:** o servidor mantém coleta integral dos ticks normais. O cliente coleta mudanças do snapshot confirmado, fora do replay, com deduplicação por tick/estado e contadores de replay no footer. `ScenarioRecorder.cs` recebeu a mesma prevenção; limites não foram aumentados, e os runners continuam exigindo confirmação de aplicação/vida/expiração. A fonte exata que sofreu overflow está preservada em `BindFixture-replay-overflow.cs`, SHA-256 `b7c9e436eebde286d58eec27ea140994cc3f0a8552d914de8022fcbf4400d0a6`.

**Próxima Luna:** usar o contexto Windows autorizado que enxerga ambos os Pipelines; recompilar os quatro evals em dry-run e repetir Bind movement / owner 001. Examinar novo footer do cliente, amostras `verified-snapshot`, confirmação do prazo e sequência de ticks do servidor. Se PASS, continuar os sete casos Bind. Os dois casos Blizzard são independentes: após cleanup/preflight, podem rodar mesmo se Bind parar INCOMPLETE por coleta. Falha funcional interrompe a sequência afetada e precisa voltar para correção. Não repetir gate/build/cargas com fonte igual. Seguir os comandos e limites do [README atualizado](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md).

O modelo de implementação não iniciou Unity Play ou testes nesta correção. A fonte do candidato permanece `17ca184…`; os resultados antigos não são convertidos em PASS pela mudança de instrumentação. Capacidade, matrizes longas e soak continuam adiados.

## Preparação mais recente: Luna executa e acompanha

O usuário reiterou que **Luna deve executar/acompanhar os testes**, enquanto o modelo de implementação prepara e corrige código. Confirmou também que capacidade, matriz longa e soak permanecem adiados até concluir funcionalidade. O objetivo atual é prontidão funcional da base existente de habilidades/movimento; não equivale a lançar o RPG completo ou liberar serviço público.

Há uma [rodada concreta preparada](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md): oito casos Bind com entrada real (`movement`, `melee`, `lunge`, `spell`, vítimas 001/002) e dois casos Blizzard móvel/Release (donos 001/002). Os novos drivers e a coleta ampliada estão **NOT RUN**; somente o parser PowerShell e a revisão estática foram conferidos nesta preparação. Luna deve começar pelos quatro evals em dry-run indicados no README, conferir ambos os endpoints/donos e executar os casos uma chamada por vez. Acompanhar cada sessão/recibo até seu término; preservar FAIL/INCOMPLETE e devolver falhas que exijam alteração de código ao modelo de implementação.

Fonte do jogo permanece `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`, com gate/build/cargas anteriores reaproveitáveis. O fixture antigo validado foi preservado por SHA-256 em `BindFixture-v1.cs`; cada execução nova identifica seus próprios scripts externos. Não repetir builds/cargas com fonte igual. Os casos novos não aprovam automaticamente os outros critérios da checklist. Não repetir uma lista genérica sem usar os drivers preparados.

## Próxima sessão: somente aceite Play pendente

**Atualização posterior ao INCOMPLETE da fixture Bind:** foi preparada e executada uma [fixture externa documentada](Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md), aplicada no `onAfterPhysicsPass` do servidor. **Seis casos PASS:** prazo exato de 120 ticks, reaplicação sem somar durações e morte/respawn sem herdar Bind, para vítimas host e cliente, com confirmação por snapshots do cliente. Recibos na última seção do [relatório](TestRun-AbilityCorrections-2026-11-10.md). Candidato permanece `17ca184…`; nenhuma fonte do jogo foi alterada. A injeção é explicitamente identificada, não testa entrega por ataque. **Bind ainda exige W/Space/Ctrl/lunge e ataque/magia sob efeito ativo**; os demais grupos continuam pendentes. Ambos os Editors foram devolvidos a Edit Mode sem salvar cenas.

**Estado atual conferido após o relato de Luna:** gate integrado [e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json) PASS, quatro manifests `completed` no mesmo RunId, digest atual `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. As três cargas curtas e a comparação já passaram: [mixed sem trace](../TestResults/CombatLoad/Luna-20261111-mixed-no-trace-01/result.json), [mixed com trace](../TestResults/CombatLoad/Luna-20261111-mixed-input-trace-02/result.json), [comparação](../TestResults/CombatLoad/Luna-20261111-mixed-input-trace-02/observer-comparison.json), [burst](../TestResults/CombatLoad/Luna-20261111-burst-impaired-trace-03/result.json). Coortes aceitas 78/78, 75/75 e 525/525; overhead médio 1,681%, abaixo de 5%. Esta conferência de artefatos não é uma nova execução de runtime.

**Esta seção rege a próxima sessão.** As ordens de repetir gate/cargas, os digests e os estados de Editor anteriores abaixo são históricos. Não repetir UI/seleção, casts básicos, gate ou cargas já aprovados com fonte igual. Conferir o estado real dos Editors antes de abrir os dois endpoints para Play. Capacidade, matriz longa e soak continuam adiados.

Preparar as fixtures faltantes antes de repetir probes genéricos. Executar os critérios ainda sem evidência nos dois papéis, host e cliente; acrescentar uma linha por critério/papel ao relatório, com tick, identidade e evidência pertinente:

| Grupo pendente | Próximo caso concreto |
| --- | --- |
| Bind: interações restantes | Usar a fixture autoritativa documentada, já validada para os dois jogadores. Falta exercitar W/Space/Ctrl/lunge bloqueados e ataque/magia permitidos sob Bind ativo, com prova de entrada capturada/consumida. Prazo, reaplicação e limpeza no respawn já passaram; não repeti-los isoladamente. O plano expiry aplica após 90 ticks de preparação e dura 120 ticks de movimento; coordenar o driver de entrada com essa janela e registrar sua identidade. |
| SustainedBlizzard móvel | Usar trajetória de cursor controlada, medir posição por tick e teto 3 unidades/s; cursor parado e limites de alcance/solo/cobertura; Release encerra a área. O probe de aim fixo não cobre esse grupo. |
| Vida e reconciliação | Rastrear identidades de área/projétil e vida; produzir correção observável da previsão, registrar antes/depois e conferir ausência de duplicação/dano repetido ou herança pela nova vida. Preservar a distinção entre Release do canal e vida dos orbs já emitidos. |
| ConeBreath e Grenade | Completar emissões/ângulo/intervalos e limites dos orbs, Release e identidades; comparar preview/voo/impacto da granada e explosão junto à cobertura com vítima ocluída. Rejeição Placement não demonstra explosão ocluída. |
| Armas e carga | Inspecionar a trajetória das cinco armas ao longo do movimento e trocar seleção durante a carga, sem cast residual; reutilizar evidência básica/de parede já aprovada. Captura isolada fora do ataque não aprova movimento visual. |

Os valores e expectativas detalhados permanecem na seção 2. Captura de 50 ms não demonstra todos os eventos por tick; complementar com evidência autoritativa adequada. Se faltar uma capacidade da fixture, identificar precisamente essa capacidade e prepará-la; não encerrar todos os outros casos apenas porque um ainda está NOT RUN. Falha funcional exige preservar a tentativa e parar a sequência afetada para correção dirigida. Não reduzir expectativas nem declarar o aceite completo sem cobertura.

Se a preparação exigir mudança de fonte, registrar o novo digest e revalidar conforme o escopo alterado; não apresentar os recibos atuais como aprovação de uma fonte posterior. Nenhum build ou teste novo foi executado nesta revisão documental.

## Histórico: ordem de encerramento revisada

**Gate integrado concluído: PASS.** RunId `40c782034fca4b989178a5369d95fa01`, recibo final em `2026-11-10T23:38:46Z` (20:38 em São Paulo), `phase: completed`, `scope: regression-build-smoke`, saída 0. [Recibo](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.json) e [log](../TestResults/Verification/40c782034fca4b989178a5369d95fa01.editor.log). Passaram 2.258 checks, quatro builds/manifests schema 2, inspeção release e smoke dedicado com dois clientes. O runner terminou; os PIDs de início são históricos. A próxima Luna deve executar as três medições curtas das etapas 4–5 do guia, uma por vez; não repetir o gate com fonte igual.

Fonte da execução: `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`, mesma fonte do ChecksOnly [d6d3356a](../TestResults/Verification/d6d3356a1bb444baa2b172db9fb2dbdb.json), **2.258 checks / 11 suites / zero falhas**. Os quatro manifests em `Build/V0.2.0.7/{smoke,release}/{client,server}` estão `completed` e têm essa fonte e o RunId integrado. Os resumos de versões anteriores abaixo são históricos. Conferir fonte/manifests antes das cargas; mudanças relevantes exigem novos builds.

A revisão de sequência após o último relato mostrou uma barreira documental excessiva: o runner integrado não depende de um recibo de aprovação visual. **Build/smoke integrado e medições curtas podem avançar enquanto o aceite específico continua INCOMPLETE.** Esta seção substitui as instruções antigas que condicionavam toda execução integrada à conclusão dos critérios Play. Os critérios e as expectativas de cada teste permanecem exigidos para encerrar o ciclo; a mudança é na ordem de coleta de evidência.

1. Gate integrado executado e aprovado acima. Preservar essa evidência e os players; não repetir sem mudança de fonte ou outro motivo concreto.
2. Somente com esse gate aprovado e players correspondentes, executar o par sem/com InputTrace, comparação e burst impaired curtos já descritos. Não iniciar cargas após falha do gate de builds ou da comparação.
3. Fechar os cenários Play restantes com fixtures adequadas e evidência visual/autoritativa. Build/smoke PASS não aprova esses cenários e não altera o parecer INCOMPLETE deles.

O trabalho de fixture ainda necessário é concreto: Bind deve ser aplicado por combate ou dentro da simulação autoritativa, pois escrita externa do estado previsto foi reconciliada; SustainedBlizzard precisa de entrada que mova o cursor, não do probe genérico de aim fixo; morte/respawn/reconciliação precisam de eventos observáveis com identidade de área/projétil. Preparar esses casos em vez de repetir casts genéricos que já passaram. Capturas de um frame não encerram os critérios temporais.

Grenade básica já recebeu confirmações independentes com trace; não é necessário repetir novamente só por haver um FAIL histórico. Continuam pendentes comparação preview/voo/impacto e explosão junto à cobertura. Uma rejeição Placement é evidência de colocação recusada, não de uma explosão ocluída.

## Fonte e ponto de partida

- Projeto: `C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician`.
- Cliente ParrelSync da última execução: `C:\Users\PC\Documents\GamesFolder\Purrnet-Purrdiction-Technician_clone_2`. `clone_0` é legado; não usar como endpoint deste candidato.
- Unity **6000.6.8f1**, protocolo **12**, conteúdo `ability-examples-26-v3`, 26 habilidades e seis escolhas de modificador. CLI **1.0.0-beta.17**, confirmada como a mais recente pelo comando de atualização em 10/11.
- O ChecksOnly atual [d6d3356a](../TestResults/Verification/d6d3356a1bb444baa2b172db9fb2dbdb.json) aprovou **2.258 checks**, 11 suites, zero falhas. `AbilityNextChecks` tem 183 casos; `ToolingChecks` tem 15. Digest atual: `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. O gate integrado PASS está identificado no início; não repetir ChecksOnly isoladamente com essa fonte.
- Os quatro players publicados ainda são anteriores às correções. Gerar novos players antes de qualquer carga standalone.

**Estado observado em 10/11, 19:40 de São Paulo (`22:40Z`):** host PID `27296`/porta `7800` e `clone_2` PID `9480`/porta `7801` estão abertos, fora de Play, com ControllerLab salva, sem compilação ativa e zero erros/warnings no Console nessa janela. Não há runner ativo. Conferir caminhos/estado novamente e reutilizar essas instâncias se ainda existirem; os PIDs anteriores são históricos. A preferência VCS já modificada antes desta tarefa foi preservada, não redefinida para o estado do Git.

## Prioridade atual: confirmar Grenade e completar o aceite

O probe anterior calculava LMB por uma janela fixa de 0,12 s. Callbacks tardios ou espera por amostra de servidor podiam pular toda essa janela, sem emitir Press. Esse defeito de agendamento foi corrigido: um callback tardio inicia o pulso uma única vez; Release espera confirmação de que a captura criou Press. Falta dessa confirmação em um segundo resulta em INCOMPLETE, com evidência, sem retry automático.

Foram adicionados contadores somente sob `UNITY_EDITOR`: frames capturados/LMB/bloqueados/UI, gesto, comando Press criado e leituras contendo Press. O recibo de servidor inclui sequência consumida/rejeições. O sidecar `NetworkProbes/<RunId>.input.jsonl` registra até 2.048 amostras e um footer. O runner exige identidade, término íntegro e zero drops; um trace incompleto não qualifica PASS. Essas estatísticas não participam das decisões de gameplay, não são protocolo e não são um diário nativo de pacotes.

**Confirmação dirigida já executada:** Grenade no cliente a **5,852 unidades**, alvo com 100 HP, passou com um comando Press, cinco leituras locais, sequência 2 consumida, zero rejeições e **25 de dano**. O host passou a 3,202 unidades com uma Press, sete leituras, sequência 3 consumida e 25 de dano. Ambos os traces terminaram sem drops. Ver a última seção do [relatório](TestRun-AbilityCorrections-2026-11-10.md). A causa exata do FAIL histórico `f3c7dc...` permanece indeterminada por falta de trace naquela tentativa; não apagá-lo nem chamar o teste novo de prova retroativa.

**Próxima Luna:** acompanhar primeiro a execução integrada identificada no início; se aprovada, executar as medições curtas na ordem técnica indicada. As confirmações independentes de Grenade cliente já passaram e não precisam ser repetidas sem mudança relevante. Depois continuar os critérios específicos pendentes; não recomeçar a checklist. Não atribuir PASS visual por uma imagem parada ou por texto do probe.

Se houver nova falha, usar os contadores para localizar o estágio: pulso não capturado, gesto bloqueado pela UI/foco, comando criado mas não lido, sequência ainda não consumida, rejeição do servidor ou cast sem efeito. `lastAimValid` e posição capturada devem ser examinados para Grenade. Guardar a tentativa e parar, sem reenviar clique automaticamente. Um INCOMPLETE com trace não demonstra que o problema é apenas do harness.

Seguir a ordem de encerramento revisada no início: o gate integrado pode avançar enquanto os critérios específicos são preparados. Capacidade/matriz longa/soak permanecem adiados.

## Seleção: diagnóstico concluído e retomada

A falha original de Luna foi preservada. A revisão do script `AbilityWheelTraversal.cs` mostrou que ele clicava no dropdown com coordenadas fixas e avançava por callbacks de Editor, sem confirmar novo frame ou abertura do popup. **Não emitia scroll:** o PASS anterior do host não constituía evidência de roda. O cast extra do cliente continua sendo um evento observado; seu mecanismo exato não foi demonstrado.

O probe mantido [NetworkAbilitySelectionProbe](../Assets/Game/Editor/NetworkAbilitySelectionProbe.cs) separa os dois caminhos, espera frames e popup/layout e rejeita cliques fora da UI esperada. Foram executados **52 passos reais de scroll e 52 seleções por ponteiro em cada papel**: 208 passos, incluindo ReturningBlade, zero casts adicionais, equipamento local/UI/servidor concordante. Os quatro ledgers e recibos autoritativos estão na última seção do [relatório](TestRun-AbilityCorrections-2026-11-10.md). O gameplay não foi alterado. A diferença entre o digest desses probes e o recibo final é somente a restauração da preferência automática de VCS, também registrada no relatório.

Para uma regressão de seleção justificada por nova mudança, usar no eval, uma execução por vez:

```csharp
return NetworkAbilitySelectionProbe.Begin(false); // scroll real
```

```csharp
return NetworkAbilitySelectionProbe.Begin(true); // dropdown, bounds atuais
```

Consultar `NetworkAbilitySelectionProbe.Result` até PASS/FAIL/INCOMPLETE. `Abort()` encerra uma tentativa identificada. Não usar o script antigo de coordenadas fixas como gate de roda. Não repetir os quatro casos aprovados apenas para aumentar a contagem.

**Resultados anteriores mantidos:** modificadores e atalhos 1–6 nos dois papéis já passaram, assim como casos básicos e evidência limitada de parede para as cinco armas. O observador já passou Begin/Capture/End nos dois papéis. O aceite específico continua INCOMPLETE; builds/cargas seguem agora sua própria ordem técnica, sem qualificar automaticamente esses critérios.

## ChargedSlash: ensaio corrigido e runner mantido

O batch temporário `WeaponProbeBatch.cs` agenda `Next` repetidamente enquanto o resultado anterior permanece terminal. Seus registros duplicados e END/PASS posteriores a FAIL não qualificam sequência. **Não reutilizar esse batch.**

O probe antigo também aproximava por tempo fixo, aceitava distância de 1,9 unidades e esperava dano máximo independentemente da carga. O pedido de 0,18 s é inferior ao mínimo nominal de 12 ticks/0,20 s. A implementação de gameplay incrementa a ativação ao iniciar a carga; portanto um cast sem dano após uma soltura curta pode ser correto.

`NetworkCombatProbe` agora exige alcance confirmado por posição local e autoritativa antes de enviar Press, aguarda equipamento/cooldown e registra duração de carga observada, dano esperado e distância inicial. Se não conseguir aproximar em 12 s, retorna INCOMPLETE sem atacar. A expectativa de carga usa ticks do servidor, não o tempo nominal de parede. O gameplay não foi alterado.

Usar o runner mantido para **um único caso por chamada**, na conta licenciada, com os peers já conectados em Play:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\Tools\Invoke-EditorCombatProbe.ps1 -ProjectPath . -Definition ChargedSlash -HoldSeconds 0.21
```

Para cliente, usar `-ProjectPath ..\Purrnet-Purrdiction-Technician_clone_2`. O runner confere Busy, acompanha o mesmo RunId, espera liberação do scope e compara com o recibo autoritativo; grava um resumo exclusivo em `TestResults/EditorCombatProbe/<id>/result.json`. Retorno de ferramenta com processo ativo exige acompanhar essa mesma sessão, não iniciar outro caso. Não encadear a próxima chamada após FAIL/INCOMPLETE.

Foram aprovados, nos dois papéis, **11 ticks/0 dano**, **13 ticks/11 dano** e **66 ticks/40 dano**, com alcance confirmado e sem duplicação/sobreposição de probes. Uma tentativa nominal de 0,20 s no host mediu 11 ticks; não chamá-la de teste do limite exato. O limite exato de 12 ticks/10 dano passou no check rápido, não foi demonstrado em ambos os peers por estes testes de hardware. A carga máxima aqui tem evidência básica de dano/cast, mas sua apresentação visual e troca durante carga ainda faltam. Ver recibos na última seção do [relatório](TestRun-AbilityCorrections-2026-11-10.md).

Os Editors foram fechados após o gate final de 18:27 de São Paulo (`21:27Z`). Na próxima sessão, abrir os endpoints se necessário. Antes de batch, esperar o encerramento real dos processos, não apenas a resposta `quitting`. Se Unity alterar a preferência de VCS, restaurar pelo host; o clone compartilha ProjectSettings e o ParrelSync bloqueia saves no clone. Não salvar cenas de teste.

Ler [contexto](ProjectContext.md), a última seção do [relatório](TestRun-AbilityCorrections-2026-11-10.md), este documento e o [guia com comandos de build/carga](Luna-TestGuide-AbilityCorrections-2026-11-10.md). Este handoff corrige os caminhos e o ponto de partida do guia anterior.

## O que os novos checks demonstram

Os testes chamam o caminho real de `MeleeAttack` durante a janela ativa das cinco armas. Exigem um único dano por vítima, repetição inerte, resultado reproduzível após restaurar estado e nenhum dano através da parede. Exercitam Bind pelo `CapsuleSimulation` com corrida/salto/dash/lunge e queda sob gravidade; pulsos/Release/identidade dos orbs; e sequência/replay/encerramento da área sustentada. Fixtures e catálogo são restaurados ao terminar. Não foi alterado gameplay para obter PASS.

Esses resultados não demonstram renderização, entrega de comandos pela rede, restauração de objetos pelo SDK ou desempenho standalone. O observador abaixo foi preparado para recolher essas evidências sem importar C# durante Play.

## 1. Preflight e observação

Conferir processos ativos antes de iniciar outra execução. Usar a conta Windows licenciada `PC`; a conta isolada não vê o mesmo serviço de licença. Usar a skill `unity-cli`, descobrir comandos do Editor com `unity command --project-path <raiz> --format json` e direcionar cada peer explicitamente.

Conferir o digest com `Get-VerificationSourceDigest` de `Scripts/CI/Verification.Common.ps1`. Se diferir do último recibo final aprovado, repetir `Invoke-ControllerVerification.ps1 -ChecksOnly`; caso contrário, avançar. Confirmar junctions de `Assets`/`ProjectSettings` e igualdade em bytes de `Packages` do clone. O clone não contém o checkout CI completo; seu digest isolado não é comparável ao host. Confirmar configuração, protocolo, conteúdo, donos distintos e dois peões conectados.

Preparar paredes/fixtures temporárias pelos comandos do Editor em ambos os peers antes do caso que depende delas; nunca salvar esses objetos na cena. Parar ambos antes de importar C#. Não encerrar uma tentativa somente porque o probe genérico não cobre o critério: preparar o caso específico e recolher sua evidência.

O helper de Editor `AbilityAcceptanceEvidence` é somente leitura. Pelo eval descoberto, iniciar em **ambos** os Editors, um arquivo por peer:

```csharp
return AbilityAcceptanceEvidence.Begin("weapons-open-host", 30);
```

Durante o caso, marcar a condição observada e depois finalizar:

```csharp
AbilityAcceptanceEvidence.Capture("released");
return AbilityAcceptanceEvidence.Status;
```

```csharp
return AbilityAcceptanceEvidence.End();
```

O helper grava JSONL exclusivo em `TestResults/AbilityAcceptance`: identidade de origem do host, configuração de ambos, foco, tick, vida, estado de combate, posição e identidades de projéteis/áreas. Limite de 120 s/2.400 amostras; intervalo de Editor de 50 ms. Não é um diário por tick: não inferir prazo exato, todas as emissões ou um rollback de amostras que podem pular ticks. Para esses critérios, usar os checks por tick já executados e os recibos/trace autoritativos durante Play. Arquivo sem linha final ou com `observation-error`/`assembly-reload` não é coleta completa. O helper nunca atribui PASS.

Begin/Capture/End já foi exercitado nos dois peers. Conferir os novos arquivos de cada caso sem repetir isoladamente esse exercício com fonte igual. Não usar este observador em medições de desempenho; ele é exclusivo de Editor.

## 2. Completar o aceite nos dois papéis

Executar cada caso com host como atacante e depois cliente como atacante. Guardar resultado por critério e papel, posição/vida/estado antes e depois e captura visual examinada. Começar UI com alvos frescos, antes de danificá-los. `NetworkTrainingUiProbe.Begin()` / `.Result` e `NetworkCombatProbe.BeginDefinition(...)` / `.Result` continuam disponíveis; não repetir apenas seus casts e chamar a tabela inteira de PASS.

| Caso | Procedimento e evidência necessária |
| --- | --- |
| Roda/modificadores | Focar Game View; rolar 26 passos em cada sentido, confirmar cada definição autoritativa e retorno ao início. Percorrer os seis modificadores e atalhos 1–6; IDs 40/41 ausentes; nenhum cast causado pela UI. Usar input real/sintético, não apenas chamar `Cycle`. |
| Cinco armas | Em alvo visível, uma ativação/dano por vítima; repetir com parede entre caster e alvo. Examinar movimento visual de Slash, ChargedSlash, Thrust, LungeThrust e WeaponSpin. Confirmar soltura mínima/máxima de carga e troca durante a carga, sem cast residual. Checks de consulta não substituem essa apresentação. |
| ConeBreath | Observar três emissões por pulso, ângulo de 70°, pulsos separados por 18 ticks; diferenciar `pulse`/`emission`. Soltar logo após um pulso: nenhuma emissão nova, orbs existentes continuam até colisão, 24 ticks ou 6 unidades. Conferir dano único por orb e nova identidade no pulso seguinte. |
| Grenade | Em chão livre e junto à cobertura, comparar trajetória/volume amarelo do preview com voo e ponto real de explosão; dano zero atrás da parede. Guardar posições/impacto e imagem. Conferir limites de tempo/percurso dos projéteis. Não deduzir concordância visual só porque usam a mesma equação. |
| SustainedBlizzard | Mover cursor válido, mantê-lo parado e depois mirar fora do alcance, fora do solo e atrás da cobertura. Medir distância entre posições e ticks; teto 3 unidades/s. Release encerra emissões/área. Amostras sem mudança de tick não demonstram avanço da simulação. |
| Bind | Aplicar Bind pelo combate ou por fixture temporária explicitamente identificada no servidor. Verificar prazo único de 120 ticks após aplicação; W/Space/Ctrl/lunge não deslocam voluntariamente, ataque e magia continuam. Reaplicar perto do fim, confirmar extensão sem empilhar efeitos; matar/respawn limpa o estado. Se usar injeção de estado, não chamar isso de teste de entrega do modificador. |
| Vida e reconciliação | Criar área e projétil identificados; soltar, trocar seleção, matar/respawn do dono e observar até expirar. Verificar remoção de área antiga e nenhuma herança pela nova vida. Para orbs já emitidos, Release não os apaga; devem terminar pelo próprio limite. Produzir reconciliação observável em sessão de teste e registrar tick/vida/ativação antes/depois, sem dano ou objetos duplicados. Perda de foco não demonstra rollback. |

Não atribuir falha a um projétil ainda dentro de seu prazo válido. Não atribuir PASS a reconciliação sem evidência de que ocorreu. Uma imagem estática do HUD não aprova trajetória, cobertura ou limpeza. Se um critério realmente não puder ser executado, registrar `NOT RUN` e a condição exata; não avançar o gate manual como aprovado.

Um critério ainda não tentado é pendência, não ordem para encerrar a sessão: preparar e executar os casos restantes. No ConeBreath, a aproximação agora usa 4 m para evitar impacto imediato; a coleta de 50 ms ainda não demonstra todos os intervalos exatos por tick. Para negativos de cobertura, declarar zero dano como esperado antes do caso e guardar evidência da fixture; um FAIL do probe positivo não equivale a PASS geral. Falha funcional ou coleta inválida exige parar a sequência afetada, preservar evidência e relatar. Respeitar as dependências técnicas de builds/cargas descritas no início.

Preservar a primeira falha. Corrigir apenas uma condição de ensaio identificada (alvo já danificado, foco ou fixture divergente) antes de repetir; não afrouxar expectativa. Em falha funcional, guardar o caso e parar a sequência para correção dirigida. Registrar warnings novos por janela; não esconder os `Input starvation` históricos nem presumir que demonstram defeito atual.

## 3. Builds e três medições curtas

O gate integrado pode ser executado com aceite Play ainda INCOMPLETE. Finalizar observadores, parar clone e host, preservar cenas modificadas e confirmar o encerramento real dos Editors. Seguir as etapas 3–5 do [guia](Luna-TestGuide-AbilityCorrections-2026-11-10.md), uma chamada por vez:

1. Gate integrado já PASS no recibo `40c782034fca4b989178a5369d95fa01`; conferir fonte/manifests, sem repetir `Invoke-ControllerVerification.ps1` com fonte igual. Sem `-Full`.
2. Duas execuções `Invoke-CombatLoad.ps1`, 2 clientes/120 s, mixed, Qualification: sem e com `-InputTrace`; depois `Compare-InputObservation.ps1` com PASS.
3. Uma execução burst de 2 clientes/120 s com 80 ms/20 ms/2% de impairment e `-InputTrace`, conforme os parâmetros do guia.

Não executar uma etapa dependente depois de FAIL/INCOMPLETE de sua pré-condição técnica: cargas exigem build/smoke aprovado; burst exige comparação aprovada. O aceite visual pendente fica registrado separadamente. Não executar as três cargas em paralelo. Manter piso de RAM de 768 MiB e os gates de coorte integral, duplicação, p99 e integridade do coletor. Não adicionar `-Full`, 30 clientes, runs de 600 s, matriz de capacidade ou soak. Um PASS em 2 clientes não resolve a capacidade nem as dez perdas históricas.

## 4. Acompanhar até o relatório

Esperar os processos reais, consultar recibos/logs em intervalos de 15–30 s e comunicar progresso em até 60 s. Um timeout de ferramenta não prova que o runner terminou. Confirmar RunId, PID, código de saída, fonte antes/depois e recibo final. Não iniciar cópia de uma execução ainda ativa.

Acrescentar os resultados ao [relatório](TestRun-AbilityCorrections-2026-11-10.md), preservando tentativas anteriores. Informar por etapa e papel `PASS / FAIL / INCOMPLETE / NOT RUN`, links para evidências, motivo da parada e o que ainda falta. Para cargas: tentadas/aceitas/ausentes/rejeitadas, duplicações, p99, RAM mínima, drops/faults e conclusão do coletor. Campo não medido é “não coletado”. Distinguir novo defeito demonstrado, problema do ensaio e ausência de cobertura. Não dizer “tudo funciona” enquanto restar um critério de aceite sem evidência.

Mensagem para iniciar após a troca:

> Leia a seção inicial de Documentation/Luna-AcceptanceHandoff-2026-11-10.md e a fixture em Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md. Gate e três cargas curtas já passaram na fonte 17ca184…; a fixture Bind também passou prazo/reaplicação/respawn para os dois jogadores. Complete somente os critérios Play restantes, começando por entrada W/Space/Ctrl/lunge e ataque/magia sob Bind ativo, com prova de captura/consumo. Continue Blizzard móvel, vida/reconciliação e visuais/Release de Cone/Grenade/armas nos dois papéis. Preserve evidência por critério, pare a sequência afetada em falha funcional e identifique precisamente qualquer capacidade de fixture ausente. Não inicie matriz longa, capacidade ou soak.

## Atualização da retomada — 10/11/2026

O recibo ChecksOnly mais recente é [d6d3356a](../TestResults/Verification/d6d3356a1bb444baa2b172db9fb2dbdb.json): PASS, 2.258 checks, 11 suites, digest `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. A fonte alterada nesta retomada limita-se às ferramentas de Editor `NetworkCombatProbe` (aproximação ConeBreath a 4 m) e `ToolingChecks` (dois controles).

Grenade cliente foi confirmada independentemente duas vezes a 5,852 m (um cast/25 dano em cada); outro caso observou voo/impacto a 3,493 m. O input trace anterior foi íntegro, sem drops/rejeições. Cobertura terminou em rejeição Placement, zero casts/dano: o negativo não demonstra granada explodindo junto à parede. ConeBreath teve duas emissões triplas observadas e 6 dano; coleta de 50 ms não prova o intervalo exato por tick. SustainedBlizzard host/cliente teve seis pulsos/24 dano; cursor móvel e limites espaciais seguem sem medição. Bind da fixture direta foi reconciliado e não vale como teste persistente.

Retrato daquela retomada, antes da revisão de ordem: aceite Play INCOMPLETE, FAIL histórico de Grenade preservado e build/cargas NOT RUN pela pré-condição documental então vigente. Esse impedimento de sequência foi revisto no início deste documento; a execução integrada posterior terminou PASS. Capacidade, matriz longa e soak continuam adiados.

Estado final registrado: host/clone em Edit Mode, sem runner ativo; fixture LunaGrenadeCover removida, nenhuma cena salva e SHA-256 da ControllerLab igual ao snapshot de recuperação. Console sem erros/warnings atuais; buffer conserva o erro da tentativa de comando inexistente, sem limpeza.

## Atualização após as cargas curtas — 10/11/2026

O gate integrado e quatro manifests PASS reutilizados, sem rebuild: RunId `40c782034fca4b989178a5369d95fa01`, digest `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. Mixed sem trace passou (82/82 aceitas). Mixed com trace falhou no analisador: CSV inclui coluna final `definition`, não aceita pelo schema esperado; reliability deu 78/78, coleta declarou 0 drops/faults/callback failures, mas a análise ficou INCOMPLETE. A comparação também falhou por não haver dois resultados finais aprovados. Burst ficou NOT RUN porque exige comparação PASS. Ver métricas/recibos e a razão completa no [relatório](TestRun-AbilityCorrections-2026-11-10.md). Build aprovado foi reutilizado; nenhum rebuild. Capacidade, matriz longa e soak permanecem adiados.

## Correção do parser e bloqueio de proveniência — 11/11/2026

Ajustado `Analyze-InputPipeline.ps1` ao CSV de 22 campos, incluindo `definition` também na checagem de comando estável. Reanálise da coleta preservada completou: 78/78 aceitos em três journals, zero fora da coorte. O JSON pré-correção e o `result.json` FAIL original foram preservados; a reanálise não altera o resultado daquela execução.

A fonte atual agora tem digest `ae164442903e6eb33929a11b9778a10055f320611834aa1dab39bba4913ef4f8`; builds e controle sem trace aprovados têm `1737605c51b9131e77faee3cb5590f3cce11e5813c70c282630d9257d8024a50`. O runner mantido exige correspondência e bloqueia a carga com trace sobre esses builds. Assim, nova carga trace/comparação, novo baseline e builds são NOT RUN sem contornar esse controle. Burst permanece NOT RUN. Para seguir mantendo proveniência, será preciso novo gate/build e nova baseline sem trace junto com a carga trace; o burst depende da comparação PASS. Relatório detalhado: [TestRun](TestRun-AbilityCorrections-2026-11-10.md). Capacidade, matriz longa e soak continuam adiados.

## Resultado final da correção do parser e cargas — 11/11/2026

O fixture de regressão `valid pipeline` também foi atualizado para 22 campos, conservando os negativos. Após uma primeira falha por fixture desatualizado (preservada em `TestResults/VerificationTools/0e470c6cab2842b18088b3ffd71c4b5c`), os 51 controles passaram. Gate integrado PASS: recibo [e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json), 11 suites/2.258 checks, quatro manifests smoke/release em cliente/servidor, release assembly inspection, standalone smoke e combat smoke. Digest final `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; configuração `b3e584c6853816ebb02359397065fe32c34aac412229226389b2062c5b34d6d7`. Log Unity teve 12 avisos ILPP sobre hint paths duplicados; sem erros de compilação, gate PASS.

As duas cargas mixed Qualification (2 clientes/120 s) passaram e formam par comparável. Sem trace: 78/78 aceitas, RTT p99 67,081 ms, forward p99 0,937 ms, RAM livre mínima 4.810 MiB. Com trace: 75/75 aceitas, análise da coorte completa (75/75, três journals, zero fora da coorte), 0 drops/faults/callback failures, RTT p99 67,142 ms, forward p99 0,937 ms, RAM mínima 4.637 MiB. Comparação PASS, overhead médio de forward 1,681% (limite 5%).

Após a comparação PASS, o burst curto de 2 clientes/120 s com 80/20/2% e InputTrace passou: 525/525 aceitas, análise completa, 0 drops/faults/callback failures, RTT p99 agregado 334,305 ms (client1 868,019; client2 333,988), forward p99 1,091 ms, RAM livre mínima 4.365 MiB. O RTT foi medido com geradores locais; este caso não qualifica WAN ou capacidade. Em todos os três casos houve um starvation jump por cliente; houve lead pause nos dois clientes dos casos mixed e no client2 do burst.

O FAIL inicial por incompatibilidade CSV e o primeiro gate por fixture antigo continuam preservados. Nenhuma carga segue ativa, digest conferido sem alterações após a sequência. Ver métricas detalhadas no [relatório](TestRun-AbilityCorrections-2026-11-10.md). Critérios Play permanecem INCOMPLETE; capacidade, segundo PC, matriz longa e soak permanecem adiados.

## Retomada de aceite Play por papel — 11/11/2026

Digest verificado novamente: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Reutilizar o gate integrado e as três cargas curtas PASS descritos acima; não repetir build/carga sem mudança de fonte. Nesta retomada, host PID 27188 e cliente `clone_2` PID 9816 foram observados e devolvidos a Edit Mode sem salvar cenas.

A fixture temporária de Bind executou seu callback uma vez, mas `bindUntil` permaneceu zero nos registros do jogador em ambos os peers. Portanto Bind, inclusive restrições, ataques/magia, 120 ticks, reaplicação e respawn, permanece INCOMPLETE por fixture, sem FAIL de gameplay. Registros: [host](../TestResults/AbilityAcceptance/8383548fdbba4e40bbea3e6365bcec39.jsonl), [cliente](../TestResults/AbilityAcceptance/49b59d6792eb4633aff6c978fd91eb53.jsonl); tentativas longas preservadas em [host](../TestResults/AbilityAcceptance/f66c7b1d88b846fcaa3f880f859ba945.jsonl) e [cliente](../TestResults/AbilityAcceptance/6412f6d3ec3d475b8090840f4d4ac5ee.jsonl).

A matriz completa por critério e papel está no [relatório de execução](TestRun-AbilityCorrections-2026-11-10.md). SustainedBlizzard segue INCOMPLETE para cursor móvel, velocidade, restrições espaciais e Release. Reconciliação, identidades/limpeza e deduplicação seguem INCOMPLETE. ConeBreath tem evidência histórica apenas parcial; cadência exata/Release seguem INCOMPLETE. Grenade tem confirmações históricas isoladas de cliente, mas preview-vs-voo/impacto/cobertura segue INCOMPLETE. As cinco animações e a troca durante carga sem cast residual seguem INCOMPLETE nos dois papéis. Nenhum FAIL funcional novo foi observado; não alegar PASS geral.

Próxima ação: preparar fixtures específicas antes de cada sequência e produzir registros Play visuais/autoritativos nos dois papéis. Revalidar qualquer fonte alterada antes de declarar aprovada. Não iniciar capacidade, matriz longa ou soak.

## Resultado dos dry-runs e bloqueio da primeira interação — 11/11/2026

A fonte permaneceu `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`; gate/build e três cargas curtas aprovados foram reutilizados. Manifest e packages-lock conferem entre host e clone. Quatro evals compilaram em dry-run (`success=true`, sem diagnósticos): BindFixture, BindInputDriver, ScenarioRecorder e BlizzardInputDriver.

A primeira chamada do runner sem elevação não achou o Pipeline do clone; o INCOMPLETE [152fce54](../TestResults/BindFixture/152fce54c33245b294557c565a339845/result.json) foi preservado. Com CLI autorizada, `Bind movement / owner 001` executou, mas ficou INCOMPLETE porque o recorder do cliente atingiu 8.192 linhas: [resultado e registros](../TestResults/BindFixture/253d1ef0768a432d9309fe5987aeb10e/). O servidor aplicou Bind no tick 5988/prazo 6109 e registrou input consumido (jump/dash), vetor não zero, zero ativações de jump/dash e posição horizontal constante. A confirmação do clone não terminou; não atribuir PASS ao caso/papel.

Correção requerida em `BindFixture.cs`: o callback salva uma linha por `onAfterPhysicsPass`, incluindo replay (linha 107), até o limite 8192 (linha 67). No cliente o replay esgotou a capacidade antes da confirmação. Preservar os dados, ajustar a coleta sem remover o controle por tick, e rodar novamente os quatro dry-runs antes de retomar. O runner encerrou a sequência. Owner 002 movement, melee/lunge/spell para ambos e os dois Blizzard ficaram NOT RUN; não iniciar enquanto a correção não estiver validada. Callbacks ativos vazios, host/clone em Edit Mode, cenas sem salvar. Capacidade, matrizes longas e soak permanecem adiados.

## Resultados da retomada corrigida — 11/11/2026

Os quatro dry-runs passaram sem diagnósticos; digest permaneceu `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Gate/build e três cargas aprovados foram reutilizados. A matriz e os caminhos de evidência por caso estão no [relatório de execução](TestRun-AbilityCorrections-2026-11-10.md).

Bind movement owner 001 **PASS** após a mudança do recorder, com 4.100 replays agregados no cliente, confirmação e expiração limpas. Os outros seis: melee, lunge e spell nos dois donos, também **PASS**. Bind movement owner 002 **INCOMPLETE**: o servidor não observou as novas sequências/vetor dentro da janela; após expiração ocorreu um jump no tick 3205. Requer investigação da entrega tardia; recibo [b17fd083](../TestResults/BindFixture/b17fd08315c747778eeebe6a19956cd0/result.json). A tentativa anterior sem jogador local e a falha antiga de overflow continuam preservadas. Não classificar o evento tardio como FAIL definitivo sem correlacionar input e tick.

Blizzard foi executado independentemente depois de cleanup/preflight: host owner 001 **INCOMPLETE** (`actor-ended`, nenhum input); cliente owner 002 **INCOMPLETE** (Press e cast/canal iniciados, mas só 12 ticks de canal e cancelamento autoritativo no tick 3104, antes do Release planejado tick 3192). Consultar grupos [12926a05](../TestResults/AbilityScenarios/12926a05f62c43538f96f38d1428eb09/) e [b240b84a](../TestResults/AbilityScenarios/b240b84a9b1541ac9261005e518b1eb1/). Manter a diferença de canalização para correção do driver/diagnóstico; não reduzir a expectativa de cobertura.

Ambos os Editors terminaram em Edit Mode, sem salvar cenas, e os callbacks estavam vazios. A aceitação geral continua INCOMPLETE. Capacidade, matrizes longas e soak seguem adiados.

## Resultado da rodada focal — 11/11/2026

Os quatro dry-runs passaram. Reexecutados somente Bind movement / owner 002 e Blizzard owners 001/002; os três terminaram **PASS** na fonte `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Digest, sete PASS Bind existentes e builds/cargas foram reutilizados. Evidência e métricas por caso (incluindo frame gaps, `channelHeld`, `hasInputSample` e `missingInputTicks`) estão na nova seção final do [relatório](TestRun-AbilityCorrections-2026-11-10.md).

Blizzard host: 76/76 ticks Channel com input presente/held e zero missing-input; gap máximo 37,154 ms. Blizzard cliente: 50/76 amostras held/input presente, sequência máxima missing-input 6 ticks (limite HoldGrace); gap máximo 43,241 ms. O runner passou os critérios prescritos, mas não resumir essa segunda série como input contínuo. Ambos os peers encerraram em Edit Mode, sem salvar cenas e com callbacks vazios. Critérios de outras habilidades ainda pendentes continuam independentes; capacidade, matrizes longas e soak permanecem adiados.

## Resultado da dupla ConeBreath — 11/11/2026

Seguidos o README atual e o escopo desta retomada. Dry-run de `BlizzardInputDriver.cs` e `ScenarioRecorder.cs`: PASS, sem diagnósticos. Fonte/build aprovados reutilizados; digest antes/depois `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`.

- Owner 001: **INCOMPLETE**, gap de input 248,275 ms excedeu HoldGrace antes de atingir um pulso. Um Press e cinco ticks autoritativos de canal foram vistos; sem orb/pulso. Recibo e traces preservados em `TestResults/AbilityScenarios/e7bce9ed2eea449e942323f3bd2f666b/`.
- Owner 002: recibo original **FAIL** no ângulo. O analisador tem defeito PowerShell de resolução de sobrecarga: `[Math]::Min(-1, double)` converte o cosseno para inteiro. Recalcular, sem alterar tolerância, os vetores registrados do primeiro pulso resulta em 69,994298° total, 34,997431° e 34,997434°; portanto a geometria observada satisfaz o limite angular. Não alterar o FAIL original nem atribuir PASS completo: os critérios de lifetime/percurso/persistência após o ponto da falha não foram executados pelo analisador. Evidência preservada em `TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/`.

**Próximo passo:** corrigir apenas a tipagem double em `Analyze-ConeSamples.ps1`, mantendo exatamente os limites; fazer dry-run/análise offline dos registros owner 002 e continuar todos os critérios posteriores. Preservar o JSON original e versionar resultado de reanálise separado. Depois, retomar owner 001 somente com causa/estratégia de coleta corrigida, sem aumentar HoldGrace nem enfraquecer critério. Não executar outros cenários nesta etapa. Bind interaction 8/8 e Blizzard positivo 2/2 aprovados permanecem reutilizáveis. Capacidade, matrizes longas e soak continuam adiados.

Relatório detalhado: [TestRun](TestRun-AbilityCorrections-2026-11-10.md).

## Reteste ConeBreath após correção de Math overload — 11/11/2026

Dry-run de `BlizzardInputDriver.cs` e `ScenarioRecorder.cs`: **PASS**, código 0, `success=true`, sem diagnósticos. Executados somente os dois cenários `-Scenario ConeBreath`, sequencialmente, com a versão corrigida do analisador; nenhuma tolerância/critérios foi alterada. Gate/build, Bind e Blizzard previamente aprovados reutilizados. Digest candidato confirmado nos recibos: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`.

- Owner 001: **PASS**, grupo `c3f87c3ddc6c4fc99c0e2dcfd818e188`; 2 pulsos, 6 orbs, 144 estados de voo consecutivos (24 por orb), 6 sobreviventes ao Release até expiry, máximo 5,75 unidades; clear-flight 0 hits/0 dano, Release explícito, cliente confirmou ativação/orbs. Input frame gap máximo 90,970 ms. [Recibo](../TestResults/AbilityScenarios/c3f87c3ddc6c4fc99c0e2dcfd818e188/result.json).
- Owner 002: **PASS**, grupo `96c0f8b4bcbb42bfaf91bcd5305d1ed3`; mesmos gates e contagens; máximo 5,75 unidades; 0 hits/0 dano. Input frame gap máximo 45,244 ms. [Recibo](../TestResults/AbilityScenarios/96c0f8b4bcbb42bfaf91bcd5305d1ed3/result.json).
- Tentativa anterior preservada como **INCOMPLETE** no grupo `3e283d3705b64caba94b0eda7e8280f0`: os Editors estavam em Edit Mode; preflight impediu Press, não foi falha funcional. Após iniciar Play, confirmei host 001/servidor e clone 002/cliente conectados, ator ID 9, vida 1 antes do reteste.

Ambos os Editors terminaram em Edit Mode sem salvar. Usar os resultados para os critérios ConeBreath no escopo de cadência, geometria, clear flight, lifetime e Release. Limitações fora deste cenário seguem pendentes (dano/contact dedup, visual presentation, owner death/reconciliation). Relatório: [TestRun](TestRun-AbilityCorrections-2026-11-10.md). Capacidade, matrizes longas e soak continuam adiados.
