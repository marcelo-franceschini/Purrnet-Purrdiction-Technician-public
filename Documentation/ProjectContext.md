# Contexto do projeto para continuar o desenvolvimento

Revisão de contexto: 2026-11-13. **Tarefa ativa: migração do fluxo de agentes, preservando o trabalho anterior de teste.** Leia o [estado da migração](AIWorkflow/MigrationStatus.md), o [plano vigente](AIWorkflow-ImplementationPlan.md) e a [síntese de validação](ValidationStatus.md) antes de escolher o próximo trabalho.

**Handoff operacional posterior ao checkpoint:** começar por [Tarefa atual](AIWorkflow/CurrentTask.md) e [Guia operacional](AIWorkflow/OperatingGuide.md). A primeira versão local tem memória em arquivos, modelos High, controles Zed e [quadro GitHub privado](https://github.com/users/kenzorxuauj/projects/1). A demonstração ainda não passou: três ensaios Flash falharam no timeout, inclusive após a confiança nativa Google; uma inspeção de quota gerou mensagem indevida, cancelada. Total de quatro invocações Google e zero Claude. O run 03 confirmou nenhuma alteração em fontes protegidas. Chamadas paradas, sem repetição autorizada. Código/documentação locais continuam sem commit/push. As adições em Scripts alteraram o digest corrente; o digest abaixo é da validação histórica, sem novo teste Unity.

**Autorização atual:** o usuário aprovou staging dos 23 caminhos revisados, criação dos dois commits e push para fix/readiness-hardening como kenzorxuauj, incluindo o novo objeto LFS de 62,96 MiB. O commit de evidência já foi publicado e os dois ZIPs necessários foram recuperados do GitHub em cache novo e conferidos. Esta síntese integra o segundo commit autorizado. Manter PR 2 em draft; sem force-push, merge, deploy, mudança de conta/licença ou testes Unity. Configurações Zed/memória/quadro continuam etapas separadas.

**Base preservada:** V0.2.0.7, protocolo 12, conteúdo ability-examples-26-v3, 26 definições/seis modificadores; Unity 6000.6.8f1. Candidato **17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61**, recalculado nesta auditoria e igual ao [gate e77397fd](../TestResults/Verification/e77397fd3bdf4b6d99c48a2aec659f8d.json). O gate registrou PASS em 2.258 checks/11 suites, quatro builds/manifests, inspeção release e smoke. Cargas curtas aprovadas conservam sua identidade e escopo; não houve novo teste Unity nesta revisão.

**Ponto do trabalho de jogo:** o [relatório local acumulado](TestRun-AbilityCorrections-2026-11-10.md) encerrou o aceite funcional de Bind, Blizzard, ConeBreath, Grenade, cinco armas, troca durante carga e lifecycle/reconciliação no escopo observado. A [síntese de validação](ValidationStatus.md) distingue declaração do relatório, recibos conferidos e limites. A antiga ordem de executar somente os Cone ou repetir o aceite deixou de representar o próximo passo.

**Bloqueio de capacidade:** progressões 2/8/16 registraram PASS; a etapa de 30 teve tentativas preservadas por RAM, roster sem snapshot conclusivo e diagnóstico final com **87 ações legais ausentes** e **98,834% de CPU**, acima do limite de 85%. Matriz de 12 repetições e soak de 7.200 s permanecem NOT RUN. Prontidão global continua INCOMPLETE; outro PC físico, interação manual em build comum e serviço público não foram qualificados por esses resultados.

**Continuidade e backup:** o [checkpoint de evidência publicado](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/commit/1ae3978b9283773d6c3cc56f9e5bd485dd7e1601) conserva o trabalho de aceite/capacidade. Os dois objetos LFS foram baixados do GitHub para cache novo e conferidos por tamanho/SHA-256, usando kenzorxuauj; o complemento contém 3.459 entradas novas/alteradas e utiliza 786 selecionadas da base. Cinco hashes históricos de fixture sem fonte exata e a origem clone_2 da captura estão explícitos. A base da validação continua 6a8b760/17ca184…; esta publicação não altera gameplay nem aprova produção. A entrega final inclui o segundo commit de migração na mesma branch/PR draft.

**Contas e ambiente:** GitHub deve ser kenzorxuauj; Unity, o login Google joaocolitti. As identidades CLI foram conferidas, mas Unity não tem pin por projeto e Hub/ativação têm conferência própria pendente. No Zed, as três sessões ACP passaram sem prompts; onboarding, retomada visual, memória comum, quadro e delegação continuam incompletos. A consulta à raiz principal não encontrou Editor conectado.

**Próxima ação proposta:** depois da entrega dos dois commits, concluir a interface Zed e a continuidade da conversa, verificar identidades/permissões e implantar memória/quadro mediante aprovação própria. Depois, analisar offline as 87 identidades e a preservação de snapshots/métricas antes de propor nova carga. Não repetir campanhas aprovadas por seguir o [handoff Luna histórico](Luna-AcceptanceHandoff-2026-11-10.md).

A investigação do legado está concluída em seu escopo. Fontes de intenção, limites e decisões abaixo permanecem úteis; o estado operacional vigente está nas três sínteses ligadas no início.

## O que estamos construindo

O [plano de prontidão](ProductionReadinessPlan.md) orienta a qualificação. O [estado atual da validação](ValidationStatus.md) registra gate/aceite funcional anteriores e os bloqueios posteriores de capacidade; [ReadinessImplementation](ReadinessImplementation.md) preserva o histórico da implementação. A branch de revisão está publicada no repositório privado e o PR permanece draft. Isto não autoriza execução, merge ou deploy nesta migração.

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

O [plano e implementação dos exemplos](abilities-real-examples.md) e a [continuação implementada](abilities-next-implementation-plan.md) descrevem a etapa histórica de **28 definições**, cinco modificadores e protocolo **11**, conteúdo `ability-examples-28-v2`. O [recibo daquela etapa](Evidence/AbilityNext-2026-11-10/README.md) registra 2.037 checks e cenários curtos em host/clone. As correções atuais reduziram o catálogo para 26, acrescentaram Bind e usam protocolo 12, conforme o início deste documento. Parar ambos os peers antes de alterar scripts. Não conectar players antigos ao candidato.

A continuação acrescentou piercing, fan, homing, ricochete, retorno, granada, Ray carregado, giro, cone, trap, anel, nevasca sustentada, Drain, arco, lunge e feixe com giro limitado. Healing, allied beam e electric corridor ficam excluídos. Drain causa somente dano no inimigo, sem retorno de saúde/mana. Root motion tem suporte de autoria para curva horizontal de clip genérico; a curva atual é provisória e não há clips/VFX finais aprovados. Esta seção descreve a implementação; a retomada vigente, os grupos já aprovados e as qualificações pendentes estão em ValidationStatus.

1. Preservar o checkpoint de evidência e concluir a migração. Depois, analisar offline as 87 ações ausentes e a preservação de dados do harness antes de propor nova carga. Manter perfil, orçamento e piso de RAM; não reiniciar matriz/soak enquanto a etapa dependente estiver FAIL/INCOMPLETE.
2. Validar o ambiente em outro PC físico quando houver esse ambiente disponível; ParrelSync não conta como outro PC.
3. Fazer melhorias de legibilidade em alterações separadas, sem prometer ganho de desempenho.
4. Especificar sistemas do produto e retomar a escolha de backend quando uma necessidade atual exigir.

Esses itens são evolução do projeto. A recuperação de contexto está encerrada com seus resultados e limitações no [relatório final](Investigation/Completion.md).

## Pedido reutilizável para uma nova tarefa

> Leia Documentation/ProjectContext.md e os documentos ligados ao requisito da tarefa. Compare a solicitação com o código e as versões instaladas. Antes de uma mudança relevante, apresente diagnóstico, evidência, benefício, custo, alternativa e critério de aceitação. Diferencie requisito, proposta e resultado observado. Faça as mudanças autorizadas em incrementos verificáveis e atualize a documentação. Use português brasileiro claro e mantenha os identificadores do código exatos.
