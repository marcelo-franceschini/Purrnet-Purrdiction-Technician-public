# Abilities: plano de implementação e exemplos reais

Atualização de código, ainda sem testes: [correções de 2026-11-10](AbilityCorrections-2026-11-10.md) substituem as versões de arma, removem Drain e a duplicata Arc slash, mudam cone/Blizzard e acrescentam Bind. Catálogo atual: 26 opções, seis modificadores, protocolo 12. Resultados e contagens abaixo pertencem à execução anterior.

Revisão: 2026-11-10. Base inicial: V0.2.0.7, checkout `847fb7aa9de92c23bd3cff465222384e617ea28f`. **As doze habilidades desta primeira rodada e as 16 da continuação estão implementadas: 28 opções, apresentação provisória e dropdowns separados Abilities/Modifiers.** O usuário fará a revisão manual; builds novos, matriz longa de rede/capacidade e soak permanecem adiados. Os números são parâmetros de protótipo, não balanceamento qualificado. Protocolo atual: **11**, conteúdo `ability-examples-28-v2`; não conectar executáveis antigos.

**Continuação implementada:** o [plano e resultado da rodada seguinte](abilities-next-implementation-plan.md) registra N01–N16, contratos, checklist e evidência atual. Inclui piercing, homing, ricochete, retorno, granada, Ray carregado, giro, cone, trap, anel, nevasca sustentada, Drain, arco, lunge e feixe de giro limitado. Exclui healing/allied beam/electric corridor; Drain causa apenas dano no inimigo. A [evidência nova](Evidence/AbilityNext-2026-11-10/README.md) separa os resultados atuais dos recibos da primeira rodada preservados abaixo.

## 0. Plano de retomada: começar por aqui

### 0.1 Pedido e decisão de escopo

O primeiro pedido desta rodada foi escolher habilidades e variações naturais para animação e efeitos e registrar os passos antes de programar. Depois do plano, o usuário autorizou implementar, pediu apenas dois dropdowns separados — Abilities e Modifiers —, adiou os testes muito longos e reservou para si o teste jogável. Este documento registra o plano e o estado da implementação; a seção 0.9 orienta a retomada.

Decisão: produzir **12 definições selecionáveis, agrupadas nas seis famílias atuais**. Usar volumes simples, preparação e recuperação explícitas, projéteis retos, uma forma radial compartilhada e uma única área persistente por conjurador. Carga corpo a corpo entra como extensão pequena e explícita. Ray carregado fica para depois: nesta rodada, sua intenção visual será atendida por um disparo com preparação fixa, sem misturar carga variável e histórico de rede.

Os nomes entre crases na tabela são chaves propostas de conteúdo, ainda inexistentes no código. Não são novos valores de `AbilityId`. As seis famílias e seus números de rede permanecem identificáveis, inclusive `Charge` como família histórica do projétil carregado.

### 0.2 Lista fechada para implementar

| # | Habilidade / chave proposta | Família | Regra escolhida e apresentação natural | Trabalho necessário |
| --- | --- | --- | --- | --- |
| 1 | Corte frontal / `slash` | `Strike` | Apertar; box frontal largo durante uma janela curta; uma vítima recebe um acerto por ativação. Corte curto à frente, sem prometer arco completo da lâmina | Base atual + definição de conteúdo e apresentação |
| 2 | Estocada / `thrust` | `Strike` | Apertar; box estreito e profundo, direção fixa; animação de avanço da arma, personagem sem lunge | Extents e offset frontal por definição; não usar colisão do osso |
| 3 | Pancada de martelo / `hammer_impact` | `Strike` | Apertar; preparação longa, impacto radial único perto e à frente, recuperação longa. Martelo desce e produz uma onda curta que nasce inteira no impacto | Entrega radial de uma consulta; não somar um segundo hit de arma |
| 4 | Corte carregado / `charged_slash` | `Strike` | Segurar e soltar; carga aumenta só dano; após soltar, curta preparação e o mesmo box frontal do corte | Hold/release por definição e entrega melee; continua sendo ataque físico |
| 5 | Dardo arcano / `arcane_bolt` | `Bolt` | Apertar; projétil reto pequeno, primeiro contato terminal; dardo luminoso ou fragmento de gelo sem queda | Base atual + apresentação |
| 6 | Orbe pesado / `heavy_orb` | `Bolt` | Apertar; projétil mais lento e um pouco maior, dano maior; esfera compacta e rastro curto | Ajuste de valores consumidos pela família, com vida coerente com alcance |
| 7 | Esfera carregada / `charged_orb` | `Charge` | Segurar e soltar; projétil atual, dano de 10 a 40, knockback na carga completa. Energia concentrada comunica melhor o voo reto que uma flecha com expectativa de balística | Preservar a regra atual e apresentar carga/liberação |
| 8 | Disparo preciso / `precision_ray` | `Ray` | Apertar; linha fina instantânea, primeiro contato, dano moderado; flash e traço muito breve | Base atual, incluindo histórico limitado |
| 9 | Descarga anunciada / `telegraphed_ray` | `Ray` | Apertar; preparação fixa com origem e direção travadas, depois uma linha fina instantânea. Pose de concentração, linha de aviso e flash final | Windup funcional; consulta do mundo no tick do disparo, sem rewind |
| 10 | Feixe sustentado / `sustained_beam` | `Channel` | Segurar; mira acompanha o jogador, dano por pulsos, termina no primeiro bloqueio; loop de canalização e feixe contínuo apenas visual | Base atual; manter giro livre nesta rodada |
| 11 | Erupção circular / `ground_eruption` | `GroundBox` | Apertar; marca fixa no chão, espera e explode uma vez; runa circular e coluna curta de fogo | Forma radial real, com altura limitada |
| 12 | Nevasca autônoma / `blizzard` | `GroundBox` | Apertar; marca fixa, espera, campo ativo por 3 s com seis pulsos; conjurador fica livre depois de criar o campo | Agenda restaurável, identidade de pulso, vida da fonte e limite por conjurador |

Todas as doze entram no seletor ao concluir a rodada. As seis entradas históricas de `RawAbilities.asset` continuam como referência de regressão; a erupção circular e a nevasca são definições novas, não uma troca silenciosa da geometria do GroundBox de referência. Nenhum desses efeitos habilita PvP.

### 0.3 Números iniciais e regras já decididas

Todos os tempos abaixo estão em ticks a 60 ticks/s. Dimensões são unidades do mundo. O objetivo é permitir implementação sem outra rodada de escolhas básicas; alterar um número durante o protótipo exige registrar o motivo e repetir a verificação afetada.

| Definição | Valores iniciais além das regras da tabela anterior |
| --- | --- |
| `slash` | Preservar Strike: dano 20, custo 0, preparação/ativo/recuperação 6/6/12, cooldown 30; `halfExtents = (0.9, 0.8, 1.2)`, offset frontal 1.2, altura do centro 1 |
| `thrust` | Dano 18, custo 0, fases 8/4/14, cooldown 30; `halfExtents = (0.35, 0.8, 1.6)`, offset frontal 1.6, altura do centro 1 |
| `hammer_impact` | Dano 35, custo 0, preparação 24, impacto único, recuperação 24, cooldown 72; centro no atacante + direção × 1.2 no tick do impacto, raio 1.25, altura total 2; sem knockback |
| `charged_slash` | Dano de 10 a 40, custo 0; mínimo de carga 12, potência máxima em 60, cancelar hold em 120; depois da liberação válida: fases 6/6/24, cooldown 60 contado da liberação; box e offset de `slash`, sem knockback |
| `arcane_bolt` | Preservar Bolt: dano 15, custo 5, cooldown 18, recuperação 6, alcance 24, velocidade 20/s, raio 0.15, vida 72 |
| `heavy_orb` | Dano 25, custo 10, cooldown 45, recuperação 12, alcance 18, velocidade 10/s, raio 0.25, vida 108; sem explosão |
| `charged_orb` | Preservar Charge: dano 10–40, custo 10 e cooldown 45 na liberação, recuperação 6; carga 12–60 e cancelamento em 120; geometria e voo de Bolt |
| `precision_ray` | Preservar Ray: dano 15, custo 8, cooldown 30, recuperação 6, alcance 20; linha fina, rewind total limitado a 0.15 s |
| `telegraphed_ray` | Dano 35, custo 15 e cooldown 90 no Press aceito; preparação 24, recuperação 18, alcance 20; não ajustar mira durante a preparação, sem rewind |
| `sustained_beam` | Preservar Channel: dano 3 e custo 1 por pulso, intervalo 6, duração máxima 120, cooldown 30, alcance 12, raio 0.15; 19 pulsos na sustentação completa pela ordem atual das transições |
| `ground_eruption` | Dano 25, custo 15, cooldown 120, alcance de placement 12; preparação 12, aviso após criação por 30, explosão única; raio 2, altura total 2 |
| `blizzard` | Dano 4 por pulso, custo único 20, cooldown 240, placement até 12; preparação 12, aviso após criação por 30, depois 180 ativos; raio 2, altura total 2; pulsos em +30/+60/+90/+120/+150/+180 da ativação, total nominal 24 |

Decisões comuns para evitar ambiguidades durante o código:

