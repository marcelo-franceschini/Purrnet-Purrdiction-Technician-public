# Implementação do plano de prontidão

Data inicial: 2026-11-09. Autorização: o usuário aprovou o plano e pediu a implementação conforme os padrões do projeto. **Prontidão ainda pendente.**

O [plano aprovado](ProductionReadinessPlan.md) e o [recibo da avaliação inicial](Evidence/ReadinessAudit-2026-11-09/assessment.json) permanecem como origem do trabalho. Os números daquela avaliação não são resultados da fonte modificada.

## Estado atual e decisão

Atualização: 2026-11-10 UTC, após as verificações interativas e a restauração dos Editors. **INCOMPLETE: a base ainda não está aprovada para produção.** O candidato executado é `8a667979cfac7ccdcf33ea571f8cfbb5527df881`, com digest `7dfcf91d5dc3d864bfcff539f3fbbe6a0c8242c18284ab89f1eb2caf58970461`. A documentação posterior não constitui nova execução de runtime.

| Camada | Resultado atual |
| --- | --- |
| CI real, builds e regressão funcional | PASS: 1.770 casos em nove famílias, quatro builds, inspeção de release e cenários separados de movimento, autoridade, combate, modificadores e tempo |
| Verificadores | PASS: 51 controles; evidência ausente, corrompida, de outra fonte ou com perdas impede aprovação |
| Observer limitado | PASS no controle de dois clientes: coorte completa e overhead médio de 4,32% nesta comparação; não extrapolar para 30 |
| Progressão curta baseline | PASS: 525/525 com dois clientes, 2.089/2.089 com oito e 4.173/4.173 com 16; cada execução de 120 s, burst e 15 FPS |
| Reprodução com 30 | INCOMPLETE: piso de RAM atingido durante a admissão, antes da medição; 28 clientes iniciados |
| Matriz de 30 e soak | NOT RUN: a progressão parou conforme o plano; nenhum orçamento foi relaxado |
| Perdas históricas | Pendente: a causa das dez ausências não foi localizada nem declarada corrigida |
| Release comum renderizado | PASS nos casos observados: seis habilidades, seleção, wheel, drag, help, hold/release, cancelamento por foco, reconexão e três resoluções |
| Consoles fora de Play | PASS na observação final dos dois Editors: zero erros/avisos novos, cenas limpas e fonte inalterada |
| Outro PC físico | NOT RUN: o usuário informou que somente este PC está disponível |

O [recibo atual, o arquivo de evidências e seu inventário verificável](Evidence/ReadinessHardening-2026-11-09/README.md) preservam esses resultados e os limites. O [PR continua em draft](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/pull/2). Para concluir o escopo aprovado, é necessário um ambiente com RAM suficiente para a mesma carga de 30 clientes, mantendo o piso de 768 MiB; completar investigação, matriz e soak; e executar a reprodução física pendente. Não há autorização implícita para reduzir a meta ou contar ParrelSync como outro PC.

As seções seguintes registram a evolução por incremento; suas pendências descrevem aquele momento e devem ser confrontadas com esta tabela.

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

## Pendências registradas ao fim do incremento 1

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

## Incremento 7: CI aprovado e controles do candidato final

O [CI Unity da revisão `8a667979cfac7ccdcf33ea571f8cfbb5527df881`](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42714809301) terminou **PASS**. Digest: `7dfcf91d5dc3d864bfcff539f3fbbe6a0c8242c18284ab89f1eb2caf58970461`. O recibo `0a7f187bd9a742918f48071d12c5fbd2` registra 1.770 casos, quatro builds, inspeção comum, movimento/lifecycle, autoridade com negação não loopback, combate baseline/impaired, duas matrizes de modificadores e 43/43 condições de tempo. O Git permaneceu limpo. O source check remoto também aprovou os 51 controles. O job opcional de capacidade não foi executado nesse workflow.

O artefato remoto foi baixado e conferido: 525 arquivos, nove XMLs/1.770 casos com hashes idênticos aos relatórios locais e zero arquivos `.log`. Após o encerramento efêmero, a API GitHub retornou zero runners cadastrados; nenhum serviço persistente foi instalado.

Os controles locais seguintes usam os scripts e players daquele mesmo checkout. Com dois clientes, burst, 15 FPS e 120 s: **525/525 aceitações sem observer e 526/526 com observer**. A trilha reteve toda a coorte, sem drops/falhas. A média forward foi 0,60175 ms e 0,62776 ms, respectivamente: **4,32% nesta comparação**, abaixo do orçamento de 5%. A execução sem observer passou também pelos orçamentos fixos: média de 60,003 Hz, CPU média da máquina de 11,22%, RAM livre mínima de 7.671,9 MiB, forward p99 de 1,022 ms e latência local emissão/aceitação p95 de 115,59 ms. Esses números não medem latência física de dispositivo nem WAN.

O controle com blackout deliberado de 2 s e churn/reconexão reteve **535 pedidos: 532 aceitos e três não aceitos**, sem overflow da coleta, aceitação fora do prazo ou ativação duplicada demonstrada. O resultado é DIAGNOSTIC, nunca qualificação lossless. As três identidades chegaram à serialização e a janelas candidatas de submissão; não foram vistas na decodificação ou no sanitizador do servidor. O analisador mantém a conclusão limitada `not-localized-between-observed-stages`, sem transformar cabeçalhos repetidos em identidade de pacote nem atribuir uma decisão de fila que não foi observada.

