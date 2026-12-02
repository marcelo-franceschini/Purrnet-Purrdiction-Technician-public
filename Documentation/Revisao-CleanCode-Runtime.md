# Revisão de clean code: Assets/Game/Runtime (arquivos diretos)

- **Data:** 2026-12-02
- **Base:** HEAD `3c72c92` (branch `refactor/clean-architecture`). No início da revisão a base era `73a7ea0`, com o golden master ainda não commitado (`Assets/Game/Editor/GoldenMasterChecks.cs`, `Scripts/capsule/golden.py`, `Scripts/golden/`, entre outros). Esse trabalho foi commitado em `3c72c92` durante a revisão. Os 13 arquivos do escopo não mudaram entre `73a7ea0` e `3c72c92`, e a árvore de trabalho está limpa.
- **Nível de revisão:** lido (análise estática do código-fonte). Nenhum build, suíte Unity ou smoke foi executado. Os itens marcados como "a confirmar" dependem de verificação por execução.
- **Alteração no repositório:** apenas este relatório foi criado.

## 1. Escopo e método

**Incluídos (13 arquivos):**
- `Assets/Game/Runtime/` (diretos): CapsuleInputReader, CapsuleMotor, CapsulePawnView, CapsuleSimulation, CapsuleSmokeAgent (compilado só com `CAPSULE_SMOKE_TESTS`), ControllerContract, DummyDamageNumbers, InputCaptureClock, IsometricCamera, LabUiInput, LocalLabAuthenticator.
- `Assets/Game/Runtime/Debug/`: CombatDebugView, CombatTraceHub.

**Excluídos:** LabSessionBootstrap.cs, SessionOverlay.cs, `Session/`, `Combat/`. Não há arquivos `SessionConfig*` diretamente em `Runtime/`.

**Categorias:** (1) métodos longos (acima de 40 linhas) e classes grandes; (2) responsabilidades misturadas e camadas; (3) duplicação; (4) números e strings mágicos; (5) nomes; (6) hot path e contratos que a refatoração não pode quebrar; (7) passo sugerido com risco.

**Risco** (coluna Risco): risco de regressão ao aplicar o passo. Nas linhas da categoria (6), é o risco de quebrar a restrição se ela for ignorada.
- **LOW:** mudança local, sem alterar valor, ordem ou contrato. Coberta por compilação e pela suíte relacionada.
- **MEDIUM:** altera contrato interno, vários chamadores ou ordem de chamadas. Exige suíte e comparação de saída.
- **HIGH:** altera ordem de operações de ponto flutuante, layout de rede ou de estado, fingerprint ou ordem de execução. Exige teste bit a bit e, quando há rede, verificação multiplayer.

**Classificação:** os achados das seções 3 e 6 são recomendações (estrutura, nomes, constantes). Possíveis defeitos estão separados na seção 4. Preferências de estilo estão nas categorias (4) e (5), sem risco de comportamento.

## 2. Restrições que qualquer refatoração deve preservar

1. **Fingerprint.** `ControllerContract.Fingerprint` (ControllerContract.cs:29-43) depende da ordem do array de floats (34-36), da string com tokens fixos (37-38) e do formato `R` invariante. Inclui `CombatContract.Identity` (ControllerContract.cs:40), calculada a partir de `_specs` (CombatContract.cs:68-80). `_specs` é alterado por `Install` (CombatContract.cs:62-65), chamado em `CombatWorld.Awake` (CombatWorld.cs:44). Verificação: golden `contract.fingerprint` (`Scripts/golden/golden-master.json`).
2. **Layout de rede e de estado.** `MoveInput` e `MoveState` (CapsuleMotor.cs:15-34), `LabAdmission` (ControllerContract.cs:65-69), `LabDenial : byte` (ControllerContract.cs:63), `CombatTraceRecord` e `CombatTracePacket` (CombatTraceHub.cs:12-31). Ordem, nomes e tipos fazem parte do protocolo. Mudança exige bump de schema (`moveSchema=2`, `stateSchema=2`, ControllerContract.cs:38), revisão de fingerprint e verificação multiplayer (CONTRIBUTING).
3. **Campos serializados** usados por prefab e cena: `worldLayers` (CapsuleMotor.cs:14; `PlayerCapsule.prefab`), `graphics` (CapsulePawnView.cs:9; `PlayerCapsule.prefab`), `elevation`, `azimuth`, `distance`, `fieldOfView`, `followSharpness` (IsometricCamera.cs:8-12; `ControllerLab.unity`).
4. **Expressões `#if`.** `UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS` aparece em ControllerContract.cs:15, LocalLabAuthenticator.cs:22, 98 e 114, CombatTraceHub.cs:1 e CombatDebugView.cs:1. `CAPSULE_SMOKE_TESTS` aparece em CapsuleMotor.cs:66, CapsuleInputReader.cs:77 e LocalLabAuthenticator.cs:83. `!UNITY_SERVER` aparece em DummyDamageNumbers.cs:1 e CombatTraceHub.cs:56. Um `#define` não atravessa arquivos: cada arquivo precisa manter a própria expressão. Builds smoke definem os dois símbolos juntos (ControllerBuild.cs:190).
5. **Ordem de execução.** `[DefaultExecutionOrder(-1100)]` (CapsuleInputReader.cs:7); ordem das chamadas em `Simulate` (CapsuleMotor.cs:81-95); a câmera renderiza depois da view prevista (IsometricCamera.cs:20-21).
6. **Hot path.** `Simulate`, `Step`, `Probe`, `Read`, `Capture`, `Render` e `DummyDamageNumbers.Update` rodam por tick ou por quadro. Sem LINQ, lambda que captura, boxing, delegate ou array novo. Na medição de alocação do smoke, o trabalho do harness entra na janela (CapsuleSmokeAgent.cs:242).
7. **Namespaces e tipos.** CONTRIBUTING pede preservar namespaces e tipos serializados. Os dois arquivos de `Debug/` usam `CapsuleGame.Combat`: não mover para casar com a pasta sem migração testada.
8. **Protocolo de arquivos do smoke** (CapsuleSmokeAgent.cs:160-197) e schema do JSON: o coordenador Python depende dos nomes de arquivo e dos campos.

## 3. Achados por arquivo

