# Plano de Pull Requests

## Decisão vigente (2026-12-02): PR único

O trabalho vive no repositório público `marcelo-franceschini/Purrnet-Purrdiction-Technician-public` (não é fork). O fork privado (`Purrnet-Purrdiction-Technician`, remoto `private`) e o repositório de origem (`kenzorxuauj/...`, remoto `upstream`) ficam para levar o trabalho de volta por PR depois. A entrega segue em **um PR único**:

| Base | Head | Título (Conventional Commits) |
| --- | --- | --- |
| `main` | `feat/base-multiplayer` | `feat(multiplayer): add cross-platform CI, releases, private sessions and O0-O9 diagnostics` |

- `feat/base-multiplayer` foi criada a partir de `feat/o0-o9-diagnostics-and-s4a` (topo da pilha), sem reescrever histórico; contém as quatro fases mais os commits desta run.
- As branches empilhadas abaixo permanecem **apenas locais** (não foram enviadas ao remoto) e servem como histórico/roteiro de revisão por fase.
- O PR **não é mesclado pela run**: a mesclagem é ato do mantenedor (preferencialmente *squash*, título já em Conventional Commits).
- Os PRs #2 e #5 já existentes no alvo não pertencem a este trabalho e não foram alterados.
- Acompanhamento: [Diario-Execucao-Base-Multiplayer.md](Diario-Execucao-Base-Multiplayer.md) e [Status-Execucao-Base-Multiplayer.md](Status-Execucao-Base-Multiplayer.md).

---

## Histórico: roteiro de PRs empilhados (não adotado)

Na primeira passagem desta estação não havia sessão `gh` autenticada (`gh auth status` sem login); nenhuma alteração foi enviada diretamente para `main` e todo o trabalho foi organizado em **4 branches empilhadas** (`Fase 1` -> `Fase 2` -> `Fase 3` -> `Fase 4`) com escopo pequeno e revisável por fase.

```text
main (2f12951)
 └── feat/infra-crossplatform-ci        (PR #1 — Fase 1)
      └── build/release-please-semver   (PR #2 — Fase 2)
           └── feat/private-internet-multiplayer  (PR #3 — Fase 3)
                └── feat/o0-o9-diagnostics-and-s4a (PR #4 — Fase 4)
```

---

## Ordem de Abertura e Merge (Baixo -> Topo)

| Ordem | Base | Head | Título Conventional Commit | Escopo / Checklist de Revisão |
| --- | --- | --- | --- | --- |
| **PR #1** | `main` | `feat/infra-crossplatform-ci` | `feat(ci): add cross-platform Linux/Windows tooling, packaging, and governance` | Portes seletivos de `847fb7a` (`PredictedRigidbody*`, `ParrelSync`, `Test-VerificationTools.ps1`, auditorias; sem as 26 habilidades experimentais), suporte Linux sem `CAPSULE_COMBAT_DIAGNOSTICS` no release (`CLOCK_MONOTONIC`, `Scripts/Linux/`), scripts `Scripts/Tools/*` + `Scripts/CI/*` em `pwsh`/bash, empacotadores `.zip`/`.tar.gz`/`.AppImage`, workflows CI pinados por SHA, `.github/governance/`, `README.md`, `GettingStarted.md`, `BuildAndValidation.md`. |
| **PR #2** | `feat/infra-crossplatform-ci` | `build/release-please-semver` | `build(release): configure SemVer 0.2.7 baseline and Release Please workflow` | [ReleaseProcess.md](ReleaseProcess.md), reconciliação `0.2.0.7` -> `0.2.7` preservando `Releases.md` e `CHANGELOG.md`, `release-please-config.json`, `.release-please-manifest.json`, checagens de sincronia em `Test-Repository.ps1` / `verify_repo.py`, e `.github/workflows/release-please.yml` encadeando builds + `SHA256SUMS.txt` + upload pós-`release_created`. |
| **PR #3** | `build/release-please-semver` | `feat/private-internet-multiplayer` | `feat(multiplayer): add PrivateInternet mode, host/join UI, and cross-OS config` | `SessionConfig.cs`, `LabDenial`/`LabAdmission` + `Protocol = 10`, comparação em tempo constante em `LocalLabAuthenticator.cs`, `LabSessionBootstrap.cs` sem auto-start no cliente desktop interativo e mantendo invariantes de cena do `ControllerContractValidator`, UI `SessionOverlay` / `TrainingHud.{uxml,uss}` mantendo `TrainingHudAuthoring.Validate()`, `ProjectSettings.asset` (`1280x720`, redimensionável, janela, `CapsuleLab`), `server-config.example.json`, `SessionNetworkChecks.cs` e `Guia-Sessao-Privada.md`. |
| **PR #4** | `feat/private-internet-multiplayer` | `feat/o0-o9-diagnostics-and-s4a` | `feat(diagnostics): add O0-O9 correlation, release smoke, and S4-a experiment` | Correlação O0–O9 enxuta sob `CAPSULE_SMOKE_TESTS \|\| CAPSULE_COMBAT_DIAGNOSTICS` (`PredictionManager.InputDiagnostics.cs`, hooks em `PredictionManager.cs`, `InputPipelineJournal.cs`, captura hardware `CombatInputCapture.cs`, exclusão via `Test-ReleaseAssemblies.ps1`), distinção `RTT` vs `ação -> resultado visível` no `SessionOverlay.cs`, `Invoke-ReleasePackageSmoke.ps1` + `release_package_smoke.py`, `S4-a-Controlled-Experiment.md` + `Invoke-S4aExperiment.ps1` e `Marco3-PublicService-Gaps.md`. |

