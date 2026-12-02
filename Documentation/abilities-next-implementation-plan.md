# Habilidades: plano da próxima rodada

Data: 2026-11-10. Estado: **16 definições adicionais implementadas, 28 selecionáveis; revisão manual do usuário pendente**. Base: checkout de trabalho sobre `847fb7aa9de92c23bd3cff465222384e617ea28f`, com as doze definições da [primeira rodada](abilities-real-examples.md). Os cinco modificadores continuam disponíveis em todas as opções. O [recibo desta rodada](Evidence/AbilityNext-2026-11-10/assessment.json) registra os checks rápidos e testes curtos; o [recibo anterior](Evidence/AbilityExamples-2026-11-10/assessment.json) permanece histórico.

Ambiente de referência: Unity 6000.6.8f1, Windows x64 Mono cliente/servidor dedicado, PurrNet fixado em `ac449b34c66371911d438db56f8b1bd2a1ecd169` e PurrDiction 1.4.1 embutido com patch local do relógio. Sem troca de SDK. A implementação atual usa **protocolo 11**, conteúdo `ability-examples-28-v2`; estado de emissão/passagem, alvo e áreas mudou. Executáveis antigos precisam ser reconstruídos antes de conectar.

## 1. Pedido, decisões e limites

O usuário aceitou explorar os conceitos restantes, excluiu healing, allied beam e electric corridor e confirmou que Drain deve causar **somente dano no inimigo**, sem recuperar saúde ou mana para o conjurador. A restrição inicial a piercing foi retirada em mensagem posterior: **perfuração está permitida; a prioridade é simplificar o desenvolvimento**.

Decisão de implementação: **16 definições novas**, sendo habilidades e variações concretas que compartilham poucos mecanismos. Ao concluir, serão 28 opções no dropdown Abilities, além das seis definições técnicas de referência que já não aparecem nele. Manter o dropdown Modifiers separado, com None, Slow, Stun, Silence e DamageOverTime em todas as opções. Não criar UI de jogo nesta rodada.

As doze definições existentes continuam como referência de regressão. Os projéteis e raios atuais ainda têm regra de primeiro contato em caminhos específicos; atingir vários alvos em uma área é outra forma de entrega. Este plano acrescenta resolução perfurante compartilhada para as novas definições. Não reclassificar retrospectivamente a base como se todas as suas entregas já perfurassem. Alterar a política das doze existentes exigiria uma mudança explícita de conteúdo e regressão correspondente, sem duplicar o mecanismo.

Fora desta rodada: cura própria ou de aliados, restauração de mana por Drain, vínculo entre aliados, corredor elétrico, cadeias entre alvos, inventário/backend, PvP e combinações arbitrárias de trajetórias. Não acrescentar uma skill de cura sob o nome Drain. Congelamento como estado novo também não é necessário: os modificadores existentes continuam disponíveis.

Persistem as preferências anteriores: checks rápidos e testes curtos por incremento; manual jogável pelo usuário; builds completos, matrizes longas, carga e soak permanecem adiados. A aprovação deste plano não constitui autorização para iniciar essas execuções demoradas nem para publicar o projeto.

## 2. O que a base oferece e o que precisa mudar

Fontes examinadas: [definições](../Assets/Game/Runtime/Combat/AbilityDefinitions.cs), [entrada/fases](../Assets/Game/Runtime/Combat/AbilitySimulation.cs), [captura](../Assets/Game/Runtime/Combat/CombatInputCapture.cs), [mundo](../Assets/Game/Runtime/Combat/CombatWorld.cs), [projétil](../Assets/Game/Runtime/Combat/CombatProjectile.cs), [área](../Assets/Game/Runtime/Combat/CombatArea.cs), [consultas](../Assets/Game/Runtime/Combat/CombatQueries.cs), [efeitos](../Assets/Game/Runtime/Combat/CombatEffects.cs), [identidade de hit](../Assets/Game/Runtime/Combat/CombatHitSet.cs) e [motor](../Assets/Game/Runtime/CapsuleSimulation.cs). Leitura dirigida, não auditoria integral.