### 3.1 ControllerContract.cs (85 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) Classe estática acumula constantes de simulação, fingerprint, validação Unity (`CharacterController`) e o payload de admissão. | ControllerContract.cs:11-84 | MEDIUM | Separar em constantes, `CapsuleGeometryValidator` (corpo de `ValidateCapsule` idêntico) e o arquivo de admissão (linha seguinte). Provar com `motor` (casos de geometria inválida) e `golden`. |
| (2) `LabAdmission` e `LabDenial` estão no mesmo arquivo das constantes. | ControllerContract.cs:63-84 | LOW | Mover para arquivo próprio sem alterar declarações, namespace, campos ou ordem. Incluir o `.meta`. Provar com compilação e `session-network`. |
| (3) Dois nomes para os mesmos valores de movimento: `Walk`, `Run`, `Dash` (21) e `WalkSpeed`, `RunSpeed`, `DashSpeed` (CapsuleMotor.cs:11). | ControllerContract.cs:21 | LOW | Documentar o alias. Renomear só com busca completa (o Editor usa `ControllerContract.*`). |
| (4) Tolerâncias sem nome no validador: `.99999f`, `.0001f`, `.000001f`, `1`, `0`. | ControllerContract.cs:50-58 | LOW | Constantes privadas (`UprightDot`, `GeometryTolerance`), valores idênticos. Provar com `motor`. |
| (3) A string do fingerprint repete fatos que o validador também verifica: `center=0,1,0`, `step=0`, `minMove=0`, `unitUpright=1` (38), e `stepOffset`, `minMoveDistance`, `Vector3.up` (52, 54-55). Se só um lado mudar, a identidade não acompanha. | ControllerContract.cs:38, 52-55 | MEDIUM | Não derivar a string automaticamente. Documentar a correspondência nos dois trechos e cobrir com `golden`. |
| (6) **O fingerprint depende do catálogo instalado.** `Identity` é calculada de `_specs`, que `Install` altera. Um cache de `Fingerprint` precisa ser invalidado quando `_specs` mudar. | ControllerContract.cs:29, 40; CombatContract.cs:62-80 | HIGH | Restrição. Um `static readonly` congelaria o valor dos defaults. Provar comparando o valor antes e depois de `Install`. |
| (6) Ordem e formato do array e da string do fingerprint (34-38) definem a identidade. `R` e `InvariantCulture` fazem parte do valor. | ControllerContract.cs:34-39 | HIGH | Restrição: não reordenar, não trocar formato, não incluir campo sem revisão de contrato. Provar com `golden`. |
| (6) Ordem e tipos de `LabAdmission` (`protocol`, `diagnostics`, `configuration`, `content`, `tokenProof`) são o payload de admissão `IPackedAuto`. O codegen enumera campos em ordem de declaração (`Packages/dev.purrnet.purrdiction/Codegen/StateDeltaCacheEligibility.cs:37`). | ControllerContract.cs:65-69 | HIGH | Restrição: não reordenar nem trocar tipos. Provar com `session-network` e com os papéis `reject-*` do smoke. |
| (6) `LabDenial : byte` é enviado pela rede; `None` vale 0. | ControllerContract.cs:63 | HIGH | Restrição: não reordenar membros nem remover valores. |
| (4) Unidades ausentes nos nomes: `Coyote`, `Detach`, `MissingGrace`, `JumpBuffer` (segundos); `Walk`, `Run`, `Dash` (m/s); `Height`, `Radius`, `Skin` (metros); `SlopeLimit` (graus). | ControllerContract.cs:21-26 | LOW | Documentar a unidade em comentário. Não renomear. |
| (6) `MaxActionAdvance = 1024` é a regra compartilhada por `ConsumeAction` (CapsuleSimulation.cs:20) e `Edge` (CapsuleMotor.cs:80). | ControllerContract.cs:27 | MEDIUM | Mudar exige bump de `moveSchema` e `stateSchema` (linha 38). |
| (6) A expressão `#if UNITY_EDITOR \|\| CAPSULE_COMBAT_DIAGNOSTICS` decide o campo `Diagnostics` do payload. A mesma expressão aparece em LocalLabAuthenticator.cs:22, 98 e 114. | ControllerContract.cs:15-19 | MEDIUM | Manter a expressão idêntica em todos os arquivos. Não centralizar por `#define`. Compilar o Editor e um build com `CAPSULE_COMBAT_DIAGNOSTICS`. |
| (5) O fingerprint do Controller inclui `CombatContract.Identity`: o contrato de Controller depende do de Combate. | ControllerContract.cs:40 | LOW | Manter, pois é a composição da identidade. Documentar. |

### 3.2 CapsuleMotor.cs (121 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) O componente mistura predição (`Simulate`), encaminhamento para a view, validação de input (`Validate`), mapeamento câmera para mundo (`CameraRelativeInput`) e telemetria. | CapsuleMotor.cs:9-120 | MEDIUM | Mover `Validate` e `CameraRelativeInput` para classe estática pura (`CapsuleInputMath`), com encaminhadores em `CapsuleMotor`. Provar com teste diferencial (entradas aleatórias, NaN, infinito, módulo grande) e `motor`. |
| (3) `Edge` (função local) repete a regra de `CapsuleSimulation.ConsumeAction`: `0 < unchecked(seq - consumed) <= MaxActionAdvance`. | CapsuleMotor.cs:80 | LOW | Extrair `IsFreshAction(seq, consumed)` pura, usada por `Edge` e por `ConsumeAction`. Manter como função local ou estática: lambda ou delegate aloca. Provar com teste diferencial que inclui wrap-around de `uint`. |
| (3) `Validate` roda duas vezes por tick: em `SanitizeInput` (74) e em `Step` (CapsuleSimulation.cs:47). | CapsuleMotor.cs:74 | MEDIUM | Remover a segunda chamada só depois de provar `Validate(Validate(x)) == Validate(x)`, incluindo `CombatInput.Sanitize`. |
| (3) O reset de respawn (85-87) lembra o de queda (CapsuleSimulation.cs:124-127), mas não é igual: respawn não zera `velocity`, `sliding` nem `missingTime`. | CapsuleMotor.cs:85-87 | MEDIUM | Não unificar antes de decidir se a diferença é intencional (ver P6). |
| (4) Números e IDs sem nome: default `= 1` de `worldLayers` (deveria referenciar `ControllerContract.WorldMask`); estágios `Commands(1, …)` (60) e `Commands(8, …)` (71); `1` e `.0001f` em `CameraRelativeInput` (103, 105). | CapsuleMotor.cs:14, 60, 71, 103, 105 | LOW | Constantes nomeadas com os mesmos valores. Os números de estágio vão para o JSON do journal: não renumerar. |
| (5) `WorldMask` (42) devolve `worldLayers` e tem o mesmo nome de `ControllerContract.WorldMask`, com sentido diferente. `Interpolate` (54) ignora `t`. `UpdateInput(ref input)` (55) não escreve no `ref`. Locais vagos: `Edge` (80), `tick` (79) e `lagCompensationTick` (82). | CapsuleMotor.cs:42, 54-55, 79-82 | LOW | Documentar. `UpdateInput` e `Interpolate` são overrides do PurrNet: não alterar a assinatura. Renomear os locais junto com `IsFreshAction`. |
| (2) `Local` (41) lê estado estático de `CapsulePawnView` (CapsulePawnView.cs:18): dependência invertida, do motor para a view. | CapsuleMotor.cs:41 | MEDIUM | Registro explícito, como indicado em CapsulePawnView. |
| (6) `Simulate` roda a cada tick e em cada re-simulação (rollback). Sem LINQ, lambda, delegate ou array novo. | CapsuleMotor.cs:77-96 | HIGH | Restrição. |
| (6) Ordem dentro de `Simulate`: `Begin` (81), `Respawn` (83), `Step` (90), decaimento de `external` (91), `Cancel` (92), `SpawnPending` (95). O comentário (93-94) fixa o escopo de criação. | CapsuleMotor.cs:81-95 | HIGH | Restrição. Provar com `combat` e `authority`. |
| (6) Efeitos colaterais dentro de `Simulate`: `_capsule.enabled` e teleporte (85) e `CombatWorld.Current.SpawnPending` (95). Ambos rodam de novo no rollback. | CapsuleMotor.cs:85, 95 | HIGH | Restrição: manter a idempotência; não mover para fora de `Simulate`. |
| (6) Ordem e tipos de `MoveInput` (17-20) e `MoveState` (25-32) são o layout de rede e o schema. | CapsuleMotor.cs:15-34 | HIGH | Restrição: sem reordenar, renomear ou trocar tipo, salvo com bump de schema, revisão de fingerprint e multiplayer. |
| (6) `[SerializeField] worldLayers` (14) está serializado em `PlayerCapsule.prefab`. | CapsuleMotor.cs:14 | HIGH | Restrição: não renomear. Se for inevitável, `[FormerlySerializedAs]` e teste de prefab. |
| (6) O spawn inicial é `transform.position` (53), não `ControllerContract.SharedSpawn` (ControllerContract.cs:28). A equivalência depende do ponto de spawn da cena (ControllerContractValidator.cs:112). | CapsuleMotor.cs:53 | HIGH | Restrição: não trocar por constante sem validar a cena. |
| (6) Os journals usam `#if CAPSULE_SMOKE_TESTS \|\| CAPSULE_COMBAT_DIAGNOSTICS`, exceto `AuthorityIngressAudit` (67), que só existe com `CAPSULE_SMOKE_TESTS`. Fundir os blocos pode quebrar builds só com diagnóstico. | CapsuleMotor.cs:59-73 | MEDIUM | Restrição: manter cada condição. Compilar as três combinações: nenhum símbolo, só diagnóstico e smoke. |

