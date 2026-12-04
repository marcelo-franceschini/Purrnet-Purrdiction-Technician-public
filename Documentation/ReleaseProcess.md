# Processo de Versionamento SemVer e Releases Automatizadas

Este documento registra a política de versionamento SemVer 2.0.0 e o fluxo de publicação oficial via Release Please para o repositório **PurrNet / PurrDiction Technician**, sem alterar o histórico técnico preservado em [Releases](Releases.md).

---

## 1. Rejeição do Reset `0.0.1` e Reconciliação de Baseline (`0.2.0.7` -> `0.2.7` -> `0.3.0`)

- **Por que `0.0.1` foi rejeitado:** reiniciar a numeração em `0.0.1` quebraria a ordem cronológica e de evolução em relação aos marcos documentados (`V0.1.0` até `V0.2.0.7` em [Releases](Releases.md), [ProjectContext](ProjectContext.md) e [CHANGELOG](../CHANGELOG.md)), induzindo operadores a confundir builds novas com protótipos anteriores ao controle preditivo/autoritativo de combate.
- **Mapeamento para SemVer 2.0.0 estrito (`MAJOR.MINOR.PATCH`):** a série histórica de 4 segmentos terminou em `0.2.0.7`. Como o padrão SemVer 2.0.0 e o parser genérico do Release Please operam em 3 segmentos numéricos (`X.Y.Z`), a baseline atual é fixada em **`0.2.7`**.
- **Próximo corte planejado:** a primeira release pública da nova infraestrutura multiplataforma e de sessão privada pela internet avançará para **`0.3.0`** (disparada por commits `feat:` antes da estabilidade `1.0.0`), enquanto correções isoladas sem nova funcionalidade produzirão `0.2.8` (`fix:`).
- **Fronteira entre versão de distribuição e compatibilidade de rede:**
  - `ControllerContract.Release` e `PlayerSettings.bundleVersion` identificam a versão humana e o nome dos pacotes distribuídos.
  - A compatibilidade de protocolo entre cliente e servidor continua governada por `ControllerContract.Protocol` (`10`), `ControllerContract.Content` (`controller-input-clock-9`), `ControllerContract.Fingerprint` e `CombatContract.Identity` — `Release` **não** entra no hash de `Fingerprint`.

---

## 2. Fonte Única de Verdade e Sincronização de Arquivos

O manifesto [.release-please-manifest.json](../.release-please-manifest.json) e [release-please-config.json](../release-please-config.json) mantêm sincronizados:

| Arquivo | Campo / Marcador | Papel |
| --- | --- | --- |
| `.release-please-manifest.json` | `".": "0.2.7"` | Estado atual rastreado pelo Release Please. |
| `Assets/Game/Runtime/ControllerContract.cs` | `public const string Release = "0.2.7", ... // x-release-please-version` | Versão compilada no binário cliente/servidor e lida dinamicamente pelos scripts de CI/empacotamento. |
| `ProjectSettings/ProjectSettings.asset` | `bundleVersion: 0.2.7` (sem marcador; **não** está em `extra-files`) | Metadado de versão do Unity Player (`PlayerSettings.bundleVersion`). Atualizado manualmente no PR de release (ver aviso abaixo). |
| `CHANGELOG.md` | Gerenciado por `release-please` abaixo de `# Changelog` | Notas de versão contínuas, mantendo intacto o registro histórico `## Git repository migration`. |

> [!WARNING]
> **`ProjectSettings.asset` fora do Release Please:** o Unity reserializa o asset a cada execução do Editor e **remove comentários YAML**, então o marcador `# x-release-please-version` não sobrevive (observado em Unity `6000.6.8f1`, 2026-12-02). O updater `yaml` do Release Please (17.11.2) também não consegue analisar esse asset (`%TAG !u!`). Por isso `bundleVersion` não é atualizado pelo Release Please; ele é sincronizado pelo comando `python3 -B Scripts/capsule.py sync-version`, que grava em `ProjectSettings.asset` a versão de `.release-please-manifest.json` (com `--check`, o comando apenas falha quando os valores diferem). O job `sync-bundle-version` de `.github/workflows/release-please.yml` executa esse comando no PR de release e faz o commit, mas só quando a variável `HAS_RELEASE_PLEASE_TOKEN` é `true`, porque o push precisa do `RELEASE_PLEASE_TOKEN` (pushes feitos com `GITHUB_TOKEN` não disparam o CI). As checagens de repositório (`python3 -B Scripts/capsule.py check`) continuam exigindo a **paridade** entre `.release-please-manifest.json`, `ControllerContract.Release` (com marcador) e `ProjectSettings.bundleVersion`; sem esse job, o CI do PR de release falha até o mantenedor rodar `python3 -B Scripts/capsule.py sync-version` na branch do PR e enviar o commit de `ProjectSettings/ProjectSettings.asset`.