| Evidência atual | Necessidade da rodada | Decisão proporcional |
| --- | --- | --- |
| Definições imutáveis, chave comprometida no cast, seis famílias e cooldown por família | Mais conteúdo com regras explícitas | Estender as definições; preservar família, identidade e seleção. Não criar outro sistema de equipamento |
| Projectile.Step resolve primeiro contato e termina; queries já retornam candidatos ordenados | Perfuração, pellets e retorno sem repetir dano | Resolver contatos até o primeiro mundo; acrescentar ledger por projétil/passagem e identidade de emissão |
| RayAttack também usa o primeiro contato | Feixes novos atingirem vários inimigos | Reutilizar a mesma política de contatos para linhas; cobertura continua terminal |
| Cylinder tem altura finita, filtro contra a cápsula e oclusão | Giro, cone, anel e explosão | Reutilizar cilindro; acrescentar somente cone e faixa radial varrida onde forem necessários |
| Área tem agenda restaurável e hoje assume GroundBox em vários pontos | Armadilha, anel e campo sustentado da família Channel | Definição/entrega determinam geometria e cadência; remover a suposição de família única nos pontos afetados |
| Captura reconhece carga pela definição, mas várias transições de release e hold ainda dependem da família | Ray carregado e preparação de sustain | Despachar liberação/hold pelo modo de entrada e entrega; preservar o comportamento antigo |
| MaxHoldTicks = 120 e Channel encerra antes de pulsar na borda final | Campo sustentado por três segundos mais preparação/aviso | Limite específico da definição e ordem explícita do último pulso, sem aumentar o limite das skills atuais |
| Motor aplica deslocamento físico e external é usado para efeitos como knockback | Lunge e movimento derivado de animação | Delta de habilidade separado, aplicado pelo motor; não reutilizar knockback como lunge |
| CombatEffects já aplica dano não negativo | Drain sem recuperação | Usar o mesmo dano/modificador com alvo comprometido. Não criar uma API de cura |

Só introduzir modos explícitos para entregas, trajetória e contato que estes casos utilizam. Exemplos úteis: trajetória reta/guiada/retorno/balística e contato terminal/perfurante. Não criar editor de grafos, plugins de física, um framework de combinações ou uma coleção crescente de booleanos sem validação das combinações suportadas.

## 3. Lista fechada e parâmetros iniciais

Todos os valores são propostas de protótipo, a 60 ticks/s. Dano/custo referem-se ao cast, salvo indicação de pellet ou pulso. Não são balanceamento aprovado. As chaves são propostas, ainda ausentes do código. Conservar os seis AbilityId e o ID7 aposentado; reservar chaves explícitas novas no próximo intervalo livre de AbilityDefinitionId, sem depender da posição do dropdown. O intervalo 28–43 está livre na base examinada e deverá ser reconferido antes de editar o enum.

