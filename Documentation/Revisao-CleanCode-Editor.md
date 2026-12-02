# Revisão Clean Code: `Assets/Game/Editor`

**Repositório:** `/home/boss/Desktop/Purrnet-Purrdiction-Technician` (branch `refactor/clean-architecture`)
**Snapshot:** HEAD `3c72c92` (commit `test(golden): add the deterministic golden master of the simulation core`, 07:49:37). Os 26 arquivos de `Assets/Game/Editor` fora de `GoldenMasterChecks.cs` são iguais ao HEAD. `GoldenMasterChecks.cs` tem um diff não commitado (11:02, ver nota no cabeçalho), que esta análise não cobre. Hash agregado de `cs+meta+asmdef` no snapshot do HEAD: `501602532b1231ee`.
**Escopo:** 27 arquivos `.cs` (3829 linhas). O pedido citava 26; o 27º, `GoldenMasterChecks.cs`, entrou no HEAD durante a revisão e foi incluído.
**Natureza:** somente leitura. Nenhum C# ou outro arquivo do projeto foi alterado. Nenhum Unity foi executado. Os defeitos da seção 5 foram inferidos por leitura e não reproduzidos.

Durante a revisão a árvore mudou várias vezes (entre 07:35 e 07:47 apareceram `ControllerBuild.cs` (+11 linhas), `GoldenMasterChecks.cs` (novo, depois 430 e 443 linhas), `Scripts/capsule/golden.py` e `Scripts/golden/`). Tudo foi commitado em `3c72c92`. Depois da escrita deste documento apareceram diffs não commitados em `Assets/Game/Editor/GoldenMasterChecks.cs` (10 linhas alteradas) e `Scripts/golden/golden-master.json` (4 linhas, duas chaves `motor.void.*`): sementes `VoidSeeds = {21, 22}` e um segundo cenário de motor de 900 ticks a partir de `(500, 5, 500)`, com `RunMotor` passando a receber `start` e `ticks`. Esse diff não foi auditado. Também apareceram `Documentation/Revisao-CleanCode-Runtime.md` e `Documentation/Revisao-CleanCode-Combat.md`, não rastreados e de outros trabalhos; não foram tocados. As linhas citadas valem para o HEAD `3c72c92`.

Estado final da checagem (11:07): o HEAD chegou a `8021e7c` (`refactor(motor): split CapsuleSimulation.Step into named phases and name its thresholds`). Entre `3c72c92` e `8021e7c`, o Editor só mudou em `GoldenMasterChecks.cs` (commit `88434bd`, cenário `motor.void.*`, com 4 linhas novas em `Scripts/golden/golden-master.json`). O commit `8021e7c` altera `Assets/Game/Runtime/CapsuleSimulation.cs` e não regrava a golden, que serve de oráculo para essa mudança. Há ainda um diff não commitado de 28 linhas em `GoldenMasterChecks.cs` (11:06) e alterações em `CapsuleMotor.cs` e `CapsuleInputReader.cs`. Nada disso foi auditado nem executado. As citações de `GoldenMasterChecks.cs` valem para `3c72c92`.

## 0. Como ler

- Citações `arquivo:linha` são do HEAD `3c72c92`.
- **Cat.** (categoria do pedido): 1 método longo ou god class; 2 responsabilidades misturadas; 3 duplicação; 4 magic number ou string; 5 nome; 6 hazard; 7 refator (está na coluna "Refator sugerido").
- **Risco** = risco de aplicar a sugestão. LOW: extração ou renomeação local, sem contrato externo. MEDIUM: toca contrato cruzado (nomes de check ou arquivo, JSON, digest, cena ou ativo) ou exige execução de Unity para provar. HIGH: altera ordem de efeitos (build, assets, estado estático) ou mexe em código sem teste automatizado.
- **Prova** = P1 a P6 (seção 4).

## 1. Contratos externos (o que não pode quebrar)

### 1.1 Entradas de linha de comando e de CI

| Método | Local | Chamador verificado | Situação |
|---|---|---|---|
| `ControllerBuild.RunChecksBatch` | `ControllerBuild.cs:356` | `Scripts/capsule/verification.py:72` (`checks_only`) | HEAD |
| `ControllerBuild.RunBatch` | `ControllerBuild.cs:392` | `verification.py:72` (padrão) | HEAD |
| `ControllerBuild.RunLinuxBatch` | `ControllerBuild.cs:401` | `verification.py:72` (alvo Linux) | HEAD |
| `ControllerBuild.RunGoldenBatch` | `ControllerBuild.cs:375` | `Scripts/capsule/golden.py:35` | HEAD |
| `ControllerBuild.BuildFromEnvBatch` | `ControllerBuild.cs:433` | `.github/workflows/unity-build-and-smoke.yml:248` (`buildMethod`). Lê `CAPSULE_BUILD_TARGET`, `_KIND`, `_VARIANT` (`ControllerBuild.cs:436-438`; workflow `:220-222`) | HEAD |
| `CapsuleMotorChecks.RunBatch` | `CapsuleMotorChecks.cs:323` | `Documentation/Validation.md:51` (gate de CI em workspace limpo). Nenhum script chama | Documentado |

Sem chamador no repositório (confirmar uso externo antes de remover ou mudar a assinatura):
- `ControllerBuild.Build*Batch` (`ControllerBuild.cs:410-431`): zero ocorrências em `Scripts`, `.github` e `Documentation`.
- `CombatChecks.RunBatch` (`CombatChecks.cs:284`): zero ocorrências fora do próprio arquivo.
- Sondas: `NetworkCombatProbe.Begin`, `NetworkInputProbe.Begin` e `BeginCrest`, `NetworkActionProbe.Begin` e `BeginMovementOutage`, `NetworkTrainingUiProbe.Begin`; `KernelProfile.Run`; `AuthorityAuthoring.Apply`, `ModifierAuthoring.Apply`, `PassiveShieldAuthoring.Apply`, `ControllerHardeningUpgrade.Apply` e `ControllerSceneBuilder.FixGraphicsOrigin`. Nenhum chamador de código. Aparecem só em `Documentation/History` (e `RepositoryContentReview.md` para a hardening).

MenuItems (uso humano): `ControllerSceneBuilder.cs:15` ("Game/Build Controller Lab"), `CombatLabAuthoring.cs:15` ("Game/Upgrade Raw Combat Lab"), `TrainingHudAuthoring.cs:13` ("Game/Upgrade Training HUD"), `LabPresentationUpgrade.cs:8` ("Game/Repair Lab Surfaces And Camera").

### 1.2 Relatórios JUnit consumidos por `common.assert_junit`

Regras de `Scripts/capsule/common.py:510-530`: raiz `testsuite`; atributos `tests` e `failures` obrigatórios; `tests >= 1`; `failures == 0`; número de `testcase` igual a `tests`; nenhum `failure`, `error` ou `skipped` dentro de `testcase`; `errors`, `skipped` e `disabled` (se presentes) iguais a 0; todo `testcase` com `name` não vazio; mtime do arquivo maior ou igual ao início da execução.

Lista obrigatória: `verification.py:16` (`REQUIRED_SUITES = ("motor", "combat", "training", "shield", "modifier", "authority", "input-timing", "input-clock-sdk", "session-network", "golden")`). Arquivos `TestResults/{suite}-checks.xml`, lidos em `verification.py:81-82` e `:116`. Os 10 nomes batem com os 10 arquivos que o C# grava (conferido linha a linha na tabela abaixo).

| Suíte | Arquivo | Escritor C# | `testsuite/@name` | Conforme a `assert_junit`? |
|---|---|---|---|---|
| motor | motor-checks.xml | `CapsuleMotorChecks.cs:299` (sucesso); `:22` (erro de setup) | CapsuleRegression | Sucesso: sim. Setup: NÃO (`tests="1" errors="1"`, sem `failures`, elemento `error`; D6) |
| combat | combat-checks.xml | `CombatChecks.cs:275` | CombatRegression | sim |
| training | training-checks.xml | `TrainingChecks.cs:88` | TrainingRegression | sim |
| shield | shield-checks.xml | `ShieldChecks.cs:74` | PassiveShieldRegression | sim |
| modifier | modifier-checks.xml | `ModifierChecks.cs:187` | ModifierRegression | sim |
| authority | authority-checks.xml | `AuthorityChecks.cs:150` | AuthorityRegression | sim |
| input-timing | input-timing-checks.xml | `InputTimingChecks.cs:61` | InputTimingRegression | sim |
| input-clock-sdk | input-clock-sdk-checks.xml | `InputClockSdkChecks.cs:33` | InputClockSdkRegression | sim (ver D1) |
| session-network | session-network-checks.xml | `SessionNetworkChecks.cs:170` | SessionNetworkContract | sim |
| golden | golden-checks.xml | `GoldenMasterChecks.cs:425-443` (`WriteJunit`) | GoldenMaster | sim. O modo update grava tudo como PASS (D4) |

Workflows que enviam `TestResults/*checks.xml` como artefato: `.github/workflows/unity-build-and-smoke.yml:167` e `.github/workflows/unity-windows.yml:67`.

Saídas sem consumidor no repositório: `TestResults/*-checks.txt`, `kernel-profile.txt`, `golden-actual.json`, `source-before-build.tsv`, `source-after-build.tsv`, `source-build-drift.txt` (`ControllerBuild.cs:218-222`), `build-status.json` (`ControllerBuild.cs:60`), `TestResults/NetworkProbes/*` (`NetworkProbeScope.cs:42`, `:82`, `:104`, `:141`, `:145`).

Cobertura de teste do lado Python: `Scripts/tests/test_junit.py` exercita só `assert_junit`, com XML de fixture. Nenhum teste gera o XML pelo C# nem o valida.

### 1.3 Contratos por nome de campo (`JsonUtility`)

`JsonUtility` usa o nome do campo como chave JSON. Renomear um campo quebra o contrato sem erro de compilação:
- Manifesto: `BuildState` (`ControllerBuild.cs:41-50`) e `BuildFile` (`ControllerBuild.cs:52-57`). O Python lê `sourceDigest`, `release`, `configuration`, `runId`, `target`, `status`, `sourceCommit`, `smokeHooks`, `diagnosticHooks` e `files[].path/sha256/bytes` em `common.py:462-470`, `:480-489`, `:506` e em `peers.py:129-131`.
- Sondas: `NetworkProbeScope.cs:17-38` (`Request`, `ServerSample`, `Result`). Sem consumidor no repositório, mas é protocolo de arquivos.
- Golden: `GoldenMasterChecks.cs:36-41` (`GoldenFile`: `keys`, `values`), lido e gravado por `Scripts/capsule/golden.py:20-22`.

