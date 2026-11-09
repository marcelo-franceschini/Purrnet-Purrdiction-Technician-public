# Catálogo e triagem das ferramentas históricas

Data: 2026-11-09. Escopo: os 173 arquivos de Game/GameFolder/AgentTools do primeiro inventário. Inclui as três fontes já copiadas para o código atual, para permitir conferir o conjunto completo.

## Resultado

| Destinação | Arquivos | Decisão |
| --- | --- | --- |
| Já preservados no código atual | 3 | Usar a cópia mantida; evitar duplicação |
| Candidatos a adaptação sob demanda | 5 | Reaproveitar análise quando houver a pergunta e os dados necessários; adaptação ainda não realizada |
| Manter como histórico | 165 | Preservar a fonte e consultar seu contexto; não integrar ao fluxo de rotina |

O [catálogo por arquivo](Inventory/tool-catalog.csv) contém finalidade, formato, entradas, efeitos sinalizados, referências por nome, linhas de evidência, identidade, localização arquivada e motivo da destinação. O [resumo estruturado](Inventory/tool-catalog-summary.json) permite conferir as contagens.

## Método e profundidade

1. Leram-se os 173 conteúdos para extração estática de declarações, referências e operações. Seus hashes foram confrontados com a fotografia original.
2. Os 71 scripts PowerShell foram analisados pelo parser da versão 5.1, sem executar seus comandos. Não houve erro de sintaxe nesse conjunto.
3. As fontes C# foram separadas em 94 trechos de avaliação e oito fontes declarativas, a partir das declarações detectadas e do contexto examinado. Essa separação não é uma compilação nem garante que as oito fontes possam ser compiladas isoladamente.
4. Houve leitura dirigida de 18 arquivos, incluindo análises candidatas, corrupção controlada, sincronização de clone, instalação/promoção, publicação e inspeção de assemblies. Os outros 155 receberam triagem estática de texto, sem revisão funcional completa.
5. Foram pesquisadas cópias nos sete ZIPs anteriores e preparado um arquivo de preservação verificado.

As consultas locais e extratores ficaram em `.verification/knowledge-local`. O parser produziu parâmetros e comandos sintaticamente reconhecidos; as demais marcações usam padrões de texto. Os resultados duráveis são o catálogo, seu resumo e o arquivo com manifesto. Para conferir uma linha, abra a fonte de mesmo caminho no ZIP e verifique seu hash.

As marcações podem encontrar comentários ou strings de código embutido. Ausência de marcação não prova ausência de efeito. Referências por nome de arquivo não constituem um grafo completo de chamadas; operações de um helper podem ocorrer por intermédio de outro arquivo.

Nos registros sem leitura dirigida, a finalidade e a destinação são inferências de triagem baseadas no nome, nas declarações e nas operações sinalizadas. Elas podem ser revistas quando uma necessidade concreta exigir análise funcional.

## Formatos e dependências encontradas

- **71 scripts PowerShell:** parâmetros e caminhos de entrada variam; vários orquestram outros scripts ou chamadas ao Editor.
- **94 trechos C#:** muitos contêm instruções no nível superior e dependem do contexto de avaliação do Editor, de uma sessão conectada e dos tipos do projeto.
- **8 fontes declarativas C#:** incluem fixtures, hooks e builders de diagnóstico, a parcial do relógio e os checks já mantidos.
- **65 arquivos** contêm caminhos absolutos de usuário detectados no texto.
- **7 arquivos** mencionam Assembly-CSharp. A raiz atual usa CapsuleGame.Runtime/CapsuleGame.Editor; essas inspeções antigas exigiriam revisão.

Esses resultados fundamentam a decisão de preservar as fontes fora de Assets e Scripts. A existência de um .cs histórico não o torna um componente pronto para importar.

## Efeitos que exigem contexto

