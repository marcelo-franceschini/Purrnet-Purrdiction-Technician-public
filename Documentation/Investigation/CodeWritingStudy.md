# Escrita e manutenção do código do laboratório

Data: 2026-11-09. Estado: estudo concluído no escopo de critérios e diagnóstico estático dirigido. Entrega: recomendações e sequência de trabalho, com gameplay preservado.

## Base e alcance

Use Unity **6000.6.8f1**, PurrNet fixado em `ac449b34c66371911d438db56f8b1bd2a1ecd169` e PurrDiction **1.4.1** embutido com o patch local. As fontes locais são ProjectVersion.txt, manifest/lock, package.json do SDK e a [decisão de manutenção](../Decisions/0001-PatchedPurrDiction.md).

As páginas PurrNet consultadas exibem o seletor Latest. Elas fornecem critérios conceituais; a existência e a ordem dos callbacks foram conferidas no pacote instalado. Os manuais Unity usados para serialização, assemblies e profiling são da família 6000.6. O guia C# da Microsoft é referência de convenção, sem estabelecer suporte das suas APIs ou exemplos no runtime Unity.

Foram lidas partes críticas de CapsuleMotor, CapsuleInputReader, InputCaptureClock, CombatState, CombatCommandDelivery, AbilitySimulation, CombatWorld, CombatQueries, LocalLabAuthenticator, InputTimingChecks, KernelProfile, ControllerBuild e das bases de identidade/relógio do SDK. Isso não constitui uma auditoria integral de cada método ou de segurança de produção.

## Fontes oficiais e aplicação

