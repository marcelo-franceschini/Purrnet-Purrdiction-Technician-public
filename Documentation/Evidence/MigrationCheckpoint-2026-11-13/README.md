# Checkpoint local de evidência e recuperação

Preparado em 2026-11-13, America/Sao_Paulo. **Estado deste recibo na preparação: LOCAL_ONLY, sem staging/commit/push.** O usuário autorizou preparar o checkpoint; a publicação é uma etapa separada do [plano de commits](COMMIT-PLAN.md) e exige conferir a revisão remota/LFS. Este recibo registra a coleta local, não detecta publicações posteriores. **Prontidão do jogo: INCOMPLETE.** Nenhum teste Unity ou prompt de outro modelo foi executado nesta preparação.

## Conteúdo e dependência obrigatória

| Arquivo | Função |
| --- | --- |
| [evidence.zip](evidence.zip) | 3.459 entradas novas/alteradas: recibos, trilhas de teste, dados de capacidade, capturas do jogo e fontes/snapshots |
| [manifest.json](manifest.json) | Caminho, tamanho e SHA-256 de cada entrada; seleção da base e mapa dos links do relatório |
| [verification.json](verification.json) | Recibo de integridade dos arquivos, com escopo e limitações |
| [fixture-provenance.json](fixture-provenance.json) | Conferência de fontes históricas explicitamente identificadas por fixtureSha256 |
| [COMMIT-PLAN.md](COMMIT-PLAN.md) | Dois conjuntos propostos para publicação, ainda sem staging/commit/push |

Este é um arquivo **incremental**, dependente do [ZIP anterior](../AbilityAcceptance-2026-11-11/evidence.zip) e de seu [manifest](../AbilityAcceptance-2026-11-11/manifest.json). Foram verificadas 786 entradas selecionadas já presentes nessa base, sem copiá-las outra vez. Base e complemento preservam **4.245 entradas selecionadas**; isto não é a contagem total dos dois ZIPs nem backup integral do computador.

| Arquivo | Bytes | SHA-256 |
| --- | --- | --- |
| Novo evidence.zip | 66.016.111, aproximadamente 62,96 MiB | 5185f074579f967994f782321a7ce0e31f8abc01cbe00c629d74a9949074cf25 |
| evidence.zip da base de 11/11 | 18.686.914 | 30217f5e6c2c88fafb67b8869b1079bb848e1eab5554134be5fba2c3bc6e6902 |

A árvore original e os arquivos publicados anteriores não foram alterados. O complemento contém 186.936.511 bytes antes da compressão. Os ZIPs usam os atributos Git LFS existentes; a disponibilidade remota do novo objeto ainda não foi testada porque não houve publicação.

## O que o checkpoint preserva

- O [relatório acumulado](../../TestRun-AbilityCorrections-2026-11-10.md), seus casos PASS/FAIL/INCOMPLETE e a fonte registrada.
- Progresso funcional de Bind, Blizzard, ConeBreath, Grenade, armas/troca e lifecycle, sem transformar essa coleta em nova aprovação.
- Tentativas de capacidade, incluindo paradas por RAM, divergência de roster e o diagnóstico de 30 clientes com 87 ações ausentes e CPU acima do orçamento.
- Recibos, trilhas e arquivos de suporte selecionados por referências/IDs de execução e dependências. Nem todo diretório de TestResults foi copiado.
- As fontes atuais e doze fontes históricas em subpastas das fixtures, além do perfil de qualificação e uma síntese de validação no instante da coleta.
- A observação exploratória do usuário de que o jogo parecia utilizável, algumas armas foram experimentadas e apareceram no host, sem afirmar completude ou perfeição.

Fonte do jogo: **17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61**. Base Git: **6a8b760cc68ba248ea81b9b8475ee71f8b2a6e40**, branch fix/readiness-hardening. O código-fonte versionado é recuperado pelo Git; players/executáveis não fazem parte deste ZIP.