| ID do plano / chave proposta | Família | Regra inicial e valores |
| --- | --- | --- |
| N01 `piercing_bolt` | Bolt | Projétil reto de referência para o resolvedor novo. Dano 15, custo 5, cooldown 30, recuperação 6, velocidade 20/s, alcance 24, raio 0.15, vida 72. Um acerto por vítima no voo; mundo encerra |
| N02 `fan_shot` | Bolt | Três projéteis em −10°, 0°, +10° relativos à mira. Dano 8 por pellet, custo único 8, cooldown 45, recuperação 12, velocidade 20/s, alcance 12, raio 0.1, vida 36. Cada pellet pode acertar a mesma vítima uma vez: máximo nominal 24 por cast |
| N03 `homing_orb` | Bolt | Um alvo inimigo escolhido pelo servidor à frente da mira, no nascimento do voo. Dano 18, custo 8, cooldown 45, velocidade 12/s, alcance percorrido 18, raio 0.2, vida 90, giro até 90°/s. Sem troca automática de alvo |
| N04 `ricochet_bolt` | Bolt | Voo reto e até dois ricochetes no mundo. Dano 15, custo 8, cooldown 45, velocidade 20/s, alcance percorrido 24, raio 0.15, vida 72. Contato com inimigo não consome ricochete |
| N05 `returning_blade` | Bolt | Ida de até 8 unidades, depois retorno ao conjurador vivo. Velocidade 16/s, vida total 90, raio 0.2, dano 10 por passagem, custo 8, cooldown 60. Inimigos não interrompem ida/volta; um hit por vítima em cada passagem |
| N06 `grenade` | Bolt | Arremesso para ponto válido até 12 unidades. Voo nominal de 36 ticks, gravidade 20/s², raio físico 0.2; detona no primeiro mundo ou no fim do fusível. Dano 25, custo 15, cooldown 90, recuperação 12; explosão de raio 2 e altura total 2, sem dano direto do casco |
| N07 `charged_ray` | Ray | Segurar 12–60 ticks; soltar inicia preparação final de 6 ticks com origem/direção travadas. Dano 10–40, custo 15 e cooldown 90 na liberação, recuperação 18, alcance 20. Consulta presente no disparo, perfurante até o mundo; cancelar hold em 120 |
| N08 `weapon_spin` | Strike | Um giro, não sustentado: preparação 12, ativo 12, recuperação 18, cooldown 60, custo 0, dano 22. Cilindro de raio 2/altura 2 acompanha o ator; cada vítima recebe um hit no cast inteiro |
| N09 `cone_breath` | Channel | Sopro sustentado com alcance 6, abertura horizontal total de 70° e altura total 2. Dano 3/custo 2 por pulso a cada 12 ticks, duração 120, cooldown 45. Primeiro pulso em +12; pela convenção exclusiva de Channel, nove pulsos até +108 |
| N10 `proximity_trap` | GroundBox | Placement até 12, preparação 12; armar 30 ticks após criação, detectar a cada 6, expirar em 300 a partir da criação. Raio de gatilho 1, aviso de disparo 6, explosão de raio 2/altura 2; dano 25, custo 15, cooldown 180. Uma trap por caster, contando reserva |
| N11 `expanding_ring` | GroundBox | Placement até 8, preparação 12, aviso após criação 18. Depois expandir de raio 1 para 4 em 30 ticks, espessura total 0.5, altura 2. Dano 20, custo 12, cooldown 120; um hit por vítima na passagem da frente |
| N12 `sustained_blizzard` | Channel | Centro fixado no Press, placement até 12; preparação 12, aviso 30, atividade 180. Seis pulsos de dano 4/custo 3, intervalo 30; raio 2/altura 2, cooldown 240 no Press. Exige hold até cada pulso; limite de segurança específico de 240 ticks |
| N13 `drain` | Channel | Fixar um inimigo pelo contato da linha inicial; dano somente nele. Alcance 12, dano 4/custo 2 por pulso a cada 12, duração 120, cooldown 45: nove pulsos, nominal 36. Nenhuma saúde ou mana retornada ao caster |
| N14 `arc_slash` | Strike | Trajetória de lâmina definida em dados: arco horizontal de −70° a +70°, alcance 1.8 e espessura inicial de consulta 0.15. Dano 20, custo 0, preparação 8, ativo 8, recuperação 14, cooldown 36; um hit por vítima no cast |
| N15 `lunge_thrust` | Strike | Estocada com avanço de 1.2 unidades durante 12 ticks de preparação. Dano 20, custo 0, ativo 6, recuperação 18, cooldown 60; box/offset da Thrust existente. Direção fixa, deslocamento pelo motor e sujeito a colisão |
| N16 `limited_turn_beam` | Channel | Variante do feixe: alcance 12, raio 0.15, dano 3/custo 1 a cada 6 ticks, duração 120, cooldown 45. Direção gira até 90°/s e perfura inimigos até o mundo; 19 pulsos pela convenção existente |

Recuperação das variações de projétil sem valor próprio: 6 ticks. Velocidade durante carga, melee e canalização: 50%, como referência atual. Preparação final de Ray imobiliza; lunge bloqueia movimento WASD durante seu deslocamento, mantendo gravidade e colisão. Entradas novas também respeitam morte, stun, salto/dash, silence para spells, equipamento, recursos e cooldown. Nenhuma definição concede invulnerabilidade.

## 4. Contratos que evitam complexidade desnecessária

### 4.1 Perfuração, alvos e identidade de dano