### 3.3 CapsuleSimulation.cs (146 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (1) `Step` tem 89 linhas (43-131) e 10 blocos: validação, timers, grounding, coyote, facing, jump e dash, movimento, snap, velocidade e recuperação de queda. | CapsuleSimulation.cs:43-131 | HIGH | Dividir em fases privadas que recebem `ref MoveState`. Pré-requisito: teste de caracterização bit a bit (top 10, passo 1). Depois dele o risco cai para MEDIUM. |
| (3) Predicado de grounded repetido: `support.walkable && support.contact && s.vertical <= 0 && s.detach <= 0` (58) e a variante com `after` (118). | CapsuleSimulation.cs:58, 118 | LOW | Função pura `IsGrounded(Support, in MoveState)`. |
| (3) `ConsumeAction` (17-23) é a mesma regra de `Edge` (CapsuleMotor.cs:80). | CapsuleSimulation.cs:17-23 | LOW | Usar `IsFreshAction` compartilhada (ver CapsuleMotor). |
| (3) O reset de queda (124-127) repete em parte o de respawn (CapsuleMotor.cs:85-87). | CapsuleSimulation.cs:124-127 | MEDIUM | Decidir a divergência antes (ver CapsuleMotor e P6). |
| (4) Números sem nome: `.1f` de dt máximo (46); `.25f` (27); `.01f` de raio mínimo (28); `.5f` (29, 104); `.05f` de limiar de deslize (59); `.0001f` (62, 73); `.000001f` (41, 89); `.1f` de normal mínima no snap (111); `.01f` de facing (121); `2` em `2 * g * h` (66). | CapsuleSimulation.cs:27-29, 41, 46, 59, 62, 66, 73, 89, 104, 111, 121 | LOW | Constantes privadas com os mesmos valores. Em `2 * g * h`, manter a ordem das operações. |
| (6) `capsule.slopeLimit`, `skinWidth` e `radius` são lidos do componente (35-36), não das constantes. A validação aceita diferença de até `1e-4` (ControllerContract.cs:53-55). Trocar por constante muda os bits. | CapsuleSimulation.cs:35-36 | HIGH | Restrição: manter a leitura do componente. |
| (6) A ordem das expressões de float (66, 96, 102, 104, 111) define os bits da trajetória. | CapsuleSimulation.cs:66-111 | HIGH | Restrição: não reagrupar nem reordenar. Provar bit a bit. |
| (6) Sequência de `Probe` e `Move`: Probe (57), Move (88, 89, 104, 106), Probe (108), Move do snap (114), Probe (115). O probe depende do transform já movido. | CapsuleSimulation.cs:57-117 | HIGH | Restrição. |
| (2) O núcleo "puro" depende de `CharacterController`, de `Physics.SphereCast` e escreve no `transform` (121, 124). Não há fronteira para testar sem Unity. | CapsuleSimulation.cs:24-37, 121-130 | HIGH | Não criar interface de probe no caminho quente sem medir. Extrair só as funções já puras (`Surface`, `ConsumeAction`, `ResolveContinuousInput`) para testes EditMode (LOW). |
| (2) `Step` revalida o input (47) com `CapsuleMotor.Validate`: a simulação depende de um tipo do componente. | CapsuleSimulation.cs:47 | LOW | Mover `Validate` para a classe pura (ver CapsuleMotor). |
| (5) `s` (44) em vez de `state`; `ordinary` (velocidade desejada), `wish`; aliases `ContactTolerance` e `MaxSnapDistance` (9) para constantes de `ControllerContract` com outro nome. | CapsuleSimulation.cs:9, 44, 61, 83 | LOW | Renomear internos. Manter os aliases públicos enquanto houver chamadores (verificar antes). |
| (6) `Step` e `Probe` rodam por tick e em re-simulações. `Physics.SphereCast` não aloca; `Support` é struct por valor. | CapsuleSimulation.cs:24-37, 43-131 | HIGH | Restrição: sem LINQ, lambda, `params` ou novo array. |

### 3.4 CapsuleInputReader.cs (91 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) O componente mistura observação do relógio de ticks (18-27), política de captura (28-44), amostragem de teclado (62-65, 80-86), encaminhamento de combate (45-46) e hook do smoke (77-79). | CapsuleInputReader.cs:8-90 | MEDIUM | Extrair o latch de frame e a leitura do relógio como estruturas puras. Deixar o amostrador de teclado separado. Manter `DefaultExecutionOrder` e os pontos de `Capture`. Provar com `input-timing` e `input-clock-sdk`. |
| (3) Bloco `actorId`, `ownerId` e tick duplicado: 57-61 e 72-76. | CapsuleInputReader.cs:57-61, 72-76 | LOW | Helper `CombatContext(state)`. Provar com `combat` e `authority`. |
| (3) `predictionManager.networkManager.tickModule` e `tickDeltaDouble * tickPacingScale` repetidos. | CapsuleInputReader.cs:21-25, 33-35 | LOW | Propriedades privadas `TickModule` e `IntervalSeconds`. Provar com `input-timing`. |
| (3) Guarda do teclado `k == null \|\| !Application.isFocused \|\| LabUiInput.KeyboardBlocked` repetida. Também em CombatDebugView.cs:37. | CapsuleInputReader.cs:63, 81 | LOW | Helper `TryGetKeyboard(out Keyboard)`. Preservar: `Read` continua com `hasSample = true` sem teclado. |
| (4) Sentinelas `-1` (16) e ordem `-1100` (7) sem nome. O comentário (40) tem typo ("at1000"). | CapsuleInputReader.cs:7, 16, 40 | LOW | `const int NoFrame = -1`. Constante ou comentário para a ordem, valor inalterado. |
| (4) Teclas fixas no código: `spaceKey`, `leftCtrlKey`, `rightCtrlKey` (64-65); `dKey`, `aKey`, `wKey`, `sKey` (82-83); `leftShiftKey`, `rightShiftKey` (86). | CapsuleInputReader.cs:64-86 | LOW | Constantes de mapeamento. Mudar tecla é mudança de comportamento. |
| (5) `LateUpdate` tem condição difícil de ler (42). `_jump` e `_dash` são contadores de sequência. | CapsuleInputReader.cs:16, 42 | LOW | Locais nomeados (`needsRecovery`, `updatedThisFrame`). Renomear para `_jumpSequence` e `_dashSequence`. |
| (5) `ResetBinding` (89) também reinicia o estado de combate; o nome não diz. | CapsuleInputReader.cs:89 | LOW | Documentar ou renomear para `ResetLocalBinding`. |
| (6) `[DefaultExecutionOrder(-1100)]` faz a captura ocorrer depois da reconciliação do PredictionManager (comentário 40-41). | CapsuleInputReader.cs:7, 38-44 | HIGH | Restrição: não alterar a ordem. |
| (6) `wasPressedThisFrame` (64-65) só é lido dentro de `Capture`, que é bloqueado por `FreshCaptureReady` (28-37, 54). Mover essa leitura muda quais bordas entram em cada tick. | CapsuleInputReader.cs:28-37, 54, 62-65 | HIGH | Restrição. Cobrir cada padrão de quadro com `input-timing`. |
| (6) `TryRead` do smoke (77-79) roda depois de `_combat.Read` (76): a ordem define o `combat` que o agente enxerga. | CapsuleInputReader.cs:76-79 | MEDIUM | Restrição (só em build smoke). |
| (6) `Camera.main` (84) é consultado a cada tick enquanto `_camera` for nulo. | CapsuleInputReader.cs:84 | LOW | Manter o cache e o `if (!_camera)`. |

