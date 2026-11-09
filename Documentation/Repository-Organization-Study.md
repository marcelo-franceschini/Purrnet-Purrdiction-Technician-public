# Organização do repositório Unity / PurrNet

Este documento registra o estudo anterior à migração. A implementação e seus resultados estão no [registro do port](Migration.md); use [GettingStarted](GettingStarted.md) para preparar um checkout atual.

Data: 2026-11-09. Base inspecionada: fonte declarada V0.2.0.7, Unity 6000.6.8f1. Estado: estudo e plano de migração, sem reorganização de assets ou alteração de gameplay nesta etapa.

## Objetivo e método

Preparar um repositório que outro programador consiga clonar, compreender, validar e modificar sem depender deste computador. Os critérios são reprodução do ambiente, clareza de responsabilidades, revisão de mudanças e preservação das referências Unity e do comportamento multiplayer.

A Unity afirma que não existe uma única organização de pastas para todos os projetos. A recomendação oficial é documentar convenções, aplicá-las de modo consistente e distinguir conteúdo próprio de dependências. A estrutura abaixo é uma decisão para este projeto, fundamentada nessas práticas; não é uma certificação de qualidade ou uma estrutura obrigatória do motor. [Organização de projetos, Unity](https://unity.com/how-to/organizing-your-project).

O estudo combinou inventário de arquivos, leitura dos documentos atuais e de desenho, revisão de trechos centrais de movimento, input, combate, autenticação e build, inspeção de manifests e varreduras estáticas de metadados, assemblies e caminhos. Ferramentas históricas foram inventariadas e pesquisadas, sem revisão linha a linha de todas elas. Não foram executados o jogo, testes Unity, builds, arquivos dos ZIPs ou pipelines remotos nesta etapa. Contagens históricas de testes são declarações dos relatórios existentes, não resultados obtidos por este estudo.

## Estado encontrado

| Área | Constatação local | Consequência |
| --- | --- | --- |
| Raiz | Git na raiz do workspace; projeto Unity em `Game/GameFolder` | Abertura e comandos precisam distinguir raiz Git de raiz Unity |
| Código próprio | 42 arquivos C# em `Assets/Game/Runtime` e 25 em `Assets/Game/Editor` | Há separação básica de runtime e Editor, mas nenhuma asmdef própria do jogo |
| Ferramentas | 173 arquivos em `AgentTools`, incluindo 102 C#; seis scripts em `Scripts/CI` | Separar automação mantida, fixtures, scripts de publicação e procedimentos históricos |
| Portabilidade | 58 arquivos em ferramentas/scripts/código pesquisados contêm `C:\Users\PC` | Cada ocorrência precisa ser classificada; várias são defaults de parâmetros ou workspaces de verificação |
| Inspeção de assemblies | Sete ferramentas em `AgentTools` procuram `Assembly-CSharp` | A adoção de asmdefs exige atualizar verificadores de release |
| Assets | 255 arquivos, incluindo 139 `.meta`; nenhuma entrada sem `.meta` e nenhum GUID duplicado em `Assets` na varredura | É uma condição estática favorável; não comprova que todas as referências importam corretamente |
| PurrNet | Manifest usa `#release`; lockfile registra `ac449b34c66371911d438db56f8b1bd2a1ecd169` | A resolução atual já está registrada; não é correto afirmar que todo clone baixa automaticamente o último release |
| PurrDiction | Pacote local 1.4.1 com patch de relógio, aproximadamente 465 arquivos | A fonte embutida é uma dependência necessária, não cache descartável |
| Controle de versão Unity | `VersionControlSettings.asset` ainda usa `Unity Version Control` | Configurar o fluxo Git no Editor e documentar a origem UVCS do checkpoint |
| Serialização | `EditorSettings.asset` registra `m_SerializationMode: 2` | Preservar Force Text e definir política de merge e fins de linha |
| Documentação | 24 Markdown na raiz Unity, 13 estudos numerados e README na raiz Git, além de `Documentation` | Falta uma entrada única; o README externo ainda destaca a etapa antiga de 75 checks |
| Evidências | Sete ZIPs em `Documentation/Evidence`, 84,48 MiB no total | Decidir armazenamento antes do primeiro commit; documentação e evidência são objetos distintos |
| Build | `ControllerBuild` gera cliente e servidor Windows x64 Mono, com variantes smoke e release | Esse é o alvo comprovadamente descrito pelo código; não declarar suporte de build multiplataforma |
| CI | Existem runners locais; não há configuração de pipeline remoto no inventário | Um script executável localmente não estabelece que uma CI hospedada já funciona |
| Revisão de código | 63 linhas de runtime e 68 de Editor excedem 200 caracteres | Definir estilo e fazer formatação em mudança própria, para facilitar revisão |

A fotografia inicial tinha cerca de 1.010 arquivos candidatos a Git e 88,8 MiB. Boa parte da quantidade vem do SDK embutido e dos `.meta`. Reduzir o número sem conhecer a função desses arquivos pode quebrar o projeto. O material gerado é muito maior: `Library` cerca de 1.645 MiB, `Build` 1.310 MiB e `TestResults` 1.204 MiB, além do clone ParrelSync. As medidas são do workspace local e podem mudar.

## Fundamentos que devem ser preservados

- `CapsuleSimulation` é usado pelo motor e pelos checks; evitar uma implementação alternativa só para testes.
- `ControllerContract` centraliza protocolo, versão de conteúdo e configuração de partida. Mudanças de schema, simulação e dependências exigem revisão de compatibilidade cliente/servidor.
- `ControllerBuild` inclui assets, scripts, configurações, manifests e SDK embutido na identidade do build e detecta alterações durante a geração. Uma migração de caminhos muda essa identidade; registrar uma nova base, sem reescrever evidências antigas.
- Os oito gates existentes produzem relatórios XML e são chamados por `ControllerBuild.RunChecksBatch`. Preservar esses gates antes de decidir converter parte deles ao Unity Test Framework.
- Fixtures e diagnósticos já usam `CAPSULE_SMOKE_TESTS` e `CAPSULE_COMBAT_DIAGNOSTICS`. Preservar a verificação de que os hooks não entram no release comum.

## Estrutura recomendada

Um repositório para este jogo, com a raiz Unity coincidindo com a raiz Git. `Assets/Game` já distingue conteúdo próprio e aparece em builders e validadores; mantê-lo evita uma renomeação sem benefício funcional. Documentação continua em `Documentation`, fora da importação de assets.

```text
Repository/
  Assets/
    Game/
      Runtime/                 # inicialmente uma assembly de runtime
        Combat/
        Debug/
      Editor/                  # assembly exclusiva do Editor
      Config/
      Prefabs/
      Scenes/
      Materials/
      Geometry/
      Shaders/
      UI/
    ParrelSync/                # dependência importada atual, preservada na fase inicial
    Plugins/                   # respeitar as regras especiais desta pasta Unity
    Settings/
  Packages/
    manifest.json
    packages-lock.json
    dev.purrnet.purrdiction/    # fonte do pacote com o patch local
  ProjectSettings/
  Documentation/
    README.md
    GettingStarted.md
    Architecture.md
    BuildAndValidation.md
    Decisions/
    History/
    Evidence/
  Scripts/
    CI/                        # comandos reproduzíveis e sem interação de desktop
    Tools/                     # ferramentas mantidas e documentação de uso
  README.md
  CONTRIBUTING.md
  CHANGELOG.md
  THIRD_PARTY_NOTICES.md
  .gitignore
  .gitattributes
  .editorconfig
```

O desenho mostra o destino; as pastas novas só devem ser criadas quando receberem conteúdo. `Tests/EditMode` e `Tests/PlayMode` podem ser adicionadas com assemblies de teste quando houver testes correspondentes. Configuração de CI, templates de PR e responsáveis por revisão ficam no formato do provedor escolhido; `.github` só é necessária se a equipe adotar GitHub.

Evitar uma segunda camada `src/UnityProject` neste repositório de um jogo e evitar duplicar o jogo em projetos separados para cliente/servidor. O build atual já diferencia as variantes. Se aparecer uma necessidade real de monorepositório ou de vários projetos Unity, essa decisão pode ser revista.

## Código e fronteiras de assemblies

Adotar inicialmente `CapsuleGame.Runtime` em `Assets/Game/Runtime` e `CapsuleGame.Editor` em `Assets/Game/Editor`, com Editor como única plataforma permitida na segunda. A assembly de Editor referencia a de runtime. Runtime referencia explicitamente as dependências usadas, incluindo `PurrNet.Runtime`, `PurrNet.Prediction` e `Unity.InputSystem`; confirmar referências adicionais durante a compilação.

Não começar criando uma assembly por pasta ou classe. `CapsuleMotor` contém estado de combate, `CapsuleSimulation` aceita `MovementConstraint` de combate, e `AbilitySimulation` usa `CapsuleSimulation.ConsumeAction`. Separar movimento e combate em assemblies agora produziria dependências circulares. Unity proíbe ciclos entre assemblies: é preciso manter tipos relacionados juntos ou refatorar a direção das dependências. [Referências entre assemblies, Unity 6.6](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/assembly-definition-files/assembly-definitions-referencing).

Uma evolução posterior pode separar contratos de simulação, integração de rede, apresentação e automação. A extração só se justifica com uma responsabilidade concreta, referências em uma direção e testes protegendo a mudança. Preservar o namespace `CapsuleGame` na primeira migração, para evitar misturar organização com renomeação de tipos serializados.

Antes de introduzir asmdefs, atualizar as sete ferramentas de inspeção que procuram `Assembly-CSharp.dll`, revisar acesso a membros internos e validar codegen/serialização de PurrNet e PurrDiction nos quatro builds. Não substituir em massa identificadores de assembly dentro de YAML. [Organização em assemblies](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/assembly-definition-files) e [assemblies de Editor e teste](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/assembly-definition-files/assembly-definitions-creating), Unity.

## Regras específicas de PurrNet e PurrDiction

1. **Dependências reproduzíveis.** Versionar manifest e lockfile. Preferir declarar no manifest o SHA completo atualmente resolvido de PurrNet, para tornar a intenção explícita; aplicar a mudança pelo fluxo de Package Manager e revisar a resolução produzida. O lockfile é mantido pelo Unity e não deve ser reescrito manualmente. [Lockfiles](https://docs.unity.com/en-us/engine/6000.5/manual/packages-list/dependencies-lp/upm-conflicts-auto) e [dependências Git](https://docs.unity.com/en-us/engine/7000.0/manual/packages-list/upm-git-dependencies/upm-git), Unity.
2. **Patch embutido preservado.** Versionar integralmente `Packages/dev.purrnet.purrdiction`, incluindo metadados, patch e licenças disponíveis. Registrar base upstream, arquivos alterados, motivo, regressões e condição de retirada do patch em `Documentation/Decisions`. Não editar `Library/PackageCache`. Unity recomenda versionar pacotes embutidos com o projeto. [Pacotes embutidos, Unity](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/dependencies-lp/upm-embed). O procedimento e a base do patch estão no [documento local](PurrDiction-Clock-PatchV0.2.0.7.md).
3. **Responsabilidades de rede.** PurrNet cuida da infraestrutura de conexão e objetos; PurrDiction organiza input, estado e replay. Documentar a sequência efetivamente usada no código instalado. A documentação atual de PurrDiction não comprova que uma API nova existe nesta cópia 1.4.1. A instalação também não adiciona automaticamente PurrNet como dependência do pacote. [Instalação oficial de PurrDiction](https://purrnet.dev/docs/client-side-prediction/installation).
4. **Estado e apresentação.** Inputs e estado mutável que afeta ticks devem ser recuperáveis; replay não pode repetir efeitos externos. UI, áudio e apresentação usam os pontos de view/eventos adequados. Isso deve orientar a organização e revisão do código. [Estado](https://purrnet.dev/docs/client-side-prediction/state-handling) e [boas práticas](https://purrnet.dev/docs/client-side-prediction/best-practices), PurrDiction.
5. **Registries e referências.** Preservar GUIDs, prefabs e a configuração de registros ao mover assets. O projeto usa um `NetworkPrefabs` vazio e manual, e uma lista manual de prefabs previstos; não preencher automaticamente o primeiro como se isso fosse uma correção obrigatória. Revalidar os dois registros conforme as respectivas responsabilidades. [Network Prefabs](https://purrnet.dev/docs/systems-and-modules/network-manager/network-prefabs) e [configuração de prefabs previstos](https://purrnet.dev/docs/client-side-prediction/installation), PurrNet.
6. **Clones locais.** Na versão instalada de ParrelSync 1.5.3, `ClonesManager.cs` copia `Packages` e cria links para `Assets` e `ProjectSettings`. Sincronizar o pacote com patch com os clones parados. Nenhum clone entra no Git. A descrição atual do upstream pode diferir da implementação instalada; o procedimento local precisa seguir o código inspecionado. [Repositório oficial ParrelSync](https://github.com/VeriorPies/ParrelSync).

`LocalLabAuthenticator` aceita apenas loopback. Compartilhar o repositório permite cada parceiro executar um laboratório local; jogar entre computadores pela Internet requer outra etapa de autenticação/transporte. Organização de pastas não remove essa restrição. A matriz de suporte inicial deve dizer Windows cliente/servidor Mono, laboratório local, e registrar as demais plataformas como não validadas.

## Documentação versionada e armazenamento

Manter `Documentation` no mesmo repositório, atualizada no mesmo PR do comportamento que descreve. Dar a cada assunto uma entrada atual e preservar documentos históricos identificados por versão. A migração proposta é:

| Conteúdo atual | Destino e tratamento |
| --- | --- |
| README externo e README Unity | Um README principal curto, com links para onboarding, arquitetura, build e limitações |
| Estudos `01` a `13` | `Documentation/History/InitialStudy`, com aviso de que o código atual pode ter substituído decisões |
| Manual V0.2.0.7 | Base para o manual atual; versões anteriores mantidas em History |
| `planned_changes`, changelogs e diagnósticos por versão | History organizado por versão; decisões ainda válidas resumidas em Decisions |
| Relatórios e índices de evidência | Permanecem versionados, preservando hashes e distinção entre execução histórica e atual |
| `RESUME-AFTER-RESTART.md` | Revisar como handoff temporário; extrair procedimentos duráveis para GettingStarted/BuildAndValidation |
| `AgentTools` | Promover somente ferramentas mantidas para `Scripts/Tools`; conservar a proveniência histórica necessária sem pôr scripts de publicação UVCS na CI cotidiana |

Para preservar os sete ZIPs de evidência no repositório, a recomendação é Git LFS antes do primeiro commit. Versionar `.gitattributes` e documentar instalação de LFS para parceiros e CI. Git LFS mantém no Git um ponteiro para o conteúdo armazenado separadamente; precisa ser configurado e o conteúdo precisa ser enviado ao servidor. Não basta criar padrões sem provisionar LFS. [Funcionamento do LFS](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-git-large-file-storage) e [configuração compartilhada](https://docs.github.com/en/repositories/working-with-files/managing-large-files/configuring-git-large-file-storage), GitHub.

Se a equipe preferir armazenar essas evidências como artefatos de release, manter índices e hashes em Git e atualizar os links para o armazenamento durável. Os ZIPs não são necessários para compilar, mas contêm evidências que a documentação atual referencia. Não removê-los do primeiro snapshot sem preservar uma localização acessível. Para novos binários de arte e áudio, escolher LFS conforme tamanho e frequência de alteração, sem aplicar LFS indiscriminadamente a arquivos de texto Unity.

## Git e colaboração

- Usar `main` como integração e branches curtas por mudança. Integrar por pull request com ao menos uma revisão e os checks necessários. Um fluxo simples é suficiente para esta equipe; branches permanentes extras precisam de uma necessidade de releases concreta.
- Definir `.gitattributes` para texto e binários, fins de linha consistentes e regras de LFS escolhidas. Definir `.editorconfig` e convenções C#; separar reformatação de alterações funcionais. [Convenções C#, Unity](https://unity.com/how-to/naming-and-code-style-tips-c-scripting-unity).
- Manter cada asset com seu `.meta`, inclusive nas movimentações. Configurar Force Text e UnityYAMLMerge por desenvolvedor com o executável do Unity instalado. O caminho absoluto da ferramenta fica na configuração local, não em um caminho de um usuário dentro do repositório. [Smart Merge, Unity](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/project-configuration/version-control/smart-merge).
- Combinar trabalho simultâneo sobre a mesma cena/prefab e preferir componentes de conteúdo menores quando o mapa crescer. Não dividir a cena atual apenas para produzir mais pastas.
- Documentar revisão obrigatória de alterações de protocolo, estado previsto, SDK e configurações multiplayer. Definir responsáveis quando houver nomes reais da equipe, sem criar CODEOWNERS com usuários fictícios.
- Definir proteções de branch no servidor escolhido depois de os checks realmente rodarem. Esses controles não são criados simplesmente por adicionar um arquivo ao projeto. [Proteções de branch](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches) e [status checks](https://docs.github.com/en/pull-requests/reference/status-checks), GitHub.

O `.gitignore` desta etapa foi corrigido: uma regra genérica para toda pasta `Build` ocultaria também `Assets/Game/Editor/Build`. As exclusões agora nomeiam as saídas na raiz e na localização Unity atual. Clones com qualquer sufixo `_clone_` no diretório `Game` também são excluídos, não apenas o clone zero. A migração deve revisar essas regras para a localização final.

A origem UVCS do trabalho precisa permanecer documentada. O primeiro commit Git será um snapshot de migração, não uma importação automática do histórico UVCS. Staging não é histórico publicado. Conferir o manifesto do primeiro commit antes de criá-lo.

## Build, testes e entrada de novos parceiros

O onboarding deve informar Unity 6000.6.8f1, Git no PATH, LFS se adotado, módulos exatos de Windows cliente e Dedicated Server, backend Mono, versão suportada da Unity CLI e alvo inicial Windows. Eliminar dependência de `C:\Users\PC`, descobrir a raiz a partir do script ou receber parâmetros explícitos. Pastas externas para baseline e resultados precisam de argumentos documentados.

O runner atual recebe a raiz Unity explicitamente:

```powershell
& .\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath (Get-Location).Path
```

Esse comando é um ponto de entrada existente, não uma execução feita neste estudo. Ele usa `unity run`; a ferramenta e seus requisitos precisam constar no onboarding. `ControllerBuild.RunBatch` chama os gates e os quatro builds. Antes de integrar CI, confirmar os parâmetros e requisitos atuais dos runners standalone e combat.

Separar a validação por custo e dependência de ambiente:

| Momento | Verificação proposta | Ambiente |
| --- | --- | --- |
| Pull request | Importação/compilação, contratos e oito gates existentes | Windows com versão exata do Editor e módulos |
| Integração/release | Cliente e servidor, variantes comuns e smoke, inspeção de exclusão de hooks e smoke entre processos | Runner Windows configurado para o procedimento |
| Agendada ou alteração de rede/SDK | Latência, perda, entradas em atraso, reconciliação e perfis de carga | Runner com recursos e condições registrados |
| Alteração de input/UI | Fixtures que dependem de janela, foco e injeção de input Windows | Desktop interativo controlado ou avaliação manual registrada |

Ferramentas de captura de tela e input do desktop não devem ser anunciadas como gates headless antes de serem adaptadas e comprovadas nesse ambiente. Relatórios e executáveis ficam em artefatos com revisão Git, versões de dependências, configuração e checksums. Licenciamento do Editor e credenciais de CI são configurados no provedor/runner, não incluídos no código.

A aceitação final exige clone limpo em outro caminho, sem `Library`, builds, resultados ou workspaces externos deste PC; importar, executar o laboratório, gerar cliente/servidor e verificar que o procedimento não deixa alterações inesperadas no Git. Depois repetir no computador de um parceiro. Igualdade de versões favorece reprodução, mas não prova builds byte a byte idênticos nem determinismo entre plataformas.

## Plano de execução e critérios de saída

| Etapa | Mudança concreta | Critério de saída |
| --- | --- | --- |
| 1. Congelar a base | Registrar revisão UVCS conhecida, manifest, lockfile, inventário do patch e conteúdo proposto para Git | Snapshot identificável; evidências históricas intactas |
| 2. Preparar a distribuição | Definir Git/LFS para evidências, revisar avisos de terceiros e decidir licença do código próprio com seus responsáveis | Primeiro commit com conteúdo e direitos de distribuição documentados; LFS funcional se usado |
| 3. Unificar raiz e documentos | Preparar cópia de fonte limpa com raiz Unity/Git única; organizar docs e atualizar links e defaults | Projeto abre no novo caminho; nenhum clone ou cache necessário |
| 4. Tornar ferramentas portáteis | Classificar as 58 ocorrências de caminhos locais; promover ferramentas mantidas e documentar parâmetros | Verificação não requer a árvore de diretórios deste PC |
| 5. Introduzir assemblies e estilo | Duas asmdefs próprias, atualizações de inspeção de assemblies, referências explícitas e formatação separada | Compilação, codegen, gates e builds preservados |
| 6. Integrar equipe e CI | Onboarding, revisão, pipeline configurado, artefatos e proteções no servidor | Clone independente validado e checks reais associados a PRs |

Não mover o projeto ativo ou seus clones ligados enquanto os Editors estiverem abertos. A migração de raiz deve ocorrer numa cópia de fonte preparada para isso, com os GUIDs preservados e atualização deliberada de caminhos. Toda etapa que altera código, assets ou dependências precisa de validação própria antes da seguinte.

Na cópia embutida de PurrDiction, o inventário local encontrou licenças dos componentes SoftFloat/libm/FixedPoint, mas não uma licença principal na raiz do pacote. Localizar e preservar a licença e os avisos correspondentes à revisão upstream efetivamente incorporada antes da distribuição. Consultar o [upstream de PurrDiction](https://github.com/PurrNet/PurrDiction); este estudo não confirmou o texto da licença no commit histórico citado pelo patch. A licença do código próprio é uma decisão dos titulares, não deve ser escolhida automaticamente porque uma dependência usa MIT.

Uma revisão profissional deverá conseguir responder: onde a simulação vive, como o SDK foi alterado, como reproduzir um build, quais checks passaram nessa revisão, quais plataformas são suportadas e como propor uma mudança. Esses são os critérios de entrega deste plano.
