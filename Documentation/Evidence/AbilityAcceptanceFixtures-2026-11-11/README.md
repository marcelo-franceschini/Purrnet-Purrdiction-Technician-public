# Fixture autoritativa de Bind para aceite Play

## Correção atual: ângulo, identidade e premissa de voo livre

O clamp de cosseno do analisador agora usa limites explicitamente `double`, mantendo a tolerância angular de 0,01°. [Nove controles offline](../../../TestResults/AnalysisControls/95fd7a571b20429595957dc53c84584e/result.json) passaram, cobrindo ângulos conhecidos positivos/negativos, escala, vetor inválido e IDs numéricos/legados. `Test-ConeGeometry.ps1` não inicia Unity.

A [reanálise separada do owner 002](../../../TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd/cone-reanalysis-96955930b4ca401a9ff216df498b0e54.json) passa os gates de geometria/cadência/Release anteriores ao lifetime, mas termina **INCOMPLETE**: houve dois hits/seis de dano do instigador na janela, quatro orbs com 24 estados e dois com 18. Isso não prova o lifetime em voo livre nem atribui inequivocamente cada impacto a um orb; colisão pode encerrar um projétil legalmente. O recibo original FAIL e os JSONLs permanecem byte a byte iguais. A primeira reanálise, que ainda classificava os 18 estados como FAIL, também foi preservada.

Para reanalisar gravações concluídas sem tocar no recibo original:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Reanalyse-ConeScenario.ps1 -RunDirectory TestResults/AbilityScenarios/19f56bb4058c4907b109fbf53c40c1bd
```

Esse comando só lê evidência e cria `cone-reanalysis-<id>.json`, com hashes antes/depois e status próprio; não é uma nova execução de runtime e não substitui `result.json`. Não repetir essa mesma reanálise sem alteração que a justifique.

**Preparação para os dois casos ainda pendentes, NOT RUN:** o preflight Cone exclui agora o envelope de movimento/home/respawn dos dummies e exige instigador parado/alinhado com a posição do servidor. O gate de voo livre rejeita como INCOMPLETE uma gravação contaminada por hits/dano; não relaxa o requisito de 24 ticks para os casos realmente livres. O recorder serializa IDs como `uint`, compatíveis com os objetos usados no warm-up: a versão anterior gravava o struct SDK, portanto não correspondia ao tipo pré-aquecido. Também registra posições/vida/dano/movimento/home dos alvos para investigar contatos. Os scripts anteriores foram arquivados em `Before-ConeAngleFix/`, com hashes conferidos contra o recibo original.

Luna deve compilar `BlizzardInputDriver.cs` e `ScenarioRecorder.cs` em dry-run e executar somente os dois ConeBreath dos comandos abaixo, um por vez, em sessão saudável/quieta. Se nenhum corredor visível ficar fora dos envelopes, corrigir a posição inicial/fixture antes de qualquer Press, preservando a tentativa; não desativar colliders/alvos nem reduzir margens para forçar PASS. Ao ocorrer novo gap/cancelamento/contato, preservar o diagnóstico e parar a sequência afetada. Bind, Blizzard positivo, builds e cargas permanecem aprovados/reutilizáveis; capacidades/matrizes longas/soak continuam adiados.

## Estado consolidado e comandos da rodada Cone

## Situação atual: Bind e Blizzard positivo aprovados; próximos são dois ConeBreath

Os oito casos de interação Bind estão aprovados, além dos seis casos anteriores de prazo/reaplicação/respawn. Os dois casos Blizzard de cursor válido, velocidade e Release também passaram na fonte `17ca184…`. O cliente manteve input/held em 50/76 ticks e chegou a seis ticks sem input; isso respeitou a tolerância observada, mas não é entrada contínua. A transição final nos dois servidores tem `hasInputSample=true`, `channelHeld=false`, `missingInputTicks=0`, confirmando Release explícito em vez de expiração da tolerância. Reutilizar essas evidências, sem repetir estes casos nem builds/cargas.

**Próxima preparação, NOT RUN:** ConeBreath em voo livre, owners 001 e 002. O driver e o wrapper mantêm seus nomes para compatibilidade com os recibos Blizzard; o parâmetro `-Scenario ConeBreath` escolhe o novo ramo. Antes de executar, Luna faz dry-run de `BlizzardInputDriver.cs` e `ScenarioRecorder.cs`, confere peers/donos e callbacks limpos e acompanha uma chamada por vez:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Invoke-BlizzardScenario.ps1 -Owner 001 -Scenario ConeBreath
```