### 1.4 Digest de fonte (contrato C# e Python)

- C#: `SourceFiles()` em `ControllerBuild.cs:74-80` (pastas `Assets`, `Scripts`, `ProjectSettings`, `Packages/dev.purrnet.purrdiction`, mais `Packages/manifest.json` e `Packages/packages-lock.json`). Filtro `IncludeSourceFile` em `:62-72`. Hash por arquivo em `:82-86`. `SourceDigest()` em `:115-132`, com o domínio `"all-assets+scripts+project-settings+embedded-sdk-v4"` (`:122`) e o escopo de proveniência (`:165`).
- Python: `PROVENANCE_SCOPE` (`common.py:22`); `is_source_file` (`common.py:397-401`); `source_digest` (`common.py:415`); `_write_string`, formato 7-bit do `BinaryWriter` (`common.py:404`).
- Paridade por leitura: os filtros coincidem (`__pycache__`, `.pyc` e `.pyo` sem diferença de caixa, `.DS_Store` com caixa exata, `Thumbs.db` sem diferença de caixa).
- Divergências (LOW): ordenação C# por `StringComparer.Ordinal` (UTF-16) contra Python por bytes UTF-8, que só difere com caracteres fora do BMP. Pasta ausente lança exceção em C# (`ControllerBuild.cs:74-78`) e é ignorada em Python.
- Cobertura: `Scripts/` entra no digest, inclusive `Scripts/golden/golden-master.json`. O código do PurrNet não entra: `dev.purrnet.purrnet` é dependência git (`Packages/manifest.json:14`), com cache em `Library/PackageCache`.
- Lacuna: nenhum teste em `Scripts/tests` compara `common.source_digest` com `ControllerBuild.SourceDigest()`. O "byte-identical" de `common.py:416` não tem teste que o prove.
- Efeito colateral: `NormalizeBuildSettings` (`ControllerBuild.cs:16-39`) regrava `RenderPipelineGlobalSettings` (`:33-38`) em cada `RunChecksBatch` (`:360`).

### 1.5 Validadores e ativos que eles exigem

Ativos conferidos com `stat` (todos existem): `Assets/Game/Scenes/ControllerLab.unity`; `Assets/Game/Prefabs/PlayerCapsule.prefab`; `Assets/Game/Prefabs/Combat/{Bolt,GroundBox,Target}.prefab`; `Assets/Game/Config/Combat/RawAbilities.asset`; `Assets/Game/Config/{PredictedPrefabs,NetworkPrefabs,ServerStrict}.asset`; `Assets/Game/Materials/{Capsule,Floor}.mat`; `Assets/Game/UI/{TrainingHud.uxml,TrainingHud.uss,TrainingHud.tss,TrainingPanel.asset}`; shaders `Assets/Game/Shaders/{AntialiasedWorldGrid,CombatDebugLines}.shader`. Os nomes `weapon-3` e `weapon-6` existem no UXML (`TrainingHud.uxml:40`, `:43`).

Exceção: `Packages/dev.purrnet.purrnet/Defaults/NetworkRules/ServerStrict.asset` (`ControllerSceneBuilder.cs:81`) não existe no caminho do repositório. Existe em `Library/PackageCache/dev.purrnet.purrnet@71db8b485245/Defaults/NetworkRules/ServerStrict.asset` (977 bytes). Só resolve depois de o Unity importar o pacote.

| Validador | Local | Exige (cena, objetos, ativos) | Chamado por |
|---|---|---|---|
| `ControllerContractValidator.ValidateLab` | `ControllerContractValidator.cs:63-133` | Cena ativa `ControllerLab.unity`, `sceneCount == 1`, Edit Mode (`:66`). Prefab `PlayerCapsule` (`:16`, `:68`). Exatamente 1 NetworkManager com UDP `127.0.0.1`, porta `5000`, `maxConnections` igual a `MaxPlayers`, tickRate e `Deny` em mismatch (`:79-88`). Exatamente 1 PredictionManager (`:94-99`). 1 PredictedPlayerSpawner com um ponto `LabSpawn` em `SharedSpawn` (`:101-118`). Prefab registrado sem pooling (`:119-120`). Ramps `25 degree ramp`, `40 degree ramp`, `60 degree steep slope` e `Ramp-backed stairs` com MeshCollider (`:122-127`). Nenhum `Visual stair*` com collider (`:128-130`). `bundleVersion == Release` (`:131`) | `ControllerBuild.cs:94`; callback `OnPreprocessBuild` (`:18`, ordem 0); `TrainingHudAuthoring.cs:40`; `CombatLabAuthoring.cs:70`; `AuthorityAuthoring.cs:22`; `ModifierAuthoring.cs:13`; `PassiveShieldAuthoring.cs:20`; `ControllerHardeningUpgrade.cs:43`; checks |
| `CombatContractValidator.ValidateLab` | `CombatContractValidator.cs:14-51` | Chama `TrainingHudAuthoring.Validate()` (`:16`). Instala o catálogo (`:19`, efeito colateral). 1 CombatWorld com catálogo e dois prefabs transientes (`:17-20`). Colisão 8-9 e 9-9 ignorada (`:21`). Policy FullPrediction (`:22`). `_forwardViewOffsets` e `_maxLagCompensationSeconds == 0.15` (`:25-27`). Atores `PlayerCapsule` e `Target.prefab` (`:28-31`, `:52-73`). `Bolt` e `GroundBox` registrados uma vez, sem pooling (`:32-41`). Atores mais `MaxPlayers` no máximo `MaxActors` (`:43`). Alvo registrado uma vez (`:45-47`) | `ControllerBuild.cs:95`; `OnPreprocessBuild` (`:13`, ordem 1); `CombatLabAuthoring.cs:70`; `AuthorityAuthoring.cs:22`; `ModifierAuthoring.cs:13`; `PassiveShieldAuthoring.cs:20`; checks |
| `TrainingHudAuthoring.Validate` | `TrainingHudAuthoring.cs:42-51` | 1 SessionOverlay com layout, stylesheet, panelSettings e tema (`:44-46`). PanelSettings com `ConstantPixelSize` e scale 1 (`:47-48`). Nenhum UIDocument na cena (`:49-50`) | `CombatContractValidator.cs:16`; `SessionNetworkChecks.cs:31`; `TrainingHudAuthoring.cs:40` |

### 1.6 asmdef e fronteira Runtime e Editor

- `Assets/Game/Editor/CapsuleGame.Editor.asmdef`: references = `CapsuleGame.Runtime`, `PurrNet.Runtime`, `PurrNet.Prediction`, `Unity.InputSystem`, `ParrelSync`; includePlatforms = `Editor`.
- `Assets/Game/Runtime/CapsuleGame.Runtime.asmdef` não referencia `CapsuleGame.Editor`. Regra respeitada.
- Busca por `UnityEditor` e `CapsuleGame.Editor` em `Assets/Game/Runtime`: nenhum resultado. Regra respeitada.
- `Packages/dev.purrnet.purrdiction/Runtime/Prefabs/PredictedPrefabs.cs` usa `UnityEditor` só dentro de `#if UNITY_EDITOR` (linhas 7-11, 54-95, 103-195).
- Observação: os 27 tipos do Editor estão no namespace global (`namespace` aparece 0 vezes em `Assets/Game/Editor`), mas o asmdef declara `rootNamespace: CapsuleGame.Editor`. Há risco de colisão de nomes (`Build`, `Probe`, `Check`).
- `ParrelSync` é dependência de compilação do assembly Editor: `ClonesManager.IsClone` aparece em 5 lugares, e `GetOriginalProjectPath` em `NetworkProbeScope.cs:42`.

## 2. Duplicação e helper compartilhado

Contagens no snapshot (grep em `Assets/Game/Editor/*.cs`):
- 9 definições de `void Check(` locais: `CapsuleMotorChecks.cs:37`, `CombatChecks.cs:19`, `SessionNetworkChecks.cs:22`, `AuthorityChecks.cs:20`, `ModifierChecks.cs:18`, `ShieldChecks.cs:17`, `TrainingChecks.cs:19`, `InputTimingChecks.cs:18` e `NetworkTrainingUiProbe.cs:76` (variante `Check(id, pass, message)`).
- 11 chamadas a `XmlWriter.Create` em 10 arquivos; 10 gravações de `WriteAttributeString("failures", ...)`.
- 10 `File.WriteAllLines("TestResults/...")` (7 são TXT de suíte; 3 são saídas de build em `ControllerBuild.cs:218-222`); 12 `Directory.CreateDirectory("TestResults")`; 8 `File.Delete("TestResults...")`. Sete arquivos apagam os resultados no início. `AuthorityChecks.cs`, `InputTimingChecks.cs` e `InputClockSdkChecks.cs` não apagam.
- 6 criações de fixture com `NewScene(...)`; 5 `OpenScene(...)`; 10 `EditorApplication.update +=` e `-=`.
- 42 acessos por nome (`FindProperty("...")`), a maioria a campos serializados do PurrNet e alguns a componentes do próprio projeto.

**Proposta: `RegressionSuite`** (Editor-only, mesmo assembly). Esqueleto:

```csharp
var suite = new RegressionSuite("CombatRegression", "combat-checks"); // TestResults/combat-checks.{xml,txt}
suite.Check("nome do caso", pass, "detalhe");   // substitui os 9 harnesses
suite.Run(() => { /* corpo atual */ });          // guarda Edit Mode; apaga saídas antigas;
                                                 // exceção vira testcase "setup/runtime" (primeira linha no nome, pilha no detalhe);
                                                 // finally grava TXT e XML; lança se houver FAIL
```

Schema único: `testsuite` (`name`, `tests`, `failures`), `properties` opcional, `testcase/@name` e `failure` com o detalhe. TXT com uma linha por caso.

Classes que passariam a usar (10): `CapsuleMotorChecks` (inclui o caminho de setup), `CombatChecks`, `TrainingChecks`, `ShieldChecks`, `ModifierChecks`, `AuthorityChecks`, `InputTimingChecks`, `InputClockSdkChecks`, `SessionNetworkChecks` e `GoldenMasterChecks` (`WriteJunit` e o caminho de update). Não usariam: `NetworkProbeScope` e as 4 sondas (protocolo de arquivos próprio, sem XML).

Preservar sem mudança: nomes de suíte (tabela 1.2) e nomes-base de arquivo (`*-checks`), porque `verification.py:16` e `:81-82` dependem deles.

