# Implementação do plano de prontidão

Data inicial: 2026-11-09. Autorização: o usuário aprovou o plano e pediu a implementação conforme os padrões do projeto. **Prontidão ainda pendente.**

O [plano aprovado](ProductionReadinessPlan.md) e o [recibo da avaliação inicial](Evidence/ReadinessAudit-2026-11-09/assessment.json) permanecem como origem do trabalho. Os números daquela avaliação não são resultados da fonte modificada.

## Incremento 1: confiança nas verificações

- O analisador de tempo exige schema, coorte não vazia, identidade única, payload disponível correspondente, recibo do sanitizador, validade de seis ticks e cronologia monotônica consistente. Uma falha invalida o resultado anterior antes da análise.
- O validador de metadata exige exatamente um GUID válido, sem duplicação ou arquivo órfão.
- O perfil Qualification da análise de carga exige entrega integral dos comandos legais. O perfil Diagnostic conserva o limiar histórico, com rótulo explícito; recuperação deliberada não recebe aprovação lossless por associação.
- O runner de carga exige os relatórios de desempenho e os diários autoritativos. Ausência de coleta impede PASS. O encerramento conserva erros tardios e identifica término forçado.
- Builds são produzidos em staging, com manifesto invalidado antes da geração e inventário SHA-256 de todos os arquivos publicados. Os runners verificam fonte, variante, revisão do Editor, runId e arquivos efetivamente executados.
- O comando `Invoke-ControllerVerification.ps1 -Full` acrescenta autoridade, combate impaired, modificadores baseline/impaired e a matriz de tempo. O recibo distingue esse escopo de capacidade, interação do release e outro PC.
- XML é conferido por nós de casos/falhas e totais correspondentes, incluindo casos omitidos ou skipped.
- Os dois modificadores `new` redundantes foram removidos do SDK embutido, sem alterar nome/tipo da propriedade. ParrelSync ignora entradas vazias e não tenta criar links para as duas pastas opcionais ausentes.

## Evidência nova, até este incremento

O teste inicial de 15 controles detectou 11 falhas nos verificadores antigos. Após as correções, os 15 passaram. A ampliação para 27 controles, incluindo artefato adulterado, manifesto falho, fonte divergente, diário ausente e XML inconsistente, também passou. Os controles positivos continuam aprovados. São testes das ferramentas, não de gameplay.

O comando `unity recompile` no Editor original retornou compilação concluída, zero erros e zero avisos na primeira conferência das correções de build/SDK/ParrelSync. Alterações posteriores ainda exigem a compilação e os gates do candidato final.

O perfil em [qualification-profile.json](../Scripts/CI/qualification-profile.json) fixa os orçamentos antes dos ensaios. A máquina de referência tem 12 processadores lógicos e aproximadamente 16 GiB de RAM instalada; com os dois Editors abertos havia aproximadamente 4,7 GiB livres na consulta inicial. O piso de RAM permanece 768 MiB. Os orçamentos adicionais são critérios deste candidato, não resultados medidos nem metas históricas atribuídas ao usuário.

Os journals de smoke têm armazenamento fixo para os ensaios longos: até 8.192 requisições por cliente, 262.144 comandos únicos no sanitizador e 131.072 aceitações no servidor. Esse armazenamento é exclusivo dos testes; a memória real e qualquer overflow continuam sendo critérios de execução. O ensaio de 2 h usa mixed; burst de 2 h não está qualificado por essas capacidades.

## Trabalho obrigatório em andamento

Preparar o checkout independente; executar os gates e os players; localizar a perda com observação limitada; aplicar a correção demonstrada; completar a matriz e o soak; testar o release comum renderizado; verificar logs por fase. A reprodução em segundo PC físico depende daquele ambiente e ainda não foi executada. O CI remoto ainda precisa de execução real; a limitação do plano GitHub para proteção permanece.

Nenhum campo pendente desta seção deve ser interpretado como PASS. Os próximos incrementos devem registrar a revisão e os digests realmente ensaiados, incluindo falhas e tentativas incompletas.

## Incremento 2: observação limitada e primeira execução independente