| Exemplo | Evidência examinada | Consequência para aproveitamento |
| --- | --- | --- |
| PhaseCorrupt.cs | Altera currentState da sonda e do peer | É uma injeção de teste, não uma consulta |
| CombatCorrectionProbe.cs | Altera saúde, mana, contadores, cooldown, alvo e posição do cliente | Precisa de isolamento e verificação de restauração; nunca é uma correção de gameplay |
| InputFix/InstallSkippedClockFix.ps1 | Substitui âncoras e copia fonte para o SDK | A correção atual já está instalada; não reaplicar |
| InputFix/PromoteInputTimingFix.ps1 | Copia fontes e altera manifestos/contrato a partir da candidata | Depende de bases antigas; manter como registro do procedimento |
| InputFix/SyncClonePackages.cs | Verifica original, clone parado e diretório real antes de sincronizar | Preserve as pré-condições se houver necessidade de adaptar |
| InputFix/UvcsPublishInputFix.cs | Valida recibos e chama CheckinPendingChanges | Publicação depende de autorização atual e do sistema de versionamento vigente |
| Inspect-AuthorityAssemblies.ps1 | Espera Assembly-CSharp.dll da release histórica | O runner atual de inspeção deve continuar sendo a referência |
| Invoke/Start e helpers de hardware | Chamadas e referências a processos, janelas, foco e entrada de dispositivo | A análise precisa seguir as dependências; não tratar esses arquivos como CI sem desktop |

As referências de linha de cada arquivo estão na coluna Signals. Um mesmo arquivo pode ter efeitos diretos e efeitos por helper.

## Cinco candidatas

| Fonte antiga | Pergunta que pode responder | Condições para adaptar |
| --- | --- | --- |
| InputDiagnosis/AnalyzeControlledInput.ps1 | Em qual etapa observada uma ação controlada deixa de avançar? | Exige hooks nativos, correspondência de owner, trilhas sem falhas e controles positivos |
| InputDiagnosis/AnalyzeTracedLoad.ps1 | Como as requisições do owner instrumentado percorrem uma carga? | O original acompanha apenas 001; ampliar o contrato antes de generalizar a outros jogadores |
| Review-InputTiming.ps1 | Qual a relação aproximada entre emissão e amostras do tick servidor? | Interpolação é estimativa; ausência de recibo não identifica descarte ou perda de pacote |
| Review-LoadPhases.ps1 | Como o início e o trecho posterior diferem? | Preservar a coorte completa; separar fases não pode remover falhas do gate original |
| Review-AuthorityWire.ps1 | As ativações registradas respeitam identidade, idade e cooldown nos casos previstos? | Revalidar schema dos recibos, contratos e conjunto esperado de casos |

Uma adaptação deve receber caminhos explícitos, validar os dados antes de produzir conclusões e preservar erros e tentativas incompletas. Use uma cópia de dados conhecidos para verificar o resultado. Não execute o helper antigo como substituto dessa adaptação.

### Contrato adicional identificado no encerramento

Em Review-InputTiming.ps1, a linha 13 descarta emissões fora das amostras do servidor com `continue`; a linha 23 exige cobertura de todas as aceitas. Essa verificação não garante cobertura integral das não aceitas. Uma adaptação deve preservar toda a coorte ou registrar as exclusões e seus motivos antes de comparar grupos. A localização pode ser conferida no arquivo preservado; os números de linha descrevem seus bytes originais.

Em AnalyzeTracedLoad, o owner 001 e as condições da trilha são parte do contrato. Em Review-LoadPhases, separar o intervalo frio não remove falhas do total original. Em Review-AuthorityWire, os casos e a quantidade de ativações esperadas pertencem à versão histórica. Essas condições foram incorporadas ao [plano de observação](InputLossInvestigationPlan.md).

## Preservação verificada

Nos sete ZIPs antigos foram enumeradas 9.194 entradas. Compararam-se por SHA-256 as 80 entradas cujo tamanho coincidia com alguma fonte de ferramenta. Encontraram-se 42 cópias, correspondentes a 40 fontes; 133 fontes não tiveram cópia byte a byte localizada. Isso não exclui a existência de versões alteradas ou normalizadas.

O novo [arquivo de fontes históricas](../Evidence/LegacyTools-2026-11-09/README.md) preserva os 173 arquivos e um manifesto. Todos os conteúdos foram verificados por tamanho e SHA-256 após a gravação. A lacuna de preservação local foi tratada sem incorporar as ferramentas ao código mantido. A disponibilidade num clone remoto dependerá de commit, publicação e acesso ao objeto LFS.

## Conclusão deste ciclo

A catalogação e a destinação inicial dos 170 itens antes pendentes estão concluídas. A revisão funcional e a execução não foram realizadas para os 173 arquivos. As cinco candidatas permanecem propostas de reaproveitamento; as fontes históricas foram preservadas para permitir avaliações posteriores.
