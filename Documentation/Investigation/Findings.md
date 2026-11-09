# Achados da investigação

Data: 2026-11-09. Os IDs F e M remetem ao [registro de fontes](Sources.md). O [inventário](Inventory/inventory-summary.json) fixa a base de comparação.

## A01 — A visão de produto estava fora da documentação principal

**Confirmado como intenção.** A mensagem primária M01/5057 descreve hubs seguros, instâncias PvPvE, extração, matchmaking por portal/NPC e limite de poder. M04/57 menciona mapas gerados. A síntese agora está em [ProductVision.md](../ProductVision.md), com hipóteses e lacunas identificadas.

**Limite:** a descrição não comprova implementação nem viabilidade de infraestrutura. A leitura ampliada no encerramento localizou o pedido posterior de uma base Nakama/PostgreSQL no protótipo de outubro; essa escolha histórica não é uma adoção automática no laboratório atual.

## A02 — O código de runtime do jogo foi preservado

**Confirmado por comparação neste ciclo.** Os 42 arquivos C# sob Assets/Game/Runtime têm correspondência byte a byte na pasta antiga. O manifesto distingue identidade binária de equivalência de texto.

**Limite:** isso não é uma nova execução de regressão e não garante equivalência de todo o projeto. Há diferenças em build, configuração, manifestos e metadados, descritas abaixo.

## A03 — Todos os documentos antigos inventariados têm destino

**Confirmado no escopo.** O mapa contém 41 documentos com destinos existentes. Quatorze têm correspondência automática; as diferenças dos 27 restantes foram examinadas. Predominam links relocados e avisos que distinguem histórico de instrução atual. As adições pertinentes incluem o procedimento atual do patch, o caminho do runner mantido e a indicação de que a migração já foi executada.

**Decisão:** usar os documentos atuais de entrada; manter History como registro. Não copiar novamente os 41 arquivos para criar outra coleção concorrente. O mapa registra destino, não uma declaração de identidade byte a byte dos documentos editados.

## A04 — Os sete ZIPs históricos permanecem idênticos

**Confirmado por SHA-256 neste ciclo.** Os sete ZIPs do legado correspondem em bytes aos arquivos atuais. O ZIP input-fix-validation contém 1.884 entradas, com 27.671.448 bytes de tamanho descompactado declarado no índice.

**Limite:** o índice foi enumerado; todos os conteúdos internos não foram revalidados. O recibo selecionado Final/console-gate.json foi lido sem extrair ou executar arquivos.

**Atualização do encerramento:** os sete arquivos foram novamente conferidos contra a identidade original. Todas as 9.194 entradas foram lidas por streaming para cálculo de hash; 2.602 identidades foram comparadas aos dois manifestos de conteúdo disponíveis. Nos demais arquivos, os hashes por entrada não têm valor esperado independente. Isso não reexecuta ou requalifica os testes antigos.

## A05 — A diferença de redação sobre o console não era falha comprovada

**Resolvido no escopo do recibo.** F05 afirma console limpo no handoff. O documento atual remete aos valores exatos do recibo. F08 e sua cópia no ZIP registram zero avisos/erros na inicialização do host e do clone, com gate aprovado e observação declarada de 60 s.

**Limite:** isso descreve aquela sessão. Não comprova ausência permanente de avisos após reiniciar o PC. O handoff também registra um problema histórico distinto com a porta de mensagens da integração do Visual Studio.

## A06 — O conjunto de ferramentas exige seleção, não reinstalação

**Confirmado por inventário.** Há 173 arquivos em AgentTools. Três já têm cópias byte a byte no código mantido:

| Fonte antiga | Destino atual |
| --- | --- |
| InputFix/AnalyzeProductionInput.ps1 | Scripts/CI/Analyze-InputTiming.ps1 |
| InputFix/InputClockSdkChecks.cs | Assets/Game/Editor/InputClockSdkChecks.cs |
| InputFix/PredictionManager.InputClock.cs | Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs |

Os outros 170 não têm correspondência automática. Foram examinados pontos de entrada selecionados de instalação, promoção e análise. Há scripts que alteram fontes e dependem de workspaces absolutos antigos.

