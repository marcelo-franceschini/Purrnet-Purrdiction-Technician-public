# Backlog do projeto

Itens aprovados para evolução do projeto, fora do escopo do PR de base multiplayer. Cada item indica o estado e o critério de pronto.

## Em andamento (PR 2, empilhado sobre o PR 1)

| # | Item | Critério de pronto |
| --- | --- | --- |
| 1 | Rede de segurança contra erros de IA: Dependabot para as ações fixadas por SHA, modelos de PR e issue, `CODEOWNERS` | Arquivos em `.github/`; Dependabot abrindo PRs de ações |
| 3 | Ferramentas só em Python (sem PowerShell nem shell), com um ponto de entrada: `python3 -B Scripts/capsule.py <comando>` | Nenhum `.ps1`/`.sh` versionado em `Scripts/` e `.github/`; `repo_checks` aplica a regra; CI usa só Python |
| 4 | Higiene do repositório | Prompts de execução fora da `main`; política de evidências como assets de Release registrada |
| 6 | Revisão e refatoração Clean Code e Clean Architecture do C# | Ver "Refatoração" abaixo |

### Refatoração Clean Code / Clean Architecture

Regras: o comportamento não muda (exceto bugs apontados e testados); testes de caracterização antes de refatorar; as 9 suítes e o CI verdes a cada passo; sem `asmdef` novo (a fronteira `Runtime`/`Editor` e os validadores de cena não podem quebrar); cada arquivo novo com `.meta` de GUID único; `ControllerLab.unity` intacto.

| Fase | Escopo | Estado |
| --- | --- | --- |
| 1 | Camada de sessão: `SessionConfig`, `LabSessionBootstrap`, `LocalLabAuthenticator`, `SessionOverlay` | Concluída (a interface do `SessionOverlay` ainda tem 654 linhas) |
| 2 | Revisão de `Runtime`, `Runtime/Combat` e `Editor` (a) e refatoração do núcleo com golden master (b) | Revisão concluída; `CapsuleSimulation.Step` e `AbilitySimulation.Begin` refatorados e provados. Movimento dos jogadores roda em ECS por um adaptador (`CapsulePawnWorld`), com física no `CharacterController`. `CombatWorld`: a costura `ICombatNetwork` (5476b99) e o golden próprio (`Scripts/golden/combat-world-golden.json`, 27 cenas, rodado em batch) estão prontos. Projéteis e áreas em ECS (`CombatShotWorld`): o estado de simulação vive em componentes (`BoltState`, `AreaState`) durante o passo. Um adaptador copia `currentState` para dentro no início do passo e de volta ao fim, e a liberação em `OnDisable` devolve o estado de trabalho. A ordem de passo é a de `objectId`, a mesma do golden. Continuam fora do ECS, como exceções documentadas: consultas de física e a criação/remoção pela hierarquia do PurrNet. O golden do `CombatWorld` ficou idêntico (27 chaves); o aborto por overflow não é exercido pelo golden e tem checagem própria em `AbilityExampleChecks`. R2: as partes `CombatWorld.Shots` e `CombatWorld.Deliveries` existem desde `f6a24da`. Nesta rodada, o estado de combate dos atores (`CombatActorWorld`), o dummy (`CombatDummyWorld`) e o passo do mundo (`CombatStepWorld`, com um sistema que roda as fases na ordem fixa) passaram para ECS. Gate de checagens: 14 suítes e golden de 79 chaves passaram |
| 3 | `Editor`: `ControllerBuild` e os testes de regressão | Concluída: escritor de relatório compartilhado; `ControllerBuild.Build` em fases; `CombatChecks` por tema; `CapsuleMotorChecks` em seções. Mesmos checks, na mesma ordem e com os mesmos resultados |
| 4 | Relatório de cobertura da revisão | [Refatoracao-Cobertura.md](Refatoracao-Cobertura.md) |

## Próximos

| # | Item | Observação |
| --- | --- | --- |
| 2 | Testes no formato padrão da Unity (Unity Test Framework, EditMode) | Começar pelos testes de lógica pura (`SessionConfig`, contratos) |
| 5 | Segurança do token: hoje a prova (hash) viaja por UDP sem criptografia e serve como senha | Obrigatório antes de abrir sessões para desconhecidos; ver `Marco3-PublicService-Gaps.md` |
| 7 | Dependências: o patch local de relógio do PurrDiction | Propor ao projeto original ou manter um fork nomeado |
| 8 | Entrega: servidor em contêiner, IL2CPP nos releases (medir antes), runner Windows no CI | |

## Pendências de validação (herdadas do PR 1)

- Windows: executar os `.exe`, os scripts e o smoke dos pacotes (comando único: `python3 -B Scripts/capsule.py windows-validation`).
- Duas redes (Windows ↔ Linux) e conferência visual da interface.
- Primeiro ciclo real do Release Please e sincronização do `bundleVersion`.
- Incluir `PR Title` nos checks obrigatórios depois do primeiro merge; `actionlint`.
- S4-a em escala real.

## Ferramentas do kenzorx: o que não foi portado

Estado em 2026-12-02. Mapeamento completo em [Auditoria-Ferramentas-Kenzorx.md](Auditoria-Ferramentas-Kenzorx.md).

- Os equivalentes Python `editor-combat-probe`, `bot`, `capacity-ramp` e `sync-delay` foram adicionados. A rampa e o ajuste de sincronização foram executados com dois clientes e até 98 bots; a sonda interativa e o bot de prática ainda precisam de validação no ambiente correspondente.
- Portadas por função, com as correções posteriores do kenzorx **não conferidas uma a uma**: as 12 ferramentas alteradas no `upstream/main`. Critério de pronto: cada correção entra no Python com teste, ou fica registrada como não aplicável.
- Estender o golden master para definições de habilidade (ver *Limitações conhecidas* na descrição do PR da integração).

## Revisão geral da documentação (chat dedicado)

`Documentation/` é grande e mistura material vivo com histórico e artefatos de execução (`Investigation/`, prompts, evidências). Fica **para um chat próprio**, sem executar agora. Direção:

1. separar o que é leitura de hoje do que é arquivo morto;
2. evidências binárias como assets de Release, só o recibo no repositório;
3. um índice curto e verdadeiro (`Documentation/README.md`), com cada documento apontando para o comando que o comprova;
4. remover duplicações entre `ProjectContext`, `GettingStarted`, `BuildAndValidation` e `README.md`.

## Descartado

- Fatia vertical jogável (decisão do mantenedor).
