# Revisão de Clean Code: Runtime/Combat

## Escopo e base

- **Escopo:** 29 arquivos `.cs` em `Assets/Game/Runtime/Combat/`, 2.546 linhas. O pedido citava 28; o diretório tem 29, e todos foram lidos integralmente.
- **Snapshot:** HEAD `3c72c92`. O escopo Combat é idêntico em `73a7ea0` (base da leitura inicial) e em `3c72c92` (`git diff` vazio), então as linhas citadas valem para os dois.
- **Mudança durante a revisão:** o commit `3c72c92` ("test(golden): add the deterministic golden master of the simulation core") entrou no HEAD enquanto esta revisão era feita. As referências ao golden usam a versão commitada. Antes desse commit, o golden existia só no working tree, em alteração.
- **Tipo:** revisão estática e somente leitura. Nenhum teste, build ou execução do Unity foi feito. Este documento é o único arquivo escrito.

## Legenda

- **Categorias:** (1) método longo ou classe deus; (2) responsabilidade mista ou camada invertida; (3) duplicação; (4) número ou texto mágico; (5) nome; (6) caminho quente ou invariante que o refactor não pode quebrar. A categoria abre cada achado.
- **Risco do passo:** **LOW** = local ou privado, com prova existente. **MEDIUM** = muda estrutura de método ou classe, formato de diagnóstico, ou tem cobertura parcial. **HIGH** = toca layout serializado, Identity, ordem de fases ou estado global. Itens marcados como aviso não são passos de refactor.
- **Provas:**
  - **[G]** golden master: `PYTHONDONTWRITEBYTECODE=1 python3 -B Scripts/capsule.py golden`. Definido em `Assets/Game/Editor/GoldenMasterChecks.cs` (commit `3c72c92`; todas as linhas do golden citadas aqui são desse commit).
  - **[E-combat]**, **[E-mod]**, **[E-shield]**, **[E-train]**, **[E-auth]**: suítes Editor `CombatChecks`, `ModifierChecks`, `ShieldChecks`, `TrainingChecks` e `AuthorityChecks`.
  - **[S]**: smoke e qualificação (`Scripts/capsule`).
  - **[N]**: teste novo. Nenhuma prova existente cobre o trecho.

## Resumo de achados

- **Achados nas tabelas por arquivo:** 173, em 29 arquivos. Por risco do passo: **LOW** 110, **MEDIUM** 46, **HIGH** 11. Há seis avisos sem passo de refactor (marcados como `— (aviso)`).
- **Possíveis defeitos:** 9 com evidência de código (PD-1 a PD-9), todos de gravidade baixa ou latentes. Há duas hipóteses a confirmar (H-1, H-2) e quatro itens verificados e descartados.
- **Passos de refactor prioritários:** seção 4 (dez passos, ordenados por valor e risco).

## 1. Invariantes que o refactor não pode quebrar

| Invariante | Evidência | Proteção atual |
|---|---|---|
| Identity do combate (SHA-256 do texto) | `CombatContract.cs:68-81`; entra em `ControllerContract.Fingerprint` (`ControllerContract.cs:40`), que é gate de admissão (`ControllerContract.cs:81`) | [G] `contract.combatIdentity` e `contract.fingerprint` (`GoldenMasterChecks.cs:117-118`). `Semantics` (`CombatContract.cs:45`) é entrada literal do hash |
| Layout de `IPackedAuto` e `IPredictedData`: nome e tipo na ordem de declaração | `GoldenMasterChecks.cs:124-132` (`OrderBy(f => f.MetadataToken)`). Afeta `ActorKey`, `CombatCommand`, `CombatInput`, `AbilityCooldowns`, `CombatState`, `AbilityTally`, `VictimSet`, `CombatShape` e os `Data` de `CombatWorld`, `CombatProjectile`, `CombatArea` e `CombatDummy` | [G] `schema.*`. Renomear campo também quebra [G] |
| Valores de enum em `byte` e ordem dos intervalos | `CombatContract.cs:10-16` (`// ID7 is retired`); `Primary` depende do intervalo do enum (`CombatContract.cs:49`) | [G] indiretamente. `AbilityId.Shield` = 7 é ID aposentado, usado em testes de recusa (`CombatChecks.cs:144`, `TrainingChecks.cs:55`, `ShieldChecks.cs:65`, `AuthorityAttackScenario.cs:97`) |
| Campos serializados | `CombatWorld.cs:23-27` (`catalogue`, `projectilePrefab`, `areaPrefab`, `diagnosticShader`) em `ControllerLab.unity:1329-1332`; `CombatDummy.cs:18` (`moving`) em `Target.prefab:180`; `AbilityCatalogue.cs:9` (`definitions`) em `RawAbilities.asset:15` | `CombatContractValidator.cs:20` exige os dois prefabs. Renomear quebra cena ou prefab |
| Chaves de JSON e colunas de CSV lidas pelo Python | `input_timing.py:225-226` (`trialCount`, `faults`); `authority_smoke.py:313` (`id` e `kind` do `attack.json`, `AuthorityAttackScenario.cs:21`); colunas em `Scripts/tests/test_load.py:20-26` e `test_pipeline.py:31` | Testes Python em `Scripts/tests`. Renomear DTO ou cabeçalho quebra a análise |
| Aritmética de ponto flutuante e inteiro | `AbilitySimulation.cs:163` (`surfacePoint+up-(position+up)`); `:224` (`Mathf.RoundToInt`, arredondamento ao par); `CombatContract.cs:34` (`TickRate/6`, divisão inteira) | [G] cobre `Begin`, não reescrita de expressões. Não simplificar |
| Ordem das fases de `CombatWorld.Step` | `CombatWorld.cs:115-198`; `phases=instigatorSpawn-lateBatch1` (`CombatContract.cs:45`) | Não encontrei teste de ordem dedicado (lacuna; passo 6) |
| Estado global com protocolo | `CombatQueries.BeginPass()` (`CombatWorld.cs:120`, `AuthorityChecks.cs:141`, `CombatChecks.cs:178`); `CombatWorld.Current` (`CombatWorld.cs:40`); `CombatContract._specs` (`CombatContract.cs:46`) | Não converter em instância sem medir o orçamento de consultas (`QueryBudget`) |
| Null de `UnityEngine.Object` | `CombatActor.cs:14-16, 21, 28`; `CombatContract.cs:50`; `CombatQueries.cs:25-27` | Não trocar `!x` nem `x ? :` por `is null` ou `?.`: objeto destruído só parece nulo pelo operador da Unity |
| Símbolos de compilação | No escopo: `UNITY_EDITOR \|\| CAPSULE_COMBAT_DIAGNOSTICS` (7 blocos), `CAPSULE_SMOKE_TESTS \|\| CAPSULE_COMBAT_DIAGNOSTICS` (12), `CAPSULE_SMOKE_TESTS` (9), `CAPSULE_COMBAT_DIAGNOSTICS` (2), `UNITY_EDITOR` (1). `UNITY_SERVER` não aparece no escopo; o guard de servidor do hub está em `Debug/CombatTraceHub.cs:56` | Compilar as quatro combinações (editor, player, player com diagnóstico, servidor) a cada mudança de `#if` |
| Números de contrato dentro do Identity | `CombatContract.cs:73-77` | Renomear constante é seguro; mudar valor não |
| Alocação zero no caminho quente | `CombatWorld.cs:121` e `:185` (cópias de `VictimSet`); `CombatHitSet.cs:5` (declarado sem alocação) | [G] mede só `AbilitySimulation.Begin` (`GoldenMasterChecks.cs:247`). Lacuna para `CombatWorld` e `CombatQueries` |