### 3.5 CapsulePawnView.cs (59 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) `Render` mistura cor (35), registro global de `Local` (38, 45, 51), reset de input (39, 52), reset de interpolação (43) e câmera (46-47). | CapsulePawnView.cs:27-48 | MEDIUM | Separar em `ApplyOwnership`, `ApplyPresentation` e `FollowCamera`. Manter a ordem: `Local` antes da câmera. |
| (2) `public static CapsuleMotor Local` (18) é estado global mutável sem reset de domínio. `LabUiInput` tem `RuntimeInitializeOnLoadMethod`; esta classe não tem. | CapsulePawnView.cs:18 | MEDIUM | Registro explícito com dono e reset de domínio. Na prática, `OnDisable` e `Release` limpam o campo. |
| (3) Limpeza de dono duplicada: `Local == _motor` e `_input.ResetBinding()` em 38-39 e em 51-52. | CapsulePawnView.cs:38-39, 51-52 | LOW | `ReleaseOwnership()` privado. |
| (4) Cores (35): `new Color(.15f, .85f, 1)` e `new Color(1, .6f, .22f)`. String `"_BaseColor"` (35) e `"Graphics"` (23). | CapsulePawnView.cs:23, 35 | LOW | Constantes. `Shader.PropertyToID` cacheado (a troca só acontece na mudança de dono). |
| (5) `_color` é um `MaterialPropertyBlock`; `_pose` é um `PredictedTransform`; `Release()` serve a `OnDisable` (57) e a `Destroyed` (CapsuleMotor.cs:99). | CapsulePawnView.cs:12-14, 49-57 | LOW | Renomear campos para `_propertyBlock` e `_predictedTransform`. |
| (6) `[SerializeField] graphics` (9) está em `PlayerCapsule.prefab`. `Transform.Find("Graphics")` (23) é o fallback por nome. | CapsulePawnView.cs:9, 23 | HIGH | Restrição: não renomear o campo nem o fallback. |
| (6) `OnDisable` chama `Release` (57), que solta o binding de input. Desativar o pawn do dono solta o input. | CapsulePawnView.cs:57 | HIGH | Restrição. |
| (6) `Local = _motor` (45) precisa ocorrer antes de `_camera.Render` (47). `CombatDebugView` lê `CapsuleMotor.Local` (CombatDebugView.cs:70). | CapsulePawnView.cs:45-47 | MEDIUM | Restrição. |
| (6) `MoveState? verified` é passado por valor a cada quadro (LateUpdateView): cópia de struct grande, sem alocação. | CapsulePawnView.cs:27 | LOW | Aceitar. Se otimizar, passar por `in`. |
| (4) `Camera.main` (46) é consultado a cada quadro enquanto `_camera` for nulo. | CapsulePawnView.cs:46 | LOW | Manter o cache. |

### 3.6 IsometricCamera.cs (46 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (5) `Preview(Vector3)` (31) é o caminho de runtime (chamado por `Render`, 28), mas o nome sugere pré-visualização. Editor também o chama: ControllerSceneBuilder.cs:149 e LabPresentationUpgrade.cs:39. | IsometricCamera.cs:28, 31 | LOW | Renomear para `ApplyPose` junto com os dois chamadores do Editor. |
| (5) O parâmetro `snap` (21) significa "reposicionar sem suavizar". Não tem relação com `MaxSnap` do Controller. | IsometricCamera.cs:21, 25 | LOW | Renomear para `teleport`. |
| (4) Números: `.8f` de altura do foco (23), `.2f` de near (38), `100` de far (39). O `.8f` também aparece no Editor (ControllerSceneBuilder.cs:149). | IsometricCamera.cs:23, 38-39 | LOW | Constantes `FocusHeight`, `NearClip`, `FarClip`. |
| (6) Campos serializados `elevation`, `azimuth`, `distance`, `fieldOfView`, `followSharpness` (8-12) estão em `ControllerLab.unity`. | IsometricCamera.cs:8-12 | HIGH | Restrição: não renomear. |
| (6) `Time.unscaledDeltaTime` (24): a suavização não depende de `timeScale`. | IsometricCamera.cs:24 | MEDIUM | Restrição: não trocar por `deltaTime`. |
| (6) A câmera só deve atualizar depois do update da view prevista (comentário 20; chamada em CapsulePawnView.cs:47). | IsometricCamera.cs:20-21 | MEDIUM | Restrição. |
| (5) A lente só é reaplicada quando `_lensDirty` (34) está ativo; além da inicialização (15), só `OnValidate` (18) o ativa. Mudar `fieldOfView` em runtime não reaplica. | IsometricCamera.cs:18, 34-41 | LOW | Documentar. Não afeta a configuração atual, que vem de campos serializados. |

### 3.7 LabUiInput.cs (16 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) Estado estático com delegates serve de registro entre a UI (SessionOverlay.cs:154-155 e 641-642) e a entrada da simulação (CapsuleInputReader.cs:63, 81; Combat/CombatInputCapture.cs:69). | LabUiInput.cs:9-10 | MEDIUM | Registro com dono (token), que impede apagar o bloqueador de outro. Manter a API estática. |
| (5) O comentário diz que "simulation never consults this local gate" (6), mas a entrada da simulação consulta (CapsuleInputReader.cs:63, 81; CombatInputCapture.cs:69). | LabUiInput.cs:6 | LOW | Corrigir o comentário (ou o acoplamento) em commit próprio. |
| (5) `Reset()` (14) não diz o que faz. `KeyboardBlocked`, `KeyboardBlocker` e `PointerBlocked` são nomes próximos. | LabUiInput.cs:9-14 | LOW | Renomear `Reset` para `ClearBlockers`. O atributo é o gancho, não o nome. |
| (6) `KeyboardBlocked` é avaliado a cada tick. O delegate não aloca; `??false` significa "sem bloqueador, não bloqueado". | LabUiInput.cs:11-12 | HIGH | Restrição: manter o padrão e a semântica. |
| (6) `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` (13) zera os delegates a cada domínio, necessário com domain reload desligado. | LabUiInput.cs:13-14 | HIGH | Restrição: não remover. |

### 3.8 InputCaptureClock.cs (18 linhas): modelo de referência

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (4) `+1` em `interval * ((double)maximumTicks + 1)` (13) é o slot atual do orçamento de recuperação. | InputCaptureClock.cs:13 | LOW | Nomear (`budgetSlots`) e comentar. |
| (5) `Valid` (9) é um predicado. `IsFiniteTiming` deixaria isso claro. Entrada inválida dispara recuperação (`!Valid` em 13). | InputCaptureClock.cs:9-13 | LOW | Renomear e documentar. |
| (6) Aritmética em `double` e comparações `>=` e `<` (13, 16) definem o slot vivo. | InputCaptureClock.cs:12-16 | HIGH | Restrição. Provar com `input-clock-sdk` e testes de fronteira (`boundary`, `boundary + interval`, `boundary + interval * (N + 1)`). |
| (ok) Sem alocação, sem Unity, sem estado mutável. É o modelo a seguir. Nenhuma refatoração de código é necessária; faltam testes EditMode de fronteira. | InputCaptureClock.cs:7-17 | LOW | Adicionar os testes de fronteira. |