Depois de aprovar e limpar o primeiro caso, executar Owner 002 com o mesmo Scenario. **Não copiar a sequência antiga de três casos abaixo**: ela descreve a etapa anterior, agora concluída.

O preflight escolhe aim fixo em chão visível e três trajetórias sem contato nos seis metros iniciais, antes do único Press. Não reposiciona atores nem altera habilidades. O driver usa warm-up já existente e planeja Release 37 ticks após observar Channel, antes da duração natural; preserva os orbs existentes até seus próprios limites. O recorder mantém snapshots por tick normal no servidor e observações confirmadas no cliente.

O [analisador Cone](Analyze-ConeSamples.ps1) confere pelo menos dois pulsos, três emissões 0/1/2 por pulso, abertura simétrica 70° (35° para cada lado), intervalo de 18 ticks, nenhum novo nascimento após Release, orbs preexistentes sobrevivendo à soltura, trajetória/lifetime consecutivos de 24 ticks e percurso observado até seis unidades. Exige amostra explícita de Release no servidor e confirmação/observação no cliente. O resultado registra SHA-256 próprio do analisador, driver e runner.

**Limites:** o voo livre não testa contato/dano único por orb, apresentação visual, morte do dono, reconciliação ou remoção física de objetos órfãos. Expiração aqui significa que a identidade deixa de estar inicializada/ativa no limite observado. Negativos espaciais de Blizzard, Grenade preview/cobertura, visuais/troca durante carga e vida/reconciliação continuam pendentes. A versão anterior do driver/wrapper foi preservada em `Before-ConeScenarios/`; novos scripts não herdam PASS de uma versão antiga. Nenhuma execução Unity foi feita pelo modelo de implementação nessa preparação. Capacidade/matriz longa/soak continuam adiados.

## Histórico de preparação: rodada Bind/Blizzard anterior

**Retomada atual — somente três casos:** Luna já aprovou sete interações Bind no candidato `17ca184…`; preservar esses resultados. Faltam movement / owner 002 e Blizzard móvel/Release / owners 001 e 002. As revisões atuais dos helpers estão **NOT RUN**. O conjunto anterior de scripts foi preservado em `Before-InputTimingCorrections/` para comparação com os hashes dos recibos.

Os dois casos de cliente incompletos mostraram lacunas de amostragem de aproximadamente 1,65 s (movement) e 1,69 s (Blizzard), maiores que os seis ticks/100 ms de tolerância de manutenção do canal. Isso não prova a causa das lacunas ou uma falha funcional. A preparação atual aquece os dispositivos/serialização sob entrada neutra e exige pelo menos 12 capturas efetivas e 0,5 s estável antes do gesto. Bind espera um token de prontidão fresco do dono, com grupo/owner/modo e timestamp, antes de aplicar o efeito; o driver considera também o tick observado do servidor para a margem restante. Nenhum prazo de Bind, HoldGrace ou expectativa de habilidade foi ampliado.

O movimento sintético dura 0,35 s de relógio do Editor, em vez de depender de um relógio local que possa ficar parado; um único gesto continua exigindo consumo autoritativo dentro de Bind. Uma lacuna de entrada maior que HoldGrace durante o gesto encerra o ensaio como INCOMPLETE, sem repetir o gesto. Os traces agora incluem sequência local de jump/dash, contadores de captura, prontidão de captura e gaps. Os recorders leem `CapsuleMotor.currentInput` de forma somente leitura: no servidor, mostram entrada efetivamente simulada, incluindo hasSample/channelHeld/comandos e contador de ticks sem input. Dados equivalentes lidos no cliente são observações locais, não prova de consumo pelo servidor.