### Leitura Dinâmica nos Scripts

Os comandos abaixo leem a versão diretamente de `ControllerContract.cs` via `common.project_release()` (`Scripts/capsule/common.py`), evitando versões hardcoded divergentes (smokes, cargas e timings leem a versão por `Scripts/capsule/peers.py`):

- `python3 -B Scripts/capsule.py verify`
- `python3 -B Scripts/capsule.py release-assemblies`
- `python3 -B Scripts/capsule.py package`
- `python3 -B Scripts/capsule.py standalone-smoke`
- `python3 -B Scripts/capsule.py combat-smoke`
- `python3 -B Scripts/capsule.py authority-smoke`
- `python3 -B Scripts/capsule.py combat-load`
- `python3 -B Scripts/capsule.py input-timing-probe`
- `python3 -B Scripts/capsule.py input-timing-matrix`
- `python3 -B Scripts/capsule.py s4a`
- `python3 -B Scripts/capsule.py capacity-qualification`
- `Scripts/capsule/peers.py` (e todos os módulos de runners que o importam)

---

## 3. Fluxo Automatizado em `.github/workflows/release-please.yml`

1. Todo `push` na branch `main` aciona o job `release` (`googleapis/release-please-action` fixado por SHA), usando **Conventional Commits**:
   - `fix:` incrementa `PATCH` (`0.2.7` -> `0.2.8`);
   - `feat:` incrementa `MINOR` (`0.2.7` -> `0.3.0`);
   - `feat!:` ou `BREAKING CHANGE:` antes da `1.0.0` incrementa `MINOR` (ou `MAJOR` conforme evolução para `1.0.0`).
2. Enquanto o PR de release estiver aberto, o Release Please atualiza versões e `CHANGELOG.md` nele sem publicar tag prematuramente.
3. Quando o PR de release é aprovado/mesclado em `main`, o Release Please cria a tag `vX.Y.Z` (`include-component-in-tag: false`) e a GitHub Release, emitindo `outputs.release_created == 'true'`.
4. Somente quando `release_created == 'true'`, os jobs encadeados no mesmo workflow (`build-release-packages` reutilizando `.github/workflows/unity-build-and-smoke.yml` e `publish-release-assets`) executam:
   - Build e smoke para Windows (`x64`) e Linux (`x86_64`) na tag `vX.Y.Z`;
   - Empacotamento em `.zip` (Windows cliente/servidor), `.tar.gz` e `.AppImage` (Linux cliente/servidor);
   - Geração de `SHA256SUMS.txt` sobre os artefatos publicados;
   - Upload idempotente para a GitHub Release com `gh release upload "$TAG_NAME" ... --clobber`.

### Nota Operacional: `GITHUB_TOKEN` vs `RELEASE_PLEASE_TOKEN`

- **Padrão suportado sem configuração extra (`GITHUB_TOKEN`):** o encadeamento pós-`release_created` ocorre dentro da própria run do workflow `release-please.yml`, logo os builds oficiais, checksums e uploads funcionam mesmo usando apenas `secrets.GITHUB_TOKEN`.
- **Limitação conhecida do GitHub Actions com `GITHUB_TOKEN`:** Pull Requests abertos ou atualizados usando `GITHUB_TOKEN` não disparam automaticamente workflows `pull_request` (por regra anti-recursão do GitHub). Para que o PR aberto pelo Release Please execute automaticamente os checks de PR (`PR Title Check`, `Source Checks` e `PR Unity Build`), configure um secret `RELEASE_PLEASE_TOKEN` (PAT fine-grained ou GitHub App token com `contents: write` e `pull-requests: write`). Enquanto esse secret não existir, feche e reabra manualmente o PR de release (ou faça um push vazio) para disparar os checks de PR.