- Regra padrão das novas linhas/projéteis ofensivos: inimigos são atravessáveis; a primeira geometria sólida do mundo limita o segmento. Mundo vence em contatos coincidentes, preservando a ordenação atual. Overlaps de área usam oclusão por vítima.
- O resolvedor aproveita os contatos ordenados da consulta; não refaz um raycast para cada inimigo quando o mesmo segmento já fornece os candidatos. Ledger de vítimas por valor, com a vida do alvo, evita acerto duplicado em ticks consecutivos e replay. A trajetória continua sendo avançada uma vez por tick.
- Um projétil reto/guiado/ricocheteante acerta cada vítima uma vez no voo inteiro. Boomerang tem passagem 0 e 1: limpar o ledger ao mudar para retorno e distinguir a passagem no hit. Não resetar vida, distância ou identidade de ativação nessa transição.
- Fan tem três emissões independentes, com índices 0–2 e distribuição fixa, sem RNG. Uma vítima pode receber três hits distintos. Não codificar índice de pellet dentro de pulse: acrescentar campos explícitos de emissão/passagem em estado, hit, deduplicação e trace, com defaults que preservem a base.
- Chave observável: fonte/vida, ativação, definição, emissão, passagem/pulso e alvo/vida. Campos que mudam a interpretação de rede exigem atualização explícita de protocolo, packing, identidade de configuração, probes e recibos. Não atribuir agora uma versão já executada a esse schema futuro.
- Dano e modificador pertencem ao cast/emissão comprometido. Dano de pellets pode somar; a reaplicação do mesmo modificador continua seguindo a regra existente de renovação, sem multiplicar a magnitude ou agendas de DoT.
- Não ampliar automaticamente o limite atual de 16 vítimas por ledger/overlap. Ao atingir limites de consulta/hit, encerrar a emissão afetada com falha observável, sem nova tentativa com outra identidade ou aplicação parcial silenciosa. Preservar a política de batch do mundo; revisar como ledger, término e overflow interagem antes de acrescentar novas entregas.
- CanTarget e a política sem contatos PvP continuam válidas. Drain é o caso de alvo único comprometido, não uma corrente que muda de vítima.

Benefício: um resolvedor de contatos atende tiro perfurante, fan, homing, ricochete, retorno e novas linhas. Custo: ledger previsto e identidade de emissão, já necessários para as variações aceitas. Alternativa rejeitada: tratar cada projétil como um caso separado de perfuração ou inventar exceções de parada/rearme na colisão com inimigos.

### 4.2 Trajetórias de projétil

| Trajetória | Decisão de estado e término | Casos obrigatórios |
| --- | --- | --- |
| Reta / fan | Definição, direção, emissão, vida, distância e vítimas no estado previsto. Reservar todos os três pellets antes de aceitar custo/spawn; nenhum leque parcial | Mesmo inimigo em três pellets; replay com três spawns; reserva insuficiente por ator/global; parede antes de vítimas |
| Homing | Escolher inimigo elegível e visível até 12 unidades, em cone frontal de 30° totais; menor ângulo, depois distância e ActorKey como desempate estável. Guardar ActorKey, decidir no passe do mundo com poses atuais. Sem alvo válido, disparar reto; se ele morrer, mudar de vida ou sair de elegibilidade, continuar na última direção. Sem reacquisição | Empate estável, perda do alvo, respawn, teto de giro, mundo bloqueando, hit uma vez apesar de contornar a vítima |
| Ricochete | Refletir a direção pela normal do mundo. No máximo dois ricochetes na vida e três segmentos no mesmo tick; consumir só a distância restante daquele tick. Separação mínima no contato deve contar no percurso e não atravessar superfícies | Canto/duas faces, impacto quase tangente, contato repetido sem avanço, contato ator+mundo coincidente, vida/distância sem renovação |
| Retorno | Voltar ao atingir 8 unidades ou encontrar mundo. Retorno mira o centro atual do caster; recolher a 0.5 unidade, encerrar em novo mundo, morte/vida diferente/desaparecimento da fonte ou expiração. A mudança de passagem ocorre uma vez; não inverter ao atingir inimigo | Mesma vítima uma vez na ida e outra na volta; movimento do caster, parede na volta, transição em replay e cancelamento da fonte |
| Balística | Calcular velocidade inicial no servidor para atingir o ponto aceito em 36 ticks, com gravidade fixa. Avançar com sweep esférico por tick; atores não detonam o casco. Uma explosão na primeira parede/chão ou fim do fusível; sem ricochete nesta definição | Piso/rampa/parede fina, fusível no mesmo tick do impacto, explosão única, colisão antes do ponto planejado, replay sem dupla detonação |

Granada usa inicialmente a validação atual de placement, incluindo alcance/superfície e visibilidade inicial; lançar por cima de cobertura para um ponto oculto fica fora deste protótipo. A explosão é centrada na posição do projétil no impacto, com altura ±1; é uma consulta radial atual. Não adicionar um hit direto além dela. A marca visual no chão não autoriza atingir outro piso.