Diferença observável a declarar: o texto do elemento `failure` muda. `CapsuleMotorChecks` grava `FAIL nome: detalhe`, `CombatChecks` grava só o detalhe e os demais gravam o nome. O veredito (presença do elemento) não muda, e `assert_junit` não lê o texto.

Prova (P1): rodar `RunChecksBatch` antes e depois e comparar (a) nomes das suítes, (b) `tests` e `failures`, (c) lista ordenada de `testcase/@name`, (d) veredito de `assert_junit` nas 10 suítes. A única diferença permitida é `utc`.

## 3. Achados por arquivo

Agrupadas por arquivo, nas seções 3.1 a 3.27. Cada tabela segue as categorias do pedido; a coluna Prova indica o teste que cobre a sugestão.

### 3.1 `AuthorityAuthoring.cs` (25 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 2 | Migração de capacidade do transporte mais validação dupla (`:17-22`). | Remover se já aplicada (passo 4 do plano). | LOW | P4 |
| 3 | Guarda igual às outras (`:15-16`); `bundleVersion` (`:20`); validação dupla (`:22`). | Helper de guarda repetida (ver 3.10 e 3.26). | LOW | P4 |
| 4 | Texto de retorno com `30`, `64/256/128` (`:23`) fixos. | Montar a partir das constantes. | LOW | — |
| 6 | `FindAnyObjectByType<NetworkManager>()` (`:17`) e `GetComponent<UDPTransport>()` (`:18`) sem checagem de null. | Erro explícito. | LOW | — |
| 6 | Sem `MenuItem` e sem chamador de código. Citado só em `Documentation/History/Releases/V0.2.0.6/UserManual.md`. | Confirmar e remover. | LOW | — |

### 3.2 `AuthorityChecks.cs` (156 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 140 linhas (`:16-155`). | Grupos: regras de rede, limites de batch, near-cooldown, fuzz, malha côncava. | MEDIUM | P1 |
| 2 | Mistura regras de `NetworkManager` (`:27-41`), cooldown de intenção, fuzz (`:123-136`) e física de malha (`:137-146`). | Separar. | MEDIUM | P1 |
| 3 | Harness (`:20`) igual ao de `SessionNetworkChecks.cs:22` e `ModifierChecks.cs:18`. XML (`:150-152`) igual. Fixture de cena (`:137`, `:148`). | `RegressionSuite`. | LOW | P1 |
| 4 | `ControllerContract.MaxPlayers==30` e `30*...` (`:25-26`) repetem o 30. `36` e `96` (`:25`) são limites. `1024` (`:108`, `:111`) é `ControllerContract.MaxActionAdvance` (`ControllerContract.cs:27`). `4097` (`:114`) é `CombatContract.MaxCoordinate+1` (`CombatContract.cs:41`). `4` (`:48`, `:51`) é `MaxCommands`. | Constantes do contrato. | LOW | P1 |
| 5 | Nome com erro `"fit30-player"` (`:26`). Nomes `entering`, `committed`, `value`, `s`. | Renomear (muda identidade do caso; anotar). | LOW | P1 |
| 6 | `CombatContract.ResetDefaults()` (`:148`) restaura `Defaults()` de código (D8). | Restaurar o valor anterior. | MEDIUM | P1 |
| 6 | Filtro de log por texto `"Physics.ClosestPoint"` (`:140`), acoplado à mensagem do Unity. | Documentar a versão do Unity ou usar outra checagem. | MEDIUM | P1 |
| 6 | `FindAnyObjectByType<NetworkManager>()` sem checagem (`:27`). | Erro explícito. | LOW | — |

### 3.3 `CapsuleMotorChecks.cs` (329 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `RunChecks` tem 287 linhas (`:32-318`) com 66 checks. God method. | Dividir por grupo (movimento, rampas, ações, prefab, admissão). | MEDIUM | P1 (mesmos 66 nomes) |
| 2 | Mistura fixture de cena (`:44-45`, `:292-294`), simulação, mutação de prefab (`:204-231`), XML e TXT (`:296-315`) e entrada batch (`:323`). | Relatório em `RegressionSuite`; mutação em grupo próprio. | MEDIUM | P1 |
| 3 | Harness próprio (`:37-38`). XML duplicado (`:22-26`, `:299-315`). `ControllerContractValidator.PrefabErrors(copy).Length != 0` repetido 6 vezes (`:209-229`). Cópia do controller a partir do template (`:49-53`) repete `GoldenMasterChecks.cs:289-291`. | `RegressionSuite`; `ExpectInvalid(copy, rótulo)`; `CapsuleFixtures.CopyController`. | LOW | P1 |
| 4 | Literais de contrato: `1f / 60` (`:65`, `:94` etc.); `5`, `6.5f` e `10` (`:94-96`, `:250`, `:255`) são `ControllerContract.Walk/Run/Dash` (`ControllerContract.cs:21`); máscara `1` (`:175`) é `ControllerContract.WorldMask` (`ControllerContract.cs:20`); ticks `180`, `90`, `120`; tolerâncias `.03f`, `.05f`, `.0001f`. | Constantes do contrato; tolerâncias nomeadas. | LOW | P1 |
| 5 | Três entradas (`Run`, `RunChecks`, `RunBatch`) com nomes parecidos. Variáveis `bad` e `huge` reatribuídas (`:73-75`, `:287`). Nomes de caso com números embutidos (`"run 6.5 m/s"`, `:96`). | Nomes de entrada claros; não reaproveitar variáveis. | LOW | P1 (nomes idênticos) |
| 6 | Caminho de setup sem `failures` (`:19-27`): D6. | Usar o helper. | LOW | P1 |
| 6 | `testcase/@name` extraído por `message.Substring(5).Split(": ")[0]` (`:309`): nome com ": " é truncado. | Gravar o nome direto. | LOW | P1 |
| 6 | Campos privados lidos por string: `_graphics`, `_characterControllerPatch`, `worldLayers` (`:220-228`). | Mesma dependência de nomes do validador (ver 1.5). | MEDIUM | P1 |
| 6 | `LayerMask.NameToLayer("Player")` pode devolver -1 (`:48`, `:228`) sem checagem; `1 << -1` passa em silêncio. | Checar e lançar. | LOW | P1 |

### 3.4 `CombatChecks.cs` (285 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 270 linhas (`:14-283`) com 87 chamadas `Check`. God method. | Dividir por suíte temática: aceitação, buffer, canal, carga, entrega, queries, falha de prefab. | MEDIUM | P1 |
| 2 | Mistura fixture, simulação, filas de entrega, queries físicas, injeção de falha em prefab e relatório. | `CombatFixtures` e `RegressionSuite`. | MEDIUM | P1 |
| 3 | `Command` e `Step` locais (`:27-35`) repetem `ModifierChecks.cs:20-28`, `TrainingChecks.cs:25-27`, `AuthorityChecks.cs:54-58` e `ShieldChecks.cs:18`. O último argumento tem quatro semânticas: `Math.Max(0,tick-3)` (`:34`), `tick-3` (`TrainingChecks.cs:27`), `tick` (`AuthorityChecks.cs:58`) e `0` (`ShieldChecks.cs:18`). | `CombatFixtures.Begin(...)` com nome explícito para cada semântica. | MEDIUM | P1 |
| 3 | Padrão `bool rejected=false; try{...}catch(InvalidOperationException){rejected=true;}` repetido em `:244-253` e `:263`. | `Rejects(Action)`. | LOW | P1 |
| 3 | Criar ator (prefab, `RefreshReferences`, `Bind`) repetido em `TrainingChecks.cs:72-76`, `AuthorityChecks.cs:144` e `:189-196`. | `CombatFixtures.SpawnActor(path, point)`. | LOW | P1 |
| 4 | `257` (`:256`) é `CombatContract.QueryCapacity + 1` (`CombatContract.cs:39`). `16` (`:97`) é `MaxVictims` (`:39`). `4` (`:80-81`) é `MaxCommands` (`:38`). `.15f` (`:177`) é raio. `QueryBudget+1` (`:236`) já é relativo. | Constantes do contrato. | LOW | P1 |
| 5 | Nomes de uma letra reaproveitados (`s`, `c`, `d`, `r`, `copy`, `shape`). | Renomear. | LOW | P1 |
| 6 | `RunBatch` sem guarda de batch (`:284`): D7. | Adicionar a mesma guarda de `CapsuleMotorChecks.cs:325`. | LOW | — |
| 6 | Estado global de query (`CombatQueries.Work` e `Overflows`) e catálogo instalado pelo validador (`:23`). | Resetar por suíte, explicitamente. | MEDIUM | P1 |

### 3.5 `CombatContractValidator.cs` (74 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `ValidateLab` tem 37 linhas (`:14-51`). `ValidateActor` tem 19 (`:52-73`). | — | LOW | P4 |
| 2 | Valida e também instala o catálogo (`:19`), valida física (`:21`), prediction (`:22-27`) e prefabs (`:28-47`). | Separar `InstallCatalogue()` como passo explícito (passo 8 do plano). | HIGH | P4 + P1 |
| 3 | Modelo de erro diferente de `ControllerContractValidator`: lança no primeiro erro aqui e agrega lá (`:132`). | Unificar (muda mensagens). | MEDIUM | P4 |
| 4 | Camadas `8` e `9` (`:21`), `"Player"` (`:55`), `2` (`:67`) e `1` (`:64`). Mensagens fixas "0.15-second" (`:27`) e "0.5 seconds" (`:72`). | Constantes; montar a mensagem a partir delas. | LOW | P4 |
| 5 | `#if UNITY_EDITOR` ou `CAPSULE_COMBAT_DIAGNOSTICS` (`:48-50`): `UNITY_EDITOR` é sempre verdadeiro neste assembly, então a condição não muda nada. | Remover o `#if` ou documentar. | LOW | P4 |
| 6 | Igualdade exata de float: `lossyScale != Vector3.one` (`:55`), `localRotation != Quaternion.identity` (`:63`), `c.center != Vector3.up` (`:64`), `storeHistoryInSeconds != HistorySeconds` (`:71`). Frágil a arredondamento. | Tolerância. | MEDIUM | P4 |
| 6 | `OnPreprocessBuild` (`:13`) valida em todo build do jogador, inclusive de outras cenas. | Documentar. | LOW | — |

