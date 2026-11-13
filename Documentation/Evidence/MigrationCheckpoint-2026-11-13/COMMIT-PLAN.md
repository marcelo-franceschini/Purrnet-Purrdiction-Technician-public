# Plano de commits para revisão

Data: 2026-11-13. **Plano aprovado pelo usuário para staging, dois commits e push dos 23 caminhos abaixo**, incluindo o novo objeto LFS de aproximadamente 62,96 MiB. A aprovação mantém PR 2 em draft, sem force-push, merge, deploy, mudança de conta/licença ou testes Unity. Este documento registra escopo e ordem; os resultados efetivos de publicação são conferidos na branch remota e no estado da migração.

## Pré-condições

- Identidade GitHub deve ser kenzorxuauj, tanto em gh quanto no transporte de autenticação Git.
- Origem: repositório privado kenzorxuauj/Purrnet-Purrdiction-Technician; branch fix/readiness-hardening; PR 2 permanece aberto/draft.
- Confirmar HEAD e situação remota antes de publicar. A base desta preparação é 6a8b760cc68ba248ea81b9b8475ee71f8b2a6e40; não sobrescrever avanço remoto com force-push.
- Revalidar hashes do pacote e dos nove arquivos preexistentes de testes/fixtures. Conferir que não entraram novos arquivos de usuário entre revisão e staging.
- Manter Git LFS existente; não aceitar mudança de plano, compra de armazenamento ou outra cobrança como efeito colateral.
- Considerar as lacunas de origem/fonte histórica descritas no README; não declarar backup integral nem nova aprovação de testes.

## Commit 1 proposto — Preservar evidência posterior de aceite e capacidade

Conjunto explícito de **15 arquivos**:

1. Documentation/TestRun-AbilityCorrections-2026-11-10.md
2. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardDeathOwnerFixture.cs
3. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardDeathServerFixture.cs
4. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardOcclusionServerFixture.cs
5. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardSpatialFixture.cs
6. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/GrenadeCoverFixture.cs
7. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/GrenadeCoverServerFixture.cs
8. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/GrenadeCoverServerRecorder.cs
9. Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/WeaponSwitchFixture.cs
10. Documentation/Evidence/MigrationCheckpoint-2026-11-13/README.md
11. Documentation/Evidence/MigrationCheckpoint-2026-11-13/COMMIT-PLAN.md
12. Documentation/Evidence/MigrationCheckpoint-2026-11-13/evidence.zip
13. Documentation/Evidence/MigrationCheckpoint-2026-11-13/manifest.json
14. Documentation/Evidence/MigrationCheckpoint-2026-11-13/verification.json
15. Documentation/Evidence/MigrationCheckpoint-2026-11-13/fixture-provenance.json

O relatório e as oito fixtures são trabalho anterior preservado; a preparação do ZIP não os reescreveu. Arquivos históricos arquivados não são novas ferramentas mantidas nem novos testes executados.

## Commit 2 proposto — Reconciliar estado do jogo e plano da migração

Conjunto explícito de **oito documentos**:

1. Documentation/AIWorkflow-ImplementationPlan.md
2. Documentation/AIWorkflow-Reassessment-2026-11-13.md
3. Documentation/AIWorkflow/MigrationStatus.md
4. Documentation/ValidationStatus.md
5. Documentation/ProjectContext.md
6. Documentation/BuildAndValidation.md
7. Documentation/Luna-AcceptanceHandoff-2026-11-10.md
8. Documentation/README.md

Atualizar as sínteses depois do checkpoint para que um novo agente não execute o handoff Luna antigo nem interprete integração ACP como operação diária aceita. A visão operacional final é o HEAD dos dois commits juntos; não entregar a outra sessão apenas o commit intermediário com resumos antigos.

## Publicação e conferência posteriores

Preparar somente os conjuntos aprovados, inspecionar diff staged e atributo LFS e criar os commits em ordem. Não usar git add de toda a árvore. Não misturar alterações surgidas depois desta revisão.

O push aprovado preserva branch e PR draft, sem merge/deploy. Publicar primeiro o commit de evidência, conferir a revisão remota e recuperar/verificar os dois objetos LFS necessários. Só então preparar o commit de handoff com esse resultado confirmado e publicá-lo. A entrega operacional é o HEAD dos dois commits, não o estado intermediário. A publicação de cada etapa só é declarada após sua conferência.

Excluídos dos commits: Artifacts/AIWorkflow, ZIP anterior, TestResults brutos, Library, executáveis, perfis de agentes, credenciais, bancos de memória e conversas privadas. Helpers temporários da preparação ficam em Artifacts e não mudam o digest de Scripts.