- **Geometria radial:** disco horizontal com altura finita, não esfera. Broad phase por volume já suportado e filtro geométrico explícito contra a hurtbox, incluindo seu raio; verificar sobreposição na borda e na altura. Não testar somente a distância ao pivot nem fazer uma esfera alta atingir outro piso. A consulta e o desenho de diagnóstico devem representar a mesma regra; detalhes na seção 0.6.
- **Mira e movimento:** slash, thrust e martelo fixam direção horizontal no Press e seguem a posição do motor; velocidade a 50% durante preparação/janela ofensiva. Corte carregado permite escolher direção na liberação, fixa-a para a preparação final e o golpe, com velocidade a 50% desde a carga. Descarga anunciada imobiliza durante a preparação para preservar origem/direção do aviso. Outras famílias mantêm as restrições atuais.
- **Cancelamento:** morte, stun, salto e dash cancelam preparação, carga, canalização e janela melee aplicáveis antes de gerar novo dano. Silence cancela spells nessas fases, mas não os ataques da família `Strike`. Trocar equipamento cancela holds e remove ação em buffer conforme a base; não apaga recuperação ou cooldown. Sem reembolso de custo já pago.
- **Carga:** liberação abaixo de 12 ticks cancela sem ataque; potência fica limitada em 60; não disparar automaticamente. Aos 120, cancelar. Modificador e definição ficam comprometidos no Press, direção do corte na liberação. O tap curto, release duplicado e limite exato serão casos obrigatórios.
- **Áreas:** placement validado no Press e novamente ao terminar a preparação, preservando a base. Centro fica fixo. Aviso começa quando a área é criada; nevasca só causa dano depois dos 30 ticks de aviso e mais 30 até o primeiro pulso. A emissão não exige hold ou linha contínua com o caster depois de criada. Trocar equipamento não encerra a área; morte, mudança de vida/respawn ou desaparecimento da fonte encerram as novas áreas. Conferir a chave completa da fonte antes de cada detonação/pulso.
- **Capacidade:** no máximo uma nevasca por conjurador, contando preparação reservada, aviso e campo ativo. Outra tentativa é rejeitada sem substituir a existente. Continua contando nos limites globais e por ator de áreas. Erupções seguem os limites existentes. O sexto pulso da nevasca ocorre antes de expirar no tick +180; nunca há pulso imediato ao entrar ou retornar ao campo.
- **Modificadores — atualização solicitada pelo usuário:** disponibilizar `None`, `Slow`, `Stun`, `Silence` e `DamageOverTime` em todas as doze habilidades, por enquanto. O dropdown Modifiers mostra sempre as cinco opções; trocar habilidade preserva a seleção. O servidor continua recusando IDs desconhecidos e compromete o modificador no Press. Preservar as regras atuais de duração, renovação e aplicação por contato/pulso, incluindo Channel e Blizzard; não introduzir outra cadência ou conversão. Esta decisão substitui a restrição inicial a None/Slow. O catálogo de referência mantém suas 30 combinações.

### 0.4 Etapas de implementação e ponto de retomada

As marcações P1–P7 registram implementação e verificações focadas; a qualificação completa continua em P9. A revisão jogável das doze fica para o usuário em P8.

- [x] **P0 — Fechar o plano:** lista de 12, decisões de comportamento, limitações e evidência local neste documento.
- [x] **P1 — Referência registrada:** HEAD/diff e contexto conferidos; antes das mudanças, CombatChecks 101, TrainingChecks 41 e ModifierChecks 304 passaram. Alterações documentais preexistentes foram preservadas.
- [x] **P2 — Definições e seleção:** `AbilityDefinitions`, `AbilityExamples.asset`, identidade do candidato, estado/comandos com chave de conteúdo e dois dropdowns. Validação de família/definição, modificador e cooldown compartilhado exercitada nos checks focados.
- [x] **P3 — Variações de baixo custo:** sete definições próximas da base implementadas; offset por definição, voo congelado por chave e visualização provisória. Regressão antiga preservada; revisão de sensação/alcance fica em P8.
- [x] **P4 — Impacto radial:** martelo e erupção compartilham cilindro finito. Broad phase em box, filtro contra cápsula vertical com calotas arredondadas e oclusão; checks de borda, cantos invisíveis, altura, piso e cobertura.
- [x] **P5 — Persistência limitada:** agenda restaurável, guarda por tick, seis pulsos, chave de pulso em hits/traces, fonte/vida e slot por conjurador. Um cast de nevasca no host aplicou 24 de dano. Entrada/saída em movimento e efeitos sobre várias fontes continuam na revisão jogável/qualificação ampliada.
- [x] **P6 — Carga melee:** hold/release por definição, preparação final e entrega física. Checks de tap, release repetido, replay, silêncio, salto e expiração de hold; teste curto no host aplicou 40 de dano com uma ativação.
- [x] **P7 — Linha anunciada:** origem/direção congeladas, movimento bloqueado durante preparação e consulta presente. Checks de timing e estado; teste curto no host aplicou 35 de dano com uma ativação. Leitura do aviso e esquiva por movimento ficam na revisão manual.
- [ ] **P8 — Apresentação e revisão jogável:** consumir fases/ticks, deduplicar feedback e revisar todos os 12 na câmera real com volumes visíveis. Registrar o que foi observado com formas provisórias e o que depende de clips/VFX ainda ausentes; não declarar animação final validada sem esses assets.
- [ ] **P9 — Qualificação ampliada adiada pelo usuário:** builds correspondentes, multiplayer independente/impairment, carga e soak conforme `BuildAndValidation`. Os checks rápidos de Editor fazem parte desta entrega; não equivalem a este gate completo.

**Registro de continuidade:** P0–P7 implementadas; próximo passo P8, teste manual pelo usuário. P9 fica adiada por sua instrução. A capacidade de 30 clientes e a verificação em outro PC continuam pendências próprias. A versão do trabalho ainda não foi promovida a release.

### 0.5 Contrato mínimo para ter variantes de verdade

Esse suporte vem antes da expansão de conteúdo, porque o catálogo atual aceita exatamente seis definições e os caminhos de entrada, cooldown, UI e contagem usam `AbilityId` diretamente.

1. Manter os seis `AbilityId` existentes e o ID7 aposentado. Adicionar uma chave estável de definição associada à família, sem usar índice visual da lista como identidade de rede. Conservar um perfil/catálogo de referência que resolva as seis definições antigas. A compatibilidade de protocolo será explícita: cliente e servidor da nova rodada devem compartilhar a nova identidade; preservar números não torna builds antigos compatíveis.
2. Equip seleciona família + definição em ordem; Press/Release só usam a definição efetivamente equipada e conhecida pelo servidor. Estender sanitização, captura/reenvio, buffers, estado equipado e recibos. Comando antigo, repetido, de outra vida ou com definição de outra família é recusado segundo o contrato correspondente; retransmissão legítima continua inerte.
3. Guardar a definição comprometida no cast e nos efeitos criados. Escolher chave + catálogo imutável durante a partida, incluindo seu hash no contrato; não permitir reinstalação do catálogo durante uma sessão ativa. Geometria de projéteis/áreas não pode passar a ler a variante atualmente equipada. Hoje `CombatProjectile.Step` e `CombatArea.Shape/Step` consultam configuração global por família: esses caminhos precisam mudar antes de variantes coexistirem.
4. Compartilhar cooldown por família nesta rodada. Trocar `slash` por `thrust`, ou erupção por nevasca, mantém o deadline já estabelecido. Equipar outra variante não encurta recuperação nem altera cast em curso; novas tentativas também respeitam a fase e a capacidade. Preservar cooldown no respawn conforme a base.
5. Declarar modo de entrada e entrega apenas para as combinações escolhidas: Press, hold com liberação, hold canalizado; melee em box, impacto radial, projétil, linha e área. Não reinterpretar `Charge` como todo carregamento, nem criar editor de grafos/framework de combinações arbitrárias.
6. Incluir definições, políticas de forma/cadência/cancelamento e modificadores permitidos em validação e identidade de configuração. Conforme os pedidos posteriores, a UI tem um dropdown Abilities com as 12 definições e outro Modifiers com as cinco opções em todas elas. LMB usa a habilidade; atalhos/scroll conservam seleção por família. Probes e diagnósticos registram família e definição para distinguir variantes. O perfil de exemplos também reconhece as seis definições de referência para os probes de regressão; elas não aparecem no dropdown e conservam a matriz antiga de modificadores. Este é um catálogo de laboratório.

### 0.6 O que sabemos que funciona aqui ao escrever habilidades e código

“Funciona” abaixo distingue mecanismos da base inicial de resultados históricos. A releitura inicial foi estática; as novas execuções focadas estão registradas na seção 0.9 e no recibo. Fontes: [AbilitySimulation](../Assets/Game/Runtime/Combat/AbilitySimulation.cs), [CombatWorld](../Assets/Game/Runtime/Combat/CombatWorld.cs), [CombatState](../Assets/Game/Runtime/Combat/CombatState.cs), [CombatProjectile](../Assets/Game/Runtime/Combat/CombatProjectile.cs), [CombatArea](../Assets/Game/Runtime/Combat/CombatArea.cs), [CombatHitSet](../Assets/Game/Runtime/Combat/CombatHitSet.cs) e [critério de escrita](Investigation/CodeWritingStudy.md).