O recorder Blizzard aquece os contratos de serialização dos primeiros objetos antes do gesto e usa buffering/flush periódico em Editor update, em vez de flush a cada tick simulado. O driver aquece a forma do próprio trace sob entrada neutra. Os runners conferem conexão, papéis, ID/vida compartilhados; Blizzard reconfere a sessão após carregar os recorders. Footers registram instante e contexto de sessão quando atores somem. Essas medidas removem trabalho frio conhecido do intervalo ativo e acrescentam observabilidade; o benefício real só pode ser confirmado na próxima execução.

**Luna:** repetir os quatro dry-runs. Executar uma chamada por vez para `Invoke-BindFixture.ps1 -Owner 002 -Plan expiry -Interaction movement`, depois `Invoke-BlizzardScenario.ps1 -Owner 001` e `-Owner 002`, com os mesmos paths abaixo. Se houver gap/cancelamento precoce, preservar os artefatos e examinar `hasInputSample`, `channelHeld`, `missingInputTicks`, comandos e contexto de sessão, além do gesto solicitado. Não inferir input contínuo de uma linha isolada `held=true`. Não repetir os sete PASS nem builds/cargas. Permanecem pendentes os outros critérios específicos de habilidades; estes três casos não fecham sozinhos o aceite geral.

**Correção após o overflow de replay — nova execução por Luna pendente:** a tentativa `253d1ef0` teve 8.109 linhas de replay e somente 83 de avanço normal antes do limite de 8.192. A versão correspondente foi preservada em [BindFixture-replay-overflow.cs](BindFixture-replay-overflow.cs). O servidor agora continua registrando todos os ticks normais; o cliente registra em Editor update somente mudanças do snapshot confirmado, deduplicadas por tick verificado e estado relevante. Replays são contados no footer, não gravados como amostras. `ScenarioRecorder.cs` recebeu a mesma política preventiva. Os limites continuam 8.192/12.000: não foram elevados para mascarar repetição. Nenhum critério de confirmação de Bind/vida/expiração foi retirado; o runner exige a nova origem `verified-snapshot` no cliente.

Luna deve recompilar os quatro evals em dry-run e repetir **Bind movement / owner 001** com os novos hashes. Se PASS, continuar os sete casos Bind restantes. Os dois casos Blizzard são independentes desse efeito injetado: podem ser executados após cleanup/preflight dos peers mesmo se Bind terminar INCOMPLETE por coleta, desde que seus próprios evals e endpoints estejam válidos. FAIL funcional interrompe a sequência afetada. O aceite geral continua exigindo todos os critérios; essa independência não converte pendências em PASS.

**Preparação posterior — execução reservada a Luna:** os novos drivers e as extensões de coleta abaixo estão **NOT RUN**. O modelo atual fez preparação/revisão e conferência estática, sem iniciar Play, build ou teste. O usuário confirmou que capacidade, matrizes longas e soak continuam adiados. Luna deve compilar os evals em dry-run, executar e acompanhar os casos, preservar falhas e relatar seus resultados.

O código exato da fixture previamente validada foi preservado em [BindFixture-v1.cs](BindFixture-v1.cs), SHA-256 `187cb48582cfe6a484a0f0366bc2014d8c41e3b6ffabe779da61f53c245c162c`. Os seis PASS de prazo/reaplicação/respawn permanecem associados àquela versão. `BindFixture.cs` agora acrescenta campos de entrada consumida e estado de combate ao TSV; a preparação atual não é uma nova validação de runtime dessa versão.

O ensaio anterior terminou INCOMPLETE porque a aplicação não permaneceu observável. Esta fixture chama `ModifierEffects.Apply` no `PredictionManager.onAfterPhysicsPass` do servidor, dentro da simulação e antes do late pass de combate. O callback de TickManager e uma escrita feita pelo eval fora da simulação não são equivalentes a esse ponto. O receptor registra também o snapshot `verifiedState`, distinguindo confirmação do servidor de estado apenas previsto.

## Escopo e preservação do candidato