**Lacunas de prova.** [G] não exercita `CombatWorld.Step`, `CombatQueries`, `CombatProjectile`, `CombatArea`, `CombatHitSet`, `CombatInputCapture`, `CombatCommandDelivery`, `CombatGestureGate` nem o journal. Efeitos (`CombatEffects`, `ModifierEffects`) aparecem só nas suítes Editor (`ModifierChecks.cs:118-139` cobre `TickDot`). A lista de suítes exigidas está em `Scripts/capsule/verification.py:16`.

## 2. Achados por arquivo

### 1. AbilityCatalogue.cs (34 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (4) Limites de validação como literais (`1000`, `36000`, `3600`, `100`, `10`, `6`) | 12, 16-21 | LOW | Constantes nomeadas (`MaxDamage`, `MaxCooldownTicks` etc.), mesma lógica. [E-shield] + [G] |
| (4)(3) `d.damage<10` (Charge) repete o mínimo de carga de `Mathf.Lerp(10, …)` | 29; `AbilitySimulation.cs:224` | LOW | Um `MinChargeDamage` nos dois lugares. [G] |
| (3) Valores de ataque em três fontes: este validador, `CombatContract.Defaults()` (`CombatContract.cs:51-61`) e `RawAbilities.asset`. Batem hoje, 6 de 6 | 9, 12-30 | MEDIUM | Check no Editor que compara asset com `Defaults()`. Ponto de partida: `ShieldChecks.cs:70`. [E-shield] |
| (2) Regra de jogo (geometria do projétil, janela de canalização) dentro do ScriptableObject | 23-30 | MEDIUM | Mover as regras para classe estática pura; `Validate()` só chama. [E-shield] |
| (5) `d` e `i` curtos. `definitions` deve permanecer (campo serializado) | 9, 13-15 | LOW | Renomear só locais (`spec`). Não renomear `definitions` (`RawAbilities.asset:15`). [E-shield] |

### 2. AbilitySimulation.cs (262 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Begin` com 135 linhas e 10 parâmetros, quatro deles booleanos | 25-159 | MEDIUM | Extrair fases privadas, na mesma ordem: timers (28-37), cancelamentos forçados (42-48), fases de cast (51-63), entrada de comandos (66-106), seleção e buffer (108-140), canalização (145-158). [G] + [E-shield] + [E-mod] |
| (5) `Begin` roda a cada tick (`CapsuleMotor.cs:81`, `CombatDummy.cs:28`); o nome sugere inicialização | 25 | MEDIUM | Renomear para `Tick`, com alias de transição. [G] + compilação do Editor |
| (3) Expiração de timers repetida (`if(x>0&&tick>=x)x=0`) | 34-36 | LOW | `ExpireUntil(ref ulong until, ulong tick)`, mesma condição. [G] |
| (3) Janela de buffer repetida em cinco predicados | 79, 83, 123, 133, 137 | LOW | `IsBufferExpired(...)`, mesma aritmética. [G] |
| (3)(5) Lista de fases "Channel ou Charging" repetida | 46, 91, 141 | LOW | `IsHolding(phase)`. [G] |
| (4) Números sem nome: `6u` (23), `>3` no tipo de gatilho (76), `.0001f` (164, 200), `.5f` e `1` do posicionamento (227, 230), `.15f` (231), `10` (224), `.5f` e `0` de movimento (238-240), `+1` de `HoldGrace` (37) | listados | LOW | `ChannelCancelRecoveryTicks`, `DirectionEpsilonSq`, `PlacementTolerance`, `MinChargeDamage`, `SlowMoveScale`, `CastMoveScale`, `MaxTriggerKind`. Valores iguais. [G] |
| (4)(5) Precedência de OU lógico e E lógico sem parênteses | 133, 239 | LOW | Parênteses explícitos, mesma árvore. [G] |
| (2) Telemetria e auditoria dentro da regra (`AuthorityIngressAudit`, `InputPipelineJournal`, `AuthorityAcceptanceAudit`) | 11-15, 28-29, 72-74, 108-110, 142-143, 168-170, 188-192 | MEDIUM | Observador injetado (no-op em produção) ou `[Conditional]`. Mesma ordem de chamadas. [E-auth] + [S] |
| (3)(4) `CombatWorld.Current` seguido de `.predictionManager` repetido em cinco lugares | 15, 176, 182, 189, 219 | LOW | Método `World()` que devolve o mundo ou null. [G] + [E-auth] |
| (2) Raycast de posicionamento dentro de regra de domínio | 227-234 | MEDIUM | Consulta injetada ou função do mundo, na mesma ordem dos raios. [E-combat] |
| (1)(3) `Respawn` copia 14 valores à mão; campo novo esquecido reinicia em silêncio | 253-258 | MEDIUM | Método `CarryOverOnRespawn` com a mesma lista e teste de campo novo. [G] + [E-shield] |
| (5) `Start` devolve `bool` que nenhum chamador usa | 166; 125, 138 | LOW | Tornar `void`. [G] |
| (6) `Direction` (163): não simplificar para `surfacePoint-position`. `(a+up)-(b+up)` difere de `a-b` em float | 163-164 | HIGH se simplificado | Manter a expressão literal. [G] |

### 3. AuthorityAcceptanceAudit.cs (41 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (6) `Observe` recebe `CombatState` por valor, no servidor de smoke | 26; chamada em `AbilitySimulation.cs:189` | LOW | `in CombatState`. [E-auth] |
| (2) Escrita de CSV (`StreamWriter`) no mesmo tipo do registro | 33-38 | MEDIUM | Classe `AcceptanceCsv` separada, com cabeçalho e colunas iguais (consumidos pelos testes Python). [S] + diff byte a byte |
| (4) Capacidade `131072` literal | 21 | LOW | Constante com justificativa. [S] |

### 4. AuthorityAttackScenario.cs (149 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Update` com 89 linhas e `switch` de cerca de 35 casos por string | 58-146; switch 73-123 | MEDIUM | Tabela de casos (enum com parse de string, ou dicionário de ações); mesmos pacotes enviados. [S] (suíte `authority`) |
| (2) Reflexão em APIs internas do PurrNet (`RecordUploadedInputs`, `InputHistorySpan`, `SendInputToServer`, `SendFrameToRemote_Original_`) | 32-33, 35-49, 76-77, 127, 140 | HIGH | Isolar em `PurrNetInternals`, com verificação de versão e falha explícita. [S] |
| (3) `new CombatInput{count=1,a=command}` repetido cerca de 12 vezes | 85-111 | LOW | Helper `Single(command)`. [S] |
| (3) Montagem de wire (bool, `PredictedComponentID`, `PackedUInt`) espelha a leitura do journal | 133-138; `InputPipelineJournal.cs:125-127` | MEDIUM | Formato compartilhado ou comentário de contrato. [S] + `Scripts/tests/test_pipeline.py` |
| (4) Números e strings de caso sem nome (`255`, `256`, `4097`, `999`, `9999`, `1025`, `800`, `4096`, `512`, `1024`, `32`), e `"Near Target B"` | 69-111, 127-139 | LOW | Constantes. `4097` vira `CombatContract.MaxCoordinate+1`. Nomes de cena em constante comum. [S] |
| (6) `FindObjectsByType().First()` (LINQ) e reflexão a cada requisição | 68, 76 | LOW | Cachear. Só smoke. [S] |
| (5) Classe `Request` com `kind` em string | 21 | LOW | Enum `AttackKind` que mantém a string do JSON. [S] |