### 3.6 `CombatLabAuthoring.cs` (152 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Apply` tem 56 linhas (`:16-71`). `ConfigureActor` tem 22 (`:82-103`). | `ConfigureLayers`, `FixtureScene`, `ConfigureManager`. | MEDIUM | P4 |
| 2 | Mistura ativo de catálogo (`:24-27`), prefab do jogador (`:28-36`, `:82-103`), transientes (`:112-124`), alvo (`:125-146`), fixtures de cena (`:52-68`), TagManager e física (`:74-81`) e validação (`:70`). | Separar. | MEDIUM | P4 |
| 3 | `Register` (`:147-151`) repete `ControllerSceneBuilder.cs:75-76`. Corpo do alvo (`:139-141`) repete `ControllerSceneBuilder.cs:53-58`. CharacterController (`:88-89`) repete `ControllerSceneBuilder.cs:44-45`. | Fábrica de ator compartilhada. | LOW | P4 |
| 4 | `capsule.height=2` e `radius=.4f` (`:96`) são `CombatContract.HurtHeight/HurtRadius` (`CombatContract.cs:41`). Coincidem hoje, mas são duas fontes. Também: `layer 9` (`:77`), `"Hurtbox"` (`:92`), `"Raw Combat Fixtures"` (`:52`), `"Near Target A/B"` (`:65-67`), `i==2` (`:60`), coordenadas (`:56`), `"Assets/Game/Materials/Capsule.mat"` (`:141`). | Constantes e `LabNames`. | LOW | P4 |
| 5 | `Transient(path, bool area, ...)` (`:112`) tem flag booleana. Nomes de raiz `"GroundBox"` e `"Bolt"` (`:115`). | Enum de tipo de transiente. | LOW | P4 |
| 5 | `Folder` (`:72`) e a constante `TrainingHudAuthoring.Folder` (`TrainingHudAuthoring.cs:12`). | Nomes distintos. | LOW | — |
| 6 | D10: `Transient` devolve o prefab existente sem reconfigurar (`:114`). `Dummy` reconfigura (`:127-133`). | Unificar a idempotência (decidir o comportamento). | MEDIUM | P4 |
| 6 | `Dummy` usa `contents.transform.Find("Graphics")` (`:131`) e `LoadAssetAtPath<Material>` (`:141`) sem checar null. Dependência silenciosa do passo do `ControllerSceneBuilder`. | Erro explícito. | LOW | P4 |
| 6 | Grava o prefab do jogador (`:34`) e salva a cena (`:69`) antes de validar (`:70`). | Validar antes de gravar. | MEDIUM | P4 |
| 6 | `_characterControllerPatch` recebe o componente `CharacterController` (`:109`) por conversão implícita Object para bool. | Comparar com `null` explicitamente. | LOW | P4 |
| 6 | `PredictionManager` por `FindAnyObjectByType` sem checagem (`:40`). | Erro explícito. | LOW | P4 |

### 3.7 `ControllerBuild.cs` (445 linhas; `Build` com 161)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Build` tem 161 linhas (`:138-298`) e mistura preflight, staging, `BuildPlayer`, drift, hash, publicação e manifesto. | Extrair `StagePlayer`, `VerifyNoDrift` e `PublishStaging`, mantendo a ordem: normalização (`:145`), digest (`:160`), manifesto inicial (`:171`), `finally` (`:200-214`), drift (`:215`). | HIGH | P3 |
| 2 | Responsabilidades misturadas: hash (`:82-86`, `:241-247`, `:279-281`), IO de publicação (`:257-284`), reflexão no Unity Connect (`:21-25`), git (`:331-348`) e entradas batch (`:356-434`). | `SourceInventory` (`:62-86`, `:115-132`), `BuildPublisher`, `BuildSettingsNormalizer` (`:16-39`), `BatchEntryPoints`. | MEDIUM | P3 (digest) e P1 |
| 3 | SHA-256 aparece três vezes. `Build/V{Release}/...` e `Build/Linux/V{Release}/...` são montados duas vezes (`:147-149`, `:172-174`). A proveniência é literal em `:122` e `:165`, e em `common.py:22`. A guarda `isBatchMode` aparece em `:358` e `:386`. | `Sha256File`, `BuildRoot(linux)`, `const ProvenanceScope` (valor igual a `common.py:22`), `RequireBatchMode()`. | LOW | P3 |
| 4 | Magic: `"TestResults/..."` (`:60`, `:218-222`, `:352`); `"build-manifest.json"` (`:262`, `:322`); `"CapsuleLab.exe"` (`:134`); `"/bin/chmod"` (`:304`); `state.files.Length + 1` (`:285`, o +1 é o manifesto); defines `CAPSULE_SMOKE_TESTS` e `CAPSULE_COMBAT_DIAGNOSTICS` (`:96-100`, `:190`); `"Build"` (`:314`). | Constantes em um lugar, com o +1 comentado. | LOW | P3 |
| 5 | `Build(string kind, bool smoke, bool linux)` (`:138`) usa flags posicionais. `Write(BuildState)` (`:350`) grava o status, e o nome não diz isso. `BuildRunId` (`:59`) lê a env no carregamento do tipo; nenhum workflow define `CAPSULE_BUILD_RUN_ID`. | `BuildRequest(kind, variant, target)`; `WriteStatus`. | MEDIUM | P3 |
| 5 | `BuildFromEnvBatch` valida `target` e `variant` (`:439-442`) mas não `kind`; `kind` só é validado em `Preflight` (`:90-91`). | Validar os três no mesmo lugar. | LOW | P3 |
| 6 | `.previous-<guid>` (`:252`) e `.staging/<guid>` (`:172-174`) nunca são limpos: `Build/` cresce sem limite. | Política de retenção explícita (decisão do dono; não apagar automaticamente). | MEDIUM | — |
| 6 | `NormalizeBuildSettings` regrava `RenderPipelineGlobalSettings` e chama `SaveAssets` (`:33-38`) a cada `RunChecksBatch` (`:360`). | Documentar como efeito colateral ou separar em passo de build. Checagem somente leitura exige decisão. | MEDIUM | P1 + `git status` após checks |
| 6 | Caminhos relativos ao cwd: `:218-222` e `:352`. `StatusFile` usa `GetFullPath` (`:60`). `SourceFiles()` usa pastas relativas (`:74-80`). | `Path.GetFullPath` a partir da raiz do projeto. | LOW | P3 com cwd diferente |
| 6 | `SourceCommit()` redireciona stderr e não lê (`:339`): D15. | Ler stderr ou não redirecionar. | LOW | — |
| 6 | O digest não cobre o código do PurrNet (`Packages/manifest.json:14`). | Declarar a lacuna no contrato, ou incluir o cache do pacote. | MEDIUM | decisão de escopo |

### 3.8 `ControllerContractValidator.cs` (134 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `ValidateLab` tem 71 linhas (`:63-133`). `PrefabErrors` tem 30 (`:31-61`). | `ValidateNetwork`, `ValidatePrediction`, `ValidateSpawn`, `ValidateRamps`. | MEDIUM | P4 |
| 2 | Mistura validação de prefab, cena, rede, prediction e callback de build. | Separar. | MEDIUM | P4 |
| 3 | Repete o `ControllerSceneBuilder`: `BuiltInSystems` (`:94`) é `ControllerSceneBuilder.cs:103`; `UpdateViewMode.LateUpdate` (`:99`) é `:105`; `StartFlags` (`:87-88`) é `:92-93`; `arraySize != 1` (`:107`) é `:114`; nomes das ramps (`:122`) são `:125-128`; `"Visual stair"` (`:130`) é `:133`. | Constantes do lab compartilhadas. | MEDIUM | P4 |
| 4 | `5000` e `"127.0.0.1"` (`:79`); tolerância `.000001f` (`:112`); `_predictionPolicySource != 1` (`:56`). | Constantes. | LOW | P4 |
| 5 | `AuthorityRuleErrors` e `PrefabErrors` devolvem lista. `ValidateLab` e `ValidateCapsule` (`:37`) lançam. Três estilos. | Um estilo. | MEDIUM | P4 |
| 6 | Nomes de propriedade PurrNet como string (`:47`, `:50`, `:51`, `:56-57`, `:81`, `:95-99`, `:105-107`). Se o nome mudar, `FindProperty` devolve null e o erro vira NRE, não mensagem de validação. | Helper que lança mensagem clara. | MEDIUM | P4 |
| 6 | `catch (Exception e) { errors.Add(e.Message); }` (`:37-38`) transforma erro de programa em erro de contrato. | Capturar só o erro esperado. | MEDIUM | P4 |
| 6 | `GameObject.Find(name)` (`:124`) ignora objetos inativos. Ramp desativada vira "missing" sem explicação. | Mensagem que diga "inativo ou ausente". | LOW | P4 |

### 3.9 `ControllerHardeningUpgrade.cs` (45 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Apply` tem 36 linhas (`:9-44`). | — | LOW | — |
| 2 | Mistura prefab, cena, componentes de rede, regras e prediction numa migração pontual. | Remover se confirmado sem uso (passo 4 do plano). | LOW | P4 |
| 3 | Fiação de rede repete `ControllerSceneBuilder.cs:96-98`. `bundleVersion` (`:40`). | Fábrica de rede. | LOW | P4 |
| 4 | `"Assets/Game/Prefabs/PlayerCapsule.prefab"` (`:14`) repete `ControllerContractValidator.PrefabPath` (`:16`). `"_defaultMiscRules.versionMismatchBehaviour"` (`:34`) repete `ControllerSceneBuilder.cs:97`. | Constantes. | LOW | P4 |
| 5 | Nome "Hardening" não diz o que faz. `rules` guarda um `SerializedObject` (`:33`). | Renomear ou remover. | LOW | — |
| 6 | Sem `MenuItem` e sem chamador de código. `Undo.AddComponent` (`:28`, `:32`) misturado com `ApplyModifiedProperties` (`:31`, `:35`, `:39`), sem `WithoutUndo`, outro estilo. | Remover após confirmação. | LOW | — |
| 6 | `FindAnyObjectByType<PredictionManager>()` (`:36`) sem null: `new SerializedObject(null)` lança sem mensagem. | Erro explícito. | LOW | — |