**Decisão:** preservar as referências locais e revisar por finalidade antes de portar. A leitura de um cabeçalho não foi contada como auditoria integral. As fontes desses 170 arquivos não estão garantidas num clone do Git apenas por existir um inventário; a necessidade de arquivá-las ou mantê-las deve ser avaliada.

**Atualização do segundo ciclo:** F10 classifica todos os 173 arquivos; F11 preserva suas fontes com verificação de bytes. A revisão funcional continua distinta da triagem. A disponibilidade remota depende de publicação e acesso ao LFS.

## A07 — A migração contém diferenças deliberadas e diferenças de importação

**Confirmado por comparação estática.** Os 222 itens sem correspondência automática se distribuem assim:

| Grupo | Quantidade | Destinação ou interpretação |
| --- | --- | --- |
| Ferramentas históricas | 170 | Revisão individual pendente; não executar durante descoberta |
| Documentos | 27 | Destinos identificados; links e ajustes de migração examinados |
| Configuração local e projetos de IDE | 11 | Permanecem fora do conjunto de desenvolvimento versionado |
| Dependências | 9 | Dois manifestos fixam PurrNet; três metadados de ícones mudaram; quatro arquivos diferem apenas em BOM/fins de linha após leitura como texto |
| Assets | 2 | ControllerBuild e serialização do URP, conforme a migração |
| ProjectSettings | 2 | Convenção de fins de linha e modo de controle de versão/metadados |
| Scripts | 1 | Runner de verificação adaptado para o checkout portátil |

Os três metadados de ícones são Hingejoint, Rigidbody e StaticMesh do SDK embutido. Os GUIDs permanecem iguais; surgiram tabelas e parâmetros de importação de sprites. Isso não demonstra defeito e não justifica restaurar os metadados antigos. Sua origem precisa de análise adicional se afetar uma atualização do pacote.

Os quatro arquivos textuais fora da lista de extensões normalizadas do inventário são PurrDocs.url, Eyes.mat, ProjectileTest.physicMaterial e Runtime/SoftFloat/LICENSE. Seu rótulo automático continua NoAutomaticMatch para preservar a fotografia e os limites do algoritmo.

**Decisão:** manter a base migrada. O relatório F03 explica a normalização do URP e as verificações anteriores. Não copiar assets ou manifestos antigos por cima da raiz.

## A08 — A lacuna de 30 clientes continua aberta

**Histórico confirmado por documentação e recibos, sem nova execução.** A base V0.2.0.7 registra 7.866/7.876 requisições aceitas num perfil curto. O gate de 99% passou, mas dez requisições não chegaram ao sanitizador. O estágio exato da perda não foi estabelecido. Perfis longos, mistos e com degradação para 30 clientes continuam fora da qualificação demonstrada.

**Decisão:** tratar a localização dessas perdas como pergunta de investigação. Não classificá-las automaticamente como perda UDP, erro de combate ou falha de hardware. Paradas pelo piso de RAM continuam sendo tentativas incompletas.

**Atualização do segundo ciclo:** F12 reconciliou as identidades dos diários e reproduziu os totais de 7.876/7.866, sem duplicações na coorte, com dez requisições ausentes do sanitizador. Seus IDs foram registrados; o estágio exato permanece desconhecido.

## A09 — Há histórico recuperável mesmo sem resumos consolidados

**Confirmado no acesso local.** A tabela de resumos consultada tinha zero registros. As conversas do projeto continuavam disponíveis nos arquivos de sessões. Seguir a pista de M04 até M01 recuperou a fonte primária da visão.

**Decisão:** guardar a síntese relevante no projeto e registrar localizadores. Bancos locais e conversas brutas ficam em .verification; não se tornam dependências do repositório.

## A10 — Publicação, validação e intenção são objetos diferentes

**Histórico confirmado no escopo.** F07 registra changeset 12 publicado e fullyQualified=false; seu pending=1 é uma fotografia anterior à resolução descrita no handoff. M03 estabelece a intenção de uma base colaborativa e portátil. F03 registra a validação de um checkout independente na mesma máquina.