### 5. AuthorityIngressAudit.cs (72 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) Diagnóstico de servidor lê `CombatWorld.Current` e `CapsuleMotor.MoveInput` | 33, 46, 48 | MEDIUM | Receber dados por parâmetro; mover para pasta de diagnóstico. [S] |
| (4) `18` (motivos de falha), `262144` e `1` (limite de movimento) | 23, 29, 51-52 | LOW | `CombatFailureCount` derivado de `CombatFailure`; limites nomeados. [S] |
| (1)(3) `Command` mistura deduplicação, detecção de conflito e gravação | 34-47 | LOW | Separar `Deduplicate` e `Record`. [S] |
| (6) `Snapshot()` devolve o array interno `_rejections` (alias) | 31 | LOW | Copiar no snapshot (ver PD-5). [S] |
| (6) `Rejected` testa nulo; `Command` não | 33 e 46 | LOW | Mesma guarda (ver PD-6). [S] |

### 6. CombatActor.cs (46 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (6) Cada acesso a `Identity`, `Manager` e `State` faz checagens de objeto Unity. `Participates` e `Stepped` rodam várias vezes por ator por tick | 14-18, 22-30, 39-40; `CombatWorld.cs:110, 128, 190` | MEDIUM | Guardar o `PredictedIdentity` em `RefreshReferences`, mantendo a checagem Unity onde há destruição. [G] + [E-combat] + medição |
| (3) Predicado de autoridade `world==… && (isServer \|\| isVerified \|\| isOwner)` repetido em três classes | 40; `CombatProjectile.cs:32`; `CombatArea.cs:27` | LOW | Método estático compartilhado. [E-combat] |
| (5) Propriedade `hurtbox` em minúsculas; as demais usam PascalCase | 13; usos em `CombatQueries.cs:92, 118` e `CombatDebugView.cs:52` | MEDIUM | Renomear para `Hurtbox`, com alias transitório. [E-combat] |
| (1) `RefreshReferences` roda em `Awake` e em `OnEnable` (busca dupla) | 33-37 | LOW | Uma chamada por ativação. [E-combat] |
| (2) `VerifiedTargetState` (apresentação) dentro da entidade; mistura `?` de Unity com `?.` | 21 | LOW | Mover para a camada de apresentação, mantendo a semântica. [E-mod] |
| (6) `Key` lança `InvalidOperationException` (via `State`), mas `ObjectId` devolve `0` | 16-17, 28 | LOW | Documentar a diferença; não alterar. [E-combat] |

### 7. CombatArea.cs (43 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (5) `Detonate(tick)` altera estado e devolve `bool` (comando com nome de consulta) | 17-21, 37 | LOW | Renomear `TryDetonate`. [E-combat] |
| (4) `Vector3.up` (centro deslocado de 1 unidade) e `GroundBox` buscados três vezes | 31, 38 | LOW | Ler a especificação uma vez; constante para o deslocamento. [E-combat] |
| (4)(5) Argumentos posicionais `0, false` em `OverlapAttack` | 38 | LOW | Argumentos nomeados. [E-combat] |
| (3) Predicado `Stepped` duplicado | 27 | LOW | Ver `CombatActor.cs:40`. [E-combat] |
| (6) `Shape` recalcula o `CombatShape` a cada acesso; usado pela depuração (`CombatDebugView.cs:62`) | 31 | LOW | Cache opcional; só depuração. [E-combat] |

### 8. CombatCommandDelivery.cs (43 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (3) Janela de buffer (`tick - command.tick > BufferTicks`) repetida | 21 | LOW | `IsBufferExpired`. [G] nos efeitos e [N] na fila |
| (4)(5) Códigos de diagnóstico `1` (estágio) e `4` (decisão) sem nome | 24 | LOW | Enums `JournalStage` e `JournalDecision`, mesmos valores. [S] |
| (2) Regra de expiração e registro de diagnóstico no mesmo laço | 17-25 | LOW | Separar o predicado `IsExpired` e o callback de descarte. [N] |
| (5) `actorId` é `uint` e `ownerId` é `ulong` para a mesma identidade | 15, 34 | MEDIUM | Unificar depois de conferir os consumidores do journal. [S] |

### 9. CombatContract.cs (86 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1)(4) `Defaults()` é tabela de dados em código (seis ataques e `halfExtents`) | 51-61 | MEDIUM | Manter como fallback; check no Editor de asset igual a `Defaults()`. [E-shield] + [G] |
| (2) Contrato misturado com o hash SHA-256 da identidade e com Unity (`LayerMask`, `Mathf`, `Vector3`) | 68-82 | MEDIUM | Mover `Identity` para `ContractIdentity`, com os mesmos bytes. [G] (`contract.combatIdentity`) |
| (2) Dependência circular: `CombatContract` usa `TickRate`, `MaxActionAdvance` e `WorldMask` de `ControllerContract`, e o Identity entra no Fingerprint | 34, 79, 84; `ControllerContract.cs:40` | HIGH | Não mexer sem decisão de arquitetura; documentar. [G] |
| (4) Números de regra sem nome: `5*TickRate`, `TickRate/6`, `180`, `60`, `120`, `6` (Regen, HoldGrace, Buffer), `4096`, `256`, `2048`, `.15f`, `.5f` | 33-44 | LOW | Nomes com os mesmos valores; a string Identity não muda. [G] |
| (4) `(byte)id<5` depende de quantos modificadores existem | 36 | LOW | Comparar com `ModifierId.DamageOverTime`. [G] + [E-mod] |
| (5) `AbilityId.Shield` é o ID aposentado (valor 7) e colide com `CombatContract.Shield` (30) | 11, 33 | MEDIUM | Renomear o membro para `Retired7` (valor 7 fica); atualizar `CombatChecks.cs:144`, `TrainingChecks.cs:31, 55`, `ShieldChecks.cs:65` e `AuthorityAttackScenario.cs:97`. [E-shield] + [G] |
| (3) `Known` idêntico a `Primary` | 48-49 | LOW | Um só método. [G] |
| (6) `Get(id)` sem limite: `None` gera índice -1 e `Shield` gera índice 6 (PD-7) | 47 | LOW | Guarda com exceção clara; os chamadores atuais já validam. [G] + teste de `Get((AbilityId)7)` |
| (6) `HurtLayer` chama `LayerMask.NameToLayer` a cada acesso; `HitMask` é usado em toda fábrica de shape | 83-84; `CombatShape.cs:15-17` | LOW | Cache (passo 4 do topo). [E-combat] + [S] |
| (5) `Spell()` tem nome vago. `Semantics` repete constantes à mão (`tally=6`, `hurtLayer=9`) | 37, 45 | LOW | Renomear para `IsSpell`. Não gerar `Semantics` a partir das constantes sem [G]. |