### 3.10 `ControllerSceneBuilder.cs` (216 linhas; `Build` com 146)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Build()` tem 146 linhas (`:16-161`): layers, materiais, prefab, rede, prediction, cenário, câmera e build settings. | Dividir em passos privados com a ordem preservada. | MEDIUM | P4 |
| 2 | Mistura edição de cena, IO de ativos (`:70-83`, `:184-189`), TagManager (`:27-33`) e EditorBuildSettings (`:156-158`). | `LabAssets` e `LabScene`. | MEDIUM | P4 |
| 3 | `SetObject`, `SetBool` e `SetInt` (`:210-215`) são o mesmo padrão. Corpo do capsule repete `CombatLabAuthoring.cs:139-141`. Ramps repetidas em `LabPresentationUpgrade.cs:14-16` e `ControllerContractValidator.cs:122`. Registro manual de prefab (`:75-76`) repete `CombatLabAuthoring.cs:147-151`. | `SetSerialized(obj, path, Action<SerializedProperty>)`; tabela única de ramps; fábrica de capsule compartilhada. | MEDIUM | P4 |
| 4 | Literais de contrato: camada `8` (`:28`, `:33`, `:42`); CharacterController `2`, `.4f`, `.04f` e `45` (`:44-45`), que são `ControllerContract.Height/Radius/Skin/SlopeLimit` (`ControllerContract.cs:26`); `5000` e `127.0.0.1` (`:88`); `"60 Hz"` no log (`:160`), com `TickRate = 60` (`ControllerContract.cs:20`). | Usar constantes do contrato. | LOW | P4 |
| 5 | Método `Material(...)` (`:184`) tem o nome do tipo `UnityEngine.Material`. `Build()` (`:16`) tem o mesmo nome que `ControllerBuild.Build`. `FixGraphicsOrigin` (`:163`) é migração dentro do builder. | `CreateMaterial`, `CreateControllerLab`; mover a migração. | LOW | P4 |
| 6 | `FixGraphicsOrigin` (`:163-182`) não avisa quando `old` não tem Renderer (`:170`): no-op silencioso. | Lançar erro explícito. | LOW | — |
| 6 | Gravações sem guarda de existência em `:70`, `:77`, `:80` e `:187` (D5). | Guarda de existência para todos os caminhos (muda comportamento: decisão). | MEDIUM | P4 |
| 6 | Matriz de colisão de camadas em dois lugares: `Physics.IgnoreLayerCollision(8,8,true)` (`:33`) aqui; (8,9) e (9,9) em `CombatLabAuthoring.cs:80`. | Um passo único de configuração de camadas. | MEDIUM | P4 |
| 6 | `Shader.Find` sem checagem (`:124`, `:186`): D13. | Checar null. | LOW | P4 |

### 3.11 `GoldenMasterChecks.cs` (443 linhas no HEAD `3c72c92`; novo; diff não commitado, ver nota no cabeçalho)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 56 linhas (`:43-98`). `BuildInput` tem 45 (`:177-221`). `MeasureCombatAllocation` tem 25 (`:247-271`). | `CollectFuzz`, `CollectSchemas`, `CompareAndReport`. | MEDIUM | P2 |
| 2 | Mistura contratos, reflexão de schema, gerador de fuzz, cadeia de hash, medição de alocação, física de motor (`:275-339`), JSON e XML. | `GoldenHash`, `GoldenFuzz`, `GoldenStore` e `RegressionSuite`. | MEDIUM | P2 |
| 3 | Escritor XML próprio (`:425-443`) igual ao de `RegressionSuite`. Fixture de motor (`:275-291`) repete `CapsuleMotorChecks.cs:44-53`. `new long[6]` (`:34`) e `new int[6]` (`:144`) são o número de fases de `CastPhase`. | `RegressionSuite`; `CapsuleFixtures`; contagem de fases. | LOW | P2 |
| 4 | `8000` (`:27`), `1200` (`:28`), `200000` (`:29`), `64 * 1024` (`:30`), `2000` (`:253`), `1 << 20` (`:269`), `4` (`:189`, é `MaxCommands`), `5000` (`:263`), `255` (`:212`), `(TriggerKind)9` (`:213`), `(ModifierId)77` (`:214`), `1f / 60` e `1` (`:327`, `TickRate` e `WorldMask`). | Constantes; enums inválidos com nome. | LOW | P2 |
| 4 | Gerador de ambiente com magic por seed: `rng.Next(0, 1000) < 6` e `Next(1, 20)` (`:238`, `:240`). | Constantes do gerador. | LOW | P2 |
| 5 | `Compare` devolve `null` para "passou" (`:102-111`): convenção invertida em relação ao resto do projeto. | Veredito explícito. | LOW | P2 |
| 5 | `PhaseCoverage` é `static readonly` mutável (`:34`, `:52`). | Estado de execução local. | LOW | P2 |
| 6 | D4: o modo update (`:64-70`) regrava a golden e publica JUnit com todos PASS. `golden.py:32` copia o ambiente inteiro (`env = dict(os.environ)`) e `golden.py:34` define a variável. `verification.py:77` herda o ambiente sem checar. | Flag explícita; bloquear em CI; `verification.py` não aceitar o modo update. | MEDIUM | P2 |
| 6 | O hash inclui nomes de campos (`:380`, `:382`), e `CollectSchemas` inclui nomes e tipos (`:131`). Renomear um campo interno muda a golden sem mudar comportamento, contra a regra escrita na própria classe (`:16-20`). | Decidir: fixar a lista de campos hasheados, ou regenerar de forma controlada antes do refator. | HIGH | P2 |
| 6 | Medição de alocação (`:247-271`) usa heap delta de `GC.GetTotalMemory` com limiar de 64 KiB (`:30`, `:270`) e marcador de 1 MiB (`:269`). Pode variar com o coletor do Mono. A comparação aceita só `<= 0` (`:107-108`). Não executado: risco de falso positivo. | Rodar várias vezes em máquina limpa e medir a dispersão. | MEDIUM | P2 |
| 6 | `long.Parse` em valor da golden (`:108`) lança se o JSON for editado à mão. O XML já foi apagado (`:47`). | Mensagem clara. | LOW | P2 |
| 6 | `CollectMotor` assume prefab não nulo (`:275-278`) e `GetComponent` sem checagem (`:278`). | Checar. | LOW | P2 |

### 3.12 `InputClockSdkChecks.cs` (41 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 29 linhas (`:11-40`). | — | LOW | — |
| 2 | Invoca método privado do SDK por reflexão e também grava relatório. | Separar `SdkClock.Advance`. | LOW | P1 |
| 3 | Não usa harness: `cases.Add` direto (`:21-31`). XML igual aos demais (`:32-37`). | `RegressionSuite`. | LOW | P1 |
| 4 | `94UL` repetido seis vezes (`:19-31`) é a capacidade de histórico do SDK, sem nome. Matrizes `{0,1,5,8}`, `{0,1,3,55,95,1000}` e `{0,1,5,10000}` (`:16`). | `const ulong RecoveryCapacity`, comentado. | LOW | P1 |
| 4 | Oráculo copia a fórmula da implementação (`:20`: `Math.Min(skipped-pauses,94UL)`): teste circular. | Valores esperados escritos à mão. | MEDIUM | P1 |
| 5 | Variável `invalid` reatribuída para casos diferentes (`:23`, `:25`, `:27`, `:30`). | Nome próprio por caso. | LOW | P1 |
| 6 | D1: escreve em `TestResults/` sem `CreateDirectory` (`:32-33`). | Adicionar `Directory.CreateDirectory("TestResults")`. | LOW | P1 em checkout sem `TestResults/` |
| 6 | Mensagem de falha genérica (`:38`), sem os nomes dos casos. | Listar os nomes. | LOW | P1 |

### 3.13 `InputTimingChecks.cs` (69 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 54 linhas (`:15-68`). | — | LOW | P1 |
| 2 | Mistura pacing de `TickManager` (`:21-36`), clock de captura (`:37-46`) e fila de entrega (`:47-58`). | `ClockCases` e `DeliveryCases`. | LOW | P1 |
| 3 | Harness (`:18`) e XML (`:61-65`). `CombatCommand` inline (`:49`) repete fixtures de outras suítes. | `RegressionSuite`; fixture. | LOW | P1 |
| 4 | `{1,3,5,8}` e `{1,2,3,4,5,6,8,12,24}` (`:22`); `.001` (`:26`); `1d/60*.98` e `1d/60*1.02` (`:37`), com `60` = `TickRate`; `123` (`:39`); `{107,112,125,200}` (`:47`). | Constantes e nomes de cenário. | LOW | P1 |
| 5 | Reflexão em `TickManager._lastTickTime` (`:21`) e construção direta `new TickManager(..., null, false, maximum)` (`:24`). Depende de internals do PurrNet. | Helper com erro claro. | MEDIUM | P1 |
| 6 | Sem `EditorApplication.isPlaying` (diferente das vizinhas). Lança antes de gravar (`:20`); o XML antigo sobra, protegido só pelo mtime. | Guarda igual às outras; apagar antes. | LOW | P1 |

### 3.14 `KernelProfile.cs` (30 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 4 | `200` (`:18`), `10000` (`:21`), `go.layer = 8` (`:13`), posição `(-15, .04f, -12)` (`:13`), `1f / 60` e `1` (`:18`, `:21`), `/ 10` (`:24`, conversão ms para µs por tick). | Constantes. | LOW | — |
| 4 | Medição por `GC.GetAllocatedBytesForCurrentThread` (`:20`, `:22`). `GoldenMasterChecks.cs:245-246` diz que essa API "is not reliable on Unity's Mono". | Usar a técnica da golden ou remover a medição. | MEDIUM | — |
| 6 | Sem chamador de código. Grava `TestResults/kernel-profile.txt` (`:25`). | Confirmar. | LOW | — |

### 3.15 `LabPresentationUpgrade.cs` (92 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `ConfigureRamp` tem 46 linhas (`:46-91`) e mistura geometria, IO de mesh e collider. | Extrair `RampMeshBuilder`. | MEDIUM | P4 e hash da geometria |
| 2 | `Apply` (`:9-44`) edita cena, apaga objetos por nome (`:28-32`), mexe em material e câmera. | Separar. | MEDIUM | P4 |
| 3 | Tabela de ramps (`:14-16`) repetida (ver 3.10). `IsometricCamera.Preview(new Vector3(0,.8f,-6))` (`:39`) repete `ControllerSceneBuilder.cs:149`. Atribuição de shader (`:34`) repete `ControllerSceneBuilder.cs:124`. | Tabela e rig compartilhados. | MEDIUM | P4 |
| 4 | `6` (altura, `:56`), `.15f` (`:57-58`), `3` (`:57-59`), `1.5f` (`:66-67`), `-.2f` (`:61`), `10` (`:63`), `48` (`:69`), `5` (`:64`), `"Assets/Game/Geometry"` (`:48`), `" landing"` (`:28`), `"Grid X"` e `"Grid Z"` (`:32`), `"Floor.mat"` (`:20`, `:33`). | Constantes com nome. | LOW | P4 |
| 5 | Classe "Upgrade" e menu "Repair Lab Surfaces And Camera" (`:8`) não coincidem. `ConfigureRamp` é usado pelo builder (`ControllerSceneBuilder.cs:201`). | Mover para `RampGeometry`. | LOW | P4 |
| 6 | `Shader.Find` sem checagem (`:34`): D13. | Checar null. | LOW | P4 |
| 6 | Mesh chaveada pelo ângulo (`:50`): duas rampas com o mesmo ângulo compartilhariam o arquivo. Hoje são 25, 40, 60 e 30. | Chave explícita. | LOW | P4 |
| 6 | Apaga por nome `Grid X` e `Grid Z` (`:32`) em qualquer objeto da cena. Pode apagar objeto do usuário com o mesmo nome. | Filtrar por componente ou tag. | MEDIUM | P4 |
| 6 | Não valida no fim (`:41-43`), ao contrário de `ControllerHardeningUpgrade.cs:43`. | Chamar `ValidateLab`. | LOW | P4 |