O checkout independente `candidate-baseline`, revisão `6647ef2`, foi criado sem Library ou players herdados. Seus oito XMLs registram novamente 1.766 casos e zero falhas. O gate completo terminou FAIL antes dos cenários multiplayer: a publicação do servidor encontrou um handle de diretório mantido pelo Windows/Unity e não conseguiu renomear o staging. O manifesto foi marcado failed. Essa tentativa permanece preservada; não qualifica os quatro players ou o multiplayer.

A correção de publicação mantém staging novo, copia e confere cada arquivo, e publica o manifesto completo por último. O diretório aberto pelo Editor não precisa ser renomeado. A nova fonte exige nova geração dos quatro players.

A observação `-InputTrace` é opcional e exclusiva de smoke. Ela coleta geração/captura, serialização, janelas submetidas/recebidas, decisão da fila, consumo/descarte, sanitização e aceitação/rejeição. O SDK expõe callbacks locais somente com CAPSULE_SMOKE_TESTS. Não há campo novo no wire, RPC novo ou mudança na decisão de validade. A aplicação copia os bits antes de decodificar; falha do observer é contada e invalida a coleta.

O observer retém até 2.097.152 eventos no servidor e 65.536 por cliente. O runner confere tamanho real do registro, memória total ≤512 MiB, sessão, drops e falhas de callback. A gravação ocorre durante o encerramento controlado, fora da simulação. O analisador lê os CSVs por streaming, mantém toda a coorte e distingue decisão observada de intervalo não localizado. Relação de cabeçalho de janela não é identidade de pacote físico.

O teste das ferramentas agora tem 31 controles aprovados, incluindo observação sem captura, collector com perda e payload congelado alterado. O controle de perda da carga usa 99 aceitações válidas para 100 emissões: o perfil Qualification deve rejeitá-lo. Também há uma suíte Editor adicional com quatro casos para a desserialização de pastas opcionais do ParrelSync; os oito grupos de gameplay/SDK permanecem intactos.

As verificações com processos e a avaliação do overhead da observação ainda estão em execução/preparação. Não foi atribuída causa às dez perdas históricas nem declarada uma correção de entrega.

## Incremento 3: gates de capacidade e retomada funcional

Na revisão `3bdbdfb`, os nove XMLs registram 1.770 casos aprovados e as quatro variantes foram produzidas com manifesto completo, mesmo runId `4bc94ec1d4194c34b43aa1028c851b1a` e digest `eed0385de821987415b58ed53a41cc25db827b64c0ede69e154510105a9339bb`. O wrapper terminou FAIL por um defeito próprio de leitura de XML: no PowerShell, o atributo `name` ocultava a propriedade `Name` do elemento. O acesso foi corrigido para `PSBase.Name` e o controle positivo agora inclui um atributo `name`. A tentativa falha permanece registrada.

Os players daquela revisão passaram na inspeção das assemblies comuns, movimento com dois clientes separados, negação de protocolo/configuração/conteúdo, limpeza e reconexão, e combate baseline com seis aceitações por cliente. Recibos locais: `TestResults/Standalone/7a9a485c3020426591223434356dd158` e `TestResults/CombatStandalone/631c37e138fa41fb80db542efe32f3b3`, dentro do checkout independente. Isso ainda não é a execução completa da fonte posterior.

`Invoke-CapacityQualification.ps1` executa progressão, matriz repetida e soak sequencialmente. Cada tentativa entra no ledger antes de iniciar e qualquer falha impede a etapa seguinte. `Test-LoadQualification.ps1` aplica os orçamentos fixos, exige fonte correspondente, coorte completa, cobertura temporal, métricas de CPU da máquina inteira e entrega integral. Um relatório Diagnostic, Recovery ou com observação ligada não substitui qualificação sem observação.

`Compare-InputObservation.ps1` compara cargas equivalentes com observer desligado/ligado e recusa overhead acima do limite ou coleta incompleta. Os controles das ferramentas foram ampliados para **45 casos aprovados**, incluindo excesso de CPU/latência, falta de amostras, RAM abaixo do piso, duração insuficiente, outra fonte e perda da coorte observada. São verificações das ferramentas; overhead e capacidade reais continuam pendentes.

A consulta real ao GitHub retornou **zero runners cadastrados**. O workflow agora separa a qualificação longa em um job opcional de até 360 minutos, depois do job funcional. Preparar YAML não equivale a executar CI; não foi instalado serviço persistente, alterado plano nem modificada a visibilidade do repositório.

