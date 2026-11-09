# Protocolo de investigação

## Objetivo

Recuperar o conhecimento necessário para continuar o desenvolvimento pela raiz limpa do repositório. Para cada conclusão, registrar sua origem, validade atual e consequência prática.

Perguntas principais:

1. Qual jogo o usuário pretende construir? Qual parte já existe neste laboratório?
2. Quais requisitos foram explicitamente pedidos? Quais valores foram interpretações ou propostas?
3. Quais decisões explicam a implementação atual e o patch do SDK?
4. Quais fontes antigas já foram preservadas? Quais dependem apenas desta máquina?
5. O que as verificações demonstraram? Quais falhas e limites continuam abertos?
6. Que conhecimento precisa de um documento atual, de um registro histórico ou de uma tarefa futura?
7. Como este código deve ser escrito e mantido, dadas as versões instaladas, a autoridade do servidor, a previsão e os requisitos recuperados?

## Eixo de escrita e manutenção do código

Este eixo integra a recuperação do legado. Antes de recomendar mudanças, confronte fontes oficiais com o código e a configuração instalados. O estudo e seus critérios ficam em [CodeWritingStudy.md](CodeWritingStudy.md).

Avalie organização e responsabilidades, fronteiras runtime/Editor, autoridade do servidor, captura de entrada, previsão e rollback, serialização, desempenho e testes. Separe três categorias:

- **Correção:** requisito necessário ao comportamento contratado ou à integridade do projeto.
- **Recomendação:** prática com benefício demonstrável no contexto, cuja adoção tem custo e alternativa.
- **Preferência de estilo:** convenção de equipe que precisa ser consistente, sem ser apresentada como prova de qualidade funcional.

Cada proposta deve informar localização, evidência, consequência, benefício, custo, alternativa, prioridade e validação exigida. Registre também o que convém preservar. Uma proposta de otimização exige medição pertinente; um padrão de arquitetura exige um problema concreto que justifique sua manutenção.

O resultado desta etapa é o diagnóstico e o plano. Refatorações de gameplay, alterações de pacotes e mudanças de cena continuam fora desta investigação documental. A análise das ferramentas históricas prossegue usando os mesmos critérios.

## Fontes e fronteiras

- Use Game/GameFolder como fonte de consulta. Faça o desenvolvimento na raiz atual.
- Comece pelos arquivos autorais, manifestos, configurações, documentação e ferramentas.
- Registre caches, builds, logs, configurações locais e resultados brutos como subárvores adiadas. Leia recibos específicos quando uma pergunta justificar.
- Examine as conversas diretamente relacionadas ao projeto. Siga referências entre fontes; evite varrer conteúdo pessoal sem relação com a pergunta.
- Use a documentação oficial e a versão instalada para investigar APIs. Registre divergências de versão.
- Não execute um comando antigo apenas porque ele aparece numa conversa ou ferramenta.

## Etapas e critérios de saída

| Etapa | Procedimento | Saída necessária |
| --- | --- | --- |
| Definição | Formular perguntas e declarar inclusões, exclusões e prioridades | Escopo revisável |
| Inventário | Enumerar fontes, registrar hashes e agrupar por responsabilidade | Manifesto e limites de cobertura |
| Busca | Pesquisar termos, versões, símbolos e referências cruzadas | Consultas registradas e candidatos selecionados |
| Extração | Ler materiais pertinentes e registrar afirmações com contexto | Achados vinculados a fontes |
| Verificação | Comparar documentação, código, configurações e evidência; executar somente quando necessário | Situação de cada afirmação crítica |
| Síntese | Atualizar a fonte atual adequada e registrar pendências | Conhecimento utilizável e próximo passo |

