# Build and validation

Supported targets: **Windows x64 Mono** and **Linux x86_64 Mono** client and dedicated server, Unity **6000.6.8f1** (`237b6593792b`) with **Windows Dedicated Server Build Support**, **Linux Build Support (Mono)**, and **Linux Dedicated Server Build Support**. Keep the tested checkout closed in Unity. Supply `-ProjectPath` when invoking a script from another directory.

## Full maintained gate

**Linux:**
```bash
pwsh -NoProfile -File ./Scripts/CI/Invoke-ControllerVerification.ps1 -Target Linux
```

**Windows:**
```powershell
pwsh -NoProfile -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -Target Windows
```

An alternate installation can be selected using `-EditorPath '<path to Unity or Unity.exe>'`. The script validates the repository/environment, runs verifier unit tests (`Scripts/Tests/Test-VerificationTools.ps1`), runs the eight Editor gates (`ControllerBuild.RunChecksBatch`), builds four variants (`smoke` and `release`, `client` and `server`), inspects ordinary release assemblies (`Test-ReleaseAssemblies.ps1`), and runs movement/admission and combat smoke scenarios using separate server/client processes. Exceptions and nonzero Editor exits fail the gate.

For regression checks without player builds:

```bash
pwsh -NoProfile -File ./Scripts/CI/Invoke-ControllerVerification.ps1 -ChecksOnly
```

For quick static repository integrity checks on Linux without `pwsh`:

```bash
bash ./Scripts/Tools/test-repository.sh
```

The Editor suites are `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing`, and `input-clock-sdk` (with JUnit XML outputs in `TestResults/*-checks.xml`).

Build output layout:
- **Windows:** `Build/V<Release>/{smoke,release}/{client,server}/CapsuleLab.exe` + `build-manifest.json` (schema v2 with SHA-256 inventory).
- **Linux:** `Build/Linux/V<Release>/{smoke,release}/{client,server}/CapsuleLab.x86_64` + `build-manifest.json` (release builds contain **no** `CAPSULE_SMOKE_TESTS` and **no** `CAPSULE_COMBAT_DIAGNOSTICS`).

Reports are written under `TestResults`; packaged bundles are written under `Dist` (both git-ignored). Source changes invalidate the recorded digest, so rebuild matching endpoints after editing source or settings. Note that `ControllerBuild.SourceFiles()` and `Get-VerificationSourceDigest` ignore `__pycache__` / `*.pyc` to prevent Python bytecode from causing source drift; always run Python helpers with `python3 -B` or `PYTHONDONTWRITEBYTECODE=1`.

## Packaging distributables

After `release` builds exist:

```bash
pwsh -NoProfile -File ./Scripts/CI/Package-Builds.ps1 -Target Linux
pwsh -NoProfile -File ./Scripts/CI/Package-Builds.ps1 -Target Windows
```

- **Windows:** produces `Dist/CapsuleLab-win64-client-v<ver>.zip` and `Dist/CapsuleLab-win64-server-v<ver>.zip` with `.bat` launchers and `server-config.example.json`.
- **Linux:** produces `Dist/CapsuleLab-linux-x86_64-{client,server}-v<ver>.tar.gz` and `.AppImage` (via `appimagetool`; on hosts without `libfuse2`, test/run with `--appimage-extract-and-run`).

## Additional multiplayer scenarios

After matching `smoke` builds exist:

```powershell
pwsh -NoProfile -File ./Scripts/CI/Invoke-AuthoritySmoke.ps1 -ProjectPath .
pwsh -NoProfile -File ./Scripts/CI/Invoke-CombatSmoke.ps1 -ProjectPath . -ModifierMatrix
pwsh -NoProfile -File ./Scripts/CI/Invoke-InputTimingMatrix.ps1 -ProjectPath . -ImpairedFirst
```

Linux headless Python equivalents (run with `python3 -B`, optional `LAB_PIN=1` / `LAB_HIDE_INPUT=1` for automated load runs only):

```bash
PYTHONDONTWRITEBYTECODE=1 python3 -B ./Scripts/Linux/tests/standalone_smoke.py
PYTHONDONTWRITEBYTECODE=1 python3 -B ./Scripts/Linux/tests/combat_smoke.py --modifier-matrix
PYTHONDONTWRITEBYTECODE=1 LAB_PIN=1 LAB_HIDE_INPUT=1 python3 -B ./Scripts/Linux/tests/load.py --clients 8 --seconds 120 --input-trace
```

The load runner (`Invoke-CombatLoad.ps1` / `Invoke-CapacityQualification.ps1`) enforces the 768 MiB available RAM floor, fixed budgets from `Scripts/CI/qualification-profile.json`, and lossless command-journal accounting in `Qualification` mode.

## CI, runners and secrets

- `.github/workflows/pr-title.yml`: validates Conventional Commits PR titles.
- `.github/workflows/source-checks.yml`: validates `.editorconfig` formatting on the diff, GitHub Actions SHA pinning, JSON/YAML/Python/Bash/PowerShell AST syntax, `Test-Repository.ps1`, `verify_repo.py`, and `Test-VerificationTools.ps1` on `ubuntu-latest`.
- `.github/workflows/unity-build-and-smoke.yml` & `.github/workflows/pr-unity.yml`: reusable Windows & Linux matrix build, assembly audit, smoke tests, packaging, and 14-day temporary PR artifact upload. Controlled via repository variable `UNITY_EXECUTION_MODE` (`self-hosted` or `game-ci`) and optional `UNITY_BUILDER_IMAGE` (custom Docker image for `6000.6.8f1`).
- Required secrets for `game-ci`: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`. Optional secret for tag/release cross-workflow triggers: `RELEASE_PLEASE_TOKEN`.
- `.github/workflows/unity-windows.yml`: manual Windows qualification and capacity dispatch on `[self-hosted, Windows, X64, unity-6000.6.8f1]`.

Configure repository branch protections via `.github/governance/apply-branch-protection.sh` after confirming exact status check names on a green CI run.

## Independent reproduction

Clone a committed revision via `Scripts/CI/New-VerificationCheckout.ps1` (without copying `Library`, `Build`, or `TestResults`), run the full gate, inspect reports, and verify `git status --porcelain` stays clean.