| ID | Fonte consultada | Critério aproveitado e limite |
| --- | --- | --- |
| C01 | [Unity: C# Style Guide, edição Unity 6](https://unity.com/resources/c-sharp-style-guide-unity-6) | A equipe escolhe uma convenção legível e consistente. Consultada a apresentação oficial; não se declara leitura integral do PDF |
| C02 | [Microsoft: convenções C#](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions) | Convenções são adaptáveis ao projeto; exemplos de documentação não são uma lista normativa universal |
| C03 | [PurrDiction: boas práticas](https://purrnet.dev/docs/client-side-prediction/best-practices) | Estado restaurável, execução segura em replay, memória com proprietário definido e testes de falhas. Física Unity não implica determinismo bit a bit entre máquinas |
| C04 | [PurrDiction: segurança](https://purrnet.dev/docs/client-side-prediction/security) | O cliente propõe entrada; o servidor normaliza e verifica regras do domínio. Limites da fila de rede não substituem validação de gameplay |
| C05 | [PurrDiction: entradas](https://purrnet.dev/docs/client-side-prediction/input-handling) | Separar coleta por frame, coleta por tick, sanitização e tratamento de entradas repetidas/extrapoladas |
| C06 | [PurrDiction: estado](https://purrnet.dev/docs/client-side-prediction/state-handling) | Diferenciar estado de simulação, estado de apresentação e ponte com componentes Unity |
| C07 | [Unity 6000.6: regras de serialização](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/code-reload-serialization/script-serialization/rules) | Campos e propriedades têm comportamentos distintos. Uma troca de representação exige examinar persistência e referências; o serializador Unity não é o protocolo do PurrDiction |
| C08 | [Unity 6000.6: assemblies](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/assembly-definition-files) | Fronteiras de compilação e referências explícitas ajudam a organizar dependências; novas assemblies exigem uma necessidade concreta |
| C09 | [Unity 6000.6: CPU Usage Profiler](https://docs.unity.com/en-us/engine/6000.6/manual/analysis/profiler/visualizing-data/cpu/cpu) | Examinar tempo, chamadas, threads e GC Alloc no contexto da captura; resultados do Editor incluem custos próprios |

As tentativas de abrir o endereço antigo de boas práticas de GC não forneceram uma página acessível. A orientação de medição usa C09; não se atribuem regras a um documento que não foi lido.

## Critérios para o projeto

| Área | Categoria | O que exigir numa revisão |
| --- | --- | --- |
| Autoridade | Correção | Origem/posse, valores finitos, limites, vida, sequência, idade, recursos e cooldown verificados nas camadas responsáveis |
| Entrada | Correção | Separar amostragem local de simulação; manter identidade e prazo do comando; repetição não renova uma ação antiga |
| Rollback | Correção | Cada valor que altera um tick futuro tem estado restaurável ou reconstrução explícita. Caches transitórios não viram autoridade oculta |
| Memória de snapshots | Correção | Cópias não compartilham buffers mutáveis sem contrato de duplicação e descarte |
| Apresentação | Correção | UI, câmera e efeitos consomem estado apropriado; replay não repete persistência, serviços externos ou efeitos irreversíveis |
| Unity e rede | Correção | Preservar campos persistidos, tipos, GUIDs, registries e compatibilidade do protocolo ao mudar representação |
| Dependências | Correção | Editor permanece fora do player; patch do SDK tem origem, delta, motivo e verificação definidos |
| Responsabilidades | Recomendação | Hardware, simulação, consultas, apresentação e ferramentas têm funções identificáveis; dividir código quando isso reduzir dificuldade concreta |
| Legibilidade | Recomendação | Expor guardas, transições e ordem dos efeitos. Comentários explicam invariantes e decisões pouco evidentes |
| Convenção | Preferência de equipe | Aplicar .editorconfig e CONTRIBUTING. Pontuação, prefixos e largura de linha não comprovam correção funcional |
| Desempenho | Recomendação baseada em medição | Identificar cenário, backend, build, máquina, população, métricas e custo da instrumentação antes de otimizar |
| Verificação | Correção do processo | Exercitar comportamento observável, falhas e replay; preservar os gates atuais e distinguir resultado histórico de execução nova |

## O que preservar na implementação examinada

1. **Estado explícito.** MoveState contém consumo de ações e estado de combate. CombatState mantém timers, seleção, comando em buffer e vítimas; VictimSet usa armazenamento por valor. Trocar esse conjunto por uma lista compartilhada exige resolver cópia e histórico. Ver [CombatState.cs](../../Assets/Game/Runtime/Combat/CombatState.cs).
2. **Intenção e validação.** CapsuleMotor normaliza movimento e encaminha sanitização de combate; AbilitySimulation verifica sequência, vida, prazo, equipamento e modificador selecionado no estado. Esses pontos cooperam; não precisam virar uma única função gigante. Ver [CapsuleMotor.cs](../../Assets/Game/Runtime/CapsuleMotor.cs) e [AbilitySimulation.cs](../../Assets/Game/Runtime/Combat/AbilitySimulation.cs).
3. **Prazo imutável.** CombatCommandDelivery repete a identidade original e descarta comandos antigos ou de outra vida. Seu cache local não é a autoridade de aceitação. Ver [CombatCommandDelivery.cs](../../Assets/Game/Runtime/Combat/CombatCommandDelivery.cs).
4. **Ordem do relógio.** CapsuleInputReader e InputCaptureClock tratam o orçamento de catch-up e a captura após reconciliação. Um exemplo simplificado da documentação não substitui esse comportamento já investigado. Ver [leitor](../../Assets/Game/Runtime/CapsuleInputReader.cs) e [relógio](../../Assets/Game/Runtime/InputCaptureClock.cs).
5. **Trabalho limitado.** CombatWorld e CombatQueries usam capacidades e buffers explícitos. Isso reduz oportunidades de crescimento não limitado, mas não prova ausência de alocações nem capacidade para qualquer população. Ver [consultas](../../Assets/Game/Runtime/Combat/CombatQueries.cs).
6. **Fronteiras e verificação.** Runtime e Editor já têm asmdefs separados. ControllerBuild chama oito gates e protege a identidade das fontes. InputTimingChecks verifica casos usando o TickManager instalado, além de expiração e execução única. Ver [gates](../../Assets/Game/Editor/ControllerBuild.cs) e [casos de tempo](../../Assets/Game/Editor/InputTimingChecks.cs).

No SDK instalado, PredictedIdentityWithInput.PrepareInput chama GetFinalInput/SanitizeInput no caminho local e sanitiza no caminho servidor aplicável. PredictedIdentityStatefull implementa leitura de estado e rollback. A recuperação local permanece em PredictionManager.InputClock.cs. Essa conferência fundamenta a aplicação dos critérios, sem concluir que todo caminho possível foi auditado.

## Recomendações concretas

### R01 — Facilitar a revisão das transições de combate

- **Categoria/prioridade:** recomendação de manutenção, P2.
- **Evidência:** 42 arquivos de runtime têm 63 linhas acima de 200 caracteres; 25 arquivos Editor têm 68. O limiar serve à triagem e não é um gate. AbilitySimulation.Begin e CombatWorld.Step concentram várias operações por linha.
- **Consequência:** revisão de sequência de guardas, consumo, cancelamento e efeitos exige acompanhar operações compactadas.
- **Benefício esperado:** facilitar leitura e revisão de mudanças futuras; nenhum ganho de CPU é alegado.
- **Custo:** diff volumoso e necessidade de confirmar preservação da ordem dos efeitos.
- **Alternativa:** reformatação apenas dos métodos alterados numa tarefa funcional futura.
- **Plano/validação:** mudança separada, sem renomear dados serializados ou alterar condições; revisão do diff e gates correspondentes. Não reorganizar a execução para produzir uma aparência mais elegante.

### R02 — Acrescentar um mapa curto de invariantes e seus testes

- **Categoria/prioridade:** recomendação de manutenção, P1 documental.
- **Evidência:** contratos, oito gates e verificações de integração existem em arquivos diferentes; o manual descreve parte da relação.
- **Consequência:** um novo colaborador precisa reconstruir quais verificações protegem idade, deduplicação, custos, modificadores e relógio.
- **Benefício esperado:** orientar mudanças com menos dependência da conversa original.
- **Custo:** manter links quando funções e casos mudarem.
- **Alternativa:** ampliar a tabela do manual em vez de criar outro documento extenso.
- **Plano/validação:** o [mapa inicial](Invariants.md) foi entregue neste ciclo, com referências conferidas. Ampliá-lo conforme mudanças relevantes; não criar testes que apenas repitam uma expressão da implementação.

### R03 — Portar somente análises que respondam a uma pergunta atual

- **Categoria/prioridade:** recomendação, P1 para seleção e P2 para eventual implementação.
- **Evidência:** ferramentas antigas incluem instaladores, publicação UVCS, automação de desktop, corrupção controlada de estado e análises de recibos. Três fontes já possuem cópias atuais.
- **Consequência:** copiar todo AgentTools mistura contextos, caminhos e poderes distintos. Muitos .cs são trechos de avaliação, não arquivos prontos para importar em Assets.
- **Benefício esperado:** recuperar análises úteis sem ampliar a superfície de manutenção de rotina.
- **Custo:** cada candidata precisa de parâmetros portáteis, contrato de entrada/saída, erros claros e verificação em dados conhecidos.
- **Alternativa:** consultar a fonte arquivada numa investigação pontual.
- **Plano/validação:** usar o [catálogo das ferramentas](LegacyToolsReview.md); portar em mudança própria quando o conjunto de evidências necessário estiver disponível.

### R04 — Medir o cenário que se pretende melhorar

- **Categoria/prioridade:** recomendação de desempenho, P2.
- **Evidência:** KernelProfile mede o kernel ocioso no Editor e declara exclusão de rede, render, packing/histórico e replay. O resultado histórico de 30 clientes inclui dez requisições ausentes antes do sanitizador.
- **Consequência:** o microbenchmark não identifica sozinho o gargalo da população maior.
- **Benefício esperado:** priorizar uma otimização a partir de tempo, alocações e estágio observados.
- **Custo:** ambiente representativo e instrumentação cujo custo precisa ser acompanhado.
- **Alternativa:** manter a implementação e seu limite declarado até haver uma medição que justifique a mudança.
- **Plano/validação:** definir uma pergunta por captura, separar wall time de CPU e comparar a mesma carga. Não deduzir ganho de throughput apenas de formatação, ECS, pooling ou retirada de validações.

## Sequência de adoção

1. Incorporar estes critérios ao protocolo e às instruções da investigação.
2. Catalogar e preservar fontes históricas; selecionar análises pertinentes à perda de requisições.
3. Mapear invariantes, contratos e gates existentes.
4. Executar uma mudança de legibilidade somente quando seu escopo estiver separado e verificável.
5. Propor alterações de arquitetura ou desempenho após evidência de necessidade e um critério de aceitação.

Este estudo não recomenda migração de motor, pacote, modelo de autoridade ou framework de arquitetura. Tais escolhas exigem uma hipótese de benefício e verificação própria. A ausência de uma proposta aqui também não equivale a certificação de que todos os caminhos estão corretos.
