# Contexto do projeto para continuar o desenvolvimento

Revisão documental: 2026-11-10. Investigação do legado concluída no escopo de recuperação, diagnóstico e planejamento. A base de gameplay permanece V0.2.0.7; o commit investigado é `d2b09e5f320c025f10112cb56b2b9e7eba670147`. A [revisão do conteúdo versionado](RepositoryContentReview.md) explica a organização e as decisões de retenção.

## O que estamos construindo

O [plano de prontidão](ProductionReadinessPlan.md) foi aprovado pelo usuário após a avaliação inicial. A implementação produziu um CI real aprovado e conferência do release comum, mas o parecer permanece **INCOMPLETE**: a progressão de 30 clientes parou no piso de RAM, a matriz/soak não foi executada, as dez perdas históricas não foram localizadas e só há um PC disponível. Consulte [resultados e pendências atuais](ReadinessImplementation.md) e o [recibo do candidato](Evidence/ReadinessHardening-2026-11-09/README.md) antes de usar os números históricos abaixo como referência. A autorização posterior inclui publicar a branch de revisão no mesmo repositório privado e executar o CI; o PR permanece em draft.

Um RPG de ação online PvPvE, organizado em expedições por mapas instanciados, com cidades seguras, exploração, coleta e extração. A entrada nos mapas deve ocorrer por portal ou NPC, com matchmaking e limite de poder. Mapas gerados fazem parte da intenção recuperada. Algoritmo, economia, persistência e regras completas de perda/extração ainda precisam de especificação. [Visão e decisões de origem](ProductVision.md).

O laboratório atual fornece movimento e combate com autoridade do servidor e previsão do cliente. Não implementa ainda o jogo completo. A faixa de 20–50 jogadores por mapa era uma hipótese inicial; o limite configurado de 30 não comprova capacidade de produção.

```mermaid
flowchart LR
    A[Captura local] --> B[Entrada por tick]
    B --> C[Previsão do cliente]
    B --> D[Envio ao servidor]
    D --> E[Validação e simulação autoritativa]
    E --> F[Estado confirmado]
    F --> G[Reconciliação]
    C --> G
    G --> H[Apresentação]
```

## Base válida

| Tema | Referência atual |
| --- | --- |
| Projeto Unity/Git | A raiz deste repositório, com Assets, Packages e ProjectSettings |
| Editor e alvo | Unity 6000.6.8f1; Windows x64 Mono, cliente e servidor dedicado |
| PurrNet | Revisão fixada em ac449b34c66371911d438db56f8b1bd2a1ecd169 |
| PurrDiction | 1.4.1 embutido, com patch local do relógio; consultar a decisão antes de atualizar |
| Cena | Assets/Game/Scenes/ControllerLab.unity |
| Compilação | CapsuleGame.Runtime e CapsuleGame.Editor, com fronteira de Editor explícita |
| Admissão | Laboratório restrito a loopback; identidade/hosting público não estão qualificados |
| Combate entre jogadores | A política de treinamento exclui PvP; o objetivo PvPvE do produto não muda essa regra por si só |

[Preparação do ambiente](GettingStarted.md), [arquitetura](Architecture.md), [segurança](Security.md) e [decisão do SDK](Decisions/0001-PatchedPurrDiction.md) detalham esses limites.

Game/GameFolder é a cópia antiga, ignorada pelo Git. As abas do IDE que apontam para ela são referências históricas. O clone compartilha Assets e ProjectSettings por junctions; após as correções e a sincronização desta campanha, seus 469 arquivos de Packages correspondem em bytes ao original, sem extras. A contagem anterior de 467 descrevia a base recuperada. Arquivos locais desktop.ini de configuração de ícone foram registrados separadamente. Nenhum arquivo do clone deve substituir automaticamente a raiz atual.

## Requisitos que orientam as próximas mudanças