Não combinar homing, ricochete, balística e retorno na mesma definição nesta rodada. Os limites atuais de 8 projéteis por ator/256 globais continuam; fan reserva três slots, não um. Reserva de casts pendentes/carregados e contagem de spawn precisam usar número real de emissões e tipo de entrega, não apenas AbilityId.

### 4.3 Geometria de área e trajetória de arma

- Giro usa o cilindro inteiro durante a janela ativa e um ledger de cast. Mostrar o raio inteiro como perigoso; o protótipo não promete que a posição do osso giratório determina o hit.
- Cone usa broad phase limitada e teste de interseção entre setor horizontal e a projeção da cápsula, com altura finita/calotas e visibilidade por vítima. Definir 70° como abertura total; incluir a largura da hurtbox na borda. Um cone visual não pode continuar consultando apenas uma linha grossa.
- Anel consulta a faixa percorrida entre o raio anterior e o atual, incluindo a espessura e a hurtbox, não um disco preenchido crescente. A vítima que permanece no centro pode ficar segura; o ledger permanece até terminar a onda, mesmo se ela sair e voltar.
- Arc slash usa trajetória declarada em dados relativos ao ator. Em cada tick, resolver cápsulas/segmentos ao longo do arco com subdivisão limitada por espessura e deslocamento máximo. Teto inicial de oito subdivisões por tick; uma definição que exige mais deve falhar validação, não criar lacunas de hit. Contabilizar cada consulta no orçamento.
- Guardar ou reconstruir explicitamente o ponto anterior da arma, âncora do ator, progresso e direção comprometida. Continuar movimento, parede, cancelamento e replay com o mesmo ledger por ativação. Nunca usar OnTriggerEnter ou a pose interpolada do cliente para causar dano.

Alternativa mais barata já entregue: box frontal. Arc slash só recebe o nome de trajetória real após seus testes de percurso e leitura visual; uma animação lateral sozinha não cumpre essa entrega. Os novos tipos de ShapeKind, se necessários, devem ser acrescentados ao enum e ao diagnóstico sem alterar números existentes.

### 4.4 Armadilha, sustain e Drain

**Armadilha:** estados reservado/preparando, armando, armado, disparado e expirado. Primeiro exame de gatilho no tick de armar, depois a cada seis ticks. Um inimigo já dentro no armamento também dispara. A detecção exige elegibilidade e visibilidade; o alvo do gatilho não congela a lista de vítimas da explosão. Aos seis ticks de aviso, consultar quem está presente. Troca de habilidade preserva a trap; morte, nova vida ou desaparecimento da fonte encerram. Não criar polling de trigger por frame.

**Blizzard sustentada:** sem aura móvel e sem alvo rastreado. Para Press no tick T: preparação até T+12, aviso até T+42, pulsos em **T+72, T+102, T+132, T+162, T+192 e T+222**. Canalização permanece válida no tick do último pulso e termina depois dele; usar comparação/ordem que não cancele em T+222 antes do passe da área. Release/cancelamento naquele tick suprime o pulso, como qualquer interrupção anterior à resolução.

O campo é a única autoridade de sua cadência; AbilitySimulation não emite um Ray paralelo nem cobra mana duas vezes. Cada pulso exige hold válido, mesma fonte/vida/ativação, fase sustentada e mana para custo 3. Falta de recursos termina o cast/campo sem pulso. Release, foco perdido conforme o tratamento atual, timeout de amostra, troca, morte, salto/dash, stun ou silence interrompem. Definições atuais conservam hold máximo 120; somente esta ganha teto 240. Não cobrar custo de pulso durante aviso nem reembolsar pulsos passados.

Área sustentada ocupa um slot até acabar; reservar no windup. Ao desfazer a reserva, preservar rollback e não liberar slot duas vezes. Uma sustentada por cast; trap e blizzard autônoma mantêm seus próprios limites e continuam contando nos quatro slots por ator/128 globais. Não adicionar um limite global maior para fazê-las caber.

**Drain:** a consulta inicial escolhe o primeiro inimigo elegível da linha antes da primeira parede. Guardar ActorKey no estado; o cliente continua enviando intenção de mira, não uma vítima autoritativa. Depois de ligado, cada pulso confere mesmo alvo/vida, alcance e oclusão do mundo. Morte, respawn, perda de alcance/visibilidade ou cancelamento encerram o vínculo, sem pular para outro inimigo. Só um novo Press liga novamente. O caster anda a 50%; mover a mira não troca o alvo. Intervenientes não recebem dano do vínculo e mundo bloqueia. Reutilizar dano e modificadores atuais, sem crédito de HP/mana e sem dano negativo.