### 10. CombatDummy.cs (43 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) Dummy de treino mistura patrulha, respawn, física e entrada de cast | 24-40 | MEDIUM | Separar `DummyPatrol` (puro); `Simulate` orquestra. [E-train] |
| (4) `2` (meia-largura da patrulha), `.3f` (velocidade), `1` e `-1` | 31-34 | LOW | `PatrolHalfWidth`, `TrainingDummySpeedScale`. [E-train] |
| (4)(5) `AbilitySimulation.Begin(ref combat, default, true, tick, …, false, false, false, 0)` com booleanos posicionais | 28 | LOW | Argumentos nomeados. [G] |
| (6) Lê `transform.position` como entrada da simulação | 28, 31-32 | — (aviso) | Mudar só depois de confirmar a restauração pelo PredictedTransform (H-1). |
| (5) `[SerializeField] bool moving`, serializado em `Target.prefab:180` | 18-19 | HIGH | Manter o nome; se for preciso, `[FormerlySerializedAs]`. |
| (3) Respawn reposiciona o CharacterController, com o mesmo padrão de `CapsuleMotor.cs:83` | 29-30 | LOW | Helper compartilhado. [E-train] |

### 11. CombatEffects.cs (42 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (5)(2) `CombatHit` (DTO central) está neste arquivo, não no próprio | 5-15 | LOW | Mover para `CombatHit.cs`, mesmo tipo. [G] |
| (3) `max(atual, tick+1+duração)` repetido aqui e em `ModifierEffects.cs:14-16` | 35-36 | LOW | `ExtendUntil(ref ulong, tick, duration)`. [G] + [E-mod] |
| (4) `ShieldDelayTicks+ShieldPointTicks` sem nome: por que a soma? | 25 | LOW | `ShieldRechargeStartTicks`, mesmo valor. [E-shield] |
| (2) A morte chama `ModifierEffects.ClearDot` e `AbilitySimulation.Cancel`; `ModifierEffects.TickDot` chama `Apply` daqui (ciclo) | 30-31; `ModifierEffects.cs:34` | MEDIUM | Separar `ApplyDeath` do efeito de dano; o ciclo some. [E-mod] + [E-shield] |
| (4) Literais `0` (slow, stun) e projeção XZ `new Vector3(knock.x,0,knock.z)` sem nome | 35-37 | LOW | `FlattenToGround(knock)`. [E-combat] |

### 12. CombatFailureText.cs (26 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) Texto de tela em inglês dentro do domínio de combate | 10-22 | LOW | Mover para UI ou localização, com as mesmas chaves. [N] comparando strings |
| (5) `default` cobre `None`, `Malformed`, `Sequence`, `Lifetime`, `Dead` e `QueryLimit` sem distinção | 22 | LOW | Documentar a intenção. [N] |

### 13. CombatGestureGate.cs (26 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (5) `_blockLeft` e `_left` não dizem o que bloqueiam | 7, 11-24 | LOW | `_ignoreUntilRelease`, `_leftWasDown`. [N] |
| (3) `!overUi && !blocked` repetido em Press, Release e Held | 19-21 | LOW | `bool allowed = !overUi && !blocked;`. [N] |
| (6) Classe pura, sem Unity: pode ser testada de forma exaustiva | 11-24 | — (aviso) | Tabela exaustiva (entradas × estado anterior) antes de mexer. [N] |

### 14. CombatHitSet.cs (38 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (4) Constantes de hash sem nome (`73856093`, `19349663`, `83492791`, `2654435761`, `16777619`, `2166136261`) | 28 | LOW | Constantes nomeadas. O resultado não depende do hash (seção 3). [N] com chaves repetidas |
| (6) Verificação de potência de 2 em tempo de execução sobre constante | 20 | LOW | Remover ou trocar por checagem de compilação. [N] |
| (5) `Result` aninhado com nome genérico (`Added`, `Duplicate`, `Full`) | 8 | LOW | `AddOutcome`. [N] |
| (2) Regra de deduplicação implícita: source, target, activation, pulse e ability entram; damage e knock não | 10-16, 27 | LOW | Comentar a regra e testar dois hits com dano diferente. [N] |

### 15. CombatInputCapture.cs (119 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) Captura de hardware (Keyboard, Mouse, Camera, Physics, Time, LabUiInput) misturada com a máquina de comandos (sequência, equip, modificador, buffer) | 31-116 | MEDIUM | Separar `CombatIntentMachine` (puro, recebe amostra) de `UnityIntentSampler`. [N] antes |
| (1) `Capture` com 49 linhas; `Seed` com seis atribuições numa linha | 60-108; 29 | MEDIUM | Extrair `ApplyEquip`, `ApplyModifier`, `ApplyGesture`. [N] |
| (4) `200` (alcance do raio), `.01f` (roda), `5`, `1` e `%6` (roda), `-1` (quadro sem valor) | 18, 37, 81-82 | LOW | `AimMaxDistance`, `ScrollDeadzone`, `PrimaryAbilityCount`, `FrameUnset`. [N] |
| (3) Janela de buffer (70, 90, 95) e predicado `blocked` (68 e 113) repetidos | 68, 70, 90, 95, 113 | LOW | `IsBufferExpired`, `IsBlocked(state)`. [N] |
| (5) `_desired`, `_requested`, `_desiredModifier`, `_requestedModifier`, `k`, `m` | 12, 15, 67 | LOW | `_pendingEquip`, `_keyboard`, `_mouse`. [N] |
| (2) Código `4` para fila cheia é lido como expiração (PD-2) | 53-56 | LOW | Escolher código novo só com decisão de produto. [S] |

### 16. CombatLoadScenario.cs (125 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `ReadIntent` com 47 linhas e três modos (burst, sonda, mixed) | 70-116 | MEDIUM | Estratégia por modo, na mesma ordem. [S] |
| (2) A sonda de tempo decide o press dentro do produtor de intenção | 78-83; `InputTimingProbe.cs:31-36` | MEDIUM | Injetar a fonte de intenção. [S] |
| (4) Cronograma sem nome: `180`, `11`, `120` (76), `18` e `5` (88), `6`, `5` e `%6` (92-96), `125`, `30`, `100` (105), `48` e `66` (109-112), `160`, `8`, `4` (113-114) | listados | LOW | Constantes. `BoltManaCost` vem de `CombatContract.Get(Bolt).cost` (valor 5 hoje). [S] |
| (3) Array `Skills` repetido em três cenários | 23; `CombatSmokeScenario.cs:42`; `ModifierSmokeScenario.cs:25` | LOW | Um `SmokeSkills` compartilhado. [S] |
| (3)(5) Três fábricas `Command` com assinaturas diferentes | 37; `CombatSmokeScenario.cs:113`; `ModifierSmokeScenario.cs:40` | MEDIUM | Fábrica única com nomes de parâmetro. [S] |
| (6) `GameObject.Find` a cada tick enquanto `_target` é nulo; `GetComponent` repetido em `Press` | 92; 42-45 | LOW | Buscar uma vez e guardar o `CombatActor`. [S] |
| (1) `Reset` com cerca de 20 atribuições numa linha | 35 | LOW | Quebrar por grupo de estado. [S] |

