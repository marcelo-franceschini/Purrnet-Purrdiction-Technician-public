# Nota de importação: o que não veio do repositório do kenzorx

Esta pasta contém recibos de evidência importados do `upstream/main` do kenzorx (`899f3af`). Esta nota registra o que foi retirado na importação e por quê.

Os arquivos importados não devem ser editados para passar em verificações. Os manifestos desta pasta registram sha256 e tamanho de arquivos, e alterar um arquivo quebra essa prova.

## Retirado

- **Três `evidence.zip` (Git LFS).** Em `AbilityAcceptance-2026-11-11/`, `MigrationCheckpoint-2026-11-13/` e `ReadinessHardening-2026-11-09/`. Segundo o registro desta PR, os objetos não existem no servidor LFS do kenzorx (HTTP 404). O histórico importado foi reescrito para não publicar ponteiros sem objeto: 11 dos 24 commits têm hash novo e 13 mantêm o hash original.
- **31 fixtures** (21 `.cs` e 10 `.ps1`) de `AbilityAcceptanceFixtures-2026-11-11/`, incluindo `Before-*/`. Não foram importadas.
- **Ferramentas** `.ps1`, `.sh` e `.py` de `Scripts/`. Ver [Auditoria-Ferramentas-Kenzorx.md](../Auditoria-Ferramentas-Kenzorx.md).

## Links que não resolvem nesta árvore

Todos são consequência do que foi retirado. Não foram corrigidos, para não alterar documentos importados.

- `Documentation/Evidence/AbilityAcceptance-2026-11-11/README.md` → `evidence.zip`
- `Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/README.md` → fixtures listadas acima
- `Documentation/Evidence/MigrationCheckpoint-2026-11-13/README.md` → `evidence.zip` (2 links)
- `Documentation/Evidence/ReadinessHardening-2026-11-09/README.md` → `evidence.zip`
- `Documentation/TestRun-AbilityCorrections-2026-11-10.md` → 4 fixtures e `Invoke-EditorCombatProbe.ps1`
- `Documentation/ProductionReadinessPlan.md` → 9 scripts `.ps1`
- `Documentation/Investigation/Invariants.md` → 4 scripts `.ps1`
- `Documentation/History/Releases/V0.2.0.1/UserManual.md` → 2 scripts `.ps1`

Links para `TestResults/` e para caminhos locais de outras máquinas também não resolvem, mas não estão versionados em nenhuma das duas árvores. Não são efeito desta importação.