### 4.5 Ray carregado, mira lenta e movimento do personagem

Ray carregado usa potência escolhida na liberação aceita, origem/direção fixadas naquele momento, seis ticks de aviso final e consulta presente no disparo. Não usar histórico do início da carga nem somar rewind à preparação anunciada. Custo/cooldown começam na liberação; antes do mínimo, cancelar sem tiro; após o máximo de potência, manter até soltar ou atingir o limite de hold. Modificador continua comprometido no Press. Testar Press/Release no mesmo tick, release repetido/expirado, cancelamento, origem travada, cobertura e vítimas atuais no disparo.

O feixe de giro limitado guarda direção autoritativa e aplica teto angular por tick. CombatWorld deve consumir essa direção; não recalculá-la livremente a partir do ponto cru de mira e assim contornar o limite. Sua apresentação usa a mesma direção e para no primeiro mundo.

Lunge usa curva horizontal de deslocamento por tick, não teleporte. Acrescentar um delta de habilidade separado ao contrato entre simulação de combate e motor; aplicar por CharacterController.Move com gravidade, contato, rampas e paredes. Não sobrescrever external de knockback nem mover o Transform em LateUpdate. Salto/dash concorrentes continuam obedecendo à ordem/cancelamento do motor, sem somar dois avanços completos.

Root motion entra como **suporte de autoria para esse mesmo lunge**, não como outra skill ou relógio: quando houver clip, ferramenta Editor extrai/amostra uma curva horizontal imutável, validada e incluída na identidade de conteúdo; servidor e cliente simulam a curva, e o Animator a apresenta. Não usar Animator.deltaPosition do frame para definir posição de rede. Começar com curva provisória; sem clip real não declarar integração visual final aprovada. Movimento vertical continua com o motor; saltos/voos derivados de animação exigiriam outro incremento.

## 5. Ordem de implementação e retomada

O trabalho começou por Q1; os mecanismos foram integrados no mesmo laboratório. As etapas abaixo têm evidência na seção 7 e no recibo. Esses resultados não equivalem à qualificação ampla de Q9.

- [x] **Q0 — Escopo e plano:** registrar exclusões, piercing permitido, Drain sem recuperação, lista/contratos e validação. Entrega documental atual.
- [x] **Q1 — Referência e compatibilidade:** conferir diff existente e estado dos dois Editors; parar Play em ambos antes de editar C#. Registrar checks curtos de referência, IDs livres e recibo. Planejar novo schema/protocolo e incluir configuração de contato/trajetória/tempo no hash; preservar GUIDs, campos persistidos, assemblies e SDK fixado.
- [x] **Q2 — Contatos perfurantes e emissões:** ledger previsto, identidade de emissão/passagem, bloqueio pelo mundo e reserva atômica. Implementar N01 e N02; adaptar state/hit/trace/packing/probes. Provar contagem por vítima e pellet antes de acrescentar trajetórias.
- [x] **Q3 — Geometrias reutilizáveis:** implementar N08, N09 e N11. Acrescentar cone/faixa radial ao caminho de consultas/diagnóstico. Verificar borda, altura, cobertura, giro e anel com interior seguro.
- [x] **Q4 — Trajetórias limitadas:** N03, N04, N05 e N06, uma por vez. Reutilizar contato/ledger de Q2 e explosão radial; cada uma termina com caso de parede, expiração, replay e fonte/vida.
- [x] **Q5 — Canalizações e liberação:** N07 e N16. Despacho de carga por entrega, consulta presente e mira angular limitada. Verificar que nenhum branch antigo ignora preparação/direção comprometida.
- [x] **Q6 — Estados persistentes e alvo:** N10, N12 e N13. Resolver reserva/lifecycle, agenda única, último pulso e alvo comprometido. Verificar release durante windup/aviso, custos e remoção imediata por cancelamento válido.
- [x] **Q7 — Arma e motor:** N14 e N15. Primeiro trajetória procedural com consultas limitadas, depois delta de lunge no motor. Acrescentar autoria de curva derivada de clip quando o asset estiver disponível; distinguir mecânica provisória de animação final.
- [x] **Q8 — Handoff manual:** conferir as 28 opções e os cinco modificadores nos dois dropdowns, sinais de preparação/contato/fim, leitura da câmera e posse em host/clone. Registrar testes curtos e limitações, deixar ambos parados e entregar ao usuário para jogar.
- [ ] **Q9 — Qualificação ampla adiada:** depois da revisão manual, retomar builds compatíveis, release comum, matrizes independentes/impairment e carga/soak quando solicitado, mantendo os critérios de RAM e identidade. Não executar agora.

