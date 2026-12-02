# Avaliação e plano de prontidão da base atual

Data: 2026-11-09. Estado: **plano aprovado pelo usuário; execução em andamento**. A fotografia abaixo é a avaliação anterior às correções; acompanhe o [registro da implementação](ReadinessImplementation.md) para os resultados novos.

## Parecer

**A base atual ainda não recebe aprovação de prontidão.** Há resultados históricos consistentes com o código atual, mas também há falhas reproduzidas nos validadores, perda de comandos ainda sem causa localizada e lacunas de qualificação de carga e release.

O pedido desta etapa é estudar, avaliar e apresentar soluções antes de implementar. Esta avaliação acrescenta somente este plano e um [recibo estruturado](Evidence/ReadinessAudit-2026-11-09/assessment.json). Os experimentos com dados sintéticos ficam em `.verification/readiness-audit-2026-11-09`, ignorada pelo Git. Nenhum código de produção, pacote, cena, configuração, workflow ou relatório histórico foi alterado. Nenhum build ou ensaio de carga foi iniciado. Os Editors permaneceram em Edit Mode.

O critério proposto é: **100% dos casos obrigatórios aprovados, nenhuma falha bloqueadora aberta e evidência completa para uma revisão, plataforma e matriz declaradas**. Testes não demonstram ausência universal de defeitos. Uma conclusão deve informar exatamente o que foi qualificado.

## Escopo proposto para aprovação

Qualificar a parte existente: movimento relativo à câmera, corrida, salto, dash, terreno estático, posse e ciclo de conexão, seis habilidades, escudo, modificadores, interface de treinamento, previsão, reconciliação e autoridade do servidor.

O alvo é Windows x64 Mono, cliente e servidor dedicado, Unity 6000.6.8f1 e dependências fixadas. **Trinta clientes é a meta proposta**, coerente com o limite configurado; ainda não é capacidade comprovada. A admissão permanece restrita a loopback e a política de treinamento continua sem PvP. A reprodução em outro PC significa executar o laboratório local naquele PC, não liberar conexões LAN.