---

## Comandos do roteiro empilhado (histórico; não executar para o PR único)

```bash
# 1. Subir as 4 branches empilhadas
git push -u origin \
  feat/infra-crossplatform-ci \
  build/release-please-semver \
  feat/private-internet-multiplayer \
  feat/o0-o9-diagnostics-and-s4a

# 2. Abrir os PRs empilhados (após merge do PR #N via squash/rebase, altere a base do PR #(N+1) para main se necessário)
gh pr create --base main --head feat/infra-crossplatform-ci \
  --title "feat(ci): add cross-platform Linux/Windows tooling, packaging, and governance" \
  --body "Implementa Fase 1: governanca, scripts nativos pwsh/Linux, empacotamento e matriz CI."

gh pr create --base feat/infra-crossplatform-ci --head build/release-please-semver \
  --title "build(release): configure SemVer 0.2.7 baseline and Release Please workflow" \
  --body "Implementa Fase 2: SemVer 0.2.7, Release Please e publicacao automatizada de builds + SHA256SUMS.txt."

gh pr create --base build/release-please-semver --head feat/private-internet-multiplayer \
  --title "feat(multiplayer): add PrivateInternet mode, host/join UI, and cross-OS config" \
  --body "Implementa Fase 3 (Marco 2): sessao privada online, UI Host/Join, servidor dedicado e Guia-Sessao-Privada.md."

gh pr create --base feat/private-internet-multiplayer --head feat/o0-o9-diagnostics-and-s4a \
  --title "feat(diagnostics): add O0-O9 correlation, release smoke, and S4-a experiment" \
  --body "Implementa Fase 4: pipeline O0-O9, metricas SessionOverlay, smoke real de pacotes release e experimento S4-a."

# 3. Aplicar branch protection na main (requer admin do repositorio)
python3 -B Scripts/capsule.py protect-branch marcelo-franceschini/Purrnet-Purrdiction-Technician-public --branch main
```

> [!TIP]
> Se o GitHub retargetar automaticamente PRs dependentes ao fazer merge do PR anterior na `main` (habilitado nativamente quando `delete-branch-on-merge` está ligado no PR anterior, especialmente em merges normal/rebase), confira sempre os *files changed* de cada PR após o merge anterior; em merges *squash*, execute `git rebase --onto main <antiga-base> <branch>` antes do próximo merge.