**Retomada atual:** código de Q1–Q7 implementado e handoff de Q8 preparado; próxima ação é o usuário jogar e relatar comportamento/leitura visual. Q9 permanece adiada. Clips e VFX finais continuam pendentes; a ferramenta de root motion aceita somente curvas explícitas de Transform de clips genéricos.

## 6. Verificações e critérios de aceite

Seguir [BuildAndValidation](BuildAndValidation.md), [mapa de invariantes](Investigation/Invariants.md), [CodeWritingStudy](Investigation/CodeWritingStudy.md) e [CONTRIBUTING](../CONTRIBUTING.md). Usar a raiz atual; o clone compartilha Assets/ProjectSettings e precisa permanecer fora de Play durante edição/compilação. Manipular cena/prefabs/assets pela API do Editor; manter referências e `.meta`. Nenhuma edição manual de SDK ou PackageCache é prevista.

| Camada | Verificação exigida ao implementar | O que ela não prova |
| --- | --- | --- |
| Definições e protocolo | IDs estáveis, validação por modo, hash distinto para regras distintas, defaults compatíveis; rejeitar valores inválidos e peers incompatíveis | Não prova interação renderizada nem comportamento sob rede |
| Mecânica por incremento | Casos observáveis das seções 4: contagem de hits, parede, custo, prazo, vida, cancelamento, limites e estado restaurado. Estender gates mantidos com JUnit e positivos/negativos pertinentes | Número de assertions não substitui cobertura da falha |
| Seleção/modificadores | Testar as 80 combinações novas no caminho de seleção/compromisso e regressão das anteriores; ao final, 28 × 5 opções de conteúdo. Conferir efeitos em hits simples, pellets, pulsos e ida/volta, sem inventar stacking novo | Aceitar seleção não prova que todos os contatos aplicaram efeito correto |
| Multiplayer curto | Original como host e clone como cliente, mesma identidade, peões distintos. Exercitar pelo menos uma emissão múltipla, perfuração atrás de inimigo/antes de parede, transição de retorno, sustain/cancelamento e lunge, com recibos do servidor e conferência do cliente | Conexão limpa sozinha não qualifica gameplay; dois Editors no mesmo PC não são dois PCs |
| Apresentação e UI | Abilities/Modifiers separados; menus não vazam ataque/movimento; replay não repete feedback; contorno coincide com cone/anel/arma e feixe termina no mundo | Assets provisórios não aprovam clips/VFX finais |
| Integridade documental e fonte | Links, diff, metadados, fonte/configuração e resultados identificados; manter evidências antigas em seu contexto | Não é execução de runtime |

Durante a implementação, executar apenas as suites rápidas afetadas e os cenários curtos relevantes. Ao fechar os lotes, rodar a regressão rápida integrada. Não repetir todas as suites por alterações de texto nem criar testes que espelhem constantes/expressões sem verificar uma falha observável.

As novas identidades de emissão, modos de geometria/movimento e persistência precisam de verificação multiplayer curta; não adiar toda validação de rede para Q9. Inversamente, um probe curto não autoriza escrever que a matriz de impairment foi executada. O gate `Invoke-ControllerVerification.ps1 -Full` em checkout independente curto e fechado no Editor, builds compatíveis, inspeção de assemblies, matriz/soak e segundo PC continuam com seu escopo próprio e adiamento atual.

Não elevar 1.024 unidades de query, 2.048 hits por passe, 16 vítimas, 8 projéteis por ator, 256 projéteis globais, 4 áreas por ator ou 128 áreas globais para esconder overflow. Estimar emissões × ticks/pulsos × candidatos/visibilidade/subdivisões e depois medir o cenário executado, incluindo replay e custo de apresentação. Nenhum número de capacidade foi medido por este plano.

Aceite para handoff: lote selecionável, regras e falhas previstas exercitadas, Console sem erros novos na janela observada, configurações coincidentes e recibo dos testes curtos; revisão manual explicitamente pendente. Aceite de qualificação completa é posterior e não pode ser substituído por esse handoff.