### 3.16 `ModifierAuthoring.cs` (16 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 4 | Texto "six skill definitions preserved" (`:14`) com número fixo. | Derivar de `CombatContract.Defaults().Length`. | LOW | — |
| 5 | Nome "Authoring", mas só grava `bundleVersion`, salva assets e valida (`:12-13`). | Renomear para `StampAndValidate` ou remover. | LOW | — |
| 6 | Sem chamador de código. Citado só em `Documentation/History/Releases/V0.2.0.5/changelog.md`. | Confirmar e remover. | LOW | — |

### 3.17 `ModifierChecks.cs` (193 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 180 linhas (`:13-192`) com 59 checks. | Grupos: modificadores, silêncio, DoT, hit-set, fuzz. | MEDIUM | P1 |
| 2 | Mistura regras de modificador, estruturas genéricas (`CombatWorld`, `CombatProjectile`, `CombatArea`, `CombatHitSet`) e fuzz (`:168-183`). | Separar. | MEDIUM | P1 |
| 3 | Harness (`:18`), XML (`:187-189`) e `Command`, `Select`, `Step` (`:20-28`) repetidos. | `RegressionSuite` e `CombatFixtures`. | LOW | P1 |
| 4 | Durações escritas à mão: `281` (`:51`), `161` (`:52`), `221` (`:53`), `280` (`:54`), `331` (`:111`), `340` (`:129-130`). Correspondem a `SlowTicks=180`, `StunTicks=60`, `SilenceTicks=120`, `DotTicks=180` e `DotInterval=60` (`CombatContract.cs:35`). `4096` (`:161`, `:165`) é `CombatHitSet.Capacity`, que é `HitBudget*2` (`CombatHitSet.cs:9`, privado). `5` e `6` (`:33`, `:87`) são contagens de modificadores e habilidades. | Constantes do contrato; expor a capacidade. | LOW | P1 |
| 5 | Erros de digitação nos nomes: `"first DoT tick is2"` (`:119`) e `"unrefreshed DoT exact three ticks total6"` (`:122`). | Corrigir anotando a mudança de identidade. | LOW | P1 |
| 5 | `kind` como string em `if(kind=="invalid")...` (`:77-86`). | Tabela de casos. | LOW | P1 |
| 6 | Reflexão no campo privado `_generation` (`:163`). | Método de teste no `CombatHitSet`. | MEDIUM | P1 |
| 6 | Replay "exato" por `JsonUtility` (`:138-140`, `:179`): D16. | Comparar campos por `IDuplicate` ou hash. | MEDIUM | P1 |

### 3.18 `NetworkActionProbe.cs` (80 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Tick` tem 46 linhas (`:28-73`). | `Judge` e `ScriptFor(elapsed)`. | MEDIUM | P5 |
| 2 | Mistura roteiro temporal (`:37-43`), injeção de perda (`:44-51`), critério (`:62-70`) e escopo (`:22`, `:74-79`). | Separar. | MEDIUM | P5 |
| 3 | Blackout igual ao de `NetworkCombatProbe.cs:75-77`. `2.4` em `:50` e `:67`, e em `NetworkCombatProbe.cs:77`. | `BlackoutPlan` compartilhado. | MEDIUM | P5 |
| 4 | Roteiro com `.15`, `.28`, `.35`, `2.4`, `.5`, `.01`, `.02`, `4.2`, `6`, `5`, `1u`, `100` (`:37-69`). | Tabela de roteiro nomeada. | LOW | P5 |
| 5 | Modos e estado por `bool`: `_dash`, `_movement`, `_armed`, `_blackout`, `_restored`, `_stopped`, `_stationary` (`:10-13`). | `enum ProbeMode` e estado. | MEDIUM | P5 |
| 6 | Resultado começa com "PASS" ou "FAIL" por convenção (`:69`, `:74`). | Campo estruturado. | LOW | P5 |

### 3.19 `NetworkCombatProbe.cs` (99 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Feed` tem 57 linhas (`:37-93`). | `ScriptInput` e `Judge`. | MEDIUM | P5 |
| 2 | Mistura roteiro de teclado e mouse, heurística de aproximação (`:58-69`), blackout (`:75-77`) e critério (`:80-90`). | Separar. | MEDIUM | P5 |
| 3 | Mapeamento WASD relativo à câmera (`:63-67`) repete `NetworkInputProbe.cs:71-78`. `Vector3.Distance < .05f` (`:89`) repete `NetworkProbeScope.cs:132`. | Helper compartilhado. | LOW | P5 |
| 4 | `2.0`, `.5`, `1.1`, `3.0`, `.65`, `.12`, `.1`, `.23`, `.25`, `1.8`, `1.9f`, `.22`, `2.4`, `4.2`, `7`, `8`, `40` (`:54-90`). `40` é o dano cheio de Charge (`CombatContract.cs:60`). | Constantes do roteiro e referência à tabela. | LOW | P5 |
| 4 | Mapeamento de tecla por aritmética, `(Key)((int)Key.Digit1+(int)_ability-1)` (`:57`), que assume habilidades 1 a 6 contíguas. | Tabela explícita. | LOW | P5 |
| 5 | Mesmo papel com três nomes: `Feed` aqui, `Tick` em `NetworkActionProbe` e `FeedChecked` em `NetworkInputProbe`. | Padronizar. | LOW | P5 |
| 6 | D3: sem tempo limite quando `ReadServer()` devolve null depois de armar (`:79`, `:90`). | Limite independente do servidor. | MEDIUM | P5 |
| 6 | `GameObject.Find` pelos nomes "Near Target A/B" (`:29`) acopla a `CombatLabAuthoring.cs:65`. | `LabNames`. | LOW | P5 |

### 3.20 `NetworkInputProbe.cs` (109 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `FeedChecked` tem 58 linhas (`:44-101`). | `CrestScenario` e `FlatRunScenario`. | MEDIUM | P5 |
| 2 | Dois cenários (crista e corrida plana) dentro do mesmo estado (`:54-99`). | Separar. | MEDIUM | P5 |
| 3 | `Finish` (`:102-108`) e o WASD (`:75-78`) repetidos. | Base e helper. | LOW | P5 |
| 4 | Geometria do lab em magic: `p.z >= 8.4f && p.y > 3.7f` (`:57`), `p.z > 8` (`:62`), `Mathf.Abs(p.x) > .08f` (`:69`); `.95` (`:82`); `1.3` (`:92`); `2.5f`, `5f`, `.05f` (`:98`); `12` (`:65`, `:68`). | Constantes com nome e referência à geometria. | LOW | P5 |
| 5 | `_crestProbe`, `_crestArrived`, `_armed` e `_released` são booleanos de modo e fase. | Enum de fase. | LOW | P5 |
| 6 | D2: `new NetworkProbeScope(...)` em `:27` antes de `Camera.main` em `:30`, sem try/finally. | Criar o escopo depois da validação, ou try/catch com `Dispose`. | MEDIUM | P5 |
| 6 | Não isola dispositivos (`IsolateInputDevices` ausente; o comentário `:9` diz que é intencional). As outras sondas isolam. | Documentar a decisão. | LOW | P5 |
| 6 | `Keyboard.current` usado sem checagem (`:60`, `:79`, `:84`, `:89`). | Checar. | LOW | P5 |

### 3.21 `NetworkProbeScope.cs` (168 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | Classe de 168 linhas; construtor com 19 (`:68-86`). | Separar por responsabilidade (linha 2). | HIGH | P5 |
| 2 | Seis responsabilidades: protocolo JSON em disco (`:82`, `:93-113`, `:141-145`), janela Game (`:79-81`, `:164`), isolamento de input (`:56-67`, `:151-162`), hooks de Editor (`:84-85`, `:87`), amostragem do servidor (`:88-114`) e leitura (`:115-133`). | `ProbeProtocol`, `ProbeWindow`, `ProbeInputIsolation` e `ServerSampler`. | HIGH | P5 |
| 3 | Nomes de arquivo repetidos como string: `".request.json"` (`:82`, `:93`, `:95`), `".server.json"` (`:104`, `:119`), `".result.json"` (`:141`), `".done"` (`:96`, `:145`), `"NetworkProbes"` (`:42`). | Constantes de protocolo. | LOW | P5 |
| 3 | `Finish` e a máquina de estados (`Begin`, `Tick`, `Finish`) repetidos nas 4 sondas (`NetworkActionProbe.cs:74-79`, `NetworkCombatProbe.cs:94-98`, `NetworkInputProbe.cs:102-108`, `NetworkTrainingUiProbe.cs:92`). | Base `ProbeRunner`. | HIGH | P5 |
| 4 | `.1` (`:92`), `1` segundo de obsolescência (`:122`), `.05f` (`:132`), `"UnityEditor.GameView,UnityEditor"` (`:80`), tipo interno por reflexão. | Constantes; avaliar API pública. | LOW | P5 |
| 5 | `Result` (`:33`) colide com a propriedade `Result` de cada sonda. `OwnsSamePawn` (`:55`) é propriedade com nome de ação. | Renomear (`ProbeRecord`). | LOW | P5 |
| 6 | `ReadServer` tem efeito colateral: `Baseline ??= sample` (`:123`). | Separar leitura e marcação. | MEDIUM | P5 |
| 6 | `DateTime.TryParse(..., null, ...)` (`:121`) usa a cultura atual. | `CultureInfo.InvariantCulture`. | LOW | P5 |
| 6 | `catch (...) when (...) { }` vazio (`:112`), com comentário. | Registrar. | LOW | P5 |
| 6 | Pedidos órfãos (`.request.json` sem `.done`, após queda) continuam sendo atendidos por qualquer servidor futuro (`:93-96`). | Expirar pedidos antigos. | MEDIUM | P5 |
| 6 | `Root` escreve no projeto original via ParrelSync (`:42`), fora do clone. | Documentar. | LOW | — |