### 3.9 LocalLabAuthenticator.cs (119 linhas)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (3) Clamp de `maxPlayers` duplicado: `Mathf.Clamp(maxPlayers <= 0 ? ControllerContract.MaxPlayers : maxPlayers, 1, ControllerContract.MaxPlayers)`. | LocalLabAuthenticator.cs:40, 68 | LOW | `NormalizeMaxPlayers(int)` privado. |
| (2) A política pura (`EvaluateAdmission`, 48-72) fica num MonoBehaviour. | LocalLabAuthenticator.cs:45-72 | MEDIUM | Extrair `LabAdmissionPolicy` estático. Manter `LocalLabAuthenticator.EvaluateAdmission` como encaminhador (chamador: SessionNetworkChecks.cs:120). Provar com tabela de casos, um por `LabDenial`, na ordem atual. |
| (2) `ValidateClientPayload` (89-104) grava em `_diagnostics` (99): validador com efeito colateral. | LocalLabAuthenticator.cs:98-100 | MEDIUM | Mover o registro para um hook de aceite. Manter o peer disponível em `DiagnosticPeers` (lido em CombatTraceHub.cs:169). |
| (4) `payload.diagnostics == 1` (99): número mágico. | LocalLabAuthenticator.cs:99 | LOW | Constante. `ControllerContract.Diagnostics` tem o mesmo tipo e o mesmo `#if`. |
| (3) Normalização redundante do token (82). `ConfigurePolicy` já normaliza (42) e `LabAdmission.Current` começa vazio (ControllerContract.cs:76). | LocalLabAuthenticator.cs:42, 82 | LOW | Simplificar, mantendo a ordem em relação a `ModifyAdmission` (84). |
| (3) Null-check misto: `_transport &&` (92) e `_network != null &&` (96). | LocalLabAuthenticator.cs:92, 96 | LOW | Padronizar. |
| (5) `Permits(IPAddress)` (45) não diz que testa loopback. `_requiredTokenHash` e `_clientTokenProof` têm o mesmo valor (SessionConfig.cs:169-170): o nome "proof" esconde que é o hash (P5). | LocalLabAuthenticator.cs:19-20, 45 | LOW | Renomear `Permits` para `IsLoopbackPeer`. Documentar o valor do "proof". |
| (3) Três blocos `#if UNITY_EDITOR \|\| CAPSULE_COMBAT_DIAGNOSTICS` (22, 98, 114). `DiagnosticPeers` devolve `IEnumerable` (24): o `foreach` de CombatTraceHub.cs:169 aloca enumerador toda vez que `Flush` chega a esse laço. | LocalLabAuthenticator.cs:22-25 | LOW | Expor um tipo que não aloque enumerador (por exemplo, `HashSet<Connection>` como `IReadOnlyCollection`). Só diagnóstico. |
| (6) `[RegisterNetworkType]` (11-12) e `AuthenticationBehaviour<LabAdmission, LabDenial>` (13) formam o protocolo de admissão. | LocalLabAuthenticator.cs:11-13 | HIGH | Restrição. |
| (6) A ordem das checagens em `EvaluateAdmission` (56-71) define o motivo devolvido: protocolo, configuração, conteúdo, peer, loopback, token e capacidade. `SessionNetworkChecks.cs:120` e os papéis `reject-*` do smoke dependem dela. | LocalLabAuthenticator.cs:56-71 | HIGH | Restrição. |
| (6) `ModifyAdmission` (84, só smoke) altera o payload depois de `tokenProof` (82). Os testes negativos dependem dessa ordem. | LocalLabAuthenticator.cs:82-85 | MEDIUM | Restrição (só em build smoke). |

### 3.10 CapsuleSmokeAgent.cs (246 linhas; compilado só com `CAPSULE_SMOKE_TESTS`)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (1) `Update` tem 54 linhas (172-225): deadline, controles por arquivo, telemetria, resultado de rejeição e montagem do JSON no mesmo método. | CapsuleSmokeAgent.cs:172-225 | MEDIUM | Dividir em `ComputeDeadline`, `ApplyFileControls`, `ManageTelemetry`, `WriteRejectResult` e `BuildSample`. Provar comparando as chaves e os tipos do JSON antes e depois de `standalone-smoke`. |
| (2) Classe de 246 linhas com bootstrap, configuração de rede, adulteração de admissão, roteiro de input, triagem de log, telemetria e JSON. | CapsuleSmokeAgent.cs:16-245 | MEDIUM | Dividir em classes internas. Manter o contrato de arquivos e de campos. |
| (4) Protocolo de arquivos e strings sem nome: `.quit` (178), `load-start` e `load-stop` (182), `.outage` (184), `measurement.start` (188), `-warmup` (189), `.warnings.txt` (160), `.error.txt` (170), `expected-forged-frame-denial.txt` (162), `expected-frame-denials.log` (163), `expected-denial.txt` (168), `expected-denials.log` (169), `.result.txt` (197), `PASS ` e `FAIL ` (197). | CapsuleSmokeAgent.cs:160-197 | HIGH | Constantes em `SmokeProtocol`, com os mesmos valores. O coordenador Python depende deles. |
| (4) Números de cenário e cronograma: `time >= 1` (151), `>= 2` (152), `.6` (154), `3` e `3.6` duplicados (154-155), `> 6` (202), `> 3` (186), `.2f` e `1f` (190), deadlines `900`, `600`, `480`, `90`, `120` (176), `Application.Quit(2)` (177), `Clamp(fps, 15, 120)` e `30` (115), `100` (108, 185), `* 1000` (208). | CapsuleSmokeAgent.cs:108, 115, 151-155, 176-177, 185-190, 202, 208 | LOW | Constantes nomeadas com os mesmos valores. A janela `3`..`3.6` vira uma constante só. |
| (3) `network.GetComponent<UDPTransport>()` aparece 12 vezes. `FindAnyObjectByType<PredictionManager>()` aparece 5 vezes (183, 187, 211-213), embora `_world` já esteja em cache (183). | CapsuleSmokeAgent.cs:99-216 | LOW | Um local `transport` e uso de `_world`. Muda o custo medido (ver a linha de medição abaixo). |
| (3) `Path.Combine(_directory, _role + ...)` aparece 15 vezes. `_role == "server"` aparece em 100, 112, 114 e 119. | CapsuleSmokeAgent.cs:100-242 | LOW | Helper `Artifact(suffix)` e propriedade `IsServer`. |
| (3) `Argument("-capsule…")` é lido 11 vezes. `-capsuleSoakSeconds` (174) é lido a cada quadro. | CapsuleSmokeAgent.cs:97-174 | LOW | `SmokeOptions` lido uma vez em `Initialize`. |
| (3) `CombatLoadScenario.Snapshot()` é chamado duas vezes (204 e 219). A função é pura (CombatLoadScenario.cs:117), então só repete trabalho. | CapsuleSmokeAgent.cs:204, 219 | LOW | Calcular uma vez. |
| (6) `Update` chama `File.Exists(Path.Combine(...))` a cada quadro (178) e aloca strings a cada quadro. Essas alocações caem na janela de medição (`allocation.txt`, linha 242: "including smoke sampling/JSON/diagnostics"). | CapsuleSmokeAgent.cs:172-242 | HIGH | Restrição: refatorar muda o número de alocação medido. Registrar uma nova linha de base antes de comparar. |
| (6) LINQ (220-223) e `FindObjectsByType` ficam dentro da janela de medição. | CapsuleSmokeAgent.cs:220-223 | HIGH | Restrição: a mesma ressalva. |
| (6) Campos públicos de `Sample` e `Pawn` (18-49) são serializados por `JsonUtility`. Renomear quebra o validador Python de evidências. Os campos `uint` e `ulong` (23, 36, 39) precisam aparecer no JSON gerado: conferir. | CapsuleSmokeAgent.cs:18-49 | HIGH | Restrição: mudança de schema exige atualizar o validador. |
| (6) A triagem de log depende de textos do PurrNet: "Trying to receive client RPC" e "[AuthModule] Authentication failed for conn ". | CapsuleSmokeAgent.cs:162, 166-168 | MEDIUM | Constantes e teste de regressão ao atualizar o SDK. |
| (6) Ordem em `TryRead` (136-156): AuthorityAttack, CombatLoad, CombatSmoke e, por último, o roteiro de movimento. Mudar a ordem muda o cenário. | CapsuleSmokeAgent.cs:136-156 | HIGH | Restrição. |
| (5) `SaveRequests` (235) grava auditorias e journal. `Initialize` (75) não diz que lê a linha de comando. `InputTimingProbe.Save()` (235) não recebe diretório, enquanto `Begin` (113) recebe. | CapsuleSmokeAgent.cs:75, 113, 235 | LOW | Renomear métodos internos (`FlushArtifacts`, `BootstrapFromCommandLine`). Não renomear campos do DTO. |