### 17. CombatPhaseProbe.cs (30 linhas) — `#if UNITY_EDITOR`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1)(5) Fixture de fase, marcada como removida do laboratório salvo; sem referência em `.cs`, `.unity` ou `.prefab` | 1, 7 | LOW | Remover o arquivo e o `.meta` depois de conferir com busca. [E-combat] compila no Editor |
| (6) `peer.currentState.received++` escreve no estado preditivo de outro objeto em `LateSimulate` | 24 | — (aviso) | Não usar se for mantido. |
| (5) `predictionManager.localTick` aqui e `localTickInContext` no mundo | 20; `CombatWorld.cs:117` | LOW | Confirmar a intenção antes de tocar. |

### 18. CombatProjectile.cs (62 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Step` com 24 linhas e quatro caminhos de término iguais (`initialized=false; Trace; Delete; return`) | 36-59 (40, 47, 55) | LOW | Método `Terminate(...)`. [E-combat] + [E-train] |
| (2) Projétil resolve colisão e dano (`AddHit`) no próprio objeto | 36-59 | MEDIUM | Mover a decisão para o mundo; o objeto só se move. [E-combat] |
| (4)(6) `-1` como "sem histórico" (45); `.000001f` (43); `0, 0` (54) | 43-45, 54 | LOW | `NoHistory` e `DistanceEpsilon`. [E-combat] |
| (6) `s.left--<=0` altera o contador dentro da condição; a comparação usa o valor antes do decremento | 43 | LOW | Separar o decremento, mantendo o valor comparado. [E-combat] |
| (6) Usa `transform.position` como entrada da simulação | 44, 52-58 | — (aviso) | Ver H-1. |
| (5) `Data.BeginTick` ativa o projétil e devolve false se não inicializado | 22-26 | LOW | Renomear `TryActivateTick`. [E-combat] |

### 19. CombatQueries.cs (123 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Query` com 44 linhas e quatro saídas de falha iguais (`Overflows++; failure=QueryLimit; return 0`) | 53-96 (70, 72, 80, 82) | MEDIUM | Método `Fail(...)` e um `Collect` por fase. [E-combat] + [E-auth] |
| (3) Retry "buffer pequeno, depois grande, com `Budget`" duplicado nas fases de overlap e de cast | 67-70, 77-80 | LOW | Método genérico `CollectWithRetry`. [E-combat] |
| (3)(4) Três ordenações: insertion sort (85), `Compare` (36-43) e três insertion sorts em `CombatWorld` (112, 150, 200) | 36-43, 85 | LOW | Um ordenador por chave. [E-combat] |
| (4) `64` (16-17), `.000001f` (74, 120) e `-1` implícito de histórico | 16-17, 74, 120 | LOW | Constantes nomeadas. [E-combat] |
| (6) `GetComponent<Hurtbox>()` a cada collider de cada consulta | 26 | LOW | `TryGetComponent`, mesma semântica. [E-combat] |
| (6) Estado estático (`Work`, `Overflows`, buffers) é um protocolo com `BeginPass()` | 16-22 | HIGH | Documentar; não converter sem medir o orçamento. [E-combat] |
| (5)(2) `CombatContact` mora aqui; `Contact(i)` não confere `count` | 6-13, 44 | LOW | Mover o tipo; guarda em `Contact`. [E-combat] |

### 20. CombatShape.cs (24 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (4) `radius<=10` (20) e `.001f` de quaternion (22) sem nome | 20, 22 | LOW | `MaxShapeRadius`, `QuaternionNormTolerance`. [E-combat] |
| (6) `CombatContract.HitMask` (com `NameToLayer`) em cada fábrica | 15-17 | LOW | Cache (passo 4). [E-combat] + [S] |
| (5) `Ray(from, to, radius)` devolve `ShapeKind.Sphere` quando `radius>0` | 15 | LOW | Fábrica `Sphere` separada, com a mesma saída. [E-combat] |
| (6) `Valid` depende da ordem de `ShapeKind` (intervalo de `Ray` a `Box`) | 19 | LOW | Comentar ou comparar explicitamente. [E-combat] |

### 21. CombatSmokeScenario.cs (138 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Read` com 57 linhas: sequência, alvo, movimento, asserções e cronômetros | 56-112 | MEDIUM | Separar `Approach`, `AssertOutcome` e `WaitTicks(ability)`. [S] |
| (2) Cenário depende de outros cenários (`ModifierSmokeScenario.Enabled` em 54, 59, 118; `CombatLoadScenario.Enabled` em 122) | 54, 59, 118-122 | MEDIUM | Despachante único de cenário. [S] |
| (6) `File.Exists` a cada tick até a aprovação (71) e argumentos lidos a cada tick (67, 71, 74) | 67, 71, 74 | LOW | Ler argumentos uma vez; checar o arquivo a cada N ticks. [S] |
| (4) Números sem nome: `2` s (63), `2` m (91), `30` (74), `600` (105), `100/90/90/70` (104), `42` e `60` (100-101), `10` (75) | listados | LOW | Constantes e `WaitTicks(ability)` com `switch`. [S] |
| (3)(5) Três fábricas `Command` com assinaturas diferentes (ver passo do cenário de carga) | 113-114 | MEDIUM | Fábrica única. [S] |
| (5)(6) `Sequence` colide com o conceito de número de sequência de comando; `Command` altera `_requestedTick` | 42, 113-114 | LOW | Renomear para `AbilityOrder`; separar o efeito colateral. [S] |
| (4) `#if CAPSULE_COMBAT_DIAGNOSTICS` dentro de `Report` muda o JSON entre builds | 34-37, 129-133 | MEDIUM | Decidir se o schema é fixo. Mudar o formato exige revisar os consumidores. [S] |
| (6) LINQ no `Snapshot` | 122 | LOW | Laço sobre lista pré-alocada. [S] |

### 22. CombatState.cs (109 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `CombatState` com 47 campos num struct só (cast, cooldowns, buffer, vítimas, movimento, estatísticas) | 51-77 | HIGH | Não dividir o struct: ele é o layout de rede e de rollback. Agrupar só por documentação e métodos. [G] |
| (3) Mapeamento `AbilityId` → campo repetido em `AbilityCooldowns` (46-48) e `AbilityTally` (82-84) | 46-48, 82-84 | MEDIUM | Função `Slot(id)` compartilhada; os campos não mudam. [G] |
| (3) Empacotamento de `life` nos 32 bits altos e `id` nos baixos, repetido | 94, 98 | LOW | `static ulong Pack(ActorKey)`. [G] |
| (6) `CombatInput.Set(i)` aceita `i>=3` e grava em `d` sem limite | 31 | LOW | Guarda de índice (uso atual seguro: count até 4). [G] |
| (4) `life=1` e `equipped=AbilityId.Bolt` em `Initial` sem nome | 71 | LOW | `FirstLifeId` e `DefaultEquipped`. [G] |
| (4)(2) `16` de `VictimSet` (92, 97, 99) não está vinculado a `CombatContract.MaxVictims` (39) | 39, 88-99 | MEDIUM | Checagem no Editor ou constante única derivada. [E-combat] |
| (6) `VictimSet` com 16 campos e `switch` por índice: não trocar por array (alias e alocação; comentário na linha 86) | 86-102 | HIGH | Manter. [E-combat] |
| (6) `CombatCommand buffered` dentro do estado de rollback | 65 | HIGH | Manter no layout. [G] |