### 3.22 `NetworkTrainingUiProbe.cs` (93 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Feed` tem 51 linhas (`:41-91`), com 24 comparações de tempo em sequência (`:59-72`, `:82-88`). | Tabela de passos `(início, fim, ação)`. | MEDIUM | P5 |
| 2 | Mistura geometria de UI (`Point`, `:35-40`), roteiro, asserções e texto final (`:87`). | Separar. | MEDIUM | P5 |
| 3 | `Begin` (`:24-34`) e `Finish` (`:92`) repetem o padrão das outras sondas. `Check(id, pass, msg)` (`:76`) é uma nona variante do harness. | Base de sondas. `RegressionSuite` não se aplica aqui. | MEDIUM | P5 |
| 3 | `server.targets.First(a=>a.id==_target.ObjectId)` repetido (`:79`, `:85`). `Vector3.Distance < .05f` (`:80`). | `TargetState()`. | LOW | P5 |
| 4 | `40` (`:52`) e `15` (`:79`, `:85`), que é o dano de Bolt (`CombatContract.cs:57`). `30` (`:81`), que é o escudo passivo (`CombatContract.cs:53`). `8`, `8.8` e `8.5` (`:71-72`). `.75`, `.2`, `1.5`. | Constantes. | LOW | P5 |
| 5 | `_armed` é `double` usado como timestamp e como flag (`:20`, `:48`, `:53`). | `_armedAt`. | LOW | P5 |
| 5 | `Checked` (`:22`) é conjunto de IDs já aprovados; o nome parece verbo. | `_passedChecks`. | LOW | P5 |
| 6 | D3: sem limite de tempo depois de armar; `if(server==null)return;` (`:74`). | Limite independente. | MEDIUM | P5 |
| 6 | `t.ToString("0.0")` (`:56`) usa a cultura atual; em `pt-BR` sai vírgula. Afeta só o texto de progresso. | `InvariantCulture`. | LOW | P5 |
| 6 | Mensagem de PASS com números fixos (`:87`: "Bolt15", "passive shield30"). | Derivar das constantes. | LOW | P5 |

### 3.23 `PassiveShieldAuthoring.cs` (23 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | Sem método longo (`Apply` tem 15 linhas). | — | LOW | — |
| 2 | Migração (remove o slot aposentado) com `Validate` e `Install`. | Remover se já aplicada (passo 4 do plano). | LOW | — |
| 3 | Guarda igual às outras (`:12-13`); `bundleVersion` (`:19`); validação dupla (`:20`). | Helper de lab salvo. | LOW | P4 |
| 4 | `7` para `6` (`:17`); texto "passive player shield30" (`:21`). | Constantes; texto derivado. | LOW | — |
| 6 | `Array.Resize(ref ..., 6)` (`:17`) remove a última entrada sem checar o id. Mitigado: `AbilityCatalogue.Validate()` (`AbilityCatalogue.cs:12-18`) exige 6 entradas com id igual à posição mais 1, e roda antes de `SaveAssets` (`:18-19`). Hazard, não defeito atual. | Checar `definitions[6].id == AbilityId.Shield` antes do resize. | LOW | P4 |
| 5 | Nome "Passive" não descreve a migração, que remove o slot do Shield do catálogo. | Renomear. | LOW | — |

### 3.24 `ShieldChecks.cs` (82 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 70 linhas (`:12-81`). | Grupos: recarga, dano, morte e rollback. | LOW | P1 |
| 2 | Mistura casos de domínio e relatório (`:73-78`). | `RegressionSuite`. | LOW | P1 |
| 3 | Harness (`:17`) e XML (`:74-78`) iguais aos demais. | `RegressionSuite`. | LOW | P1 |
| 4 | Ticks escritos à mão que derivam do contrato: `400`, `409`, `410`, `460`, `520`, `559-561`, `870-871`. `ShieldDelayTicks = 5*TickRate` e `ShieldPointTicks = TickRate/6` (`CombatContract.cs:34`). | Expressar em termos dessas constantes. | LOW | P1 |
| 5 | Nome com erro: `"player starts shield30 without cast or cost"` (`:23`). | Corrigir anotando a mudança de identidade. | LOW | P1 |
| 6 | Só o XML é apagado no início (`:15`). O TXT antigo pode sobrar se a execução cair antes da gravação. | `RegressionSuite`. | LOW | P1 |

### 3.25 `TrainingChecks.cs` (94 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 79 linhas (`:15-93`). Aceitável; só a extração de fixture é sugerida. | `CombatFixtures` (ver 3.4). | LOW | P1 |
| 2 | Mistura regras de equipar (`:28-46`), gesto de entrada (`:62-69`, `CombatGestureGate`) e física de alvos (`:71-83`). | Grupo de gesto separado. | LOW | P1 |
| 3 | `Input(params...)` (`:26`) e `Step` (`:27`) repetem `ModifierChecks.cs:23-28`. Harness em uma linha (`:19`). | `CombatFixtures.Input`. | LOW | P1 |
| 4 | `97` (`:48`, `:51`) é `100-3`. `400` (`:56`). `92` (`:36`) e `95` (`:43`) são o custo de Ray e Bolt (`CombatContract.cs:57-58`). `.15f` e `.5f`. | Constantes e custos da tabela. | LOW | P1 |
| 5 | Método local `Input` (`:26`) sombreia `UnityEngine.Input`. | Renomear (`MakeInput`). | LOW | P1 |
| 6 | `Make` não checa null (`:74`). Exceção vira `setup/runtime` com texto inteiro (`:85`): D12. | Helper com erro claro. | LOW | P1 |

### 3.26 `TrainingHudAuthoring.cs` (52 linhas)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 2 | Mistura criação de `PanelSettings` (`:24`), edição de cena (`:27-39`), remoção de spawns (`:33-37`) e validação (`:40-41`). | Separar. | MEDIUM | P4 |
| 3 | Guarda igual (`:17-18`); `bundleVersion` (`:38`); `"LabSpawn"` (`:35`) repete `ControllerSceneBuilder.cs:115`. | Helper; `LabNames`. | LOW | P4 |
| 4 | `scale=1` e `sortingOrder=100` (`:25`); `"Assets/Game/UI"` (`:12`) e nomes de arquivo (`:19-23`). | Constantes. | LOW | P4 |
| 5 | Constante `Folder` (`:12`) e método `CombatLabAuthoring.Folder` (`:72`). | Renomear. | LOW | — |
| 6 | D14: `FindAnyObjectByType<SessionOverlay>()` (`:27`) e `<PredictedPlayerSpawner>()` (`:29`) sem null: NRE sem mensagem. | Erro explícito. | LOW | P4 |
| 6 | Remove objetos da cena (`DestroyImmediate`, `:37`) e salva (`:39`) num só comando de menu, sem prévia. Só a cena limpa é exigida (`:17`). | Prévia ou confirmação; manter a restrição. | MEDIUM | P4 |
| 6 | Grava a cena (`:39`) antes de validar (`:40`). | Validar antes de gravar. | MEDIUM | P4 |
| 6 | `ParrelSync.ClonesManager.IsClone()` (`:17`) acopla o Editor a ParrelSync. | Isolar em um guard. | LOW | — |

### 3.27 `SessionNetworkChecks.cs` (284 linhas; `ConfigParsingCases` com 83)

| Cat. | Achado (evidência) | Refator sugerido | Risco | Prova |
|---|---|---|---|---|
| 1 | `Run` tem 177 linhas (`:15-191`). `ConfigParsingCases` tem 83 (`:194-276`). | Dividir em `ConfigCases`, `AdmissionCases`, `EndpointCases` e `PortCases`. | MEDIUM | P1 |
| 2 | Mistura parsing de CLI e JSON, hash de token, admissão, DNS, porta UDP real (`:147-154`) e textos de UI (`:273-275`). | Separar. | MEDIUM | P1 |
| 3 | Harness (`:22`) e XML (`:170-184`). `FileCfg` (`:228-233`) repete `WriteTemp` (`:278-283`). `LoadFromArguments(..., false, false, true)` repetido cerca de 15 vezes (`SessionConfig.cs:29` tem 5 booleanos posicionais). | `RegressionSuite`; `ConfigFixture.Load(args, flags)`. | LOW | P1 |
| 4 | `Protocol == 10` (`:35`) e valores de `LabDenial` (`:36-38`) são valores de fio (caracterização, ok). `Fingerprint.Length == 64` (`:39`). `"31"` (`:200`), enquanto `:265` usa `MaxPlayers + 1`. `61`, `60`, `0.5` (`:201`). Portas `5123`, `5454`, `5000` (`:62`, `:69`, `:133-136`). | Constantes; `"31"` vira `MaxPlayers + 1`. | LOW | P1 |
| 5 | Parâmetro `check` (`:194`) em minúsculo, contra `Check` (`:22`). Nomes `h1`, `h2`, `h3`, `badProto`. | Padronizar. | LOW | P1 |
| 6 | Verificação tautológica (`:32`): D11. | Remover ou explicitar. | LOW | P1 |
| 6 | Asserções acopladas a texto: `"tokenConfigured=True"` (`:78`), `"Token"` e `"lotada"` (`:274-275`). | Testar tipos e códigos, não texto. | MEDIUM | P1 |
| 6 | Literal com cara de segredo: `"SenHa-Segura-2026!"` (`:57`). É fixture, mas dispara varredura de segredo. | Gerar com `Guid`. | LOW | P1 |
| 6 | Remoção recursiva em código (`:166`) de diretório GUID criado na mesma execução. Risco baixo; registrado por ser remoção recursiva. | Manter e documentar. | LOW | — |

## 4. Provas de equivalência disponíveis

| Id | Prova | O que cobre | O que não cobre |
|---|---|---|---|
| P1 | Suítes `*-checks` via `RunChecksBatch` (`verification.py:72`) mais `assert_junit` | Movimento, combate, modificadores, autoridade, input, sessão, shield | O escritor XML e TXT em si; as sondas |
| P2 | Golden master: `GoldenMasterChecks` via `RunGoldenBatch` (`ControllerBuild.cs:375`) e `python3 -B Scripts/capsule.py golden` | Cadeia de hash do estado de combate e de motor, contratos, schema de structs, alocação | Mudança de nome de campo também muda o hash (3.11) |
| P3 | Build: `sourceDigest` e inventário `files` (path e sha256) do `build-manifest.json` antes e depois | Pipeline de build e publicação | Compara digest e inventário, não os bytes do executável |
| P4 | `ValidateLab` e `TrainingHudAuthoring.Validate` verdes, mais inspeção da cena e do prefab gerados em clone limpo | Estrutura de cena e prefab | Comportamento de jogo |
| P5 | Nenhuma automática: sessão de Unity com cliente e servidor (sondas) | Fluxo de rede e input | Tudo que não for o fluxo manual |
| P6 | `Scripts/tests/*.py` (`test_junit`, `test_artifacts`, `test_sync_version`, `test_workflow_lint`) | Lado Python | Escritor C# |