### 3.11 DummyDamageNumbers.cs (87 linhas; `#if UNITY_EDITOR` ou `!UNITY_SERVER`)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (1) `Update(Camera)` tem 41 linhas (37-77): alvos, deltas de dano, posicionamento e fade. | DummyDamageNumbers.cs:37-77 | LOW | Dividir em `RefreshTargets`, `CollectDamage` e `PositionLabels`. |
| (2) A apresentação (VisualElement) está misturada ao rastreio de dano por slot (`_targets`, `_seeded`, `_received`). | DummyDamageNumbers.cs:14-21, 42-59 | LOW | Extrair `DamageDeltaTracker` puro (entrada: ator e total). Provar com sequências: primeiro quadro, reuso de slot, ator destruído e total crescendo. |
| (3) `Vector3.up * 2.15f` duplicado. | DummyDamageNumbers.cs:68, 82 | LOW | Método `LabelAnchor(actor)`. |
| (4) Números de layout: `28` (73), `42` (74), `.25f` (75), `2.15f` (68, 82). Strings USS `"damage-numbers"` (26) e `"damage-number"` (33). | DummyDamageNumbers.cs:26-33, 68-75 | LOW | Constantes com os mesmos valores. |
| (5) `DummyDamageNumbers` não diz que é a camada de números de dano. `Update(Camera)` numa classe que não é MonoBehaviour confunde com o ciclo da Unity. `_until` (21) é o instante de expiração, com 0 como inativo. | DummyDamageNumbers.cs:10, 21, 37, 65 | LOW | Renomear (`DamageNumberLayer`, `Tick`, `_expiresAt`). Atualizar o chamador do SessionOverlay (fora do escopo). |
| (6) Varredura por quadro sobre `CombatActor.Actors` (43), com busca linear (49, 51): custo O(MaxActors²). Sem alocação hoje. | DummyDamageNumbers.cs:39-60 | HIGH | Restrição: não introduzir LINQ, `Dictionary` nem lista nova por quadro sem medir. |
| (6) `amount = unchecked(total - received)` (56) depende de `damageReceived` monotônico entre vidas. AbilitySimulation.cs:256-258 preserva o contador no respawn. | DummyDamageNumbers.cs:53-57 | HIGH | Restrição: um reset do contador faria o valor estourar para algo em torno de 4 bilhões. |
| (6) `Show` aloca `amount.ToString()` (81) a cada evento. Aceitável, pois é por evento e não por quadro. | DummyDamageNumbers.cs:81 | LOW | Não mover para o quadro. |

### 3.12 Debug/CombatDebugView.cs (151 linhas; diagnóstico)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) A classe mistura atalhos (35-41), renderização (42-67), geometria (91-135), preview de mira (68-80) e texto do HUD (136-147). | CombatDebugView.cs:10-148 | LOW | Separar o gerador de geometria (`CombatDebugGeometry`) e o texto (`Describe`). Só diagnóstico. |
| (4) Modos `0`, `1`, `2` (25, 26, 58) e `%3` (26). `_selected` (19, 28) é um deslocamento, não um índice. | CombatDebugView.cs:19, 25-28, 58 | LOW | `enum TraceSource { Both, Prediction, Server }`. Renomear `_selected` para `_olderSteps`. |
| (4) Cores: `new Color(1, .55f, 0)` (85, 87), `new Color(1, .35f, 0)` (89), `Color.*` (52, 62, 73, 83, 85, 87). | CombatDebugView.cs:52-89 | LOW | Paleta nomeada. |
| (4) Números: `32768` (12-14); `48` (54); `18` (57); `200` (72); `1.2f` e `.0001f` (78); `.12f` e `.5f` (87); `.25f` (89); `.5f` e `.9f` (127-128). | CombatDebugView.cs:12-128 | LOW | Constantes. |
| (3) `Circle` (94-98) e `Cap` (116-123) repetem o laço de ângulos. `Mathf.PI * 2 / Segments` é recalculado (97, 120). | CombatDebugView.cs:94-98, 116-123 | LOW | Helper `Arc`. Provar comparando os vértices gerados para formas fixas. |
| (3) Geometria do strike duplicada: `origin + direction * 1.2f` (78) repete `a.transform.position + Vector3.up + s.direction * 1.2f` (CombatWorld.cs:133). Se o ataque mudar, o preview diverge. | CombatDebugView.cs:75-78 | MEDIUM | Função compartilhada no Combat. Toca o caminho de combate, por isso MEDIUM. |
| (3) A guarda de teclado (37) repete a de CapsuleInputReader (63, 81). `CapsuleGame.LabUiInput` (37, 70) é qualificado sem necessidade. | CombatDebugView.cs:37, 70 | LOW | Helper. |
| (5) `Cap` (hemisfério) se confunde com `Capsule`. `Shape` público (103) desenha. `Older()` (28) e `Preview()` (68) são nomes vagos. | CombatDebugView.cs:28, 68, 103, 116 | LOW | Renomear para `Hemisphere`, `DrawShape`, `StepOlder` e `DrawAimPreview`. `Describe`, `Visible`, `Frozen` e `SourceLabel` são usados por SessionOverlay.cs:511-514 e 611: manter. |
| (4) `Graphics.DrawMesh` (66) recebe argumentos posicionais (`0`, `0`, `null`, `ShadowCastingMode.Off`, `false`). | CombatDebugView.cs:66 | LOW | Parâmetros nomeados. |
| (6) O diagnóstico aloca por quadro: `_mesh.Clear()`, `Set*` e `RecalculateBounds` (65); `TryCounterpart` copia `Newest(i)` por valor (CombatTraceHub.cs:93-103). Builds smoke ligam o diagnóstico (ControllerBuild.cs:190), e `gc0..2` e `allocation.txt` medem isso. | CombatDebugView.cs:65 | MEDIUM | Restrição para a medição: qualquer mudança exige nova linha de base. |
| (6) `Describe()` é chamado a cerca de 10 Hz (SessionOverlay.cs:403-405 e 511) e aloca strings a cada chamada. | CombatDebugView.cs:136-147 | LOW | Cache do texto quando o estado não muda. |