| O que a base demonstra | Regra para escrever a extensão | Erro que a verificação deve detectar |
| --- | --- | --- |
| `AbilitySimulation` usa fases, ticks, recurso, sequência e vida; campos só têm efeito quando o branch os consome | Acrescentar transições explícitas, validar no servidor e manter identidade/prazo do comando | Colocar `windup` no catálogo sem retardar dano; aceitar release antigo como ação nova |
| `CombatWorld` concentra resolução no passe tardio e aplica hits em lote | Integrar novas entregas nesse fluxo e preservar a política de falha por orçamento | Causar dano direto de `Update`, coroutine, trigger da arma ou evento de animação |
| Strike tem varredura translacional e `VictimSet` por valor | Preservar um hit por vítima/ativação e incluir a vida do alvo | Acertar duas vezes durante a janela ativa ou compartilhar uma lista mutável entre snapshots |
| Projétil tem guarda de tick e proteção de inicialização durante replay spawn | Preservar guardas e usar definição comprometida | Um release cria dois projéteis ou replay muda velocidade/raio de um projétil em voo |
| `CombatArea.Data` atual detona uma vez e termina | Criar agenda restaurável para aviso, ativação, próximo pulso, índice e expiração | Só repetir a chamada de detonação terminal ou emitir pulsos a cada frame |
| Hit já tem fonte/vida, ativação, alvo/vida e `pulse`; `OverlapAttack` ainda não encaminha índice de pulso | Transportar índice até hits/trace e guardar progresso no estado previsto da área | Pulsos legítimos tratados como duplicatas, ou um mesmo pulso aplicado duas vezes |
| `CombatHitSet` deduplica no passe; isso não substitui lifecycle restaurável | Combinar chave de hit, agenda e guardas de tick; usar estado compatível com rollback | Cache temporário mascarar pulso duplicado após reconciliação |
| Consultas atuais suportam Ray, Sphere, Capsule e Box; não há cilindro de dano pronto | Reutilizar broad phase e acrescentar filtro radial/altura, visibilidade e diagnóstico coerentes, dentro do orçamento | Cantos do box invisíveis, contato num piso diferente ou dano atravessando parede |
| Ray imediato usa histórico limitado; Channel e overlaps consultam o presente | Manter Ray atual; descarga anunciada consulta o presente depois da preparação | Usar vítima do início da preparação ou aplicar rewind duas vezes |
| Catálogo e protocolo têm validação e identidade de configuração | Preservar GUIDs/campos persistidos, assemblies e patch local do SDK; migrar schema de forma explícita | Cliente/servidor com conteúdo diferente parecerem compatíveis |

A forma radial implementada estende a consulta de combate. Usa a menor distância vertical ao segmento central da cápsula para calcular o raio horizontal disponível, incluindo o estreitamento das calotas; depois verifica distância radial, visibilidade e limites. O filtro ocorre antes de contar vítimas/gerar hits. A regra é específica à hurtbox vertical contratada; não generaliza colliders de arma ou malha. Centro em outro piso continua sujeito a placement, altura e oclusão.

### 0.7 Escolhas adiadas e substituição concreta

Esta tabela registra as escolhas da primeira rodada. O usuário posteriormente autorizou explorar os itens restantes, com piercing permitido e prioridade em simplicidade. O [novo plano](abilities-next-implementation-plan.md) passa a definir esse trabalho futuro; cura, vínculo aliado e corredor elétrico continuam fora do escopo.

| Ideia | Por que ficou fora da primeira rodada | Solução na primeira rodada |
| --- | --- | --- |
| Ray com carga variável e preparação final | Exige novo compromisso de direção, comando de liberação e política de histórico; soma duas mudanças à mesma entrega | `telegraphed_ray` com preparação fixa e consulta presente; carga variável continua em orbe e melee |
| Slash por osso, arco real, root motion e lunge | Pose visual interpolada não é trajetória autoritativa; deslocamento exige integração adicional com motor/replay | Corte frontal curto e estocada sem mover o ator pela animação |
| Granada balística, homing, ricochete, retorno e pellets | Acrescentam trajetórias, subidentidades e políticas de colisão fora das necessidades escolhidas | Dardo, orbe lento e esfera carregada, todos retos e terminais |
| Cone, anel expansivo, giro 360° e perfuração | Novas geometrias e cadências aumentam o escopo sem servir às 12 definições | Box frontal, impacto radial inteiro, linha de primeiro contato e campo fixo |
| Nevasca sustentada e congelamento como mecânica própria | Vínculo com o caster e congelamento próprio ampliam estado | Nevasca autônoma limitada, agora com qualquer um dos modificadores existentes |
| Limite angular do Channel, cura e vínculos entre atores | Giro limitado pede nova regra prevista; cura/vínculos pedem elegibilidade e efeitos próprios | Feixe atual com apresentação fiel e os cinco modificadores disponíveis |

Não há incompatibilidade demonstrada com o Editor para essas ideias adiadas. A escolha inicial foi de custo e risco no modelo de entrada, consultas e rollback. A reavaliação solicitada pelo usuário está agora especificada no novo plano, em incrementos próprios.

### 0.8 Critério de conclusão da implementação futura

A rodada de código estará concluída quando as 12 definições forem selecionáveis, seus casos observáveis passarem, os gates aplicáveis tiverem recibos novos e apresentação provisória/final tiver seu estado registrado. Casos mínimos: equip inválido e troca durante cast; cooldown compartilhado; rejeição por recurso/capacidade; cobertura; borda/altura radial; release curto/repetido; perda de foco/hold; morte/respawn; seis pulsos exatos; nenhum dano após expiração; replay sem dano ou feedback duplicado.

Executar regressão com o catálogo de referência e cenários próprios com o catálogo novo. A matriz histórica 6 × 5 não cobre automaticamente 12 definições. Para mudanças de entrada/estado, usar [BuildAndValidation](BuildAndValidation.md), incluindo o gate completo `Invoke-ControllerVerification.ps1 -Full` em checkout independente curto e fechado no Editor. O gate atual precisa ser ampliado para exercitar as variantes; simplesmente manter as assertions antigas não as qualifica. Medir custo de consultas com várias áreas/fontes no cenário disponível, sem relaxar o piso de RAM nem inferir capacidade de produção.

### 0.9 Implementação entregue e teste manual

Abrir a cena `Assets/Game/Scenes/ControllerLab.unity` no Editor original e pressionar Play. O host inicia automaticamente. A seleção inicial é Arcane dart. No dropdown **Abilities**, escolher qualquer uma das 28; em **Modifiers**, escolher None, Slow, Stun, Silence ou Damage over time, disponíveis em todas elas. Mirar no chão junto dos dummies e usar LMB; segurar/soltar para as cargas e manter pressionado para os canais. Movimento, salto e dash continuam disponíveis conforme as restrições de cada cast. Encerrar Play nos dois Editors antes de recompilar. As instruções específicas das 16 novas opções ficam no plano da continuação.

Os [IDs e definições](../Assets/Game/Runtime/Combat/AbilityDefinitions.cs), [checks de exemplos](../Assets/Game/Editor/AbilityExampleChecks.cs), [preparação da cena](../Assets/Game/Editor/AbilityExamplesAuthoring.cs) e [visuais provisórios](../Assets/Game/Runtime/AbilityPresentation.cs) são pontos de continuidade. `RawAbilities.asset` foi preservado; a cena usa `AbilityExamples.asset`, que habilita a tabela imutável, agora com 28 definições. Não houve troca de SDK. A preparação foi feita pela API do Editor, preservando referências/GUIDs. Os resultados abaixo pertencem à primeira rodada; a continuação tem recibo separado.

A apresentação usa formas, trilhas, anéis, barra de carga e aviso em linha reconstruídos de estado/ticks. Não há clips finais de espada, lança ou martelo, nem VFX final de neve/fogo; essa avaliação permanece explicitamente pendente. O material de apresentação respeita profundidade; o overlay de diagnóstico pode ser desligado por Volumes.

Resultado da implementação inicial: **1.836 checks rápidos aprovados**, sendo 1.770 das suites existentes e 66 de exemplos. O novo gate produz JUnit e foi incluído no fluxo mantido para execuções futuras. Integridade: 149 entradas de assets, 149 GUIDs; diff sem erros de whitespace. A atualização posterior para todos os modificadores tem verificações focadas próprias no recibo; as contagens iniciais não representam uma nova execução de todas as suites.

Atualização dos modificadores: **472 checks focados aprovados** — 127 de exemplos, 304 de modificadores e 41 de equipamento. Os checks de exemplos incluem aceitação e compromisso no servidor das 60 combinações (12 × 5), rejeição de ID desconhecido e preservação de Stun ao trocar habilidade. O dropdown com as cinco opções foi conferido no host e no clone. Não houve nova execução das demais suites nem dos testes longos.

Testes curtos no host: nevasca com uma ativação e 24 de dano; corte carregado com uma ativação e 40; Ray anunciado com uma ativação e 35; probe de dropdown/arraste/LMB/help/cancelamento aprovado após adaptar o harness ao menu. Os resultados locais ficam em `TestResults/ability-examples-fast-checks.json`, JUnit das suites e `TestResults/NetworkProbes`. O [recibo compartilhado](Evidence/AbilityExamples-2026-11-10/assessment.json) registra contagens, identidade e limites, sem incorporar logs brutos.

Os testes iniciais exercitam captura e resolução autoritativa local; não substituem outro processo/PC, perda de pacotes ou carga. Inicialmente o clone não respondeu à automação. Na continuação, após o usuário informar erros de Console, foi encontrada uma sessão Play com exceções em `PurrMonoBehaviour.OnEnable/OnDisable` e `ModulesCollection.TriggerOnUpdate`. A sessão foi encerrada, a cena salva foi recarregada e a compilação conferida. A nova sessão conectou host e clone com configuração `29c5b345691c336d0769ede3efb80bed879f3395b74d3871556b5cafd2aebc3d`, dois peões e posse local distinta, com zero erros/warnings atuais nos dois Consoles. O cursor do buffer antigo do clone permaneceu em 16820, sem novas exceções. Não foi necessário alterar o SDK.

