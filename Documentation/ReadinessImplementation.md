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