### 3.13 Debug/CombatTraceHub.cs (174 linhas; diagnóstico)

| Achado | Linha | Risco | Passo sugerido |
| --- | --- | --- | --- |
| (2) O hub estático mistura anel de registros, deduplicação, ordinais, pareamento (`TryCounterpart`), envio e recebimento de rede, ciclo de vida (`Attach`/`Detach`) e criação do GameObject de UI (57). | CombatTraceHub.cs:33-171 | MEDIUM | Extrair `CombatTraceRing` puro (Store, Newest, TryCounterpart, ordinais). Manter a API pública. Provar com sequências diferenciais e com os checks de combate. |
| (2) Acoplamento de camada: o hub depende de `LocalLabAuthenticator` para os destinatários (165) e cria `CombatDebugView` (57). | CombatTraceHub.cs:57, 165 | MEDIUM | Receber os destinatários por injeção. Criar a view a partir da própria view. Verificar o batch mode. |
| (3) `(_pendingRead + 1) % Capacity` e `_pendingCount--` repetidos (132, 167-168). Índice "a partir do mais novo" repetido (49, 117). | CombatTraceHub.cs:49, 117, 132, 167-168 | LOW | Helpers `DequeuePending()` e `IndexFromNewest`. |
| (3) Construção do registro repetida: `Record` (138-140) e `Effect` (155-157). | CombatTraceHub.cs:138-140, 155-157 | LOW | Helper com a base comum. |
| (4) Números e literais: `2` (68, 166, 168) é o máximo de registros por pacote; `.02f` (163) é o intervalo de envio; `.02` (112) é a tolerância de `historyTick`, mesmo valor com outro significado; `.0001f`, `.000001f`, `.99999f` (109-111); `ulong.MaxValue` (42, 54, 81) significa "sem tick"; `false` (55, 63). | CombatTraceHub.cs:42-112, 163-168 | LOW | Constantes `MaxRecordsPerPacket`, `FlushIntervalSeconds` e `NoTick`. |
| (5) `Enabled` (46) é público e mutável, escrito pelo smoke (CapsuleSmokeAgent.cs:117). `StoreReceived` (73) e `Store` (114) não dizem que o primeiro filtra remotos. `Receive` (66) e `Same` (83) são nomes vagos. | CombatTraceHub.cs:46, 66, 73, 83 | LOW | Renomear internos (`OnPacketReceived`, `StoreRemote`). Se `Enabled` virar propriedade, ajustar o smoke. |
| (6) Layout de `CombatTraceRecord` (12-25) e `CombatTracePacket` (26-31) é protocolo de rede (`IPackedAuto`, registro em 32). | CombatTraceHub.cs:12-32 | HIGH | Restrição: ordem e tipos. |
| (6) A ordem de `TryCounterpart` (95-101), do mais novo para o mais velho, define o par escolhido quando há duplicatas. | CombatTraceHub.cs:95-101 | HIGH | Restrição. Provar com registros duplicados. |
| (6) `Attach` (54) redefine `Enabled = true`. Isso anula `-capsuleTrace 0` se rodar depois de `OnSceneLoaded` (P3). | CombatTraceHub.cs:54 | MEDIUM | Restrição: não mover essa linha sem revisar o smoke. |
| (6) Hot path de diagnóstico: `Store` varre até 256 registros (116-117) e `Newest` copia struct (49). | CombatTraceHub.cs:49, 116-117 | LOW | Restrição: sem LINQ. Usar acesso por referência se otimizar. |
| (6) `#if !UNITY_SERVER` (56-58) deixa a view fora do servidor. A criação depende de `Application.isBatchMode`. | CombatTraceHub.cs:56-58 | MEDIUM | Restrição. |

## 4. Possíveis defeitos

Nenhum defeito de simulação (`Step`, `Probe`, `Validate`, `ConsumeAction`) foi confirmado pela leitura. Os itens abaixo são de diagnóstico, de configuração ou comportamento a confirmar.

- **P1 (correção de diagnóstico; severidade MEDIUM; confirmado pela leitura).** `CombatTraceHub.Equivalent` (CombatTraceHub.cs:104-112) não compara `hasTargetShape` nem `targetShape`, nem `normal` ou `distance`. Um par cujos hurtboxes diferem sai como "PAIRED: match within display tolerance." (CombatDebugView.cs:144) e não recebe o marcador laranja (CombatDebugView.cs:88). Correção sugerida: comparar `hasTargetShape` e `targetShape` com as mesmas tolerâncias de `shape`. É mudança de comportamento do diagnóstico: commit próprio, com teste de pares que diferem só no alvo.
- **P2 (a confirmar; severidade LOW).** `CombatTraceHub.Record` passa `world.predictionManager` a `Hurtbox.Historical` sem checar nulo (CombatTraceHub.cs:146). `Hurtbox.Historical` desreferencia `manager` em Hurtbox.cs:30, depois que as condições anteriores passam. Só ocorre se o manager for nulo numa consulta com `history >= 0`. Confirmar se `CombatWorld` pode consultar sem manager.
- **P3 (a confirmar; severidade LOW).** `CombatTraceHub.Attach` define `Enabled = true` (CombatTraceHub.cs:54). `CapsuleSmokeAgent.OnSceneLoaded` define `Enabled = false` para `-capsuleTrace 0` (CapsuleSmokeAgent.cs:117). `CombatWorld.Awake` chama `Attach` (CombatWorld.cs:46). Se um `CombatWorld` for criado depois de `OnSceneLoaded`, a opção é anulada. A ordem entre `Awake` dos objetos da cena e o evento `sceneLoaded` não foi verificada. Confirmar com um teste de `-capsuleTrace 0`.
- **P4 (comportamento a confirmar com o produto; severidade LOW).** O dash é consumido mesmo quando não ativa (CapsuleSimulation.cs:49). A ativação exige `grounded`, `cooldown <= 0` e `dashLeft <= 0` (71). O pulo tem buffer (`JumpBuffer`, CapsuleSimulation.cs:54) e o dash não tem. Um Ctrl pressionado no ar ou durante o cooldown é descartado. Pode ser intencional; não há evidência de defeito.
- **P5 (observação de segurança; limite documentado).** A prova do cliente é o próprio hash do token: `ClientTokenProof = RequiredTokenHash` (SessionConfig.cs:169-170; SessionConfigFileReader.cs:104-105). O servidor compara o hash recebido em tempo constante (LocalLabAuthenticator.cs:62-65). `Security.md:45` registra que o laboratório localhost não tem autenticação de produção nem criptografia nem política de relay nesta fase. Relevante antes de qualquer exposição fora de loopback. Não é defeito de código novo.
- **P6 (divergência de reset; a confirmar; severidade LOW).** O respawn (CapsuleMotor.cs:85-87) não zera `velocity`, `sliding` nem `missingTime`. A queda (CapsuleSimulation.cs:124-127) zera. Efeito potencial: depois do respawn, o fallback de input segue a regra antiga de `missingTime`. Pode ser intencional. Decidir antes de unificar os dois caminhos.

## 5. Verificados e descartados

