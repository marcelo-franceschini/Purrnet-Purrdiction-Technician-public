# Documentação do projeto

Este diretório faz parte do código-fonte compartilhado. A documentação descreve tanto o estado atual quanto os resultados históricos; uma evidência de uma versão anterior não valida automaticamente uma revisão nova.

## Comece por aqui

- [Tarefa operacional atual](AIWorkflow/CurrentTask.md): autorizações, modelos/esforço, orçamento, tentativas reais e bloqueio da demonstração; primeiro passo para uma sessão nova.
- [Guia de operação das assinaturas](AIWorkflow/OperatingGuide.md): memória comum, Zed, quadro privado, comandos locais e recuperação.
- [Contexto consolidado para continuar o desenvolvimento](ProjectContext.md): visão, decisões, base técnica, critérios e próximos trabalhos.
- [Reavaliação corrigida do fluxo com três assinaturas](AIWorkflow-Reassessment-2026-11-13.md): procedência, suporte atual a Antigravity e limites da integração; instalações/ACP verificados, migração incompleta.
- [Plano vigente da migração](AIWorkflow-ImplementationPlan.md): checkpoint de evidência, identidades/permissões, continuidade no Zed, memória, quadro, delegação e recuperação, com aprovações e critérios de saída.
- [Estado conferido da migração](AIWorkflow/MigrationStatus.md): o que foi executado, o que continua pendente e o escopo autorizado.
- [Estado atual da validação do jogo](ValidationStatus.md): aceite funcional registrado como concluído; diagnóstico de 30 clientes com falhas; matriz/soak NOT RUN; prontidão global INCOMPLETE.
- [Checkpoint de evidência e recuperação](Evidence/MigrationCheckpoint-2026-11-13/README.md): publicado em 1ae3978; complemento de 62,96 MiB e base anterior recuperados de GitHub e conferidos; lacunas históricas explícitas.
- [Visão geral do repositório](../README.md).
- [Instalação e uso em outro PC](GettingStarted.md).
- [Arquitetura](Architecture.md).
- [Builds e validação](BuildAndValidation.md).
- [Registro do port para Git](Migration.md).
- [Revisão do conteúdo versionado e decisões de retenção](RepositoryContentReview.md).
- [Visão do jogo e requisitos recuperados das conversas](ProductVision.md).
- [Plano e implementação dos exemplos de habilidades](abilities-real-examples.md): doze definições nas seis famílias, dropdowns Abilities/Modifiers, apresentação provisória, checks rápidos e roteiro do teste manual; qualificação longa adiada pelo usuário.
- [Plano e resultado da continuação de habilidades](abilities-next-implementation-plan.md): 16 novas definições implementadas, total de 28; perfuração compartilhada e Drain apenas ofensivo. Checks rápidos e rede curta; revisão manual pendente e testes longos adiados.
- [Investigação do legado e das memórias](Investigation/README.md): protocolo, critérios de código, ferramentas, evidências, achados e pendências.
- [Manual da versão atual declarada, V0.2.0.7](UserManual.md).
- [Estudo de organização do repositório e preparação para equipe](Repository-Organization-Study.md): diagnóstico de 2026-11-09, fontes oficiais, estrutura proposta e plano de migração.
- [Limites de autoridade e segurança](Security.md).
- [Histórico de versões](Releases.md).

## Validação e dependências

- [Guia histórico da campanha Luna](Luna-TestGuide-AbilityCorrections-2026-11-10.md): preparação anterior; a [síntese vigente](ValidationStatus.md) e o relatório acumulado identificam os casos já concluídos e os bloqueios de capacidade.
- [Plano de prontidão aprovado](ProductionReadinessPlan.md).
- [Implementação e resultados atuais da prontidão](ReadinessImplementation.md): distinguir gates concluídos, falhas e qualificações pendentes.
- [Correção de entrada V0.2.0.7 e limites conhecidos](Input-Fix-ValidationV0.2.0.7.md).
- [Patch local do PurrDiction e manutenção](PurrDiction-Clock-PatchV0.2.0.7.md).
- [Índice de evidências V0.2.0.7](Evidence/V0.2.0.7/README.md).
- [Validação anterior do controlador](Validation.md).
- [Qualificação de autoridade V0.2.0.6](Authority-QualificationV0.2.0.6.md).
- [Qualificação de modificadores V0.2.0.5](Modifier-QualificationV0.2.0.5.md).
- [Qualificação de escudo V0.2.0.4](Shield-QualificationV0.2.0.4.md).
- [Qualificação de treinamento V0.2.0.3](Training-QualificationV0.2.0.3.md).
- [Qualificação de combate V0.2.0.2](Combat-QualificationV0.2.0.2.md).

## Como manter esta documentação

Mudanças de comportamento, configuração, dependências e comandos de build devem atualizar o documento correspondente no mesmo pull request. Registre ambiente, revisão do código, procedimento e limitações ao acrescentar resultados. Preserve arquivos históricos com seus hashes originais e identifique claramente o que foi substituído.

O estudo de organização registra o diagnóstico anterior ao port. Para o estado implementado e as verificações executadas, use o registro de migração. Documentos em History e relatórios de versões anteriores preservam seus contextos originais.