O release comum está sendo conferido com servidor e dois clientes separados, sem endpoints de diagnóstico. A interface 1280×720, seleção por teclas/botões/wheel, help, movimento relativo à câmera e efeitos visíveis de Strike, Bolt, Ray, Ground Box e Channel já foram observados. Um controle com os seis botões manteve o contador de ativações em 7 antes/depois. As primeiras ações de preparação da automação não constituem um baseline sem disparos; os controles com contador são os usados para essa afirmação. Ainda faltam casos de Charge, foco/drag, resoluções restantes e reconexão comum. O guard de entrada interrompeu ações quando o foco saiu da janela própria; foi pedida uma janela curta de disponibilidade, enquanto os demais gates continuam independentes.

O ring visual de debug é uma janela limitada e seu contador mistura substituição de histórico e perdas de feed; não é usado como diário completo. Os critérios de coorte integral se apoiam nos journals de emissão, sanitização, aceitação e observação nativa, cujos contadores e cobertura são conferidos. Nenhum PASS desta seção qualifica os perfis de 30 clientes, o soak ou outro PC físico.

## Incremento 8: progressão, interação comum e parecer pendente

Na mesma fonte final, oito clientes aceitaram **2.089/2.089** comandos: média autoritativa de 59,999 Hz, CPU média da máquina de 20,43%, RAM livre mínima de 5.244,1 MiB e forward p99 de 1,957 ms. Com 16 clientes, foram **4.173/4.173**, 59,988 Hz, 55,56%, 2.204,7 MiB e 4,555 ms, respectivamente. Ambos passaram pelos orçamentos congelados. São execuções únicas de 120 s e não comprovam estabilidade prolongada.

O ensaio de 30 iniciou 28 clientes e foi interrompido pelo guard de RAM abaixo de **768 MiB** durante a espera de admissão, antes de começar a medição. O recibo permanece INCOMPLETE; a ausência posterior de `server-final.json` também está conservada, sem substituir a causa primária de recursos. Os peers próprios encerraram com código zero. O plano exige parar nessa condição: a matriz de quatro perfis, três repetições de 600 s e o soak de 7.200 s não foram iniciados. Nenhum aplicativo alheio foi encerrado e o piso não foi reduzido. Os dez comandos históricos continuam sem causa demonstrada; o controle deliberado de blackout não é sua reprodução.

As capturas do release comum confirmaram Charge/Charging durante hold e **uma ativação/um hit, com dano 40**, após release. Em uma sessão limpa, teclas e seis botões de seleção mantiveram **casts 0/hits 0**. O drag iniciado na UI conservou o contador anterior. A sessão retomada confirmou cancelamento ao minimizar durante Charge: voltou a Ready, com casts 1/hits 0 e alvo ainda em 100 HP. A janela de help bloqueou movimento, troca e ataque. HUD, help, inspector com scroll e números de dano foram conferidos em **800×450, 1280×720 e 1920×1080**. Essa evidência é observação visual com entrada nativa guardada, não uma nova contagem de testes automatizados.

O cliente 002 teve movimento independente e encerrou com código zero; seu processo substituto recebeu owner 003, enquanto o cliente 001 manteve owner, vida e contadores. Os três processos finais também encerraram normalmente com código zero, sem terminação forçada. Na sessão retomada, a revisão dos logs não encontrou exceptions nem erros de encerramento. Sessões anteriores com exit code não coletado continuam explicitamente incompletas quanto a esse encerramento.

Os quatro avisos textuais sobre DepthOfField/Panini são emitidos como **`LogType.Log`**, conforme as chamadas de `PostProcessUtils.LoadShader` no URP instalado. O shader reportou `isSupported=false`; o projeto tem stripping ativo. Não se atribui a mensagem a um shader de gameplay nem se afirma cobertura dos efeitos não exercitados. Uma sessão anterior interrompida registrou erro nativo ao gravar o cache PSO D3D12 durante shutdown; a causa não foi estabelecida e a mensagem não reapareceu no encerramento normal posterior. Ambos os registros permanecem na evidência.

Os Editors original e clone foram restaurados fora de Play, com cenas sem alterações. Uma consulta CLI com sintaxe incorreta gerou um erro do Pipeline durante a inspeção; sua entrada foi preservada antes de limpar esse evento conhecido e iniciar a observação de repouso. O intervalo final foi de aproximadamente 162 s no original e 109 s no clone, com zero erros e zero avisos novos. O modo em memória do original foi reconduzido a `Visible Meta Files`, igual ao arquivo versionado, para impedir que a integração UVCS sobrescrevesse a configuração Git ao sair. Os 469 arquivos de Packages do clone correspondem sem diferenças ou extras. O digest final da raiz e do checkout qualificado permanece idêntico ao do CI aprovado.

O bloqueio temporário do serviço de aprovação por limite de uso não executou a ação de UI recusada. Após o usuário pedir continuidade, a revisão voltou a funcionar e os casos restantes acima foram concluídos. Isso não altera os bloqueios de recursos e ambiente do parecer atual.