- WASD relativo à câmera, corrida +30%, dash com Ctrl e cooldown de 2 s, salto com Space e rampas em vez de um resolvedor próprio de escadas.
- Cada cliente admitido tem seu peão; spawn compartilhado, sem bloqueio físico entre jogadores.
- Servidor valida intenção e calcula resultados. Predição, UI e diagnóstico não concedem autoridade ao cliente.
- Seis habilidades, seleção pela UI e uso com LMB; escudo passivo de 30, espera de 5 s e regeneração de 6/s; modificadores conforme os pedidos recuperados.
- Comandos conservam identidade, vida e prazo. Reenvio não renova uma ação antiga nem autoriza ativação dupla.

O dash atual usa 2,00 da caminhada e duração de 0,15 s; essa duração e outros parâmetros complementares foram escolhas de implementação. Consulte o [manual](UserManual.md), as [decisões recuperadas](ProductVision.md) e o [mapa de invariantes](Investigation/Invariants.md) antes de mudar balanceamento ou representação.

## Resultados e limites conhecidos

O registro de migração relata 1.766 assertions, quatro builds e 43/43 casos de tempo aprovados em checkout independente na mesma máquina. São resultados históricos, não testes executados pela recuperação documental. [Recibo e condições](Migration.md).

O teste histórico curto de 30 clientes teve 7.866/7.876 aceitações. O reexame dos diários identificou as dez requisições sem recibo no sanitizador, sem duplicação na coorte. O estágio exato da perda continua desconhecido. O [plano de observação](Investigation/InputLossInvestigationPlan.md) especifica como investigá-lo sem relaxar validade, autoridade ou piso de RAM.

Nakama e PostgreSQL receberam um pedido explícito e uma experiência relatada no protótipo de outubro. Agones/k3s foram discutidos como alternativa. Essa história foi recuperada; esses serviços não são dependências ou integrações estabelecidas na base atual. A pasta do protótipo anterior não estava disponível na consulta local. Não usar comandos antigos de publicação ou infraestrutura como autorização atual.

## Como trabalhar a partir daqui

1. Defina o resultado observável e os requisitos afetados.
2. Leia o [critério de escrita/manutenção](Investigation/CodeWritingStudy.md) e localize o contrato e os gates no mapa de invariantes.
3. Separe correção, recomendação e preferência de estilo. Preserve uma solução adequada; justifique qualquer abstração ou otimização por um problema concreto.
4. Planeje mudanças relevantes antes de implementá-las. Mantenha formatação separada de comportamento e preserve campos persistidos, GUIDs, schema e cópias de estado.
5. Execute as verificações exigidas por [BuildAndValidation](BuildAndValidation.md) e registre revisão, procedimento, resultado e limite. Não reclassifique um relatório antigo como execução nova.
6. Atualize o documento atual pertinente e a evidência da mudança. Use o histórico para explicar decisões anteriores.

As 173 fontes de AgentTools estão em um [arquivo histórico verificado](Evidence/LegacyTools-2026-11-09/README.md). Cinco análises foram selecionadas como candidatas sob demanda; elas precisam de adaptação e validação antes de entrar no fluxo mantido. [Catálogo e profundidade da revisão](Investigation/LegacyToolsReview.md).

## Ordem recomendada de trabalho futuro

1. Retomar a progressão de 30 clientes quando houver RAM suficiente para manter o piso de 768 MiB; a observação limitada já foi implementada e validada no controle de dois clientes. Localizar as perdas, completar a matriz e o soak conforme o plano de prontidão.
2. Validar o ambiente em outro PC físico quando houver esse ambiente disponível; ParrelSync não conta como outro PC.
3. Fazer melhorias de legibilidade em alterações separadas, sem prometer ganho de desempenho.
4. Especificar sistemas do produto e retomar a escolha de backend quando uma necessidade atual exigir.

Esses itens são evolução do projeto. A recuperação de contexto está encerrada com seus resultados e limitações no [relatório final](Investigation/Completion.md).

## Pedido reutilizável para uma nova tarefa

> Leia Documentation/ProjectContext.md e os documentos ligados ao requisito da tarefa. Compare a solicitação com o código e as versões instaladas. Antes de uma mudança relevante, apresente diagnóstico, evidência, benefício, custo, alternativa e critério de aceitação. Diferencie requisito, proposta e resultado observado. Faça as mudanças autorizadas em incrementos verificáveis e atualize a documentação. Use português brasileiro claro e mantenha os identificadores do código exatos.