A tentativa completa `d50683e3614f4b839083d669c0f6dd7d`, revisão `e283c1c`, conservou os nove XMLs aprovados, mas revelou outro caso da publicação: o diretório de destino de um servidor já produzido também pode permanecer aberto. O gate terminou FAIL antes dos cenários. A correção mantém esse diretório, isola somente arquivos obsoletos dentro de Build, sobrescreve e confere cada arquivo do staging e valida o inventário completo antes de publicar o manifesto. Não há renomeação de diretório nem remoção recursiva. A fonte corrigida precisa repetir o gate.

## Incremento 4: consoles, retenção de falhas e CI temporário

Após preservar as mensagens antigas, a compilação estrita do Editor original retornou zero erros/avisos. O clone foi fechado sem alterações de cena, teve Packages copiado para backup e sincronizado pela API ParrelSync, e foi reaberto. A comparação daquele momento encontrou 469 arquivos correspondentes e nenhuma diferença. A observação posterior, com ambos fora de Play, encontrou zero erros e zero avisos nos dois consoles; os três avisos antigos de starvation eram da sessão Play encerrada, não eventos novos durante o repouso. Os Editors foram fechados sem salvar ou descartar alterações para liberar RAM dos ensaios. Formatação posterior do arquivo novo de diagnóstico do SDK não altera seus tokens e ainda deve ser propagada ao clone.

Na revisão `2833143`, as quatro variantes foram novamente publicadas sobre os destinos existentes, com runId `36f6791ccdef472cbb2f6d1e27fe4535`, e a inspeção comum foi aprovada. Os cenários seguintes estão em execução. A revisão final posterior deve repetir o workflow; não se transfere esse resultado por associação.

O wrapper agora cria recibo INCOMPLETE antes do Editor, grava o log em caminho exclusivo por runId e registra revisão, digest e fase da falha. Os logs batch das primeiras tentativas usavam um caminho reutilizado; parte deles foi sobrescrita pelos ensaios seguintes. Permanecem os recibos das falhas, os registros deste diagnóstico e os stagings; não se declara retenção integral desses logs antigos. O parâmetro `-EditorAllocationDiagnostics` permite obter callstacks dos avisos nativos de alocação, sem classificar antecipadamente sua origem.

Os controles agora somam **46 casos aprovados**; o novo caso impede aceitar um journal que omite parte da coorte presente na telemetria por cliente. O runner distingue perda legal demonstrada (FAIL) de falta de coleta/recursos (INCOMPLETE).

Foi registrado um runner temporário e efêmero para uma execução real do workflow privado, sem serviço Windows. O arquivo oficial `actions-runner-win-x64-2.338.2.zip` foi verificado pelo SHA-256 `a1f17aa987fc8158bc7521d284912267a0d01b7c2c4684b33c86783b5e8221cc`. O registro e o YAML ainda não são um resultado de CI; a execução e a remoção do registro devem ser conferidas.

O gate Full agora exige a negação de uma conexão real por endereço não loopback **da própria máquina**; a descoberta aceita apenas IPv4 de interface local ativa e não sonda outro host. Sem endereço aplicável, o gate não declara autoridade completa. A aprovação automática inicialmente recusou o push por exigir autorização explícita para enviar a fonte privada ao GitHub. O usuário autorizou esse destino; a branch foi publicada e o [PR de revisão está em draft](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/pull/2). O source check remoto da revisão `72c0e6b` passou. O workflow Unity aguarda o runner, mantido parado para não disputar recursos com os cenários locais.

A matriz de tempo também passa a manter recibo exclusivo por runId, contagens esperadas, resultados parciais e status INCOMPLETE/FAIL/PASS. O arquivo de conveniência `timing-matrix.json` agora contém esse objeto, em vez de uma lista sem status; não há consumidor mantido da lista antiga. Um perfil inicial que falha não deixa um PASS anterior no lugar do resultado atual.

## Incremento 5: execução funcional completa e primeiro CI Unity

O gate local `36f6791ccdef472cbb2f6d1e27fe4535`, revisão `2833143`, terminou PASS com 1.770 casos, quatro builds, inspeção comum, movimento/lifecycle, 30 cenários de autoridade, combate baseline/impaired, duas matrizes de 33 cenários por cliente e 43/43 pedidos de tempo (12 a 60 FPS impaired, 12 a 30 FPS e 19 a 15 FPS). A fonte permaneceu limpa. A negação real não loopback ainda não fazia parte desse wrapper; ela é obrigatória na revisão posterior. Esse PASS não inclui capacidade, interface comum ou outro PC.

