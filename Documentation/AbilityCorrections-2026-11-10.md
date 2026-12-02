# Correções após os ensaios longos

Estado atual: **gate integrado, 2.258 checks, quatro builds e três cargas curtas aprovados**, conforme o [relatório](TestRun-AbilityCorrections-2026-11-10.md). O candidato atual é o recibo `e77397fd3bdf4b6d99c48a2aec659f8d`, digest `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. O parser e seu fixture agora aceitam os 22 campos emitidos pelo InputTrace; o par mixed, comparação e burst passaram com esse candidato. Grenade básica tem confirmações independentes, sem comprovar retroativamente a causa do FAIL histórico. **Falta o aceite Play visual/detalhado**, com fixtures persistentes/móveis e reconciliação observável; seguir a seção inicial do [handoff](Luna-AcceptanceHandoff-2026-11-10.md), sem repetir a sequência aprovada com fonte igual. Capacidade, matriz longa e soak continuam adiados; o texto abaixo preserva o histórico anterior.

## Pedido e implementação

- Roda do mouse percorre todas as definições nos dois sentidos e retorna ao início. Atalhos 1–6 continuam selecionando famílias.
- Slash usa o mecanismo de Arc slash. Charged slash, Spear thrust, Lunge thrust e Weapon spin compartilham a cápsula de arma varrida, com trajetória de arco, extensão/retração ou volta completa. Preservam oclusão e deduplicação de vítimas por ativação. Foram substituídas as implementações anteriores desses exemplos; as famílias de referência continuam disponíveis para regressão.
- Drain e a entrada duplicada Arc slash foram removidos. IDs 40 e 41 ficam aposentados. Restam **26 opções**, sem renumerar as demais.
- Cone breath emite três orbs por pulso, espalhados em 70 graus. Pulso a cada 18 ticks; orb limitado a 24 ticks e 6 unidades, a 15 unidades/s. Vida do canal e dos projéteis são distintas; cada pulso/emissão tem identidade de dano própria. Soltar não apaga orbs já emitidos.
- Projéteis terminam por tempo ou distância. Granada também tem limite de percurso e guardas para valores inválidos. Seu preview usa a equação balística compartilhada, colisões por segmentos e volume de explosão no ponto final.
- Sustained blizzard segue posições válidas do cursor a 3 unidades/s, uma vez por tick, respeitando alcance, solo e cobertura. Soltar encerra a área.
- Bind / Snare dura 120 ticks (2 s). Bloqueia movimento voluntário, salto, dash e lunge; permite ataques e magias. Reaplicar estende um prazo único; morte limpa o efeito. Gravidade e recuperação de colisão permanecem necessárias. UI e recibo de combate incluem o estado.

Protocolo **12**, conteúdo `ability-examples-26-v3`. Players antigos são incompatíveis. Nenhuma cena ou catálogo `.asset` foi editado manualmente.

## Entrada: achado concreto e limite

`CombatCommandDelivery.Prune` apagava comandos cujo tick estivesse à frente do head local. Uma reconciliação para trás podia descartar uma intenção ainda válida. A correção retém o comando, não o envia antes de seu tick e impede uma sequência mais nova de ultrapassá-lo. Continua expirando no tick original mais seis e limpando na troca de vida. Há regressões preparadas para recuo, ordem, expiração e vida.

O gerador de carga agora espera equipamento/modificador confirmados pelo servidor antes de emitir Press, em vez de tratar seleção prevista como recibo. Isso corrige a premissa da coorte legal do ensaio; o servidor continua escolhendo o modificador pelo estado autoritativo. Mixed inclui Bind, portanto seu tráfego mudou. Gates de entrega integral, RAM e tempo não foram relaxados.

**Esses achados ainda não demonstram a causa das perdas históricas.** Os ensaios longos tinham `inputTrace: false`. Não há prova nova de correção de todas as perdas, do p99 de burst ou da pressão de RAM.

## Relatórios posteriores ao recibo documental

O ledger local `TestResults/CapacityQualification/Diagnostic-fe70d94c98f24eb7bdb0838f7a60b74a/ledger.json` registra seis FAIL, quatro INCOMPLETE e três DIAGNOSTIC. Digest ensaiado: `eaede5eaaac89341deb1904fc2f50a4cec3e669de8276ddc0011be6feda27a16`. A indicação anterior de matriz/soak não executados descreve o checkpoint ReadinessHardening.

O soak mixed de 7.200 s registrou 68.419/68.419 aceitações e p99 de 4,18 ms, ainda com `qualification: false`. Um burst baseline teve p99 de 28,72 ms; um impaired perdeu 5.772/33.918 ações. Quatro tentativas pararam no piso de 768 MiB. Mismatch `29|1|4`: Bolt/DamageOverTime no diário de client21, Bolt/None na aceitação. Esses resultados não são da fonte alterada nesta etapa.

## Continuação depois da troca manual para Luna

**Atualização após o gate rápido:** a etapa 2 abaixo foi concluída pelo recibo `f007d77aa5b7464db8e4782f000507cf`; a questão de licença/conexão do batch foi resolvida pela execução na conta normal. Usar o [novo guia](Luna-TestGuide-AbilityCorrections-2026-11-10.md) para a continuidade. A lista abaixo preserva o plano original.

1. Recuperar a conexão do Editor original e conferir Play/compilação. CLI não encontrou Pipeline acessível; MCP aponta para uma pasta antiga e também não conectou. Não trocar o projeto atual pela pasta antiga. Parar original e clone antes de importar C# e manter Packages compatíveis.
2. Compilar e executar checks rápidos, incluindo `ability-example`, `ability-next`, `modifier` e `input-timing`. Novos casos cobrem roda completa, IDs aposentados, Bind, pulsos e trajetória, além de acompanhamento idempotente do campo. A matriz standalone passa a exigir 36 pares e três sobreposições: 39 casos e 42 ativações por cliente, além da preparação. Corrigir falhas antes de avançar.
3. Fazer probes curtos host/clone e conferir renderização: roda nas 26 opções, cinco armas, cone com impactos/término, granada com cobertura, Blizzard seguindo/soltando e Bind permitindo ataque/bloqueando dash. Conferir morte, soltura, deduplicação e reconciliação dos transientes.
4. Gerar endpoints correspondentes antes dos runners standalone. Validar observação sem/com trace em dois clientes; depois escolher a menor reprodução curta que manifeste perdas. Preservar toda a coorte e decisões observadas. Não iniciar outra matriz longa ou soak automaticamente. Não reduzir piso de RAM ou metas nem fechar processos alheios ao ensaio.

Verificações desta etapa: leitura dirigida, busca de referências removidas e `git diff --check`. Não constituem compilação ou execução funcional.