- **D1. Outage do smoke não "prende" `packetLossChance`.** `NetworkSimulation` é struct (`Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Runtime/Transports/NetworkSimulation.cs:8`). `var simulation = _configuredSimulation` (CapsuleSmokeAgent.cs:185) copia, e a restauração reatribui a cópia original. Sem defeito.
- **D2. Journal gravando antes de criar o diretório.** `InputPipelineJournal.Begin` cria o diretório (InputPipelineJournal.cs:64) antes de qualquer escrita. A ordem de CapsuleSmokeAgent.cs:88-89 é segura.
- **D3. Estouro do valor de dano exibido.** `damageReceived` é contador `uint` acumulado (CombatState.cs:54), preservado no respawn (AbilitySimulation.cs:256-258). `unchecked(total - received)` (DummyDamageNumbers.cs:56) só estoura se o contador for zerado.
- **D4. Negação `LocalOnly` indevida por peer ausente.** `_peers` é preenchido em `OnServerConnected` (UDPTransport.cs:343), antes da autenticação. O ramo `peerAddress == null` (LocalLabAuthenticator.cs:59) é defensivo e não é alcançado pelo fluxo normal de autenticação.
- **D5. Snapshot duplicado altera o JSON.** `CombatLoadScenario.Snapshot()` é função pura (CombatLoadScenario.cs:117). A chamada dupla (CapsuleSmokeAgent.cs:204 e 219) só repete trabalho.
- **D6. `Describe()` a cada quadro.** `SessionOverlay` chama `Refresh()` com limite de 0,1 s (SessionOverlay.cs:403-405). `Describe()` roda a cerca de 10 Hz.
- **D7. Dependência de Editor no runtime.** Nenhum arquivo do escopo referencia `UnityEditor` (conforme CONTRIBUTING).

## 6. Top 10 passos de refatoração (valor / risco)

Ordenados por valor dividido por risco. Desempate: menor risco. Valor de 1 a 3; risco: LOW = 1, MEDIUM = 2, HIGH = 3 (ou MEDIUM, quando o passo 1 já estiver feito).

1. **Teste de caracterização bit a bit de `Step` (só testes).** Valor 3, risco 1, razão 3,0. Gravar trajetórias de `MoveState` com scripts de input fixos (salto, dash, rampa, queda e input ausente) e comparar os bits com o build atual. Pré-requisito dos passos 2 e 9. Verificação: o próprio teste EditMode; depois, `motor`.
2. **Constantes nomeadas em CapsuleSimulation, CapsuleMotor, CapsuleInputReader e nas tolerâncias de ControllerContract.cs:50-58.** Valor 3, risco 1, razão 3,0. Mesmos valores, mesmos literais de float. Verificação: compilação, passo 1, `motor` e `golden`.
3. **`IsFreshAction` compartilhada entre `Edge` (CapsuleMotor.cs:80) e `ConsumeAction` (CapsuleSimulation.cs:17-23).** Valor 2, risco 1, razão 2,0. Verificação: teste diferencial com `uint` perto do overflow (0, 1, 1024, 1025 e wrap-around).
4. **CapsuleInputReader: `CombatContext`, `TryGetKeyboard`, `TickModule` e `IntervalSeconds`.** Valor 2, risco 1, razão 2,0. Verificação: `input-timing`, `input-clock-sdk` e `combat`.
5. **DummyDamageNumbers: dividir `Update` e extrair `DamageDeltaTracker`.** Valor 2, risco 1, razão 2,0. Verificação: testes de sequência do tracker (primeiro quadro, reuso de slot, ator destruído, total crescendo).
6. **Mover `LabAdmission` e `LabDenial` para arquivo próprio, sem mudar declarações.** Valor 2, risco 1, razão 2,0. Incluir o `.meta`. Verificação: compilação, `session-network` e `golden`.
7. **Fingerprint: nomear os tokens e documentar a correspondência com o validador, sem mudar nenhum byte.** Valor 2, risco 1, razão 2,0. Não cachear sem invalidar por `_specs` (seção 2, item 1). Verificação: `golden`.
8. **`LabAdmissionPolicy` puro (`EvaluateAdmission` e `NormalizeMaxPlayers`), com `LocalLabAuthenticator.EvaluateAdmission` mantido como encaminhador.** Valor 3, risco 2, razão 1,5. Verificação: tabela de casos com um caso por `LabDenial`, na ordem atual, e `session-network`.
9. **Dividir `CapsuleSimulation.Step` em fases privadas (depois do passo 1).** Valor 3, risco 2 (com os testes), razão 1,5. Verificação: passo 1 (bit a bit), `motor`, `authority` e `input-timing`.
10. **CombatDebugView: `enum TraceSource`, paleta nomeada e helper `Arc`.** Valor 1,5, risco 1, razão 1,5. Verificação: compilar com `CAPSULE_COMBAT_DIAGNOSTICS` e comparar os vértices gerados para formas fixas.

**Fora do top 10 (razão 1,0 ou menos):** desacoplar `CapsuleMotor.Local` com registro explícito (CapsulePawnView, risco 2); dividir `CapsuleSmokeAgent.Update` e centralizar `SmokeProtocol` (risco 2, valor 2); extrair `CombatTraceRing` (risco 2); função compartilhada do strike com `CombatWorld` (risco 2, toca combate); renomear `IsometricCamera.Preview` para `ApplyPose` (atualizar dois chamadores do Editor).

**Correções de defeito, fora de refatoração:** P1 (`CombatTraceHub.Equivalent`), P2 e P3, em commits próprios, depois de confirmados.

## 7. Verificação recomendada

- **Gate do repositório:** `python3 -B Scripts/capsule.py verify --target Linux --checks-only` (`Documentation/BuildAndValidation.md:24`). Suítes obrigatórias (`Scripts/capsule/verification.py:16`): motor, combat, training, shield, modifier, authority, input-timing, input-clock-sdk, session-network e golden.
- **Smoke para mudanças de rede ou de estado:** `standalone-smoke`, `authority-smoke`, `combat-smoke --modifier-matrix` e `input-timing-matrix --impaired-first` (`Documentation/BuildAndValidation.md:79-87`).
- **Teste de caracterização (passo 1):** EditMode, criado antes de qualquer mudança em CapsuleSimulation ou CapsuleMotor.
- **Commits:** separar formatação e nomes de mudança de comportamento (CONTRIBUTING).

## 8. Contagem por risco

Contagem de linhas de achado nas tabelas da seção 3 (inclui as restrições da categoria 6):

| Arquivo | LOW | MEDIUM | HIGH | Total | Categoria (6) |
| --- | --- | --- | --- | --- | --- |
| ControllerContract.cs | 5 | 4 | 4 | 13 | 6 |
| CapsuleMotor.cs | 3 | 5 | 6 | 14 | 7 |
| CapsuleSimulation.cs | 5 | 1 | 6 | 12 | 4 |
| CapsuleInputReader.cs | 8 | 2 | 2 | 12 | 4 |
| CapsulePawnView.cs | 5 | 3 | 2 | 10 | 4 |
| IsometricCamera.cs | 4 | 2 | 1 | 7 | 3 |
| LabUiInput.cs | 2 | 1 | 2 | 5 | 2 |
| InputCaptureClock.cs | 3 | 0 | 1 | 4 | 1 |
| LocalLabAuthenticator.cs | 6 | 3 | 2 | 11 | 3 |
| CapsuleSmokeAgent.cs | 6 | 3 | 5 | 14 | 5 |
| DummyDamageNumbers.cs | 6 | 0 | 2 | 8 | 3 |
| Debug/CombatDebugView.cs | 9 | 2 | 0 | 11 | 2 |
| Debug/CombatTraceHub.cs | 5 | 4 | 2 | 11 | 5 |
| **Total** | **67** | **30** | **35** | **132** | **49** |

Possíveis defeitos (seção 4): 6 itens. P1 é confirmado pela leitura; P2, P3, P4 e P6 dependem de confirmação; P5 é observação de segurança sobre um limite já documentado. Itens descartados com evidência: 7 (seção 5).