A evidência é compatível com estado de rede perdido durante recarga de scripts em uma sessão Play; não houve reprodução controlada dessa causa. A correção observada foi reiniciar a sessão com cena/código atuais. Antes de novas alterações de C#, parar Play nos dois Editors; para testar, iniciar o original e depois o clone; para encerrar, parar o clone e depois o original. A conexão entre processos foi conferida, mas a matriz completa de gameplay/impairment continua adiada.

As seções seguintes preservam a análise e as receitas que fundamentam o plano. **Quando uma possibilidade aberta abaixo divergir da escolha desta seção 0, prevalece a decisão da seção 0 para esta rodada.** A seção 2 descreve a base inicial, não a totalidade das capacidades adicionadas.

## 1. Fundamentação do estudo e mudança de etapa

As seis habilidades do laboratório já permitem reconhecer famílias de combate: contato corpo a corpo, projétil, acerto instantâneo em linha, área posicionada, emissão sustentada e projétil carregado. A oportunidade é transformar essas famílias em decisões diferentes de alcance, posicionamento, preparação e risco. O mesmo volume pode receber muitas aparências; uma habilidade nova precisa também oferecer uma decisão que justifique sua existência.

O estudo anterior explorou áreas persistentes, explosões circulares, feixes canalizados, raios carregados, slash, thrust, ataques pesados e ataques carregados corpo a corpo e à distância. As referências a Ragnarok, Brand e Vel'Koz comunicam intenções úteis. A análise preservada aproveita essas intenções sem importar kits, números ou regras completas desses jogos. O pedido atual escolhe um subconjunto concreto, definido na seção 0.

A direção é manter a base autoritativa e construir pequenas variações verificáveis sobre ela. O plano antecedeu a implementação registrada na seção 0; as possibilidades abertas abaixo continuam como referência, sem troca de framework. O texto segue os critérios do [contexto do projeto](ProjectContext.md) e do [estudo de escrita e manutenção](Investigation/CodeWritingStudy.md): evidência, benefício, custo, alternativa e verificação acompanham as decisões.

O [recibo mais recente de prontidão](Evidence/ReadinessHardening-2026-11-09/assessment.json) registra aprovação funcional, mas mantém a qualificação geral incompleta. Isso permite estudar a evolução do combate; não comprova equilíbrio competitivo, capacidade para tempestades simultâneas ou funcionamento das propostas. O laboratório continua sem contatos PvP, conforme [ProductVision](ProductVision.md) e [ReadinessImplementation](ReadinessImplementation.md).

## 2. O que o código da base inicial oferecia

### 2.1 Catálogo e comportamento são coisas diferentes

Os valores abaixo foram conferidos no [catálogo usado pelo laboratório](../Assets/Game/Config/Combat/RawAbilities.asset), no [contrato](../Assets/Game/Runtime/Combat/CombatContract.cs), na [simulação](../Assets/Game/Runtime/Combat/AbilitySimulation.cs) e na [resolução do mundo](../Assets/Game/Runtime/Combat/CombatWorld.cs). A taxa configurada é 60 ticks/s; as conversões são nominais, sem somar transmissão, processamento de entrada ou interpolação.

| Família atual | Comportamento observado no código | Valores atuais relevantes | Limite para a exploração |
| --- | --- | --- | --- |
| `Strike` | Box frontal com direção horizontal fixada no início; acompanha a posição do atacante e varre a translação entre âncoras durante a fase ativa. Cada vítima é atingida uma vez por ativação | 20 de dano; 6 ticks de preparação, 6 ativos, 12 de recuperação; cooldown de 30 ticks; custo zero | Não acompanha o osso da arma nem descreve um arco de lâmina. Ajustar extents não cria um giro real |
| `Bolt` | Projétil retilíneo com volume esférico varrido; termina no primeiro contato elegível com ator ou mundo | 15 de dano, custo 5; alcance 24, velocidade 20 unidades/s, raio 0,15; vida de 72 ticks | Não tem gravidade, homing, perfuração, ricochete, retorno ou explosão |
| `Ray` | Consulta fina em linha, sem tempo de voo; primeiro contato elegível; usa histórico limitado para compensação de latência | 15 de dano, custo 8; alcance 20; cooldown de 30 ticks; recuperação de 6 | Não tem preparação funcional, largura configurável de feixe, perfuração ou carga |
| `GroundBox` | Prepara, cria uma área fixa, espera e detona uma vez em box, consultando alvos na detonação | 25 de dano, custo 15; alcance 12; preparação de 12 ticks; `duration = 30` até detonar; box de 4 × 2 × 4 unidades | `duration` é espera para a explosão. A área não pulsa durante esses 30 ticks |
| `Channel` | Enquanto mantido, atualiza a mira e emite consultas de linha com espessura; cada pulso atinge o primeiro contato elegível | 3 de dano e custo 1 por pulso; intervalo de 6 ticks; duração máxima de 120; alcance 12, raio 0,15 | Não é um feixe que atravessa vários inimigos; não há limite específico de velocidade angular da mira |
| `Charge` | Segura, solta e cria um projétil; carga muda o dano, com knockback na carga completa | Mínimo de 12 ticks; escala até 60; dano de 10 a 40; custo 10 na liberação; mesmo alcance/velocidade/raio do Bolt | Carregamento está acoplado a este projétil, não disponível automaticamente para Strike ou Ray |

`halfExtents` são metades das dimensões. O `Strike` atual tem box de 1,8 × 1,6 × 2,4 unidades, centrado 1,2 unidade à frente e uma unidade acima da posição do ator. Esse deslocamento frontal é fixo no código: aumentar a profundidade do box não desloca automaticamente seu centro.

Há consequências importantes para a autoria:

- O [validador do catálogo](../Assets/Game/Runtime/Combat/AbilityCatalogue.cs) exige seis IDs primários estáveis. Cada ID tem uma definição; não há coleção de variantes equipáveis de uma mesma família. Prototipar duas regulagens sucessivas é diferente de disponibilizá-las juntas ao jogador.
- A presença de `windup`, `active`, `duration`, `pulse` e `radius` em `AbilitySpec` não significa que todas as famílias usem todos os campos. Colocar `windup` no Ray não acrescenta sua preparação; colocar `pulse` no GroundBox não cria uma tempestade.
- Em GroundBox, são nominalmente 0,2 s de preparação do personagem e mais 0,5 s entre criação da área e explosão. Não confundir essa sequência com 0,7 s de área visível: o instante em que um aviso aparece precisa ser definido na apresentação.
- Channel agenda seu primeiro pulso para seis ticks depois do início e encerra antes de pulsar no limite de 120. Mantido sem interrupção e com recursos, são 19 pulsos, nominalmente 57 de dano e custo 19. É uma dedução da ordem atual das transições, não medição nova.
- Charge atinge potência máxima em 1 s, mas não dispara automaticamente nesse instante. Continuar segurando conserva a potência máxima até liberar ou cancelar; o limite geral de hold é 2 s. O dano máximo não cresce indefinidamente.
- Hoje GroundBox imobiliza durante sua preparação; Strike reduz a velocidade à metade na preparação e fase ativa; Channel e Charge também reduzem à metade. Salto, dash e stun cancelam fases relevantes. Uma carga reutilizada precisa decidir quais dessas regras preserva.

### 2.2 Uma composição útil para pensar

Para especificar uma habilidade, separar estas perguntas evita reduzir tudo à forma do collider:

| Eixo | Pergunta | Exemplos de decisões |
| --- | --- | --- |
| Entrada | Como o jogador começa e termina? | Apertar uma vez, segurar e soltar, sustentar até cancelar |
| Preparação | O efeito sai após um tempo fixo ou depende da carga escolhida? | Preparação de martelo versus força variável de um arco |
| Entrega | Como o efeito alcança o alvo? | Contato, projétil com viagem, linha instantânea, área no chão |
| Geometria | Qual espaço pode ser atingido? | Box, estocada estreita, disco com altura limitada, setor, anel |
| Cadência | Quantas oportunidades de acerto existem? | Uma vez por cast, uma por pulso, uma por passagem |
| Vínculo | O efeito depende do conjurador depois de criado? | Campo autônomo, tempestade sustentada, aura que acompanha o ator |
| Compromisso | Como movimento, mira e cancelamento funcionam? | Direção travada, giro limitado, passo lento, recuperação punível |
| Resultado | O que cada contato produz? | Dano, um modificador, deslocamento ou outro efeito futuro |
| Apresentação | O que informa início, perigo e término? | Pose, contorno de área, som de liberação, impacto confirmado |

Essa é uma ferramenta de especificação, não uma promessa de que qualquer combinação já funciona. As famílias estão hoje em branches explícitos da simulação. Uma máquina genérica de habilidades só se justifica se variações concretas demonstrarem a necessidade.

```mermaid
flowchart LR
    I[Entrada validada] --> P[Preparação ou carga]
    P --> E[Contato, projétil, linha ou área]
    E --> C[Uma consulta ou pulsos]
    C --> H[Acertos e efeitos autoritativos]
    P --> V[Animação e avisos]
    H --> F[Feedback confirmado]
```

## 3. As referências do pedido: onde a comparação ajuda