### 23. CombatWorld.cs (292 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Step` com 84 linhas: golpe corpo a corpo, raios, projéteis, áreas, deduplicação, aplicação, overflow e DoT | 115-198 | MEDIUM | Extrair `ApplyStrikeWindow`, `CollectStepped`, `ResolveHits`, `ApplyOverflow` e `TickDots`, na mesma ordem. Antes: passo 6. [E-combat] + [E-auth] + [E-train] |
| (2) Classe deus: 292 linhas e cerca de 22 métodos (registro, fábricas, capacidade, histórico de lag, dano, rastreamento, singleton) | 9-290 | HIGH | Extrair `CombatSpawner` (SpawnBolt, SpawnArea, Capacity) e `HitLedger` (AddHit, `_hits`, `_hitSet`, aplicação). [N] + [E-combat] |
| (2) Regra de jogo nas fábricas: `fullCharge` (224) e `detonate` (233) | 224, 233 | MEDIUM | Calcular em `AbilitySimulation` (função pura). [G] |
| (3) Contagem por ator de projéteis e de áreas, em laços quase iguais | 91-94, 98-101 | LOW | Helper de contagem sem delegate. [E-train] |
| (3) Coleta de projéteis e de áreas, em laços quase iguais | 142-146, 147-149 | LOW | `CollectStepped`. [E-combat] |
| (3) `Trace` chamado cinco vezes com argumentos quase iguais em `OverlapAttack` | 252, 263, 267, 273, 275 | LOW | Variável local com os argumentos comuns, ou `[Conditional]` (passo 3). [E-combat] |
| (4) `-1050` (8), `1.2f` (133), `-1` (241, 251), `0` e `true` posicionais (136) | 8, 133, 136, 241, 251 | LOW | `StrikeForwardOffset`, `NoHistory` e argumentos nomeados. [E-combat] |
| (3)(6) Deduplicação por varredura O(n²) com até 256 contatos | 255-261 | MEDIUM | Ordenar e varrer com o mesmo desempate. [E-combat] + [E-auth] |
| (6) `Physics.SyncTransforms()` a cada `Step`: a ordem é crítica | 125 | HIGH | Documentar; não mover. [E-auth] |
| (6) `RayHistory` percorre todos os `CombatActor.Actors`, não só os participantes | 67-76 | MEDIUM | Equivalência não é trivial; só mudar com teste. [E-auth] |
| (6) Argumentos de `Trace` são avaliados mesmo sem diagnóstico (structs `CombatContact` e `CombatShape`) | 285-290 | LOW | `[Conditional("UNITY_EDITOR"), Conditional("CAPSULE_COMBAT_DIAGNOSTICS")]` em `Trace`. Compilar as combinações. [E-combat] |
| (3)(4) Três ordenações por inserção com chaves diferentes (`ObjectId` nos atores; `id.objectId` nos projéteis e áreas) | 112, 150, 200 | LOW | Um helper por chave. [E-combat] |
| (5) `Current` singleton; `Simulate` vazio; `Update` só drena o hub | 40, 57-63 | LOW | Documentar. [E-combat] |

### 24. Hurtbox.cs (37 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) `Historical` mistura forma, validação de escala e consulta de lag-comp, com dois `out` | 27-35 | MEDIUM | Retornar struct de resultado. [E-combat] + [E-auth] |
| (5) Propriedade `Collider` (tipo `CapsuleCollider`) oculta o tipo `UnityEngine.Collider` | 10 | MEDIUM | Renomear para `Capsule` (usos em `CombatQueries.cs:118` e `Debug/CombatTraceHub.cs:147`). [E-combat] |
| (6) Comparação entre `double` e `ulong` (`predictionTick < Actor.State.lifeStart`) | 30 | LOW | Conversão explícita, mesmo valor. [E-auth] |
| (4) `.5f` (24) e `.000001f` (34) sem nome | 24, 34 | LOW | Constantes. [E-combat] |
| (6) `Shape` ignora escala que `Historical` exige (PD-8) | 13-20, 34 | LOW | Ver seção 3. |

### 25. InputPipelineJournal.cs (246 linhas) — `#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1)(2) Classe de 246 linhas: armazenamento, decodificação de pacote, CSV, JSON, argumentos de linha de comando e diagnóstico de processo | 14-243 | MEDIUM | Separar `JournalStore`, `JournalCodes` e `JournalExport`, com cabeçalhos iguais. [S] + `Scripts/tests/test_pipeline.py` |
| (4) Códigos de estágio e decisão sem nome: `9` (187, 194), `32` (187), `1` (154, 194), `0` (`Command(0, …)`), e a legenda em string | 154, 187, 194, 241 | MEDIUM | Enums `JournalStage` e `JournalDecision`; `RejectionDecisionBase = 32`. [S] |
| (4) Capacidades `2097152` e `65536`; `"server"`, `"client"`, `"session"`, `"-capsuleInputTrace"` | 36-37, 60, 68, 76, 84 | LOW | Constantes. [S] |
| (2) Decodifica `CapsuleMotor.MoveInput` a partir do formato de rede do motor | 118-127 | MEDIUM | Mover a decodificação para o módulo do motor. [S] |
| (6) `catch { _faults++; }` engole a exceção sem guardar o tipo | 131 | LOW | Guardar o último erro no relatório. [S] |
| (3) Colunas do CSV escritas duas vezes (cabeçalho na linha 223 e formato da linha na 227) | 223, 227 | LOW | Uma lista de colunas para os dois. [S] + diff byte a byte |
| (6) `Marshal.SizeOf<Entry>()` a cada `Snapshot` (reflexão) | 199 | LOW | Calcular uma vez. [S] |
| (6)(2) Contexto estático (`_hasContext`, `_contextCommand`) acoplado à ordem de chamadas de `AbilitySimulation` | 172-181 | HIGH | Passar o contexto por parâmetro. [S] |
| (5) `command = 1` e `validAim ? 1 : 0` como flags numéricos | 154, 162 | LOW | Enum `RecordKind`; `Convert.ToByte`. [S] |

### 26. InputTimingProbe.cs (66 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (2) Sonda de tempo é MonoBehaviour dentro de Runtime/Combat; cria GameObject em runtime e decide o consumo de input | 25-36 | MEDIUM | Mover para a pasta de smoke; injetar o consumo. [S] |
| (6) `Directory.GetFiles` a cada `LateUpdate` enquanto ocioso: I/O no trecho que a sonda mede | 43-47 | MEDIUM | Varrer a cada N quadros muda a medição; validar em [S]. |
| (4) `1000` (50), `32` (22), `5` (34, custo do Bolt), `"client1"` (27, 58, 61), `32000` (11) | listados | LOW | Constantes. O custo do Bolt vem do catálogo. [S] |
| (5) Nomes abreviados (`_trial`, `stallMs`, `tickBefore`) e `_trial=-1` | 14-23 | LOW | Renomear, mas manter os nomes do JSON (`trials`, `trialCount`, `faults`), lidos em `input_timing.py:225-226`. [S] |
| (6) `Thread.Sleep` em `LateUpdate` (intencional, injeta atraso) | 54 | — (aviso) | Manter e documentar. |