**Limite:** esse conjunto não comprova teste num segundo PC físico, publicação deste novo estudo ou qualificação do jogo maior. A conversa de outubro também menciona outro protótipo com infraestrutura própria; essas ações não pertencem automaticamente ao laboratório atual.

## A11 — Os critérios de escrita foram integrados ao método

**Confirmado como entrega documental.** O protocolo e as instruções agora exigem distinguir correção, recomendação e estilo. F13 confronta nove fontes oficiais com amostra crítica da base instalada, registra soluções a preservar e propõe melhorias com evidência, consequência, benefício, custo, alternativa, prioridade e validação.

**Decisão:** manter a arquitetura adequada ao laboratório e tratar legibilidade separadamente de comportamento. Uma API de documentação Latest precisa ser conferida no SDK instalado; um padrão ou otimização precisa de benefício demonstrado.

## A12 — Foi tratada uma lacuna de preservação das ferramentas

**Confirmado por comparação e arquivo verificado.** Apenas 40 fontes tiveram cópia byte a byte localizada nos sete ZIPs antigos; 133 não tiveram. F11 agora preserva os 173 arquivos e o manifesto, sem incorporar helpers ao código de desenvolvimento. A preparação local não estabelece publicação remota.

**Limite:** 18 arquivos tiveram leitura dirigida; 155 tiveram triagem estática de texto. Dos 173, cinco são candidatas a adaptação futura e 165 permanecem somente históricas; as outras três já têm cópia mantida. Parsing sem erro e preservação de bytes não comprovam funcionamento.

## A13 — As decisões de outubro foram separadas da base atual

**Confirmado como contexto recuperado.** M01/5233 contém o pedido direto de uma base Nakama/PostgreSQL. As respostas M01/5371,5721,6488 relatam experiências naquele protótipo. Seu diretório não estava disponível nesta consulta; a base atual pesquisada não contém a integração. ProductVision foi corrigido e inclui o histórico de decisão, sem atribuir esses relatos ao laboratório atual.

## A14 — O clone antigo não apresentou fonte de pacote adicional

**Confirmado no escopo da comparação.** Assets e ProjectSettings do clone são junctions para o original. As 467 fontes de Packages correspondem por caminho e SHA-256. A conferência final encontrou 27 desktop.ini locais de configuração de ícone, ausentes da primeira leitura; foram registrados e separados das fontes, sem exclusão do disco. Caches e saídas geradas do clone não foram inventariados recursivamente. O recibo está em clone-comparison.json.

## A15 — O plano de observação foi fechado sem inventar uma causa

**Confirmado como entrega documental.** InputLossInvestigationPlan descreve dez etapas observáveis, campos, cobertura de owner, limites de memória/overhead, controles e critérios de parada/relato. Registra também a lacuna de cobertura das não aceitas em Review-InputTiming. Sua implementação e execução são trabalho futuro.

## A16 — A classificação e o ponto de entrada estão concluídos

**Confirmado como entrega documental.** O registro final classifica todos os 1.007 arquivos da fotografia inicial, com destino e limite. ProjectContext liga visão, estado técnico, critérios, evidências e plano, a partir do README e do CONTRIBUTING. Completion fecha as perguntas e separa evolução do produto de trabalho pendente deste estudo.

## Critérios aplicados às sugestões

- O pedido de busca profunda foi transformado em perguntas e cobertura mensurável. Contar arquivos lidos não basta.
- A ideia de recuperar memórias foi refinada para localizar pedidos diretos e separar resumos anteriores do assistente.
- A proposta de ASD-STE100 em português foi tratada como adaptação explícita, com apoio de linguagem simples brasileira.
- A automação ficou restrita a descoberta e comparação. Busca semântica e novos serviços não foram acrescentados sem necessidade demonstrada.
- Instruções específicas ficaram neste diretório. Um AGENTS.md geral exigirá também compatibilidade com o validador, que hoje limita os arquivos aceitos na raiz.