| Referência | O princípio que vale aproveitar | Onde a equivalência termina |
| --- | --- | --- |
| Nevasca de Ragnarok | Área posicionada que ameaça por vários acertos ao longo do tempo | Uma aparência de neve sobre o GroundBox atual continuaria causando uma explosão. O guia oficial de Wizard descreve Storm Gust com múltiplos acertos, deslocamento e possibilidade de congelamento; isso já excede os modificadores atuais. A identificação com Storm Gust é uma interpretação deste estudo, não uma escolha explícita do usuário. [Guia oficial](https://renewal.playragnarok.com/gameguide/classes_skill.aspx?c=9) |
| W de Brand | A analogia solicitada é marcar um lugar, dar tempo de reação e resolver uma explosão localizada | A identidade de Pillar of Flame está na [página oficial de Brand](https://www.leagueoflegends.com/en-us/champions/brand/). A receita abaixo é uma adaptação da intenção do pedido, sem importar passiva, bônus condicionais ou parâmetros de League |
| R de Vel'Koz | Sustentar um feixe e acompanhar o alvo enquanto se expõe | A [descrição oficial em Wild Rift](https://wildrift.leagueoflegends.com/en-us/champions/velkoz/) confirma feixe canalizado direcionável. Essa fonte é de outra edição; a comparação é conceitual. Nosso Channel pode mover-se, usa primeiro contato e não implementa pesquisa, dano verdadeiro ou o restante do kit |

Reconhecer a referência é só o começo. Precisamos dizer por que o jogador escolheria aquela habilidade neste ARPG, como o adversário responde e qual regra falta no laboratório.

## 4. Catálogo de possibilidades do estudo — não é a lista de entregas

A lista fechada está na seção 0.2. Esta tabela preserva alternativas e seus limites; uma entrada aqui não acrescenta trabalho ao checklist.

Legenda de viabilidade:

- **Visual:** o comportamento central existe; faltam assets e apresentação própria. Isso ainda exige trabalho e inspeção renderizada.
- **Ajuste:** usa campos que a família já consome; é experimento de configuração, não capacidade de equipar várias variantes ao mesmo tempo.
- **Extensão:** exige mudar entrada, geometria, estado ou resolução de combate.
- **Sistema:** depende de uma capacidade mais ampla ainda ausente, como vínculo entre atores, alvos assistidos ou novas regras de defesa.

| Conceito | Base mais próxima | Identidade e resposta esperada | Viabilidade e principal restrição |
| --- | --- | --- | --- |
| Corte frontal de espada | Strike | Pressão próxima; sair do alcance ou punir a recuperação | Visual/Ajuste para um golpe frontal aproximado; arco lateral verdadeiro é Extensão |
| Estocada de lança | Strike | Corredor estreito e mais profundo; desviar lateralmente | Ajuste para aproximação por box; trajetória crescente e origem correta são Extensão |
| Pancada pesada frontal | Strike | Preparação longa, direção comprometida; contornar antes do impacto | Ajuste para box frontal com tempos maiores; revisar centro e alcance efetivo |
| Martelo com impacto circular | Strike + área | Golpe próximo seguido de explosão radial curta | Extensão: disco/cilindro, ancoragem e instante de impacto |
| Corte carregado | Charge + Strike | Escolher entre soltar cedo ou arriscar mais tempo | Extensão: carregar e liberar contato corpo a corpo |
| Giro de arma | Strike/Channel | Exposição prolongada para ameaçar ao redor | Extensão: volume radial e regra de acerto por giro ou pulso |
| Flecha, dardo, fragmento de gelo | Bolt | Antecipar movimento; alvo pode desviar ou usar cobertura | Visual; continuam retilíneos e sem queda |
| Projétil pesado e lento | Bolt | Maior ameaça anunciada; trajetória mais fácil de evitar | Ajuste de velocidade, raio e dano; revisar vida máxima |
| Arco carregado ou esfera concentrada | Charge | Escolha de tempo e potência antes de disparar | Visual/Ajuste dentro da regra atual; carga não muda velocidade ou raio |
| Espingarda ou leque de estilhaços | Bolt | Trocar alcance efetivo por cobertura angular | Extensão: múltiplos projéteis, custo e número de impactos por alvo |
| Flecha que atravessa inimigos | Bolt | Posicionar adversários em linha | Extensão: lista de atingidos e regra de continuação |
| Bumerangue | Bolt | Aproveitar ida e volta; adversário lê duas passagens | Extensão: trajetória de retorno e identidade por passagem |
| Granado ou frasco arremessado | Bolt + área | Acertar o chão para ameaçar um lugar | Extensão: arco, impacto, explosão e política de ricochete se houver |
| Disparo preciso instantâneo | Ray | Recompensar mira e escolha de janela; cobertura antes do disparo | Visual para o comportamento atual; avaliar frequência e controle associado |
| Lança arcana carregada | Charge + Ray | Preparação visível, depois liberação sem voo | Extensão: liberação de Ray e política de histórico no instante correto |
| Linha anunciada que explode | Ray | Direção trava antes do impacto; sair da linha | Extensão: preparação fixa funcional; não exige carga variável |
| Feixe direcionável sustentado | Channel | Manter contato enquanto se expõe; quebrar linha ou afastar-se | Visual para o núcleo existente; giro limitado e perfuração são Extensão |
| Sopro em cone | Channel | Ameaça larga e curta; adversário contorna a fonte | Extensão: cone/setor e múltiplos alvos; engrossar a linha não basta |
| Pilar ou erupção no chão | GroundBox | Prever posição futura; sair da marca antes da explosão | Visual para box; formato circular é Extensão |
| Nevasca persistente | GroundBox + pulsos | Negar espaço por tempo limitado; sair e escolher outra rota | Extensão: vida ativa, agenda de pulsos e controle por alvo |
| Corredor eletrificado | GroundBox + pulsos | Cortar uma passagem de forma previsível | Extensão: área orientada e persistente; não é uma parede física |
| Armadilha ativada por aproximação | GroundBox | Preparar terreno antes do combate | Extensão: armado, detecção, disparo único e expiração; tempo sozinho não detecta entrada |
| Onda expansiva ou anel | Área/Strike | Punir uma faixa, permitindo ficar dentro ou fora | Extensão: raio variável, interior seguro e acerto por passagem |
| Dreno, cura canalizada ou raio entre aliados | Channel | Manter vínculo e escolher alvo | Sistema: seleção, elegibilidade, alcance do vínculo e efeito benéfico; dano com sinal invertido não resolve |

Essa variedade já é suficiente para explorar armas e magias sem criar um framework para todo efeito imaginável. O catálogo também mostra limites reais: skins não acrescentam balística, formas visuais não mudam consultas e um modificador não cria trajetória.

## 5. Receitas de referência, com crítica de design

Estas receitas explicam as escolhas e alternativas. Os números e as regras iniciais da rodada estão na seção 0.3; opções abertas abaixo, como controle forte, carga em Ray ou giro limitado, não são requisitos de implementação. Cada definição precisa de comparação jogável antes de ser tratada como conteúdo qualificado.

### 5.1 Slash: corte frontal legível

**Intenção:** ataque próximo, relativamente largo, para pressionar quem entra no alcance. Uma espada, machado leve ou garra pode usar a mesma regra, se a animação comunicar o mesmo espaço atingível.

**Primeiro protótipo:** preservar o Strike e alinhar a animação a sua preparação, janela ativa e recuperação. O código já evita dano repetido à mesma vítima durante a ativação e varre a translação do box. Isso oferece uma base concreta para avaliar sensação de impacto.

**Crítica:** um slash visual da esquerda para a direita sobre um box frontal que fica perigoso simultaneamente em toda sua largura pode parecer injusto. A aproximação é aceitável somente se seu alcance e timing forem legíveis na câmera real. Para uma lâmina cuja posição lateral determina o acerto, definir uma trajetória autoritativa por tick e varrer segmentos ou volumes ao longo dela; a pose interpolada do osso no cliente não decide dano.

**Resposta do alvo:** afastar-se, contornar o alcance lateral ou atacar durante a recuperação. **Custo:** animação e revisão de volumes; trajetória de arco aumenta o trabalho de consultas e replay. **Alternativa:** manter golpe frontal abstrato. **Aceitação:** uma vítima recebe um acerto por ativação; o efeito termina quando a janela ativa termina; observação em movimento confirma que a lâmina não promete alcance ausente na consulta.

### 5.2 Thrust: estocada de lança ou rapieira

**Intenção:** abrir mão de cobertura lateral para alcançar uma faixa mais distante e estreita. Ela precisa perder para movimento lateral de uma forma perceptível, ou será apenas um slash maior.

**Primeiro protótipo:** box mais estreito e profundo. Revisar também o centro do volume: o offset frontal fixo de 1,2 do Strike pode fazer um box profundo invadir a retaguarda do atacante. A solução correta pode exigir parametrizar a origem ou usar segmento com raio, e não apenas mudar `halfExtents`.

**Mira:** propor direção fixada ao começar, com preparação curta e janela ativa menor que a do corte. Uma progressão da ponta para a frente é uma extensão, caso o box instantâneo não comunique bem a estocada.

**Resposta:** passo lateral e punição após erro. **Custo:** baixo para uma aproximação, maior para trajetória própria. **Alternativa:** box frontal estreito sem progressão. **Aceitação:** o alcance adicional não cria acerto atrás da arma; paredes bloqueiam; o alvo recebe um contato legítimo mesmo quando o atacante se move durante a janela ativa.

### 5.3 Martelo pesado com grande impacto circular

**Intenção:** preparação evidente, impacto amplo e recuperação longa. O peso deve aparecer em compromisso e timing, além do VFX.

**Receita proposta:** preparação fixa de 36–54 ticks (0,6–0,9 s), um único impacto e recuperação de 24–36 ticks (0,4–0,6 s). Começar com dano fixo e sem carga variável. O centro é um ponto à frente do personagem, comprometido num tick definido antes de bater; não acompanha o cursor até o último instante. Um giro centrado no corpo é outra habilidade, com outra cobertura de espaço.

**Geometria:** disco com faixa vertical explícita, não esfera alta que também atinge outro andar. [CombatShape](../Assets/Game/Runtime/Combat/CombatShape.cs) já possui sphere e capsule, mas Strike/GroundBox chamam box. É necessário ligar a geometria escolhida à entrega e verificar chão, elevações e visibilidade. Para um círculo de raio constante com altura limitada, pode-se usar candidatos de uma consulta existente e filtragem horizontal/vertical; uma esfera sozinha não representa esse disco em todas as alturas.

**Crítica:** uma preparação longa não garante esquiva se o jogador ainda puder girar livremente no último tick ou cobrir toda a rota de saída. Dano, raio, movimento e travamento precisam formar um compromisso coerente. Não acrescentar dano de contato e explosão cumulativos por acidente: o primeiro protótipo tem um evento de dano por alvo.

**Resposta:** sair da marca e punir recuperação. **Custo:** Extensão de geometria, origem e apresentação. **Alternativa:** pancada frontal lenta com o Strike atual. **Aceitação:** acerto único, centro previsível, recuperação observável e nenhum contato através de piso ou parede.

### 5.4 Corpo a corpo carregado

**Intenção:** decidir quanto tempo arriscar antes do golpe. Carga variável difere da preparação fixa do martelo: o jogador escolhe a liberação e a potência.

**Receita proposta:** `Press → Charging → Release → preparação final curta → Active → Recovery`. Começar escalando apenas o dano. Usar 12–60 ticks como faixa inicial comparável ao Charge existente é uma hipótese prática, não uma obrigação para todas as armas. Manter alcance e largura fixos primeiro permite perceber o valor real da carga.

**Decisões necessárias:** pode mirar durante a carga? Quando trava? Soltar abaixo do mínimo cancela ou produz golpe fraco? Ao atingir o máximo, dispara, permite segurar ou cancela mais tarde? Salto, dash, troca de arma, stun, silêncio, foco e perda de entrada mantêm quais consequências? O atual Strike é a única família primária que não é tratada como spell; reutilizar o ID Charge inadvertidamente faria uma pancada física ser bloqueada por silêncio.

**Crítica:** carga sem custo de exposição, sem compromisso de mira e com cancelamento gratuito pode tornar a versão rápida irrelevante. O Charge atual cobra mana e inicia cooldown somente ao liberar com sucesso; copiar essa política para melee permite ameaçar e cancelar sem pagar esses recursos. Isso pode ser desejável como finta, mas precisa ser uma regra deliberada. Não cobrar dano e mana só porque uma animação chegou ao frame de impacto.

**Resposta:** pressionar durante a carga, sair do alcance e punir erro. **Custo:** Extensão de captura, liberação e transições. **Alternativa:** heavy de preparação fixa. **Aceitação:** carga mede ticks autoritativos; soltura repetida não gera outro golpe; cancelar não deixa uma janela ativa ou um golpe em buffer aparecer depois.

### 5.5 Distância carregada: arco, canhão e esfera arcana

**Base existente:** o Charge já permite um projétil de 10–40 de dano conforme tempo segurado. Diferentes modelos, poses, sons e materiais podem transformá-lo em arco, canhão portátil ou concentração de energia, sem mudar a resolução central.

**Limite:** hoje a carga altera dano e habilita knockback completo; não altera velocidade, alcance ou raio. Flecha sem gravidade é uma aproximação de flecha, não um sistema balístico. Aumentar a velocidade preservando a vida pode esbarrar no alcance; diminuir a velocidade preservando 72 ticks pode impedir chegar às 24 unidades. Velocidade, vida e alcance devem ser revisados juntos.

**Crítica:** um arco com velocidade e raio idênticos aos de uma esfera pode parecer apenas outra aparência. Isso é aceitável para apresentação inicial. Para identidades mecânicas, escolher uma diferença por vez: velocidade, compromisso ou forma de contato. Não aumentar simultaneamente dano, velocidade, largura e controle na carga máxima sem uma perda correspondente.

**Resposta:** desviar durante a viagem, usar cobertura ou pressionar a preparação. **Custo:** Visual/Ajuste para a receita existente; balística e carga que altera trajetória são Extensão. **Alternativa:** manter um projétil carregado simples. **Aceitação:** exatamente um spawn na liberação válida, um contato terminal e knockback apenas conforme a regra escolhida.

### 5.6 Ray carregado: liberação instantânea depois de preparação

**Intenção:** concentrar energia de forma visível e liberar um tiro preciso sem viagem. É uma boa maneira de explorar Ray sem torná-lo equivalente a Bolt.

**Receita proposta:** carga de 0,2–1 s como experimento; direção ajustável no começo, sinal de mira comprometida durante os últimos 6–12 ticks antes de liberar o dano e recuperação explícita. Se o jogador pode soltar em qualquer instante, essa janela final é uma preparação após a soltura. Sem essa etapa, não se pode prometer que a direção final foi avisada antes do disparo. Começar com linha fina, primeiro contato e sem stun.

**Histórico:** a consulta deve ser ancorada ao comando de liberação aceito, não ao tick em que o jogador começou a carregar. Se houver preparação final depois da soltura, definir como o instante de disparo deriva dela, qual compensação é permitida e como o limite total é aplicado. O cliente não escolhe uma vítima antiga favorável. O Ray atual obtém histórico ao aceitar o Press; reutilizar esse caminho sem adaptação durante uma carga longa é incorreto.

**Crítica:** só colocar um brilho crescente no personagem e manter mira instantaneamente livre até o disparo avisa que existe perigo, mas não oferece a mesma resposta que uma linha travada. Essa versão ainda pode funcionar com dano menor; não deve ser apresentada como um ataque sempre desviável após ver a liberação.

**Resposta:** interromper quando possível, mudar posição durante a preparação e usar cobertura. **Custo:** Extensão de liberação, fase final e histórico. **Alternativa:** Ray de preparação fixa, sem carga variável. **Aceitação:** tempo e potência vêm do servidor; cobertura funciona; liberação expirada não vira tiro novo; histórico ausente não autoriza contato atual como substituição silenciosa.

### 5.7 Channel: pressão sustentada com mira acompanhada

**Intenção:** premiar tempo efetivo em contato e expor o atacante durante a sustentação. O Channel já fornece essa experiência central.

**Primeiro protótipo:** feixe visual contínuo para representar pulsos discretos de dano, com término visual no primeiro bloqueio e feedback de contato. O VFX pode ser suave sem tornar cada frame um acerto. Se o feixe atravessar visualmente vários inimigos, mas só o primeiro receber dano, sua apresentação promete uma capacidade ausente.

**Evoluções com propósito:** limitar giro para criar uma fuga lateral possível; trocar por cone curto para um sopro; fixar direção para uma descarga pesada. São mudanças mecânicas separadas. Perfuração aumenta o número de vítimas por pulso e exige revisão de orçamento e controle.

**Crítica:** canalizar não significa automaticamente ficar imóvel. Hoje há movimento a 50%, atualização de mira sem limite angular específico e primeiro contato. A combinação com stun repetido pode eliminar a resposta do alvo depois do primeiro contato; a seção 7 trata disso.

**Resposta:** quebrar linha de visão, sair do alcance, contornar a mira ou interromper. **Custo:** Visual para o núcleo, Extensão para giro limitado e novas geometrias. **Alternativa:** preservar a linha atual e ajustar só apresentação. **Aceitação:** cessar hold encerra emissão; replay não duplica pulsos; dano acumulado corresponde aos pulsos válidos que realmente acertaram.

### 5.8 Erupção circular: um lugar, uma explosão

**Intenção:** prever onde o alvo estará após o aviso, em vez de premiar apenas apontar para onde ele está agora. O círculo torna a distância ao centro mais fácil de ler em uma ameaça radial; box continua útil para runas e corredores.

**Receita proposta:** preservar a sequência preparação do conjurador, criação da marca e detonação única; acrescentar forma radial com altura limitada. O centro é fixado no Press aceito. O ataque consulta quem está na área no momento da explosão, não quem estava dentro quando o botão foi apertado. Decidir se o caster precisa manter distância/linha até criar a marca, preservando a validação atual de placement como base.

**Crítica:** trocar somente o desenho do box por círculo cria cantos invisíveis perigosos. A consulta precisa mudar junto. A marca de chão também não deve desaparecer antes do dano ou permanecer parecendo ativa depois da explosão.

**Resposta:** sair da marca. **Custo:** Extensão de forma e apresentação; cadência única já existe. **Alternativa:** erupção quadrada coerente com o GroundBox atual. **Aceitação:** uma detonação por ativação, volume e aviso correspondentes, entrada/saída antes do tick de explosão respeitada.

### 5.9 Nevasca: área persistente com pulsos

**Intenção:** negar espaço por um período limitado. Ela deve induzir deslocamento; não precisa congelar inevitavelmente todo alvo que encosta na borda.

**Receita proposta:** preparação, área ativa de 180 ticks (3 s), pulso a cada 30 ticks (0,5 s), expiração. Para o primeiro protótipo, primeiro pulso 30 ticks após ativar e último no tick 180, antes de encerrar: seis pulsos. Essa convenção é uma decisão proposta; trocar inclusão das bordas muda o total. Manter dano total próximo ao de uma referência de explosão única permite comparar distribuição temporal sem confundir a comparação com aumento arbitrário de poder.

**Duas habilidades diferentes:** uma nevasca autônoma permite conjurar e fazer outra coisa; uma nevasca sustentada termina quando o caster solta ou é interrompido. A autônoma oferece sobreposição com outras ações e, portanto, pode valer mais mesmo com dano total parecido. Começar pela autônoma, com uma área ativa por caster no protótipo, é uma proposta para reduzir a combinação simultânea de mudanças. Não é o limite atual, que admite até quatro áreas por ator.

**Estado exigido:** tick de ativação, expiração, próximo pulso, índice de pulso, origem/vida do caster, definição comprometida e modificador comprometido. Elegibilidade e posição das vítimas são consultadas a cada pulso. Sair e voltar não deve reiniciar a agenda nem criar um pulso gratuito por frame. Definir o destino da área quando o caster morre, respawna, desaparece ou troca de equipamento; o GroundBox atual não oferece uma política genérica para campos sustentados.

**Crítica técnica:** `CombatArea.Data` tem um tick de detonação e encerra sua própria vida ao detonar. Acrescentar um loop mantendo essa lógica terminal não produz uma área persistente correta. `OverlapAttack` também não recebe um índice de pulso, embora `CombatHit` já o tenha. A extensão precisa transportar a identidade até deduplicação e evidência; não basta reaplicar o mesmo hit indefinidamente. Deduplicação de scratch por passe não substitui estado restaurável de cadência.

**Crítica de design:** Slow persistente pode ser suficiente para transmitir frio. Congelamento, deslocamento aleatório e dano em múltiplos lugares são capacidades adicionais, não consequências naturais de um VFX de neve. Se houver várias tempestades, decidir se dano se soma e como controle se comporta; uma limitação por caster não limita uma equipe inteira.

**Resposta:** abandonar a área, procurar outra rota ou interromper a versão sustentada. **Custo:** Extensão de ciclo de vida, pulsos, identidade e orçamento. **Alternativa:** explosão gelada única com Slow. **Aceitação:** exatamente os seis pulsos previstos, alvos consultados em cada um, nenhum pulso após expiração/cancelamento e nenhum dano duplicado ao reconciliar.

### 5.10 Outras direções que merecem protótipo depois

- **Descarga anunciada em linha:** preparação fixa e direção travada, depois Ray. Testa leitura de linha sem introduzir carga variável. Pode ser mais clara que um disparo carregado livre e exige menos decisões de entrada.
- **Giro corpo a corpo:** para um giro único, acertar cada alvo uma vez durante todo o giro. Para uma sustentação, definir pulsos próprios. Uma animação giratória sobre o box frontal atual não ameaça a retaguarda.
- **Onda de choque:** círculo que cresce pode permitir atravessar a frente ou permanecer no interior já percorrido. Precisa de anel e registro de passagem; expandir uma esfera cheia continuaria ameaçando o centro.
- **Leque de projéteis:** interessante para curta distância, desde que o dano de vários pellets no mesmo alvo seja deliberado. A identidade atual não contém índice de pellet; decidir entre um resultado agregado por alvo ou identidades de subprojétil, antes de implementar.
- **Campo elétrico retangular:** usa linguagem espacial distinta da nevasca circular e pode cortar uma passagem. Não confundir dano ao atravessar com colisão física que impede atravessar.

## 6. Ray: instantâneo não significa automaticamente dominante

A expressão “0 ms” é útil para intuir a ausência de viagem, mas é imprecisa como descrição de rede. Ray ainda depende de captura, tick, validação, consulta, entrega e apresentação do resultado. A diferença mecânica é que, depois da liberação válida, o alvo não recebe um projétil viajando que possa observar e evitar durante o percurso.

Hoje o Ray é fino, tem alcance limitado, para no primeiro contato elegível e pode ser bloqueado pelo mundo. Usa histórico com limite total de 0,15 s; não é um “spawn de dano” que escolhe qualquer vítima. Esses detalhes estão em `CombatWorld.RayAttack`, `RayHistory` e [CombatQueries](../Assets/Game/Runtime/Combat/CombatQueries.cs).

Também não há evidência suficiente para chamá-lo de overpowered. No cálculo nominal de dano por cooldown, sem mana, erro, viagem, alcance ou disponibilidade de alvo, Ray oferece `15 / 0,5 = 30` por segundo, enquanto Bolt oferece `15 / 0,3 = 50`. Isso não prova que Bolt é melhor: a chance real de acertar e a segurança de aplicar controle podem inverter o resultado. É apenas um contraexemplo à conclusão de que ausência de voo equivale, sozinha, a superioridade total.

| Variante | Vantagem | Restrição que pode torná-la saudável | O que não presumir |
| --- | --- | --- | --- |
| Ray imediato, dano moderado | Resposta precisa e rápida | Linha fina, cobertura, alcance e frequência adequados | Todo ataque precisa de longa preparação |
| Ray com preparação fixa | Ameaça forte anunciada | Direção comprometida e aviso prévio legível | VFX de preparação muda a simulação sozinho |
| Ray carregado | Escolha entre tempo e potência | Exposição, etapa final previsível e recuperação | Carga obrigatoriamente oferece chance de esquiva depois de soltar |
| Channel | Exige manter contato | Interrupção, alcance, giro e custo por pulso | Feixe sustentado é um único hit ou sempre perfura |
| Bolt | Dano via trajetória visível | Tempo de viagem, colisão e possibilidade de erro | Aumentar bastante a velocidade ainda preserva a mesma experiência |

A [discussão oficial da Riot sobre counterplay](https://www.leagueoflegends.com/en-gb/news/dev/quick-gameplay-thoughts-may-14/) distingue respostas táticas e estratégicas e relaciona impacto e oportunidade de resposta. Aplicação proposta aqui: ataques de grande impacto devem expor uma resposta compreensível; não transformar todo disparo comum em uma animação lenta. Cobertura e preparação podem oferecer resposta antes do disparo. Não assumir que dash concede invulnerabilidade: a base atual o usa como deslocamento.

**Experimento recomendado:** comparar Ray atual, linha com preparação fixa e Ray carregado com o mesmo papel de alcance. Registrar acertos/tentativas por distância e movimento, dano efetivo, exposição do atacante, tempo sem poder responder sob controle e compreensão do aviso. Como PvP está desabilitado, alvos móveis e cenários controlados podem testar geometria e timing; conclusões competitivas exigem uma política PvP futura e avaliação separada.

## 7. Modificadores: reutilização técnica não garante combinações saudáveis

O sistema atual oferece um modificador selecionado e comprometido no Press aceito: None, Slow de 50% por 3 s, Stun de 1 s, Silence de 2 s ou DoT de 2 de dano por segundo durante 3 s. Tipos diferentes coexistem; reaplicar o mesmo tipo renova prazo sem somar magnitude. O DoT tem uma agenda por alvo, preserva o próximo tick ao renovar e atribui ticks futuros à aplicação mais recente. Fontes: [ModifierEffects](../Assets/Game/Runtime/Combat/ModifierEffects.cs) e [qualificação V0.2.0.5](Modifier-QualificationV0.2.0.5.md).

| Combinação | Resultado provável pela regra atual | Consequência para o design |
| --- | --- | --- |
| Channel + Stun | Cada pulso que acerta renova 1 s de stun, a intervalos de 0,1 s | Depois do primeiro contato, um alvo sem resposta externa pode ficar continuamente impedido de agir durante a emissão e após o último pulso |
| Channel + Silence | Renova bloqueio das cinco famílias classificadas como spell | Pode impedir justamente a resposta mágica que interromperia o feixe |
| Área pulsante + Slow | Renovação frequente prolonga lentidão, inclusive por até 3 s após o último contato, pelas durações atuais | O tempo de controle relevante excede o tempo dentro do campo |
| Área pulsante + Stun | Se o intervalo for menor que 1 s, a renovação pode manter controle contínuo | Uma nevasca deixa de oferecer saída após o primeiro acerto, contrariando a intenção de negar espaço por escolha de rota |
| Ray imediato + Stun | Controle aplicado sem uma trajetória para reagir durante o voo | Frequência, preparação e duração de controle precisam ser avaliadas juntas |
| Pulsos + DoT | Renovam uma agenda única; não criam três novos ticks independentes por pulso | Não calcular dano como `pulsos × dano total de um DoT isolado`; repetição pode prolongar a cauda do efeito |
| Vários casters + DoT | Compartilham a agenda local do alvo e atualizam atribuição de fonte | Acrescentar casters não equivale a multiplicar o DoT; o comportamento precisa ficar compreensível |

Essas são deduções das regras atuais, não defeitos novos reproduzidos. A matriz 6 × 5 qualifica contratos existentes; não certifica que as trinta combinações são divertidas ou equilibradas.

**Decisão atual por pedido explícito do usuário:** os cinco modificadores ficam disponíveis nas doze definições. Preservar a seleção comprometida e a aplicação existente por contato/pulso; um pulso válido pode renovar Stun ou Silence como já acontece no catálogo de referência. None continua sendo a seleção inicial. Controle forte somente no primeiro contato fica como alternativa futura e não faz parte desta alteração.

A alternativa de controle somente no primeiro contato exigiria estado restaurável por alvo/ativação e um limite definido. Impedir reaplicação pelo mesmo cast não resolve vários casters em sequência; resistência temporária ou retornos decrescentes seriam outro sistema. A escolha atual é expor todas as combinações no laboratório e manter o contrato de referência para regressão.

O carregamento também precisa preservar o momento de compromisso do modificador. Trocar a seleção durante a carga não deve mudar retroativamente um ataque já aceito, a menos que uma nova regra seja especificada e validada.

## 8. Animação e VFX: o contrato precisa ser visível

O [CapsulePawnView](../Assets/Game/Runtime/CapsulePawnView.cs) examinado cuida de apresentação de posse/câmera e recuperação, sem um pipeline de animação de arma nesses métodos. Não há fundamento para prometer que as animações futuras já estarão sincronizadas com o combate apenas por adicionar clips.

Para o Strike atual, a referência nominal é: 0–0,1 s preparando; 0,1–0,2 s ativo; 0,2–0,4 s recuperando. Cooldown termina nominalmente em 0,5 s a partir da aceitação. A animação deve comunicar essas fases; o clip não decide quando o servidor causa dano. O mesmo vale para carga, pulsos e detonação.

| Momento | O atacante precisa perceber | O alvo precisa perceber |
| --- | --- | --- |
| Preparação/carga | Comando reconhecido, força e restrição de movimento | Tipo de ameaça, origem e compromisso de direção |
| Ativação | Liberação e janela ativa | Área perigosa e, quando aplicável, espaço/tempo de saída |
| Contato | Feedback proporcional ao resultado | Origem do impacto e efeito de controle distinguível |
| Recuperação/cancelamento | Quando volta a agir e por que parou | Fim do perigo e oportunidade de resposta |
| Persistência | Campo ainda ativo e próximo término | Limites do campo, pulsos e expiração |

Proposta de integração:

1. Usar fases, ticks e identidades de ativação da simulação para reconstruir o progresso visual. Eventos de animação podem ajudar som e efeitos locais; não concedem dano ou mana.
2. Separar resposta visual prevista de confirmação de dano/morte. Replay ou reconciliação não devem tocar repetidamente impactos, sons, câmera ou números de dano.
3. Ajustar o clip ao tempo mecânico e revisar poses importantes: início, compromisso de mira, contato e saída. Animação lenta de martelo com acerto antes da descida comunica uma regra errada.
4. Manter trajetória de acerto e deslocamento do motor sob autoridade. Root motion, lunge e hitstop exigem integração própria se alterarem posição ou tempo de simulação; pausa visual não deve parar o relógio do servidor.
5. Conferir a câmera isométrica, rampas, bordas, vários pisos, oclusão e múltiplos efeitos. Usar contorno, movimento e som além de cor para distinguir aviso, efeito ativo e resíduo inofensivo.

A [referência oficial de clareza da Riot](https://www.leagueoflegends.com/en-us/news/dev/clarity-in-league/) trata correspondência entre hitbox e efeito, hierarquia visual e ruído. A aplicação acima é uma proposta para este projeto. A nevasca pode parecer volumosa sem esconder sua borda; o feixe pode parecer energético sem aparentar perfurar; o martelo pode ter destroços fora do raio desde que o limite perigoso continue inequívoco.

## 9. Caminho técnico proporcional ao problema

| Recomendação | Evidência e benefício | Custo e alternativa | Verificação exigida ao implementar |
| --- | --- | --- | --- |
| R1. Prototipar slash e thrust antes de generalizar trajetórias | Strike já tem fases, varredura translacional e deduplicação; permite testar duas leituras espaciais | Primeiro ajustar apresentação/extents e revisar origem; arco autoritativo só se a aproximação falhar | Volume, direção, movimento, parede, vítima única e leitura renderizada |
| R2. Acrescentar uma forma radial com altura explícita | Martelo e erupção circular precisam dela; GroundBox atual é box | Extensão de seleção/consulta/validação; alternativa: preservar formas retangulares | Bordas do círculo, altura, piso, visibilidade e equivalência do aviso |
| R3. Implementar uma única área pulsante limitada | CombatArea atual é terminal de detonação única; nevasca precisa de agenda restaurável | Estado, lifecycle, índice de pulso e limites; alternativa: explosão com Slow | Pulsos exatos, entrada/saída, expiração, replay, vida da fonte e excesso de capacidade |
| R4. Separar carga da entrega no menor escopo útil | Charge só libera projétil; corte carregado precisa de liberação melee | Rever captura, hold/release, custos e classificação spell; Ray recebe preparação fixa nesta rodada | Tap curto, release repetido, hold máximo, cancelamentos, foco, recursos e equipamento |
| R5. Especificar política de controle por cadência | Reaplicação renova stun/silence; pulsos elevam continuidade de controle | Estado por alvo/cast ou restrição de conteúdo; alternativa: iniciar sem controle forte | Tempo real sem resposta, reaplicação por fonte e soma entre casters |
| R6. Introduzir suporte mínimo de variantes antes da coexistência | Catálogo exige seis IDs com branches fixos; as doze definições precisam coexistir | Identidade de conteúdo, compatibilidade, UI e seleção conforme P2; protótipos sucessivos servem apenas para comparação inicial | Conteúdo validado pelo servidor, cooldown não reiniciado por troca e definição congelada por cast |

Se `Charge` passar a ser uma política de entrada, conservar a identidade histórica do ID existente ou planejar migração explícita. O comentário do contrato proíbe reciclar IDs de rede; não renumerar os seis slots para acomodar exemplos. A distinção futura entre definição de conteúdo, padrão de entrega e regra de entrada deve resolver uma necessidade observada, não impor agora um editor de grafos.

Cada valor que determina dano futuro precisa estar no snapshot ou ser reconstruível de dados comprometidos: agenda de área, índice de pulso, carga, direção travada, origem e vida de fonte/alvo. Buffers de vítimas não podem virar listas compartilhadas entre cópias. Alterar a seleção ou o catálogo ativo não deve reescrever um projétil ou campo já criado.

Os limites atuais incluem 16 vítimas por ataque de overlap, 4 áreas por ator, 128 áreas globais, 256 projéteis globais, orçamento de 1.024 unidades de trabalho de consulta e 2.048 hits por passe. Não são metas de conteúdo comprovadas. `CombatQueries.Work` inclui consultas auxiliares e visibilidade; um pulso não corresponde necessariamente a uma unidade. Uma tempestade maior pode aumentar candidatos e verificações mesmo sem aumentar o número de áreas.

Para escolher frequência, estimar primeiro `áreas ativas × pulsos/s`, depois medir consultas auxiliares, vítimas, replay, tráfego e apresentação na carga relevante. Não consultar dano a cada frame de renderização nem aumentar limites para esconder overflow. Os critérios de carga existentes continuam em [BuildAndValidation](BuildAndValidation.md).

## 10. Ordem de execução adotada e critérios para ajustar

O checklist P0–P9 da seção 0.4 é a única lista de progresso. A sequência escolhida é referência e recibo inicial, suporte de variantes, sete definições próximas da base, impacto radial, nevasca, carga melee, Ray anunciado, revisão visual e qualificação. Ray com carga variável e giro limitado do Channel foram adiados. A apresentação provisória acompanha cada incremento; P8 reúne a revisão do conjunto.

As propostas podem ser testadas enquanto as pendências de prontidão são tratadas no escopo próprio; não substituem a matriz de capacidade ou a investigação de perdas.

Para cada protótipo, registrar definição, custos, tempos, geometria, política de alvos, cancelamentos, total de oportunidades de dano e resultado esperado antes de ajustar números. Comparar com uma referência simples. Medir dano efetivo por tempo de exposição e por recurso, acertos por distância, frequência de controle e custo com várias fontes. Métricas isoladas, como dano total num dummy imóvel, não medem a experiência completa.

Verificações futuras devem observar falhas reais do contrato: um segundo dano após replay, um pulso após expiração, um tiro liberado com histórico do início da carga ou um golpe atrás do volume anunciado. Aplicar os gates apropriados do [mapa de invariantes](Investigation/Invariants.md) e multiplayer para mudanças de entrada/estado. Apresentação exige conferência renderizada; aprovação de helper ou quantidade de assertions não substitui essa observação.

## 11. Fontes e limites desta entrega

O estudo original registra leitura local dirigida de `CombatContract`, `AbilityCatalogue`, `AbilitySimulation`, `CombatWorld`, `CombatQueries`, `CombatShape`, `CombatArea`, `CombatProjectile`, `CombatHitSet`, `ModifierEffects`, `CombatEffects`, `CombatInputCapture`, `CapsulePawnView`, `ControllerContract` e `RawAbilities.asset`. Nesta revisão foram reconferidos contrato, validação do catálogo, transições, estado, passe de resolução, consultas, identidades de hit, lifecycle de área/projétil, captura e configuração. Não é auditoria integral de todos os caminhos de runtime.

Documentação orientadora: [ProjectContext](ProjectContext.md), [ProductVision](ProductVision.md), [CodeWritingStudy](Investigation/CodeWritingStudy.md), [Invariants](Investigation/Invariants.md), [Modifier-QualificationV0.2.0.5](Modifier-QualificationV0.2.0.5.md), [BuildAndValidation](BuildAndValidation.md) e [ReadinessImplementation](ReadinessImplementation.md). O [estudo inicial de combate](Combat-Skills-StudyV0.2.0.1.md) preserva sua data e propostas originais; o estado atual foi conferido nas fontes acima.

O estudo anterior registra consulta às referências externas em 2026-11-10. Esta continuação não as consultou novamente; usa o código local para decidir o escopo. Elas identificam analogias e critérios de design, sem estabelecer compatibilidade de API, valores atuais de terceiros ou regras obrigatórias para este jogo. Os números da seção 0 são parâmetros iniciais implementados; os checks e execuções curtas não estabelecem equilíbrio competitivo.

O planejamento inicial foi exclusivamente documental. Esta continuação inclui implementação e checks focados, com os limites da seção 0.9; não constitui teste de equilíbrio, qualificação de capacidade ou conclusão da matriz longa.

O recibo documental anterior conferiu 33 links e 143 assets/GUIDs, sem runtime. Esses números pertencem à etapa anterior. Os resultados novos da implementação ficam registrados separadamente para não tratar a pesquisa inicial como execução de código.