### 27. ModifierEffects.cs (43 linhas)

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (3) `tick+1+duração` com `Math.Max` (14-16), mesmo padrão de `CombatEffects.cs:35-36` | 14-16 | LOW | `ExtendUntil` comum. [E-mod] |
| (4) `3` (máximo de pulsos por chamada) sem nome | 31 | LOW | `MaxDotPulsesPerTick`. [E-mod] |
| (5) `ModifierEffects.Apply` tem o mesmo nome de `CombatEffects.Apply` (`CombatEffects.cs:18`) | 9 | MEDIUM | Renomear para `ApplyStatus`; usos em `ModifierChecks.cs:131-139`. [E-mod] |
| (2) Ciclo `CombatEffects` ↔ `ModifierEffects`: `TickDot` chama `Apply`, que chama `ClearDot` | 34; `CombatEffects.cs:30` | MEDIUM | Ver `CombatEffects.cs`. [E-mod] |
| (6) `TickDot` grava `source` de saída mesmo quando limpa o DoT | 25, 38 | — (aviso) | Documentar; consumido em `CombatWorld.cs:191-195`. |

### 28. ModifierSmokeScenario.cs (140 linhas) — `#if CAPSULE_SMOKE_TESTS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (1) `Read` com 90 linhas: preparação de tiro, alvo, matriz de 33 casos, asserções e relatório | 47-136 | MEDIUM | Separar `PrepShot`, `CaseMatrix` (tabela: ataque, modificador, espera, dano esperado) e `Assert`. [S] |
| (4) Índices da matriz sem nome: `33` (26, 36), `30` a `32` (71-74), `6` e `5` (72-73), `7` e `6` (78), `8` (89), `42` e `72` (101-102), `80`, `14`, `8` (110), `260`, `300`, `230`, `190`, `130` (122), `600` (67, 123), `3` (127), `7` (132) | listados | LOW | Tabela de casos com nomes; valores iguais. [S] |
| (4) `CombatContract.DotDamage*3` (127): o `3` é `DotTicks/DotInterval` (180/60) | 127 | LOW | Usar as constantes. [E-mod] |
| (3) `Skills` (25) igual ao dos outros cenários | 25 | LOW | `SmokeSkills` compartilhado. [S] |
| (6) `_target.name != targetName` e `GameObject.Find` no caminho por tick | 56-57 | LOW | Guardar a referência; comparar uma vez. [S] |
| (5) `_stage/6` e `_stage%6` codificam a matriz em aritmética | 72-74 | LOW | Tabela de casos. [S] |

### 29. SmokeMonotonicClock.cs (41 linhas) — `#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS`

| Achado | Linha | Risco | Passo sugerido (prova) |
|---|---|---|---|
| (6) Inicializador estático chama `QueryPerformanceFrequency` quando não é Linux; em macOS isso tende a falhar no inicializador | 13-14, 19-26 | LOW (se macOS for alvo) | Checar `OSPlatform.Windows` explicitamente e lançar exceção clara. [S] |
| (4) `1_000_000_000L` repetido | 22, 33 | LOW | `NanosPerSecond`. [S] |
| (2) P/Invoke de relógio dentro de Runtime | 13-16 | LOW | Mover para a pasta de diagnóstico. [S] |

## 3. Possíveis defeitos

Itens com evidência de código. Nenhum foi corrigido aqui (a revisão não propõe mudança de comportamento).

| ID | Achado | Evidência | Gravidade | Como confirmar |
|---|---|---|---|---|
| PD-1 | NRE latente em `AddHit` quando o alvo é nulo | `CombatContract.cs:50` devolve `true` se `!target`; `CombatWorld.cs:279-280` lê `target.Key`. Chamadores atuais protegem: `CombatWorld.cs:246, 257-258` e `CombatProjectile.cs:54` | Baixa (latente) | Teste unitário chamando `AddHit` com alvo nulo |
| PD-2 | Recusa por fila cheia gravada como decisão 4 ("old/pruned") | `CombatInputCapture.cs:53-56`; legenda em `InputPipelineJournal.cs:241`; expiração também usa 4 (`CombatCommandDelivery.cs:24`) | Baixa (diagnóstico) | Ver como `Scripts/capsule/s4a.py` trata a decisão 4 |
| PD-3 | Exceção de JSON fora do `try` no harness de ataque | `AuthorityAttackScenario.cs:62` captura só `IOException`; o `try` começa na linha 65. Com `attack.json` persistente, pode repetir a cada chamada | Baixa | Conferir o comportamento de `JsonUtility.FromJson` com JSON inválido na versão instalada |
| PD-4 | `Substring` sem guarda de tamanho | `CombatLoadScenario.cs:76` (`role.Substring("client".Length)`). Papel com menos de 6 caracteres (ex.: "host") lança exceção. Papéis atuais não disparam; origem em `CapsuleSmokeAgent.cs:83` | Baixa | Teste com papel "host" |
| PD-5 | Snapshot com alias do array interno; `Rejected` sem guarda de nulo | `AuthorityIngressAudit.cs:31` (mesma referência) e `:33` (`_rejections.Length` sem checar nulo). `Reset()` é chamado em `CapsuleSmokeAgent.cs:81`, antes das rejeições no fluxo atual | Baixa (diagnóstico) | Guardar um `Report`, forçar rejeição e comparar |
| PD-6 | Guarda desigual de `CombatWorld.Current` | `AuthorityIngressAudit.cs:46` não checa nulo; `:33` e `InputPipelineJournal.cs:192` checam | Baixa (diagnóstico) | Chamar `Observe` sem mundo ativo |
| PD-7 | `CombatContract.Get` sem limite | `CombatContract.cs:47`: `None` gera índice -1; `Shield` gera índice 6 | Baixa (latente) | Testes com `Get(AbilityId.None)` e `Get((AbilityId)7)` |
| PD-8 | Escala do hurtbox tratada de forma desigual | `Hurtbox.cs:23-25` (caminho ao vivo ignora escala) e `:34` (`Historical` exige escala 1). O dano usa `Historical` (`CombatQueries.cs:92`), então escala diferente vira `HistoryUnavailable`, não dano errado. O caminho ao vivo alimenta `Debug/CombatTraceHub.cs:147, 157` e `Debug/CombatDebugView.cs:52` | Baixa (traço e visual) | Hurtbox com escala diferente de 1 e comparar o traço |
| PD-9 | Parâmetro de duração do soak usado só como flag | `CombatSmokeScenario.cs:74`: `seconds` só é testado com `> 0`; o valor não limita a duração | Baixa | Confirmar que o encerramento é externo |

**Hipóteses a confirmar (sem prova no código):**

- **H-1 (determinismo):** `CombatDummy.cs:28, 31-32` e `CombatProjectile.cs:44, 52-58` leem e escrevem `transform.position` dentro da simulação. É seguro só se o PredictedTransform restaurar a posição no rollback. Não verificado: o pacote está em `Packages/dev.purrnet.purrdiction`.
- **H-2 (DoT):** o DoT começa em `tick + DotInterval` e os status em `tick + 1 + duração` (`ModifierEffects.cs:14-19`; `CombatEffects.cs:35-36`). `ModifierChecks.cs:119` fixa "first DoT tick is2". Provavelmente intencional; confirmar contra `Semantics`.

**Verificados e descartados:**

