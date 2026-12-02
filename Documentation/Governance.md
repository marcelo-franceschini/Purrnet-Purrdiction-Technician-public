# Governança do Repositório e Política de Commits

Este documento define as regras declarativas de proteção da branch `main`, fluxo de Pull Requests e requisitos de CI do repositório **PurrNet / PurrDiction Technician**.

## Política da Branch `main`

- **Alterações exclusivas via Pull Request:** commits e pushes diretos em `main` são bloqueados, **inclusive para administradores** (`enforce_admins: true`), quando suportado pelo plano do GitHub.
- **Histórico linear e Squash Merge:** preferir **Squash and Merge** com título do PR seguindo Conventional Commits (`squash_merge_commit_title: PR_TITLE`), mantendo a linha do tempo compatível com o Release Please.
- **Mantenedor solo:** `required_approving_review_count: 0`, evitando bloquear o fluxo de um mantenedor individual enquanto mantém a barreira de PR e status checks.
- **Proteções anti-destruição:** `allow_force_pushes: false`, `allow_deletions: false`, `delete_branch_on_merge: true`.
- **Checks obrigatórios:** adicionar os nomes exatos dos contextos à proteção somente após a primeira execução verde no GitHub Actions:
  - `PR Title (Conventional Commits)`
  - `Format and Lint`
  - `Static Analysis and Verifier Tests`
  - Quando Unity CI estiver provisionado: `Unity Self-Hosted (Windows)` / `Unity Self-Hosted (Linux)` (ou os respectivos jobs `game-ci`).

## Aplicação Automática (Idempotente)

Execute em uma máquina com sessão `gh` autenticada e permissão administrativa no repositório:

```bash
chmod +x .github/governance/apply-branch-protection.sh
./.github/governance/apply-branch-protection.sh marcelo-franceschini/Purrnet-Purrdiction-Technician-public main
```

Após confirmar os checks obrigatórios verdes em um PR:

```bash
REQUIRED_CHECKS="PR Title (Conventional Commits),Format and Lint,Static Analysis and Verifier Tests" \
  ./.github/governance/apply-branch-protection.sh marcelo-franceschini/Purrnet-Purrdiction-Technician-public main
```

> [!NOTE]
> Repositórios privados em planos sem GitHub Rulesets/Branch Protection para planos gratuitos retornam **HTTP 403** na API `/branches/main/protection` (fato observado anteriormente no histórico do projeto). Nesse caso, ative **Rulesets** ou faça upgrade/torne o repositório público caso queira imposição server-side completa.

## Conventional Commits

Todos os commits e títulos de PR devem seguir o padrão Conventional Commits em inglês:

- Tipos aceitos: `feat`, `fix`, `perf`, `refactor`, `test`, `build`, `ci`, `docs`, `chore`, `style`, `revert`.
- Validado automaticamente pelo workflow `.github/workflows/pr-title.yml` (`amannn/action-semantic-pull-request`).

## Runners Unity `6000.6.8f1`, Variáveis e Secrets

A versão `6000.6.8f1` (`237b6593792b`) pode não estar publicada nas imagens padrão do `game-ci`. O workflow reutilizável `.github/workflows/unity-build-and-smoke.yml` suporta dois modos via variável de repositório `UNITY_EXECUTION_MODE`:

| Modo (`vars.UNITY_EXECUTION_MODE`) | Runners / Requisitos | Secrets / Vars Necessários |
| --- | --- | --- |
| `self-hosted` | `[self-hosted, Windows, X64, unity-6000.6.8f1]` e `[self-hosted, Linux, X64, unity-6000.6.8f1]` com Unity `6000.6.8f1`, **Windows Dedicated Server Build Support**, **Linux Build Support (Mono)** e **Linux Dedicated Server Build Support** | Runners licenciados localmente; nenhum secret obrigatório para licença |
| `game-ci` | Runners hospedados (`ubuntu-latest`) com `game-ci/unity-builder` e imagem customizada contendo `6000.6.8f1` + módulos Windows/Linux | Secrets: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`; Var: `UNITY_BUILDER_IMAGE` |

Para releases automatizadas com dispatch encadeado ou workflows disparados por tags, configure opcionalmente o secret `RELEASE_PLEASE_TOKEN` (PAT com `contents: write` e `pull-requests: write`), embora o workflow padrão já encadeie a publicação de binários usando `steps.release.outputs.release_created`.