Os arquivos ficam fora de Assets e são carregados por `script eval`; não são importados para o jogo. A fixture não modifica cenas no disco, catálogo, protocolo nem SDK. O digest do candidato e o SHA-256 separado do fixture/runner ficam no recibo. Essa separação permite testar a mesma fonte aprovada e identificar explicitamente o código externo que aplicou o efeito.

É **injeção identificada de modificador**, não teste de entrega de Bind por um ataque. O plano `respawn` também injeta dano letal por `CombatEffects.Apply`. Os resultados cobrem aplicação replicada, prazo, reaplicação e limpeza; não aprovam W/Space/Ctrl/lunge, ataque/magia durante Bind, animação ou reconciliação de projéteis/áreas. A coleta atual resume a quantidade de passes de replay e observa snapshots confirmados; não é um diário dos estados intermediários de replay nem demonstra reconciliação de combate completa.

## Execução

Usar a skill unity-cli e a conta Windows licenciada. Conferir host e `clone_2` conectados em Play com donos distintos, alvos vivos e nenhuma outra fixture/probe ativo. `Owner` identifica a vítima: `001` é o jogador host e `002` o cliente na sessão verificada. Confirmar esses IDs em cada nova conexão.

Na raiz do projeto, executar **uma chamada por vez**:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Invoke-BindFixture.ps1 -Owner 001 -Plan expiry
```

Usar `-Owner 002` para o outro papel. Os planos são:

| Plano | Comportamento e asserções |
| --- | --- |
| `expiry` | Aplicação única após 90 ticks de preparação; prazo `applicationTick + 1 + 120`, 120 ticks seguintes integralmente registrados, limpeza no tick exato e confirmação pelo cliente. |
| `reapply` | Reaplicação 90 ticks depois da primeira; novo prazo calculado a partir da segunda aplicação, sem somar durações; confirmação dos dois prazos e expiração. |
| `respawn` | Dano letal 60 ticks após aplicar; Bind limpa na morte; vida nova, viva, sem Bind no servidor e no snapshot confirmado do cliente. |

O runner começa pela observação no clone e depois arma a aplicação no host. O servidor registra cada tick de avanço normal e termina após o critério; o cliente observa mudanças de snapshot confirmado por até 12 s, preservando tick/vida/prazo/saúde. A posição do cliente é a transformação visual observada, não uma posição autoritativa extraída do snapshot. Cada recorder tem limite de 8.192 linhas, prazo, limpeza dos callbacks ao terminar/encerrar Play/recarregar assemblies e exclusão de sobreposição por SessionState. O monitor espera ambos os footers, sem depender de sleeps fixos para emitir PASS. Cada chamada cria `TestResults/BindFixture/<group>/result.json`, `server.tsv`, `client.tsv` e recibos de início. `PASS` vale somente para o escopo declarado no resultado.

Ao ocorrer erro, preservar o diretório e inspecionar `result.json` e ambos os footers. Os callbacks são limitados a 12 s mesmo se o monitor terminar antes. Para solicitar cancelamento em um peer, executar pelo eval:

```csharp
UnityEditor.SessionState.SetBool("AbilityAcceptance.BindFixture.cancel", true);
return true;
```

O cancelamento é INCOMPLETE, nunca PASS. Não salvar a cena. Depois dos testes, parar Play nos dois peers e conferir o digest de fonte novamente.

## Casos novos de entrada sob Bind — NOT RUN

[BindInputDriver.cs](BindInputDriver.cs) usa dispositivos temporários isolados, captura normal do dono e upload ordinário. A fixture aplica Bind explicitamente; o driver não atribui estado de movimento, aceitações ou dano. O recorder acrescenta sequência de jump/dash consumida, vetor de movimento, sequência de combate, definição, fase e rejeições. O runner fixa o SHA-256 separado do driver e classifica uma expectativa funcional violada como FAIL depois de conferir a entrada; falta de captura, foco ou coleta fica INCOMPLETE.

Na conta licenciada, Luna deve primeiro executar `script eval --file <arquivo> --dry-run` para `BindFixture.cs`, `BindInputDriver.cs`, `ScenarioRecorder.cs` e `BlizzardInputDriver.cs`. Conferir `success: true` no JSON de cada resposta, além do código de saída; dry-run não carrega callbacks nem executa o corpo do script. Resolver qualquer diagnóstico antes dos casos. Não importar esses arquivos em Assets.

Com host e clone conectados em Play e donos reconferidos, executar uma chamada por vez:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Invoke-BindFixture.ps1 -Owner 001 -Plan expiry -Interaction movement
```

