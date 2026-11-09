# Reexame dos registros de 30 clientes

Data: 2026-11-09. Tipo: análise retrospectiva de evidência arquivada, sem executar o jogo ou ferramentas antigas.

## Origem e coorte

O ZIP [input-fix-validation](../Evidence/V0.2.0.7/README.md) tem SHA-256 `3f4c9bced4cbef5690301af4558ce6018fa8d50df344931bf180f170ab38806b`. A execução selecionada é `ea5a96f56b034a47a3e35498e096b6b3`, sob `Runs/CombatLoad/`.

Seu result.json registra release 0.2.0.7, 30 clientes, 120 segundos, modo burst e clientes a 15 FPS. Os parâmetros de simulação de latência, jitter e perda estão em zero. Esses parâmetros não demonstram ausência de contenção, atraso de agendamento ou perda de transporte.

A identidade de fonte é `cda64c8639a5da43740b853eefac79457b7ab1feab15e64fae91a1d814481136`; ela pertence à base anterior à migração. O reexame não qualifica o checkout atual.

## Procedimento executado

1. Conferir o hash do ZIP e a identidade declarada da execução.
2. Ler 32 diários de requisições: 30 com registros e dois vazios, client31 e server. Os vazios foram mantidos na contabilização das fontes.
3. Formar a chave `actor|life|sequence` para cada requisição e aceitação.
4. Rejeitar identidades emitidas, aceitações ou ativações duplicadas; conferir que cada aceitação pertence à coorte e preserva o tick original.
5. Buscar as dez chaves sem aceitação no diário do sanitizador, filtrado por Press.
6. Comparar os totais derivados com action-reliability.json e registrar tamanho/hash das 36 entradas selecionadas.

## Resultado

| Verificação | Resultado |
| --- | --- |
| Requisições únicas emitidas | 7.876 |
| Aceitações únicas | 7.866 |
| Requisições sem aceitação | 10 |
| Dessas dez, observadas no sanitizador | 0 |
| Identidades emitidas/aceitas ou ativações duplicadas | 0 na coorte examinada |
| Tick original de cada aceitação | Correspondente ao diário de emissão |
| Totais versus relatório histórico | Correspondentes |

As dez identidades estão no [CSV derivado](Inventory/thirty-client-missing-requests.csv). Elas pertencem a nove clientes; client6 tem duas. A lista não estabelece um padrão causal. O [recibo do reexame](Inventory/thirty-client-ledger-review.json) registra perfil, identidades e hashes das entradas.

## O que permanece desconhecido

A ausência de recibo no sanitizador delimita a observação. Não distingue falha de captura, serialização, transporte, seleção de janela, decodificação ou fila nativa. As trilhas nativas do diagnóstico anterior não estavam presentes nessa release final; não se pode transplantar a conclusão de outra execução para cada uma destas identidades.

O analisador histórico de carga instrumentada acompanha o owner 001. Reutilizá-lo sem ampliar seu escopo não explicaria automaticamente as perdas dos demais owners. As [candidatas catalogadas](LegacyToolsReview.md) ajudam a desenhar uma investigação, mas não recuperam uma etapa que nunca foi observada nesta execução.

## Próxima investigação técnica

Antes de alterar código ou repetir a carga, definir quais estágios precisam de observação por identidade, quais owners serão cobertos e como medir perda de eventos ou custo dos observers. Usar controles positivos e preservar o prazo original dos comandos. Em seguida, propor uma reprodução limitada ao problema observado, com critérios próprios e sem relaxar o gate original ou o piso de RAM.

Os perfis longos, mistos, com degradação e a qualificação de entrega sem perdas para 30 clientes continuam pendentes, conforme a [validação original](../Input-Fix-ValidationV0.2.0.7.md).