Prefixos do complemento:

- host/TestResults: origem na raiz principal;
- clone_2/TestResults: origem no peer clone_2; não presumir que owner/papel permaneceu constante entre execuções;
- workspace/Documentation: snapshots do relatório, síntese e fixtures;
- workspace/Scripts: somente o perfil de qualificação, como dado de referência.

Snapshots dentro do ZIP são históricos. Para decisões e autorizações posteriores, usar a documentação corrente do checkout, não executar instruções de um snapshot antigo.

## Cobertura e lacunas preservadas

As 32 referências novas do relato de continuação possuem ao menos uma origem preservada: **31 na raiz principal e uma contraparte de mesmo nome no clone_2**. O arquivo host/TestResults/AbilityAcceptance/weapon-spin-client.png continua ausente. A captura encontrada foi preservada como clone_2/TestResults/AbilityAcceptance/weapon-spin-client.png, SHA-256 43fb69d333bf1bf196b41ea01260611c9802e55f667d9d10fd6431d1304b73a6.

A inspeção mostrou uma captura do jogo, sem comprovar a fase ativa de WeaponSpin. Não afirmar identidade byte a byte com um original host ausente nem reclassificar o resultado visual. O mapa de origens está no manifest.

A conferência de fixtureSha256 identificou **34 referências, 26 com fonte exata preservada e oito sem correspondência, distribuídas em cinco hashes históricos**. Uma versão antiga de Bind foi recuperada da subpasta Before-InputTimingCorrections. Os cinco hashes restantes não foram encontrados na seleção/base nem na busca limitada de 737 arquivos-fonte locais; não foram fabricados. Os recibos originais permanecem intactos, inclusive os que registram PASS. Essa lacuna limita reprodução exata desses ensaios; não é uma execução nova nem uma reclassificação automática de gameplay.

Os links históricos a logs brutos de Editor e a SceneRecovery ficam fora da seleção por política de retenção. Eles estão classificados no manifest/recibo, sem alegação de recuperação. O mapa de diretórios representa arquivos selecionados; não afirma cópia integral de cada diretório.

## Integridade conferida

- Cada uma das 3.459 entradas do complemento foi reaberta e conferida por tamanho e SHA-256.
- As 786 entradas selecionadas da base também foram reabertas e conferidas.
- Nomes de membros foram verificados contra duplicação, colisão de maiúsculas/minúsculas, caminhos absolutos e travessia.
- Arquivos textuais passaram por busca de padrões de credenciais. Isso não constitui auditoria abrangente de segurança.
- O hash do relatório e das oito fixtures preexistentes deve continuar igual ao inventário anterior; o recibo de preparação não autoriza modificar esses arquivos.
- O resultado PASS em verification.json significa **integridade do checkpoint**, não prontidão funcional, capacidade ou produção.

## Recuperação após eventual publicação

1. Obter a revisão Git aprovada com os dois commits e os objetos LFS indicados no manifest.
2. Conferir os hashes dos dois ZIPs antes de extrair.
3. Extrair para um diretório isolado, mantendo host, clone_2 e workspace separados. Não sobrescrever cenas, TestResults existentes ou arquivos do checkout.
4. Usar manifest.json para localizar arquivos na base ou no complemento e verificar seu SHA-256. Para fonte de fixture histórica, consultar também fixture-provenance.json.
5. Ler a documentação corrente e seu estado de validação antes de abrir/controlar Unity. Arquivos .cs/.ps1 arquivados são evidência e não devem ser importados automaticamente para Assets ou executados.
6. Validar conta, licença, projeto, versão e instância antes de retomar qualquer tarefa autorizada.

Excluídos: executáveis, players, Library/Temp/cache, backups de cenas não salvas, logs brutos de Editor/runtime/licença, credenciais/perfis dos fornecedores, conversas privadas e bancos de memória. Este checkpoint não transfere logins, ativações Unity ou esta conversa para outra máquina.