## 7. Implementação e evidência da continuação autorizada

O plano inicial foi documental, com Q0 concluída, 103 links locais e 149 assets/GUIDs conferidos. Após o pedido «ok go», foram implementados os 16 itens N01–N16, com IDs explícitos 28–43; IDs anteriores foram preservados. A cena mantém `AbilityExamples.asset` e os dois dropdowns. Não houve alteração de SDK, aumento dos limites de capacidade nem UI de jogo.

| Etapa | Implementação | Evidência curta e limite |
| --- | --- | --- |
| Q1 | Snapshot/hash ampliados; protocolo 11 e conteúdo `ability-examples-28-v2` | Compilação dos dois Editors; identidades iguais e donos 001/002 distintos. Sem rebuild de executáveis |
| Q2 | Contato ordenado até mundo; ledger por valor; emissão/passagem no hit/trace; reserva de três pellets | Fan: 24 de dano; perfuração: 15 em dois inimigos antes da parede e zero atrás. Checks de deduplicação/modificador/primeiro contato antigo |
| Q3 | Cilindro do giro, setor finito do cone e faixa anular varrida com ledger próprio | Giro 22; cone 9 em três pulsos; centro do anel seguro e alvo na faixa testados. Borda/piso/oclusão nos checks físicos |
| Q4 | Homing sem reacquisição, dois ricochetes, retorno por passagem e granada balística | Homing 18; ricochete observado duas vezes com percurso limitado; retorno 20; granada 25 sem dano direto adicional |
| Q5 | Ray com carga/liberação e consulta presente; direção do feixe limitada por tick | Ray carregado 40 por entrada real; mínimo de carga/preparação e teto de 1.5°/tick nos checks; feixe exercitado em rede |
| Q6 | Trap armada/disparada, campo sustentado e Drain com ActorKey comprometido | Trap 25; sustentada seis pulsos/24 e cancelamento após um/4; Drain 12 em três pulsos. Sem retorno de HP/mana |
| Q7 | Arco procedural com consultas limitadas e lunge de 1.2 pelo CharacterController; perfil imutável de curva | Arco 20 e lunge 20 em cliente independente; colisão/avanço nos checks. Sem clip real para aprovar integração final |
| Q8 | 28 opções e cinco modificadores; apresentação provisória; recibo de rede e handoff | Checks rápidos e execuções curtas registrados separadamente. Revisão manual ainda pertence ao usuário |

Regressão rápida integrada: **2.037 checks aprovados**, incluindo 223 de exemplos e 44 da nova suite `ability-next`. A seleção/compromisso cobre 28 × 5 combinações; isso não é uma matriz completa de efeitos em rede. `ControllerBuild` e o fluxo mantido exigem ambas as suites de habilidades nas execuções futuras.

Fontes de continuidade: [definições](../Assets/Game/Runtime/Combat/AbilityDefinitions.cs), [entregas do mundo](../Assets/Game/Runtime/Combat/CombatWorld.Deliveries.cs), [projéteis](../Assets/Game/Runtime/Combat/CombatProjectile.cs), [áreas](../Assets/Game/Runtime/Combat/CombatArea.cs), [checks novos](../Assets/Game/Editor/AbilityNextChecks.cs), [autoria de movimento](../Assets/Game/Editor/AbilityMotionAuthoring.cs) e [recibo com condições](Evidence/AbilityNext-2026-11-10/README.md).

Limites: trajetórias/áreas usam estado previsto, não Animator/trigger por frame. A curva provisória do lunge é linear; `AbilityMotionAuthoring.Bake` suporta clips genéricos com curvas horizontais explícitas do root e rejeita trajetórias laterais/não monotônicas. Humanoid deltaPosition e clips/VFX finais não foram integrados. Não há combinação arbitrária de homing/ricochete/retorno/balística.

Para testar manualmente: iniciar Play no original; opcionalmente iniciar depois o clone. Escolher Abilities e Modifiers, mirar no chão e usar LMB. Segurar/soltar para Charged ray; segurar para cone, Drain, feixes e Sustained blizzard. O anel começa com centro seguro; colocar a faixa no inimigo. Trap exige inimigo próximo após armar. Encerrar clone antes do original e parar ambos antes de editar C#. Builds, impairment, carga, soak, segundo PC e revisão final de animações permanecem pendentes.