O [primeiro workflow Unity executado](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42709123372), revisão `ef9509f`, terminou FAIL. Seus 1.770 casos passaram, mas a raiz automática do runner tinha 104 caracteres: dois caminhos necessários atingiram 262 e 265 caracteres, e o Mono não conseguiu abri-los. Na raiz independente anterior, esses caminhos tinham 255 e 258 caracteres. Os avisos nativos de alocação apareceram depois do aborto; a origem não foi atribuída a gameplay. Os relatórios foram publicados pelo workflow e o log bruto permanece local, fora da documentação compartilhada. O runner efêmero encerrou e removeu seu registro/credenciais.

A correção de ambiente prepara um checkout independente curto de um commit exato, dentro da área do próprio runner. Compartilha somente os objetos Git; não copia Library, players ou relatórios. `Test-Environment.ps1` recusa raízes acima de 97 caracteres antes de abrir Unity. A configuração global de caminhos do Windows não foi alterada. A próxima execução deve comprovar esse procedimento e a negação não loopback.

## Incremento 6: publicação de controles e validação inicial do observer

O [segundo CI Unity](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42711070541), revisão `99ce82e`, comprovou a raiz curta de 73 caracteres, 1.770 casos e quatro builds. A negação real não loopback passou. A tentativa terminou FAIL durante o cenário 17 de autoridade: `Set-Content` falhou ao reabrir `attack.json` enquanto o consumidor consultava o arquivo; o arquivo ficou vazio. O erro era do coordenador do ensaio, não uma aceitação indevida demonstrada. Compilação teve zero avisos/erros C#, sem `DirectoryNotFoundException` nem avisos JobTempAlloc nesse build.

Os comandos entre processos agora são gravados em arquivo temporário exclusivo e publicados por move/replace atômico, com espera limitada para o leitor Windows liberar o arquivo. O conteúdo anterior não é truncado. O teste concorrente confirma que o leitor recebe somente um dos dois comandos completos. O uso de `NullString` evita o binding de `$null` como caminho vazio no PowerShell 5.1. Com os mesmos players verificados e o coordenador corrigido, os 30 cenários de autoridade e a negação não loopback passaram. Erros novos também registram stack e posição do script.

O controle inicial do observer encontrou primeiro uma conversão inválida de SwitchParameter para int, antes de iniciar peers. A conversão foi corrigida para bool e depois int; a tentativa falha foi preservada. Na repetição com dois clientes, burst, 15 FPS e 120 s, foram aceitos 526/526 pedidos sem observer e 524/524 com observer. A trilha reteve 524 identidades, sem drops, falhas de parsing ou callback. A média forward foi 0,4700 ms sem e 0,3908 ms com observer (−16,86% nesta comparação). Isso é variação da comparação sequencial e **não comprova que observar torna a simulação mais rápida**, nem estabelece um limite causal para qualquer população.

Esses ensaios usaram players da revisão `99ce82e` e ferramentas de desenvolvimento ainda não commitadas, fora daquele checkout. O recibo `development-context.json` os marca como inelegíveis para a qualificação final; os resultados não são transferidos para a revisão posterior. O gate final agora recusa essa mistura de checkout do runner e dos players. Seus testes incluem um controle positivo e a rejeição explícita de ferramentas de outra árvore.

O verificador de tempo exige também a duração efetiva da pausa (tolerância de medição de 2 ms, sem alterar os seis ticks de validade) e a sequência exata pedida pela matriz. O novo negativo recusa uma pausa de 500 ms que não ocorreu. A reanálise em cópias dos 43 casos reais anteriores aprovou as durações e a sequência; os originais foram preservados. Os controles das ferramentas agora somam **51 casos aprovados**.

A conferência do 31º cliente passa pelo mesmo monitor de RAM, ownership e erros durante a espera; o piso não fica suspenso naquele intervalo. Saídas Diagnostic usam rótulo DIAGNOSTIC também no texto do console. O usuário informou que somente este PC está disponível: reprodução em outro PC físico permanece não executada. A revisão final ainda precisa repetir CI, controles do observer e todos os gates locais aplicáveis.