Repetir somente como **outros casos distintos**, usando a tabela, sem repetir os seis casos antigos isoladamente:

| Interaction | Owners | Exigência adicional |
| --- | --- | --- |
| `movement` | 001 e 002 | W/Shift/Space/Ctrl enviados, jump/dash novos consumidos e vetor não zero no servidor sob Bind; nenhuma ativação jump/dash e deslocamento horizontal até 0,02 unidade. |
| `melee` | 001 e 002 | Um Press capturado/consumido, Slash aceito sob Bind e nenhuma ativação duplicada. |
| `lunge` | 001 e 002 | LungeThrust aceito sob Bind, sem deslocamento horizontal acima da tolerância. |
| `spell` | 001 e 002 | ArcaneBolt aceito sob Bind, sem ativação duplicada. |

O driver aguarda a seleção confirmada e a janela Bind, emite o gesto uma única vez e encerra após 60 ticks. Asserções de prazo e confirmação fazem parte do mesmo ensaio, não um novo ciclo separado de seis casos. Não tocar teclado/mouse durante um caso: o foco e os dispositivos do dono são controlados temporariamente. Os arquivos incluem `input.tsv` e `input-start.json`, além das coletas anteriores. Qualquer falha encerra aquela sequência; preservar o recibo, diagnosticar e devolver ao modelo de implementação se exigir correção de código, sem afrouxar expectativas.

## Blizzard com cursor móvel e Release — NOT RUN

[ScenarioRecorder.cs](ScenarioRecorder.cs) registra todos os ticks normais do servidor, **antes do late pass do mundo**; no cliente observa mudanças de snapshot confirmado em Editor update, com objetos previstos observados naquele instante e identificados como tais no header. Replays são resumidos no footer. [BlizzardInputDriver.cs](BlizzardInputDriver.cs) seleciona SustainedBlizzard pela entrada normal, escolhe dois destinos válidos/visíveis em preflight, segura o mouse, altera o cursor e solta antes do limite natural. Não altera aim ou posição autoritativos. Os destinos são escolhidos antes do primeiro Press; não há retry de cast. A análise permite o próximo late pass para remoção da área após Release. O runner confere identidade única, trajetória consecutiva, movimento real, teto 3 unidades/s e limpeza, preservando metadados/SHA-256 próprios.

Após cleanup e preflight dos peers, executar uma chamada por vez, primeiro Owner 001 e depois 002. Estes casos não dependem do resultado de Bind:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/Invoke-BlizzardScenario.ps1 -Owner 001
```

Os artefatos ficam em `TestResults/AbilityScenarios/<group>`, com `server.jsonl`, `client.jsonl`, `input.jsonl`, recibos de início e `result.json`. Os recorders duram até 22 s/12.000 amostras por peer; o driver é limitado a 15 s/2.400 amostras. O monitor acompanha esses mesmos arquivos até os footers, sem iniciar cópia. Em erro solicita cancelamento aos peers e preserva o resultado. Se um comando retornar sessão em execução, Luna deve acompanhar essa sessão até terminar.

**Limites deste caso:** não aprova os negativos de cursor inválido/fora do alcance/sem solo/cobertura nem a apresentação visual. Não aprova ConeBreath, Grenade, troca durante carga, animações ou vida/reconciliação dos transientes. Esses continuam na checklist específica; o novo recorder pode apoiar sua coleta quando houver um procedimento controlado. Nenhum dos dois runners qualifica desempenho ou capacidade.

Para cancelar os novos recorders/cursor no peer, usar `SessionState.SetBool("AbilityAcceptance.Scenario.cancel", true)` pelo eval. Para o driver Bind usar o cancelamento Bind já descrito. Depois conferir flags `active`, `inputActive`, `recorderActive` e `driverActive` vazias, parar Play no clone e host e manter as cenas sem salvar.
