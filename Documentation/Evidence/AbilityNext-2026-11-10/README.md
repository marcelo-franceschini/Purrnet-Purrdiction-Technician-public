# Recibo curto: 16 habilidades adicionais

Data: 2026-11-10. Estado: **pronto para revisão manual**, sem qualificação ampla. Fonte: checkout modificado sobre `847fb7aa9de92c23bd3cff465222384e617ea28f`, Unity 6000.6.8f1, SDK fixado sem alterações nesta rodada. Identidades e resultados estão no [assessment](assessment.json); o [plano atualizado](../../abilities-next-implementation-plan.md) registra regras e retomada.

São 28 habilidades selecionáveis, incluindo N01–N16, e cinco escolhas de modificador para cada uma. Protocolo 11, conteúdo `ability-examples-28-v2`; configuração `ffef82564b0c9867cc4144da9f2faf20ba55bfda62e5036d58d02f1052a4216a`. O digest da fonte final é `f36d8cbb2943815ad4268cd992698890f62c6667d9ff132d91e95b2346231aa5`. Fonte/configuração não são hash de player: não foram feitos builds novos.

## Procedimento e resultados

1. Preservar o trabalho existente e criar cópia local de Assets/Game antes da extensão. Conferir a base rápida de exemplos/combate/equipamento/modificadores. Parar Play nos dois Editors antes de mudar scripts; preservar GUIDs e SDK.
2. Implementar os mecanismos compartilhados e estender os checks mantidos. Recompilar original e clone; ambos concluíram sem erros. Executar as suites rápidas no original em Edit Mode. Resultado final: **2.037 checks aprovados**, com JUnit local em `TestResults/*-checks.xml`; 223 são de exemplos e 44 da nova suite. As 140 combinações de seleção/compromisso são verificadas, sem alegar 140 combinações completas de efeitos em multiplayer.
3. Iniciar original como host e clone ParrelSync como cliente independente, em loopback na mesma máquina. Conferir identidade igual, dois peões e posse 001/002. UI de ambos: 28 opções em Abilities e cinco em Modifiers. Probes usam dispositivos de entrada isolados e o caminho normal de seleção/LMB; os recibos leem o estado do servidor, sem enviar comandos por esse canal.
4. Exercitar ao menos um cast de cada definição nova: fan 24, homing 18, retorno 20, granada 25, Ray carregado 40, giro 22, cone 9 em três pulsos, trap 25, anel 20, sustentada 24 em seis pulsos, Drain 12 em três, arco 20, lunge 20 e feixe limitado 18 em seis. Perfuração e ricochete têm fixtures adicionais abaixo. Sustentada cancelada por Release após 1.45 s: um pulso/4 de dano, fase Ready depois da observação. Totais são dos cenários executados, não duração máxima de todos os canais.
5. Rodar o probe de ponteiro/teclado da UI no host: seleção sem tiro, arraste sem ataque, Bolt com 15 de dano, ajuda capturando movimento/ataque, RMB inerte, escudo passivo, cancelamento de carga pela troca e posse/HUD estáveis. **PASS**. Captura local do laboratório inspecionada; apresentação segue provisória.
6. Observar Console, parar clone e depois original; executar a regressão rápida final em Edit Mode. Ambos ficaram parados, sem compilar, na cena salva ControllerLab sem dirty. Integridade de metadados: 153 entradas/153 GUIDs, índice Git conferido. Conferência final: 128 links locais resolvidos em sete documentos, diff sem erros de whitespace, 11 relatórios JUnit com 2.037 casos e zero falhas. O digest foi reconferido após salvar os assets. Checks de fonte/documentação são distintos de runtime.

### Perfuração e ricochete

A fixture temporária usa três dummies estáticos na mesma linha, com dois antes de uma parede e um depois. O servidor reposiciona os alvos pela API do Editor; a parede equivalente existe nos dois processos. O peão usa seleção normal e LMB, com observação autoritativa. `PiercingBolt` causa 15 em cada alvo anterior e zero no posterior; [posições e contagens](piercing.json). O primeiro alvo foi atravessado, não apenas atingido por uma área. A fixture não foi salva na cena e desapareceu ao sair de Play.

Acrescentar uma parede atrás da fonte exercita ida/volta do ricochete. Foram observados dois ricochetes e percurso de 14.8771954 unidades, sem reiniciar vida/distância nem repetir dano por vítima; o probe de dano também passou. [Resultado resumido](ricochet.json). Não é uma matriz de todas as inclinações/cantos possíveis.

### Observações preservadas

O primeiro probe de PiercingBolt no host disparou a definição anterior porque sua janela de seleção era curta demais. O recibo FAIL foi preservado; o harness agora espera confirmação local e autoritativa da definição antes do ataque. O novo caso passou com PiercingBolt confirmado.

O primeiro probe de anel esperava dano num dummy exatamente no centro. O resultado zero corresponde ao centro seguro especificado; a expectativa do harness estava errada. Foi mantido o FAIL original e acrescentada mira com offset de 1.5 unidade para colocar a faixa sobre o dummy: 20 de dano, um único hit.

Não houve novos erros de runtime na janela observada. Foram preservados **três warnings de input starvation** do cliente ao longo das sessões curtas, com timestamps no assessment. Na última janela Play: host zero erros/zero warnings, clone zero erros/um warning. O buffer histórico da CLI ainda contém exceções da sessão recuperada anterior; ele não representa contagem atual do Console. Não declarar uma janela inteira sem warnings.

## Limites e continuidade

A verificação usa dois processos no mesmo PC, sem impairment deliberado, novos players ou ambiente de produção. Os recibos curtos não qualificam todas as combinações de alvo/modificador/replay, capacidade, redistribuição de RAM ou outro PC. Gate completo, builds, matriz, carga e soak continuam adiados conforme o pedido do usuário.

O lunge aplica curva horizontal pelo CharacterController; a curva atual é linear. A ferramenta de autoria suporta clips genéricos com curvas explícitas de Transform, sem usar Animator.deltaPosition como autoridade. Nenhum clip real ou VFX final foi integrado/aprovado. Os checks verificam amostras imutáveis/hash, avanço e bloqueio por parede; a revisão artística e o teste manual continuam pendentes.

Abrir ControllerLab no original e pressionar Play para testar. Iniciar o clone depois, se desejado. Usar dropdowns Abilities/Modifiers e LMB; segurar/soltar para cargas, manter para canais. A próxima ação é receber os relatos do usuário e ajustar os protótipos antes da qualificação longa.