## 5. Possíveis defeitos (inferidos por leitura; nada foi executado)

| ID | Sev. | Defeito | Evidência | Sintoma esperado |
|---|---|---|---|---|
| D1 | LOW | Suíte de SDK escreve em `TestResults/` sem criar o diretório. Só funciona porque `CapsuleMotorChecks.Run` cria antes, em `RunChecksBatch`. | `InputClockSdkChecks.cs:32-33` (sem `CreateDirectory`); `CapsuleMotorChecks.cs:13`; `ControllerBuild.cs:362`; `.gitignore:19` (`/TestResults/`) | Em checkout sem `TestResults/`, rodar só esta suíte lança `DirectoryNotFoundException` |
| D2 | MEDIUM | Escopo de sonda criado antes de uma falha possível, sem rollback. `NetworkProbeScope.Busy` fica verdadeiro. | `NetworkInputProbe.cs:27` (cria o escopo), `:30` (`Camera.main.transform`), sem try. `NetworkProbeScope.cs:41` (`Busy`), `:83` (`_active = this`), `:81` (GameView maximizado). Compare `NetworkCombatProbe.cs:26-33` e `NetworkTrainingUiProbe.cs:29-31`, que têm try/catch com `Dispose` | Se `Camera.main` for null, as sondas seguintes falham com "Another keyboard probe is active." até recarregar o domínio |
| D3 | LOW-MEDIUM | Sondas sem tempo limite quando `ReadServer()` devolve null depois de armar. | `NetworkCombatProbe.cs:79` (`if(server==null)return;`) torna inalcançável o `Finish` por tempo (`:90`, `elapsed>7`). `NetworkTrainingUiProbe.cs:74` e ausência de limite após `_armed` | Sonda pendurada até mudar dono ou foco |
| D4 | MEDIUM | Modo update da golden regrava o arquivo e publica JUnit com todos PASS, sem flag explícita. Ambiente herdado ativa o modo. | `GoldenMasterChecks.cs:64-70` (regrava em `:68`; JUnit em `:69`). `golden.py:32` (`env = dict(os.environ)`) e `:34`. `verification.py:77` (`subprocess.run` herda o ambiente) | Com `CAPSULE_GOLDEN_UPDATE=1` no ambiente, `verification.py` passa com a golden regravada. Em `golden.py` (modo compare), a primeira execução falha mas o arquivo já foi sobrescrito, e a segunda passa |
| D5 | MEDIUM | Guarda de `Build()` protege só a cena. Prefab, configs e materiais são gravados sem checar existência. | Guarda em `ControllerSceneBuilder.cs:18-20`. Gravações: `:70` (`SaveAsPrefabAsset`), `:77` e `:80` (`CreateAsset`), `:187` (`CreateAsset` em `Material()`). `:82` (`CopyAsset`) não sobrescreve | Se a cena for removida e os demais ativos ficarem, o comando reescreve prefab e configs. O comportamento exato de sobrescrita da Unity precisa ser confirmado no Editor |
| D6 | LOW | Erro de setup de `CapsuleMotorChecks` não casa com o schema que `assert_junit` exige. | `CapsuleMotorChecks.cs:23-26` (`tests="1" errors="1"`, `<error>`, sem `failures`). `common.py:516` | O CI rejeita como "Invalid JUnit schema", escondendo a causa. O veredito continua FAIL |
| D7 | LOW | `CombatChecks.RunBatch` sem guarda de batch. | `CombatChecks.cs:284`; contraste com `CapsuleMotorChecks.cs:325` | Em Editor interativo abre a cena e roda checagens sem aviso |
| D8 | LOW (latente) | `ResetDefaults()` troca o catálogo instalado pelo de código, e as checagens seguintes passam a ler o de código. | `AuthorityChecks.cs:148`. Ordem em `ControllerBuild.cs:362-371`. Danos iguais: `RawAbilities.asset` (20, 15, 15, 25, 3, 40) e `CombatContract.cs:53-60`. Demais campos não comparados por completo | Hoje inócuo para danos. Qualquer divergência futura do asset muda o resultado conforme a ordem |
| D9 | LOW | Lista de drift incompleta. Mudança entre o digest (`:160`) e o hash por arquivo (`:178`) não aparece na mensagem, mas o digest a detecta. | `ControllerBuild.cs:160`, `:178`, `:215-227` | Mensagem "changed: ; rebuild" sem o arquivo |
| D10 | LOW | Transiente existente não é reconfigurado; `Dummy` é. | `CombatLabAuthoring.cs:114` (retorna o existente) contra `:127-133` | Prefab antigo de bolt e área nunca é atualizado por `Apply` |
| D11 | LOW | Check tautológico conta como aprovado. | `SessionNetworkChecks.cs:32` (`Check(..., true)`) | Contagem inflada; só falha se a linha anterior lançar |
| D12 | LOW | Nome de caso com exceção inteira (várias linhas, com caminhos e números de linha). | `SessionNetworkChecks.cs:162`; `AuthorityChecks.cs:147`; `ModifierChecks.cs:185`; `ShieldChecks.cs:72`; `TrainingChecks.cs:85` | Identidade do caso muda a cada erro. TXT quebra por linha |
| D13 | LOW | `Shader.Find` sem checagem de null. | `ControllerSceneBuilder.cs:124` e `:186`; `LabPresentationUpgrade.cs:34` | Material sem shader válido, sem erro |
| D14 | LOW | `TrainingHudAuthoring.Apply` sem null-check. | `TrainingHudAuthoring.cs:27-30` (`FindAnyObjectByType` sem checagem) | NRE sem mensagem clara |
| D15 | LOW | stderr redirecionado e não lido. | `ControllerBuild.cs:339` | Risco teórico de bloqueio do processo git |
| D16 | LOW | Força do replay: a comparação por `JsonUtility` cobre só campos públicos e serializáveis. Tipos aninhados não foram auditados. | `ModifierChecks.cs:138-140`, `:179`; `AuthorityChecks.cs:91`, `:133` | Campo privado novo ficaria fora do "estado completo" sem falha |

## 6. Plano (top 10, ordenado por valor e risco)

| # | Passo | Valor | Risco | Prova |
|---|---|---|---|---|
| 1 | Corrigir D1 e D6 e migrar os 10 escritores para `RegressionSuite` (seção 2) | Alto: remove 10 cópias e um schema divergente | LOW | P1 |
| 2 | Criar `LabNames` (cena, prefab, camadas, portas, ramps, nomes de alvos, `Hurtbox`, `LabSpawn`, `Graphics`) e usar em `ControllerSceneBuilder`, `ControllerContractValidator`, `CombatContractValidator`, `CombatLabAuthoring`, `TrainingHudAuthoring`, `LabPresentationUpgrade` e sondas | Alto: um lugar para o contrato de cena | LOW | P4 e P1 |
| 3 | Trocar literais dos checks por constantes que já existem (`ControllerContract.Walk/Run/Dash/TickRate/WorldMask/MaxActionAdvance`; `CombatContract.QueryCapacity/MaxCommands/MaxVictims/ShieldDelayTicks/ShieldPointTicks/SlowTicks/StunTicks/SilenceTicks/DotTicks`; expor `CombatHitSet.Capacity`) | Médio-alto: checks deixam de quebrar quando o contrato muda | LOW | P1 (mesmos nomes e contagem) |
| 4 | Confirmar com o dono e remover migrações e entradas sem chamador (`ControllerHardeningUpgrade`, `FixGraphicsOrigin`, `AuthorityAuthoring`, `ModifierAuthoring`, `PassiveShieldAuthoring`, depois de confirmar que já foram aplicadas) | Médio: menos superfície | LOW | Compilação e `grep` de referências |
| 5 | Antes de renomear campos no núcleo: decidir se a golden hasheia nomes (3.11) e corrigir D4 (flag explícita, bloqueio no `verification.py`) | Alto: evita falso PASS em refator | MEDIUM | P2 |
| 6 | Dividir `ControllerBuild.Build` (161 linhas) em estágios; extrair `SourceInventory` e `Sha256File`; manter a ordem dos efeitos | Alto | HIGH | P3 |
| 7 | Dividir `CapsuleMotorChecks.RunChecks` (287) e `CombatChecks.Run` (270) em grupos temáticos, mantendo os nomes | Médio | MEDIUM | P1 |
| 8 | Tirar `CombatContract.Install` de `CombatContractValidator.ValidateLab` (`:19`) para passo explícito. Trocar `ResetDefaults` solto (`AuthorityChecks.cs:148`) por fixture de catálogo por suíte (D8) | Alto: remove estado global escondido | HIGH | P1 e P2 |
| 9 | Dividir `ControllerSceneBuilder.Build` (146) e compartilhar a fábrica de capsule e a tabela de ramps com `LabPresentationUpgrade` e `CombatLabAuthoring` | Médio | MEDIUM | P4 |
| 10 | Consolidar as sondas (`NetworkProbeScope` com 168 linhas e 4 sondas) em `ProbeProtocol` e base de máquina de estados, só depois de D2 e D3 | Médio | HIGH | P5 (manual) |

## 7. Contagem por risco

Contagem de linhas de achado nas tabelas da seção 3 (cada linha tem um risco de aplicar a sugestão): contadas a partir das tabelas da seção 3 (linhas com risco LOW, MEDIUM ou HIGH).

| Risco (linhas de achado, seção 3) | Quantidade |
|---|---|
| LOW | 134 |
| MEDIUM | 70 |
| HIGH | 6 |
| **Total** | **210** |

| Severidade (defeitos, seção 5) | Quantidade |
|---|---|
| MEDIUM | 3 (D2, D4, D5) |
| LOW-MEDIUM | 1 (D3) |
| LOW (inclui latente) | 12 |
| **Total** | **16** |

## 8. Limitações

- Não executei Unity nem os testes. Defeitos da seção 5 são inferidos por leitura.
- O snapshot é o HEAD `3c72c92`. O diff não commitado de `GoldenMasterChecks.cs` e `golden-master.json` (11:02) não foi auditado. O hash agregado de `Assets/Game/Editor` no HEAD é `501602532b1231ee`.
- Métodos longos foram medidos por heurística de chaves (`±2` linhas). A contagem de `Check(` exclui a definição do harness.