- *Dupla assinatura do `observed` no journal* (`InputPipelineJournal.cs:69`): `InputPipelineDiagnostics.Reset()` zera `observed` antes de cada `Begin` (`Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputDiagnostics.cs:20-23`). Os dois pontos de entrada são mutuamente exclusivos por `#if` (`CapsuleSmokeAgent.cs:88`; `LabSessionBootstrap.cs:134`).
- *`Cast` trata Capsule como SphereCast* (`CombatQueries.cs:110-112`): inativo. Capsule é criado com `swept=false` (`CombatShape.cs:17`), então não entra na varredura.
- *Underflow em `tick - command.tick`* (`CombatCommandDelivery.cs:21`): a checagem `command.tick > tick` vem antes.
- *`CombatHitSet` com `Full` antes da hora* (`CombatHitSet.cs:30`): a sondagem linear percorre os 4096 slots, então `Full` só ocorre com a tabela cheia; o resultado não depende do hash.

## 4. Top 10 passos de refactor (valor / risco)

Ordem: primeiro os de risco LOW com valor alto. O passo 6 é pré-requisito do passo 10.

**1. Nomear constantes e sentinelas, sem mudar valores (LOW).**
- Problema: literais de regra e sentinelas espalhados.
- Evidência: `AbilitySimulation.cs:23, 224`; `ModifierEffects.cs:31`; `CombatWorld.cs:133, 241`; `CombatQueries.cs:74`; `AbilityCatalogue.cs:16-21`; `InputTimingProbe.cs:34` (o `5` repete o custo do Bolt).
- Benefício: uma fonte por regra; evita divergência que já existe.
- Custo: baixo. Alternativa: manter literais com comentário.
- Prova: [G] (Identity e fuzz iguais), [E-combat], [E-mod].

**2. Helpers de tempo: `ExpireUntil`, `ExtendUntil`, `IsBufferExpired`, `IsHolding` (LOW nos efeitos e na simulação; MEDIUM no input).**
- Evidência: `AbilitySimulation.cs:34-36, 79, 83, 123, 133, 137`; `CombatEffects.cs:35-36`; `ModifierEffects.cs:14-16`; `CombatCommandDelivery.cs:21`; `CombatInputCapture.cs:70, 90, 95`.
- Benefício: uma regra de janela, testável; nove cópias viram uma.
- Custo: baixo. Alternativa: manter as cópias.
- Prova: [G], [E-mod], [E-shield]; no input, [N].

**3. `[Conditional]` em `CombatWorld.Trace` (LOW).**
- Evidência: `CombatWorld.cs:285-290`; chamadas em `244` e `252-275`; cada chamada copia `CombatContact` e `CombatShape`.
- Benefício: nenhum custo de argumento em build de jogador; menos `#if` nos chamadores.
- Custo: baixo. Alternativa: manter o `#if` em cada chamador.
- Prova: compilar player sem e com diagnóstico; [E-combat]; medir alocação no profiler.

**4. Cachear `HitMask` e `HurtLayer` (LOW).**
- Evidência: `CombatContract.cs:83-84`; `CombatShape.cs:15-17`; `CombatProjectile.cs:44`; `CombatWorld.cs:134, 239`; `Hurtbox.cs:25`.
- Benefício: remove uma busca nativa por fábrica de shape; o projétil faz uma por tick.
- Custo: baixo. A inicialização precisa das layers carregadas: usar cache preguiçoso.
- Prova: `CombatContractValidator.ValidateLab` (`HurtLayer == HurtboxLayer`), [E-combat], [S].

**5. Remover `CombatPhaseProbe.cs` (LOW).**
- Evidência: `CombatPhaseProbe.cs:1, 7`; sem referências em `.cs`, `.unity` ou `.prefab`.
- Benefício: remove código morto do Runtime.
- Custo: baixo. Remover também o `.meta`.
- Prova: compilar o Editor; busca pelo nome.

**6. Criar prova de mundo antes de mexer em `CombatWorld` (LOW; habilita o 10).**
- Problema: [G] não exercita `Step`, consultas, projéteis nem áreas.
- Evidência: `GoldenMasterChecks.cs:137-157` (o fuzz chama só `Begin`, `Respawn` e `Movement`); a medição de alocação cobre só `Begin` (`GoldenMasterChecks.cs:247`).
- Benefício: sem ela não há prova de equivalência para o mundo.
- Custo: médio (cena de teste, Physics determinístico).
- Alternativa: só suítes Editor (asserts, sem hash de estado).
- Prova: [N], um hash do estado do mundo por tick, com seeds fixas, gravado antes de qualquer mudança.

**7. Quebrar `AbilitySimulation.Begin` em fases nomeadas e renomear para `Tick` (MEDIUM; coberto por [G]).**
- Evidência: `AbilitySimulation.cs:25-159`; chamadas em `CapsuleMotor.cs:81` e `CombatDummy.cs:28`.
- Benefício: é o maior método do escopo e o núcleo que o [G] já protege.
- Custo: médio. Alternativa: só renomear (passo 1).
- Prova: [G] (8000 ticks por seed; alocação medida em 200000 chamadas, `GoldenMasterChecks.cs:29`); [E-shield]; [E-mod].

**8. Separar `CombatInputCapture` em máquina pura e amostrador Unity (MEDIUM).**
- Evidência: `CombatInputCapture.cs:31-116` (Unity e comandos no mesmo tipo). `CombatGestureGate.cs` já é puro e serve de modelo.
- Benefício: as regras de equip, modificador e buffer deixam de depender de Unity e ganham teste.
- Custo: médio. Alternativa: testes em modo Editor com entrada simulada.
- Prova: [N], tabela exaustiva do gate e sequências de intenção gravadas antes e depois.

**9. Consolidar a matriz de `#if` (MEDIUM).**
- Evidência: `UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS` aparece em 7 blocos do escopo e 21 no projeto, incluindo `ControllerContract.cs:15-19` e `Debug/CombatTraceHub.cs:1`.
- Benefício: um símbolo derivado impede divergência entre arquivos.
- Custo: médio (compilar quatro combinações). Alternativa: script que lista as combinações.
- Prova: build matrix (editor, player, player com diagnóstico, servidor) e [G].

**10. Separar `CombatWorld.Step` e extrair `CombatSpawner` e `HitLedger` (HIGH).**
- Evidência: `CombatWorld.cs:115-198` (84 linhas), `201-234` (fábricas), `277-283` (AddHit), `152-186` (rollback).
- Benefício: maior redução da superfície de mudança no escopo.
- Custo: alto. A ordem das fases e o rollback são contratos (`Semantics`, `CombatContract.cs:45`).
- Alternativa: extrair só métodos privados (risco MEDIUM).
- Prova: passo 6, mais [E-combat], [E-auth], [E-train] e [S] (relatório do cenário de carga igual antes e depois).

## 5. Limites desta revisão

- Revisão estática. Nenhum teste ou build foi executado; as provas são indicadas, não rodadas.
- Arquivos fora do escopo foram lidos só para dependências: `ControllerContract.cs`, `Debug/CombatTraceHub.cs`, `CapsuleSmokeAgent.cs`, `LabSessionBootstrap.cs`, `Packages/dev.purrnet.purrdiction` (`PredictionManager.InputDiagnostics.cs`), `Assets/Game/Editor` (checks e golden), `Scripts/capsule` e `Scripts/tests`.
- O comportamento de `PredictedTransform` no rollback, de `JsonUtility` com JSON inválido e de `Mathf.RoundToInt` depende da versão instalada. Esses pontos ficaram como hipótese (H-1, PD-3).
- O golden master só existe a partir do commit `3c72c92`. Antes dele, não havia prova automatizada de equivalência para o núcleo de combate.
