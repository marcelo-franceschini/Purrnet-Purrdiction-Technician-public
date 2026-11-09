# Revisão do conteúdo versionado

Data: 2026-11-09. Base examinada: `d2b09e5f320c025f10112cb56b2b9e7eba670147`, na main antes da integração da investigação. Objetivo: manter o projeto compilável como entrega principal e verificar se existe conteúdo dispensável com justificativa suficiente para exclusão.

## Resultado

Nenhum arquivo versionado foi identificado como descartável com segurança nesta revisão. A decisão é manter as fontes, dependências, ferramentas mantidas e documentação. Isso não afirma que cada método é alcançável ou que todos os assets do pacote entram no player: não foi realizada análise completa de código morto nem nova compilação.

| Grupo na base examinada | Arquivos | Função e decisão |
| --- | ---: | --- |
| Raiz | 7 | Entrada, contribuição, versões, licenças e convenções do repositório; manter |
| .github | 2 | Verificação de fontes e fluxo manual de Unity; manter |
| Assets | 259 | Cena, prefabs, materiais, runtime, Editor e metadados; manter |
| Packages | 467 | Manifestos e pacote PurrDiction embutido com patch local; manter |
| ProjectSettings | 31 | Versão e configurações do projeto Unity; manter |
| Scripts | 12 | Preparação, builds, verificação e análise mantida; manter |
| Documentation | 91 | Guias, decisões, histórico e evidências anteriores; manter |
| **Total anterior à integração** | **869** | A investigação acrescenta documentação, sem substituir a base compilável |

## O que foi conferido

- Enumeração dos caminhos rastreados pelo Git e cruzamento com as regras de exclusão: nenhum arquivo rastreado também ignorado.
- Busca por caches, builds, logs, resultados locais, configuração de IDE, cópias de projeto e desktop.ini rastreados: nenhum encontrado nas categorias verificadas.
- Comparação SHA-256 dos arquivos presentes na árvore de trabalho: nenhuma duplicata idêntica entre arquivos não ZIP e não .meta. Isso não exclui sobreposição de significado entre documentos.
- Leitura dos pontos de entrada de autoria e das referências dos diagnósticos. ControllerSceneBuilder e LabPresentationUpgrade têm menus do Editor; ControllerHardeningUpgrade e probes têm uso documentado. Ausência de uma chamada C# direta não basta para classificar ferramentas invocáveis pelo Editor como inúteis.
- Conferência das fronteiras de compilação e das fontes de build. A publicação preserva Assets, Packages, ProjectSettings e Scripts, comparados com a base investigada.

## Como a documentação acompanha o jogo

O [contexto consolidado](ProjectContext.md) serve para retomar o desenvolvimento. [GettingStarted](GettingStarted.md), [Architecture](Architecture.md) e [BuildAndValidation](BuildAndValidation.md) descrevem o uso atual. [Investigation](Investigation/README.md) guarda o método, os resultados e os limites da recuperação. History preserva registros anteriores; esses documentos não devem orientar uma execução sem conferir a instrução atual.

Inventários e recibos permitem rastrear conclusões sem publicar conversas brutas. As 173 ferramentas antigas ficam no [arquivo histórico](Evidence/LegacyTools-2026-11-09/README.md), fora de Assets e Scripts. Elas não se tornam ferramentas mantidas apenas por estarem arquivadas.

Os nove ZIPs de evidência, incluindo o novo arquivo de ferramentas, somam 89.059.178 bytes de conteúdo local e usam Git LFS. São opcionais para compilar. O [checkout com download adiado](GettingStarted.md) mantém as fontes e os textos disponíveis sem baixar os ZIPs. A documentação textual acompanha o clone da revisão que a contém; ZIPs exigem acesso aos objetos LFS.

## Critério para uma remoção futura

Para retirar uma ferramenta, identifique suas entradas pelo Editor, CLI, reflexão, documentação e automação. Para retirar assets ou partes do SDK, confira GUIDs, referências serializadas, geração de código e a estratégia de atualização do pacote. Registre o problema resolvido e execute os gates afetados.

Não se recomenda podar Examples ou documentação do pacote embutido apenas por não aparecerem na cena atual. Isso altera a distribuição de uma dependência mantida e exige uma análise própria de referências, delta e build. Os metadados Unity e avisos de terceiros também não são candidatos a uma limpeza por tamanho.

Arquivos locais ignorados e metadados internos do Git não pertencem à main. Qualquer correção nesses metadados deve ter verificação e cópia de segurança próprias; não representa uma exclusão do projeto compartilhado.

Na preparação da publicação, surgiram desktop.ini locais nas pastas de assets. O validador atual também enumera esses arquivos ignorados e cobra .meta para eles. A conferência estrutural foi feita em uma exportação limpa do conteúdo preparado, sem esses arquivos locais. Os desktop.ini de ícone encontrados sob .git/refs foram conferidos por tamanho e SHA-256, copiados para backup local e removidos para corrigir avisos de referências inválidas. Eles reapareceram durante a preparação, exigindo nova conferência antes das operações Git. Nenhuma referência Git legítima foi removida.