Publicação na Internet exige uma qualificação adicional de identidade, admissão, transporte, abuso, observabilidade e operação. O [limite atual de segurança](Security.md) permanece válido. O servidor autoritativo e o sanitizador de entrada não substituem esses sistemas, conforme o [modelo de segurança do PurrDiction](https://purrnet.dev/docs/client-side-prediction/security). Este plano não implementa o jogo completo descrito em [ProductVision](ProductVision.md).

## Base examinada e profundidade

| Item | Identidade ou cobertura |
| --- | --- |
| Checkout | `main`, HEAD `2f1295198304e4153aca25d8c059d1600ecfcc24`; limpo antes dos documentos desta avaliação |
| Fonte coberta pelo build | 769 arquivos; digest `e9e29f1547654543e68442c7996d7624a731a8f6ef58631046d23742847a2f03` |
| Configuração histórica correspondente | `6aad28bc4096f5db75ca2ad74bfca00189e642740b515bd1c41510bb591e62ba` |
| Runtime próprio | 42 arquivos, 3.798 linhas inventariadas; leitura dirigida dos caminhos críticos de entrada, movimento, combate, consultas, estado, admissão e apresentação |
| Editor próprio | 25 arquivos, 2.816 linhas inventariadas; leitura dirigida de build, contratos e gates; esta contagem não significa revisão integral de cada método |
| Ferramentas mantidas | 12 scripts PowerShell lidos e submetidos ao parser 5.1; dois workflows examinados |
| SDK | Patch local, integração de captura e pontos de processamento examinados; não é auditoria integral do SDK ou do transporte |
| Referências | ProjectContext, requisitos recuperados, invariantes, critérios de escrita, investigação de perdas e registros de qualificação |

Os níveis de revisão são distintos: inventário, leitura dirigida, análise estática, reanálise de evidência histórica e experimento executado nesta avaliação. Um inventário não equivale a teste funcional. A documentação online do PurrDiction consultada usa o seletor Latest; nomes e integração devem continuar sendo conferidos na fonte instalada. Nenhuma atualização de dependência é proposta por causa do seletor.

## O que foi verificado agora

| Verificação | Resultado e limite |
| --- | --- |
| Test-Repository no checkout real | PASS: 141 entradas e 141 GUIDs; a correção do validador foi avaliada separadamente por controle negativo |
| Test-Environment | PASS: Editor exato e módulo Windows Dedicated Server presentes; PowerShell 5.1 |
| Parser dos scripts | PASS: 12 scripts, nenhum erro de sintaxe; não comprova execução de cada cenário |
| git diff --check | PASS antes da entrega documental |
| Identidade da fonte | Digest recalculado pelo formato de ControllerBuild; igual ao registro da migração; nenhum delta em Assets, Scripts, ProjectSettings ou Packages desde a fonte qualificada |
| Arquivo de migração | SHA-256 correspondente; 45 entradas; tamanho e SHA-256 das 44 entradas listadas no manifesto conferidos |
| XML histórico | Oito relatórios; 1.766 nós testcase, em acordo com os totais; nenhum nó failure/error. Os casos não foram executados novamente |
| Manifests históricos | Quatro builds completos com o mesmo digest e configuração |
| Tempo histórico | Reanálise independente de 12 + 12 + 19 casos: as 43 aceitações têm emissão e recibo Press correspondentes, habilidade/modificador/tick preservados e idade entre zero e seis ticks |
| GitHub | Source checks aprovado no HEAD; workflow Unity existente com zero execuções registradas |
| Editors original e clone | Ambos acessíveis, parados e sem falha de compilação ou erros reportados no momento da consulta |
| Clone atual | Assets e ProjectSettings apontam por junction à raiz; manifest, lock e os dois arquivos centrais do patch correspondem em bytes. Isso não é checkout independente |

A inspeção do buffer do Editor também encontrou avisos anteriores: dois CS0109 do SDK e três avisos de criação de links no original; três avisos de input starvation no clone. O Console atual do original tinha zero avisos, mas o buffer retinha os eventos. Não foi feita limpeza do Console. Esses eventos precisam de classificação e reprodução controlada; não estabelecem, por si, a causa das dez perdas históricas.

Evidência remota: [Source checks do HEAD](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/actions/runs/42660937179). O repositório é privado. A consulta de proteção de `main` retornou HTTP 403 com indisponibilidade do recurso no plano atual. A [documentação do GitHub](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches) confirma a condição de disponibilidade por plano. Não houve mudança de visibilidade, assinatura ou permissões.

## Achados e soluções propostas

P1 indica bloqueio da aprovação no escopo afetado. P2 indica manutenção ou robustez sem defeito funcional demonstrado no checkout real. Os custos são relativos; não representam estimativas de prazo.

### F01 — O analisador de tempo aceita evidência inconsistente — P1

**Categoria:** correção do processo, reproduzida por execução. **Fonte:** [Analyze-InputTiming](../Scripts/CI/Analyze-InputTiming.ps1), linhas 10–19, e [matriz](../Scripts/CI/Invoke-InputTimingMatrix.ps1).

O analisador associa aceitações à chave `actor|life|sequence`. Ele conta recibos do sanitizador, mas não exige a presença de um recibo correspondente; também não compara habilidade/modificador/tick da aceitação com a emissão nem verifica a idade autoritativa. A matriz decide pelo número de linhas aceitas.

| Controle sintético | Resultado esperado | Resultado observado |
| --- | --- | --- |
| Emissão Bolt no tick 100, recibo e aceitação no 101 | Aceitar evidência | Exit 0, accepted=true |
| Mesma emissão e aceitação, sem recibo no sanitizador | Recusar evidência | Exit 0, accepted=true, sanitizerReceipts=0 |
| Emissão no 100 e aceitação no 500 | Recusar evidência | Exit 0, accepted=true |
| Emissão Bolt e aceitação Charge com a mesma chave | Recusar evidência | Exit 0, accepted=true |

**Consequência:** uma matriz pode aprovar uma trilha inconsistente. Isso demonstra falha do verificador, não aceitação ilegal pelo jogo. A reanálise independente das 43 trilhas arquivadas não encontrou essas inconsistências.

**Solução:** validar schema e campos obrigatórios; exigir coorte não vazia, identidade única de emissão e ativação, recibo Press correspondente, payload disponível consistente e idade autoritativa de zero a seis ticks. Conferir frequência positiva e finita, ordem dos contadores, cobertura da coorte e vínculo de revisão/configuração. Campos não registrados, como partes do aim, não podem ser declarados verificados; ampliar a coleta se forem necessários.

**Verificação:** controle positivo continua aprovado; cada corrupção isolada deve retornar erro ou resultado incompleto. Incluir duplicação, campo ausente, frequência inválida, idade negativa e identidade de outra execução. **Benefício:** tornar a conclusão auditável. **Custo:** baixo a médio. **Alternativa:** conferência independente manual a cada execução; inadequada como gate recorrente.

### F02 — O gate de carga não exige entrega sem perdas nem toda a evidência — P1

**Categoria:** correção do processo. **Fontes:** [Invoke-CombatLoad](../Scripts/CI/Invoke-CombatLoad.ps1), linhas 115 e 140–144, e [Measure-LoadReliability](../Scripts/CI/Measure-LoadReliability.ps1), linha 32.

O critério existente aceita taxa de pelo menos 99%. Além disso, a avaliação de p99 só ocorre se `server.performance.json` existir; a análise dos diários só ocorre quando seus arquivos condicionantes existem. Ausência desses arquivos não cria automaticamente uma falha. Essa conclusão vem do fluxo estático; não foi executada uma carga com coleta removida.

**Solução:** criar um perfil explícito de qualificação que exija zero comandos legais inexplicavelmente ausentes, sem duplicação, e todos os relatórios obrigatórios completos. Preservar o limiar histórico no seu contexto diagnóstico. Distinguir PASS, FAIL, INCOMPLETE e NOT RUN; dados ausentes ou inválidos impedem PASS. Em cenários de blackout, comandos deliberadamente expirados devem aparecer como resultados esperados, sem exigir sua execução tardia.

**Verificação:** remoção de relatório obrigatório, overflow de coleta, coorte incompleta ou uma emissão legal sem resultado impedem aprovação. **Benefício:** alinhar resultado e requisito. **Custo:** médio. **Alternativa:** manter 99% como objetivo explícito; não atende à aprovação sem perdas proposta aqui.

### F03 — As dez perdas de 30 clientes continuam sem causa localizada — P1 para 30 clientes

**Categoria:** problema de confiabilidade registrado, ainda sem nova reprodução. **Fontes:** [validação V0.2.0.7](Input-Fix-ValidationV0.2.0.7.md), [reanálise da coorte](Investigation/ThirtyClientEvidence.md) e [plano de observação](Investigation/InputLossInvestigationPlan.md).

O perfil histórico burst de 120 s, 30 clientes e 15 FPS aceitou 7.866 de 7.876 comandos; dez chaves não aparecem no sanitizador. A fonte é anterior à migração, embora o comportamento tenha sido preservado. A coleta não localiza captura, envio, recepção, fila ou descarte como causa. Nenhuma dessas hipóteses deve virar diagnóstico sem observação.

**Solução:** implementar a observação O0–O9 já especificada, com identidade por owner/ator/vida/seq/tick, buffers limitados e contadores de descarte. Validar primeiro dois clientes e controles conhecidos; progredir para 8, 16 e 30. Definir orçamento de memória e overhead antes da comparação e medir com/sem observação. Depois corrigir a causa demonstrada e criar uma regressão que falhe antes da correção.

Preservar prazo de seis ticks, capacidade de quatro comandos, autoridade, cooldowns e piso de RAM de 768 MiB. A [documentação de entrada do PurrDiction](https://purrnet.dev/docs/client-side-prediction/input-handling) descreve redundância sobre canais não confiáveis; isso não atribui uma causa a estas perdas.

**Verificação:** cada emissão do perfil tem resultado rastreável; não há perda inexplicada nos controles legais, duplicação ou extensão indevida de validade. Se não reproduzir, registrar “não reproduzido”; isso não comprova correção. **Benefício:** resolver o problema sem mascarar sua causa. **Custo:** alto e dependente de reprodução. **Alternativa:** reduzir o limite suportado e qualificá-lo mediante decisão explícita do usuário; não reduzir silenciosamente a meta de 30.

### F04 — O comando principal e o CI não cobrem a qualificação completa — P1

**Categoria:** lacuna de cobertura. **Fontes:** [Invoke-ControllerVerification](../Scripts/CI/Invoke-ControllerVerification.ps1), [BuildAndValidation](BuildAndValidation.md) e [workflow Unity](../.github/workflows/unity-windows.yml).

O comando principal executa oito gates, quatro builds, inspeção de release, movimento/admissão e combate básico. Autoridade em processos, matriz de modificadores e matriz de tempo são adicionais. Perfis impaired, carga, reprodução em outro PC e interação no release comum também não são resultados desse comando. O workflow Unity tem zero execuções; o check automático do HEAD valida fontes e metadata.

**Solução:** manter verificações rápidas para desenvolvimento e acrescentar uma entrada explícita de qualificação que agregue os cenários obrigatórios, sem omissões silenciosas. Produzir um recibo por etapa, com revisão, artefatos, resultado, motivo e referências. Validar XML por conteúdo e casos, além dos atributos de totais; não usar apenas “tests > 0” como proteção contra perda de cobertura.

**Verificação:** uma etapa exigida ausente, uma falha ou um cenário apenas listado impedem o recibo final de PASS. Publicar a execução Unity real quando houver runner preparado. **Benefício:** um significado verificável para a aprovação. **Custo:** médio. **Alternativa:** procedimento manual com recibos completos, identificado como manual; não declarar proteção automática.

### F05 — Reuso de manifests pode desvincular binário e fonte — P1

**Categoria:** risco demonstrado pelo fluxo estático, sem reprodução de build interrompido. **Fontes:** [ControllerBuild](../Assets/Game/Editor/ControllerBuild.cs), linhas 92–128, e os runners de processos.

O estado global de build é atualizado, mas uma exceção ou drift de fonte pode deixar um `build-manifest.json` anterior no diretório de saída. Vários runners independentes conferem igualdade entre os dois manifests, sem exigir estado completed, digest da fonte corrente ou hash dos arquivos executados. O comando completo já interrompe quando o build falha; o risco descrito afeta reuso e execução independente posterior. A inspeção de release calcula hash do assembly, mas isso não autentica todos os arquivos do player contra o build correspondente.

**Solução:** invalidar o manifesto por artefato antes do build e publicar o completo atomicamente após sucesso e verificação. Usar diretório por execução ou staging equivalente. Registrar revisão e hashes dos arquivos relevantes do player; comparar identidade esperada, configuração e variante em cada runner. Passar release e runId explicitamente; evitar selecionar um diretório mais recente como identidade da revisão pedida. Unificar apenas a pequena validação comum necessária, com parâmetros claros.

**Verificação:** build interrompido, manifesto antigo, mistura de variantes, DLL substituída e fonte divergente impedem execução/aprovação. **Benefício:** relacionar teste ao artefato entregue. **Custo:** médio. **Alternativa:** reconstruir sempre em diretório independente vazio; ainda exige vínculo no recibo.

### F06 — O release comum e a capacidade longa ainda precisam de qualificação — P1

**Categoria:** ausência de evidência suficiente para o escopo pretendido. **Fontes:** [Migration](Migration.md), [Validation](Validation.md) e [limites V0.2.0.7](Input-Fix-ValidationV0.2.0.7.md).

Os ensaios automatizados de gameplay usam smoke builds. O release comum foi compilado e inspecionado, com observações renderizadas anteriores de alcance declarado. Isso não demonstra uma rodada atual e completa do slice no release sem hooks. Também não existe resultado lossless longo/misto/impaired para 30 clientes nem execução em segundo PC físico.

**Solução e verificação:** executar a matriz final descrita abaixo no candidato corrigido, incluindo sessões renderizadas do release comum e reprodução de checkout independente. Aumentar o tempo observado e o número de repetições para a qualificação de capacidade. **Benefício:** verificar as condições que se pretende declarar suportadas. **Custo:** alto de execução. **Alternativa:** aprovar somente um subconjunto explicitamente menor; não transferir resultados de smoke ou de outra máquina por inferência.

### F07 — Metadata sem GUID recebe PASS — P2, corrigir antes do fechamento

**Categoria:** correção do validador, reproduzida. **Fonte:** [Test-Repository](../Scripts/Tools/Test-Repository.ps1), bloco de leitura de `.meta`.

Foi criado um projeto sintético mínimo com sete entradas de assets e arquivos `.meta` contendo apenas `fileFormatVersion: 2`. O comando com `-SkipGitIndex` retornou `passed=True`, `assetGuids=0`, exit 0. O validador só registra um GUID quando o padrão corresponde; não registra erro quando não corresponde. Os 141 GUIDs do checkout real estão presentes; o experimento não encontrou metadata corrompida no projeto real.

**Solução:** exigir exatamente um GUID válido por `.meta` aplicável, rejeitar duplicação/malformação e verificar órfãos no escopo contratado. **Verificação:** o controle negativo falha e o checkout real continua aprovado. **Benefício:** detectar corrupção antes do import. **Custo:** baixo. **Alternativa:** depender da importação Unity para descobrir a falha, com diagnóstico posterior.

### F08 — Encerramento e avisos precisam de critérios consistentes — P1 para o recibo; P2 para avisos conhecidos

**Categoria:** robustez do processo e questão de reprodução. **Fontes:** blocos finally de [StandaloneSmoke](../Scripts/CI/Invoke-StandaloneSmoke.ps1), [CombatSmoke](../Scripts/CI/Invoke-CombatSmoke.ps1) e [InputTimingProbe](../Scripts/CI/Invoke-InputTimingProbe.ps1); observação dos Editors.

Autoridade/carga fazem uma conferência final de arquivos de erro; movimento e combate não repetem a mesma conferência após o encerramento. O probe de tempo verifica metadata ao terminar, mas não uniformiza toda essa verificação. Não foi reproduzido um erro tardio; a lacuna está no fluxo estático. Os avisos de starvation vistos no clone também não pertencem a uma nova janela controlada desta avaliação.

**Solução:** conferir erros após o fechamento, classificar saídas esperadas, registrar término forçado/timeout e preservar a causa original. No ensaio final, separar compilação, aquecimento, janela estável, impairment e encerramento. Reproduzir starvation e medir correções/efeito no controle normal; tratar warnings conhecidos do SDK com justificativa estreita, sem suprimir uma categoria inteira ou atualizar o SDK para silenciá-los.

**Verificação:** erro no último frame ou encerramento inesperado impede PASS; aviso esperado de falha induzida permanece visível e identificado. **Benefício:** não perder falhas no fim da execução. **Custo:** baixo a médio. **Alternativa:** revisão manual dos logs completos, com o mesmo critério documentado.

#### Complemento solicitado: avisos amarelos com o Editor parado

Inspeção adicional em 2026-11-09, sem entrar em Play Mode, recompilar, reimportar ou limpar o Console. Foram consultados o estado dos dois Editors, todos os avisos/erros retidos pelo Pipeline e os sinais relevantes de Editor.log, AssetImportWorker, shader compiler e UPM. O recibo desta inspeção complementa o [assessment](Evidence/ReadinessAudit-2026-11-09/assessment.json).

| Editor | Console na consulta final | Comparação entre amostras |
| --- | --- | --- |
| Original | Zero avisos e zero erros; parado, sem compilação em andamento | Entre 20:40:48 e 20:43:05 UTC, o buffer permaneceu em 13 eventos, com cinco avisos antigos e nenhum erro |
| Clone | Três avisos e zero erros; parado, sem compilação em andamento | Entre 20:40:52 e 20:43:08 UTC, o buffer permaneceu em três eventos; nenhum novo aviso ou erro |

As três notificações amarelas atualmente presentes no clone são `Input starvation detected; jumping prediction head...`, de **17:13:18, 17:13:21 e 17:13:35 no horário de São Paulo**. Não foram geradas durante o intervalo parado observado. O stack chega a PredictionManager.ProcessQueuedFrames, que ajusta o prediction head quando recebe feedback de starvation; isso exige investigação de pacing/entrada em execução, sem atribuir automaticamente a causa ao transporte ou às dez perdas de carga.

O original também conserva no buffer avisos anteriores de compilação e de criação do clone, embora seu Console atual esteja vazio. A [referência do Console Unity 6000.5](https://docs.unity.com/en-us/engine/6000.5/manual/unity-editor/editor-windows-views-reference/console) distingue mensagens do Editor, compilação e runtime, além das opções de limpeza. A página equivalente tentada em 6000.6 retornou 404; o estado desta inspeção foi obtido diretamente do Editor 6000.6.8f1 instalado. Parar Play Mode não demonstra que uma mensagem visível acabou de ocorrer em Edit Mode.

| Sinal examinado | Diagnóstico e limite | Ação proposta e critério |
| --- | --- | --- |
| Dois CS0109 do SDK | [PredictedRigidbody](../Packages/dev.purrnet.purrdiction/Runtime/UnityPhysics/PredictedRigidbody.cs), linha 53, e [PredictedRigidbody2D](../Packages/dev.purrnet.purrdiction/Runtime/UnityPhysics/PredictedRigidbody2D.cs), linha 24, declaram `rigidbody` com `new` sem membro base acessível a ocultar. O compilador confirma isso; não é falha de compilação | Remover apenas o modificador redundante no alvo instalado, em mudança própria do SDK documentada; preservar nome e tipo da propriedade. A [explicação oficial de CS0109](https://learn.microsoft.com/en-us/dotnet/csharp/misc/cs0109) apoia essa correção. Recompilar e requalificar os artefatos; não usar supressão global de warnings |
| Três avisos ParrelSync | [LinkFolders](../Assets/ParrelSync/Editor/ClonesManager.cs), linhas 402–424, usa a mesma mensagem para destino existente e fonte inexistente. AutoBuild e LocalPackages estão ausentes nas duas cópias. [Deserialize](../Assets/ParrelSync/Editor/Preferences.cs) usa StringSplitOptions.None no split, preservando entradas vazias; o loop de links pode então tentar ligar a própria raiz já existente. A mensagem não demonstra falha dos links Assets/ProjectSettings, que foram conferidos | Ignorar entradas opcionais vazias; distinguir fonte opcional ausente, link existente correto e conflito real. Verificar isso em destinos temporários na fase de implementação, sem apagar/recriar o clone atual. Avisar apenas para uma condição que exija ação |
| Três starvation warnings do clone | Eventos anteriores de ajuste de relógio; zero novos no intervalo parado. Não demonstram correção nem falha reproduzida por esta consulta | Ensaiar baseline sem pausas e pausas/impairment controlados, medindo correções, comandos e convergência. Separar janela estável de falha induzida; investigar qualquer correção recorrente sem causa explicada |
| Shaders Terrain/Lit sem subshaders suportados | Três ocorrências de cada uma das duas mensagens no Editor.log; mensagens relacionadas no import worker. Não foi encontrado componente Terrain/TerrainCollider na cena e prefabs próprios pesquisados. Isso não prova que todo uso ou dependência indireta seja irrelevante | Conferir o contexto de import e os shaders/materials realmente usados no alvo gráfico; qualificar import e render do release após aprovação. Não remover URP ou apagar shaders apenas para reduzir o log |
| Exceções de IPC em ferramentas do Editor | Dois `Pipe is broken` no contexto de Unity.ILPP/Kestrel durante a preparação da compilação; esse fluxo posteriormente terminou com ExitCode 0. Um shader worker registra `Protocol error - failed to read magic number` antes de sair. A causa e o impacto dessa saída do worker ainda não foram reproduzidos | Acrescentar conferência de logs de compilação/import ao gate. Reproduzir em checkout independente; não aprovar falha de worker/import ou exceção recorrente sem classificação e verificação. Não atribuir esses eventos ao código de gameplay sem evidência |
| Overrides de versão no UPM | Mono.Cecil 1.11.4 solicitado foi resolvido como 1.11.6; Newtonsoft.Json 3.2.1 como 3.2.2. Esses valores correspondem ao lockfile; a resolução terminou com resposta 200 | Manter as versões resolvidas e sua rastreabilidade. Não fazer downgrade para silenciar uma notificação; tratar divergência futura do lock como problema distinto |

**Critério adicional para A02/A07/A08:** capturar contadores e cursores antes/depois de import, compilação, Edit Mode ocioso, aquecimento, gameplay, falha induzida e encerramento. Preservar mensagens, timestamps e causas. A aprovação exige zero avisos/erros novos sem explicação no escopo testado; eventos esperados precisam de justificativa específica. Um Console vazio não substitui a revisão dos logs dos workers. Nenhuma dessas correções foi implementada nesta inspeção.

### F09 — Legibilidade dificulta revisar transições críticas — P2

**Categoria:** recomendação de manutenção. **Fontes:** [CodeWritingStudy](Investigation/CodeWritingStudy.md), AbilitySimulation, CombatWorld, ControllerBuild e scripts de integração.

Há múltiplas guardas, mutações e efeitos na mesma linha. Isso aumenta o esforço para revisar ordem, consumo e cancelamento. Não foi demonstrado ganho de CPU com uma reformatação, nem defeito funcional causado apenas pelo comprimento das linhas.

**Solução:** em alteração própria, expandir os métodos críticos, nomear etapas locais quando ajudarem e explicar invariantes difíceis. Manter inglês nos identificadores, português brasileiro claro nas novas análises e as convenções existentes de código/UI. Preservar nomes e campos serializados, GUIDs, enum IDs, protocolo, ordem dos efeitos e cópia por valor. Não criar assemblies, interfaces, ECS ou serviços sem um problema que os exija.

**Verificação:** revisão do diff e gates existentes afetados; reformatação não ganha testes que apenas repitam sua implementação. Executar a qualificação final depois dessa alteração. **Benefício:** facilitar revisão profissional e manutenção. **Custo:** médio de revisão. **Alternativa:** formatar apenas os métodos tocados pelas correções funcionais.

### F10 — Proteção automática do fluxo tem uma limitação externa — P1 para alegar imposição automática

**Categoria:** restrição de serviço verificada. A consulta ao GitHub recusou a proteção no repositório privado por condição do plano; nenhum resultado Unity está registrado no serviço.

**Solução:** manter PRs pequenos, revisão e recibos de qualificação no processo atual. Verificar o runner e executar o workflow real. Se proteção obrigatória no servidor for um requisito da equipe, o usuário deve escolher uma opção de conta/organização que a suporte. Mudança de plano, custo ou visibilidade não está autorizada por este estudo.

**Verificação:** distinguir “procedimento seguido” de “regra imposta pelo GitHub”; comprovar os checks realmente exigidos quando o recurso estiver disponível. **Benefício:** não depender de uma proteção inexistente para a aprovação. **Custo:** baixo no procedimento; condição externa para imposição. **Alternativa:** fluxo manual declarado, sem prometer bloqueio técnico de merge.

## Decisões técnicas a preservar

- Um caminho de simulação compartilhado entre jogo e verificações; autoridade permanece no servidor.
- Entrada local separada de simulação, comando congelado e prazo imutável; reenvio não cria uma ação nova.
- Estado que influencia ticks futuros mantido em snapshots restauráveis, com armazenamento por valor para vítimas.
- Trabalho e buffers limitados, overflow visível e exclusão dos hooks no release comum.
- Fronteira runtime/Editor existente e dependências fixadas, inclusive o patch local do relógio.
- Evidências históricas intactas. Uma correção cria um resultado novo; não transforma uma tentativa anterior em sucesso.

Essas propriedades foram examinadas nos caminhos críticos. Preservá-las não certifica todos os caminhos do projeto ou do SDK.

## Sequência de execução após aprovação

Responsável técnico pelas ações A01–A10: agente implementador, com revisão do usuário nas mudanças de contrato/escopo. A11 depende de acesso a outro PC físico. Cada ação deve registrar condição inicial, mudança, verificação, resultado e pendência.

| Ação | Condição e trabalho | Saída exigida |
| --- | --- | --- |
| A01 | Congelar escopo e candidato; converter os requisitos em casos observáveis e completar a revisão dos caminhos ainda sem cobertura | Matriz requisito → implementação → cenário → critério; hardware de referência e orçamentos definidos antes dos ensaios |
| A02 | Reparar F01, F02, F07 e F08; usar os controles negativos já reproduzidos | Dados válidos aprovam; dados inconsistentes, ausentes e erros tardios impedem PASS |
| A03 | Reparar F05 e criar agregação explícita de F04 | Cada execução aponta à revisão e aos binários corretos; nenhuma etapa obrigatória omitida |
| A04 | Implementar e validar observação limitada de F03; medir overhead | Trilha coerente, cobertura de owners declarada, zero perda de coleta e orçamento respeitado |
| A05 | Reproduzir perdas e localizar a decisão/etapa; corrigir somente a causa comprovada | Regressão que falha antes e passa depois; autoridade e validade preservadas |
| A06 | Aplicar a melhoria de leitura escolhida em F09, separada da mudança de comportamento | Diff revisável, convenções consistentes e gates afetados aprovados |
| A07 | Gerar candidato estável em checkout independente, com Editor desse checkout fechado | Oito gates, quatro builds correspondentes, inspeção de release e fonte limpa |
| A08 | Executar comportamento, autoridade, modificadores, tempo, lifecycle e interface | Casos obrigatórios aprovados; controles inválidos rejeitados; estado convergente |
| A09 | Executar progressão e matriz de carga/soak abaixo; parar se faltar recurso | Coorte completa, nenhuma perda inexplicada, limites respeitados e tentativas incompletas preservadas |
| A10 | Executar o workflow Unity preparado; ligar recibos e emitir parecer da revisão final | Resultado do CI real ou procedimento manual explicitamente identificado; zero bloqueadores abertos no escopo aprovado |
| A11 | Reproduzir o checkout e o release em outro PC físico disponível | Preparação, gates, interação e limitações daquele ambiente registrados; sem chamar clone de segundo PC |

A ausência de reprodução da perda em A04/A05 exige um ponto de decisão explícito antes de prometer solução. A falta de recursos em A09 ou de outro PC em A11 exige um resultado incompleto/pendente, não uma declaração substituta de aprovação.

## Matriz de aceitação proposta

Os valores adicionais abaixo são propostas deste plano, não requisitos históricos atribuídos ao usuário. Devem ser congelados em A01 antes da primeira execução usada para aprovação.

| Camada | Perfil e critério |
| --- | --- |
| Integridade dos verificadores | Positivos aprovam; negativos independentes recusam evidência ausente, duplicada, expirada, contraditória ou de outra revisão; XML não aceita perda silenciosa de casos |
| Regressão | Todas as oito famílias presentes e aprovadas; registrar a contagem realmente executada. 1.766 é referência histórica, não meta artificial de cobertura |
| Builds | Quatro variantes Windows Mono; fontes/configuração correspondentes; hashes dos artefatos; nenhum hook/endpoint de diagnóstico proibido no release comum |
| Movimento | WASD/câmera, 5/6,5 de velocidade, dash/cooldown, salto, coyote/buffer e limites temporais; rampas/crest/descida/parede/teto/queda; taxas já cobertas e transições relevantes do build final |
| Combate | Seis habilidades; custos, cooldowns, cancelamento, troca, buffer, escudo e cinco modificadores; dano/ativações exatos, expiração, morte/respawn, histórico, transientes e replay sem duplicação |
| Cliente separado | Servidor dedicado e ao menos dois clientes em processos distintos; posse exclusiva, entrada do dono, observação remota, disconnect/rejoin e convergência. Host sozinho não satisfaz esta camada |
| Autoridade | 30 cenários mantidos, controles legais e rejeições exatas; origem/posse/lifetime/janelas/valores malformados e limites; executar também a negação não loopback antes de declarar esse caminho testado |
| Modificadores | Matriz de 33 cenários por cliente para dois clientes, baseline e impairment 80/20/2; conservar payload congelado e contabilidade exata |
| Tempo | Ao menos as 43 condições atuais, 15/30/60 FPS e pausas até 1 s; todas as intenções legais capturadas correspondem a uma aceitação válida; recuperação do relógio só no cliente |
| Falhas controladas | Blackout, foco, retomada e reconnect; aceitar a expiração/cancelamento contratada, impedir execução tardia ou duplicada, medir convergência após recuperação |
| Release comum renderizado | Cliente e servidor sem smoke hooks; sessão com clientes separados, seis habilidades, seleção sem disparo, wheel, drag, help, foco, hold/release e reconexão; câmera, UI e números de dano em 1280×720, 1920×1080 e 800×450 |
| Progressão de carga | Dois clientes para controles; 8 e 16 para orçamento; 30 por 120 s para reprodução. Cada etapa exige coleta íntegra e recursos suficientes |
| Qualificação de 30 | Burst e mixed, baseline e impairment 80/20/2, 600 s por perfil e três execuções independentes de cada perfil; todos os comandos legais contabilizados, nenhum sumiço inexplicado ou duplicação |
| Estabilidade | Após a matriz, uma sessão mixed de 2 h com 30 clientes; observar memória/recursos/GC/correções e estado final. Nenhum crescimento não explicado ou violação do orçamento pré-fixado |
| Desempenho | Preservar os limites atuais: taxa média autoritativa ≥58,5 Hz e forward p99 <16,67 ms. Medir também o custo total do processo/frame, picos, memória e tráfego; esses dois limites sozinhos não estabelecem um SLO completo |
| Recursos/overflow | Zero overflow de gameplay/coleta nos perfis de aprovação; manter piso de RAM de 768 MiB; pressão de memória, coleta perdida ou timeout tornam o perfil incompleto/falho conforme a causa |
| Portabilidade | Checkout sem Library/builds herdados; repetir em outro PC físico antes de declarar reprodução naquele ambiente |

Os quatro perfis de carga com três repetições consomem pelo menos 120 minutos de medição; o soak acrescenta 120 minutos. Preparação, rampas, builds e investigação ficam fora dessa conta. Separar esses ensaios em etapas/jobs: o timeout atual de 60 minutos do workflow não comporta a matriz inteira. Não foi estimado prazo de diagnóstico ou correção de uma causa ainda desconhecida.

Orçamentos de CPU total, memória, tráfego, correções e latência percebida precisam ser definidos para o hardware de referência em A01. Os relatórios existentes não fornecem um objetivo completo de produção que possa ser adotado silenciosamente. O overhead do observer também precisa de limite prévio. Um ensaio curto não prova ausência de leak, e três repetições não garantem confiabilidade fora dos perfis ensaiados.

## Critério de decisão final

A aprovação deve trazer revisão, versão, digest, hashes dos players, configuração, ambiente, perfis, duração, resultados, falhas anteriores preservadas e riscos residuais. Deve estar ligada ao candidato final, depois da última alteração funcional ou de fonte coberta pelo build.

O resultado esperado é uma declaração deste tipo, **ainda não emitida**:

> Revisão X qualificada para o slice de treinamento Windows x64 Mono, nos ambientes e perfis Y. Todos os casos obrigatórios passaram e nenhum bloqueador desse escopo permanece aberto. Os limites e as exclusões estão no recibo.

Se a meta for lançamento público, esse parecer do laboratório local continua insuficiente até a qualificação adicional de serviço. Se houver perda sem explicação, arquivo obrigatório ausente, ensaio interrompido ou ambiente não executado que faça parte do escopo aprovado, o parecer permanece pendente ou reprovado.

**Próxima ação: executar e verificar os incrementos autorizados, conforme o [registro da implementação](ReadinessImplementation.md).**