O método adapta a rastreabilidade de fontes, buscas e seleção do [checklist PRISMA 2020](https://www.prisma-statement.org/s/PRISMA_2020_checklist-ab3g.pdf). Esta investigação de software não é apresentada como revisão científica em conformidade com PRISMA.

## Estratégia de busca

Faça primeiro a busca estrutural por caminhos e tipos. Depois pesquise conteúdo com `rg`. Use `-uuu` apenas nas fontes antigas explicitamente selecionadas, pois Game está ignorada pelo Git.

| Pergunta | Termos iniciais |
| --- | --- |
| Visão do produto | Albion, ARC Raiders, hub, generated maps, instância, expedição, extraction, matchmaking, power level |
| Requisitos | user requirement, proposed, decisão, requirement, WASD, dash, shield, modifier |
| Continuidade | RESUME, handoff, publication, receipt, changeset, restart |
| Autoridade e tempo | authority, ownership, sanitizer, expiry, reconciliation, input clock, skipped, replay |
| Limites | unresolved, remaining, incomplete, failed, not qualified, pendente |

Exemplos executáveis na raiz:

```powershell
rg --files -uuu Game/GameFolder/Documentation Game/GameFolder/AgentTools
rg -n -i -uuu 'unresolved|remaining|incomplete|failed|not.*qualified' Game/GameFolder/Documentation -g '*.md'
rg -n -i '\bTODO\b|\bFIXME\b|NotImplementedException' Assets/Game Packages/dev.purrnet.purrdiction -g '*.cs'
```

A consulta por marcadores identifica candidatos. Ela não prova que uma função é usada, que uma falha é alcançável ou que um item continua pendente. Confira o contexto antes de abrir uma tarefa.

Os resultados mecânicos ficam nos CSVs. As buscas de conversas e a seleção de recibos ficam registradas em Sources.md. Amplie termos quando uma referência revelar vocabulário novo.

## Registro de evidências

Cada achado deve conter: identificador, afirmação, fonte exata, versão/data, tipo de evidência, situação atual, limite e ação recomendada.

Tipos de evidência:

- **Pedido direto:** texto do usuário na conversa de origem.
- **Proposta:** alternativa ou valor sugerido, sem aprovação explícita localizada.
- **Implementação:** código ou configuração efetivamente inspecionado.
- **Resultado registrado:** recibo, relatório ou artefato de uma execução anterior.
- **Resultado desta investigação:** comparação ou verificação executada neste ciclo.
- **Inferência:** interpretação que precisa indicar suas premissas.

Não aplique uma hierarquia única a todas as perguntas. O pedido direto estabelece intenção; o código estabelece implementação; um recibo estabelece o resultado daquele procedimento. Uma síntese anterior do assistente é uma pista para localizar a fonte primária.

Use os estados **confirmado no escopo**, **histórico**, **proposto**, **pendente** ou **refutado**. Evite percentuais arbitrários de confiança.

## Decisões de preservação

- **Manter como atual:** informação necessária ao desenvolvimento e compatível com a base atual.
- **Manter como histórico:** decisão ou resultado importante para entender uma versão anterior.
- **Reescrever com referência:** conhecimento útil com instruções antigas ou ambíguas.
- **Manter local enquanto avalia:** ferramenta ou saída sem necessidade atual demonstrada.
- **Excluir da migração:** material gerado ou local, com justificativa. Esta classificação não autoriza apagar o original.

Conclua um ciclo quando todas as fontes selecionadas tiverem uma situação registrada e as conclusões críticas tiverem evidência ou uma limitação explícita. A revisão integral termina apenas quando os itens pendentes do escopo estiverem tratados; não confunda inventário completo com leitura integral.

## Comunicação em português brasileiro

Adote linguagem técnica controlada inspirada no [ASD-STE100](https://asd-ste100.org/about_STE.html), combinada com as [orientações de linguagem clara do Gov.br](https://www.gov.br/pt-br/guia-de-edicao-de-servicos-do-gov.br/escrevendo-o-seu-texto). ASD-STE100 trata de inglês; esta adaptação em português não declara conformidade com o padrão.

- Apresente a conclusão antes dos detalhes que a sustentam.
- Use uma ação principal por passo e frases curtas em voz ativa.
- Explicite responsável, condição e resultado esperado.
- Use **deve** para obrigação, **recomenda-se** para recomendação e **pode** para opção.
- Preserve nomes do código, parâmetros, caminhos e valores exatos.
- Defina um termo por conceito. Explique a sigla no primeiro uso relevante.
- Separe comportamento esperado, comportamento observado e comportamento ainda não verificado.
- Mantenha resumos pequenos com referências para detalhes.

Glossário inicial: **entrada** é a intenção enviada pelo cliente; **autoridade do servidor** é a responsabilidade de decidir resultados válidos; **reconciliação** corrige a previsão usando estado confirmado; **evidência** é a fonte examinável; **qualificação** é a verificação de um escopo e de condições declarados.

## Melhoria das sugestões

Avalie cada proposta relevante por objetivo, evidência, benefício, custo de manutenção, risco e alternativa. Prefira inventário e comparações antes de indexação semântica: eles resolvem duplicação e identidade de forma direta. Acrescente busca semântica se as perguntas restantes demonstrarem necessidade.

Mantenha instruções pequenas e referências específicas. Essa organização segue as [orientações oficiais do Codex](https://learn.chatgpt.com/guides/best-practices). Atualize as instruções a partir de dificuldades observadas, em vez de acumular regras preventivas sem uso demonstrado.
