# Build and validation

Supported targets: **Windows x64 Mono** and **Linux x86_64 Mono** client and dedicated server, Unity **6000.6.8f1** (`237b6593792b`) with **Windows Dedicated Server Build Support**, **Linux Build Support (Mono)**, and **Linux Dedicated Server Build Support**. Keep the tested checkout closed in Unity. Supply `--project-path` when invoking a command from another directory.

All commands run through one entry point: `python3 -B Scripts/capsule.py <command>` on Linux, or `python Scripts\capsule.py <command>` on Windows. `python3 -B Scripts/capsule.py --help` lists the commands and `<command> --help` lists the options. Python 3.10+ is the only tooling prerequisite, besides `gh` for `protect-branch` and the optional `appimagetool` for AppImage packages.

## Full maintained gate

**Linux:**
```bash
python3 -B Scripts/capsule.py verify --target Linux
```

**Windows:**
```bat
python Scripts\capsule.py verify --target Windows
```

An alternate installation can be selected using `--editor-path '<path to Unity or Unity.exe>'`. The command validates the repository/environment, runs verifier unit tests (`python3 -B -m unittest discover -s Scripts/tests -t Scripts`), runs the Editor checks (`ControllerBuild.RunChecksBatch`), builds four variants (`smoke` and `release`, `client` and `server`) with `ControllerBuild.RunLinuxBatch` on Linux or `ControllerBuild.RunBatch` on Windows, inspects ordinary release assemblies (`release-assemblies`), and runs movement/admission and combat smoke scenarios using separate server/client processes. Exceptions and nonzero Editor exits fail the gate. `--full` also runs the authority smoke (`authority-smoke`) and a combat run with 80 ms latency, 20 ms jitter and 2% packet loss, and discovers a local non-loopback address for the authority checks; `unity-windows.yml` runs the Windows gate with `--full`.

Para distribuir um cliente que conecta automaticamente, defina `CAPSULE_CLIENT_ENDPOINT` como `host:porta` no ambiente do processo de build. Por exemplo, no Linux: `CAPSULE_CLIENT_ENDPOINT=lab.example.org:5000 python3 -B Scripts/capsule.py verify --target Linux`. O build release inclui `client-endpoint.txt` no inventário e os pacotes o carregam junto ao executável. Sem esse valor, o cliente abre o menu. Argumentos explícitos de sessão têm precedência; builds de smoke não incorporam o endereço. Inicie o servidor remoto com `-server -allowInternet` e configure sua rede para receber a porta UDP escolhida. Sem token, qualquer pessoa que alcança o servidor pode tentar entrar.

For regression checks without player builds:

```bash
python3 -B Scripts/capsule.py verify --target Linux --checks-only
```

O gate também executa a assembly `CapsuleGame.EditModeTests` pelo Unity Test Framework. O relatório XML e o log ficam em `TestResults/Verification`; uma execução vazia ou com testes ignorados falha na validação.

Para calcular o atraso de apresentação a partir de traces de sincronização capturados na mesma máquina, execute `python3 -B Scripts/capsule.py sync-delay <diretório> [cliente ...]`. O comando valida as amostras, grava `sync-delay.json` no diretório e exige clocks monotônicos comparáveis; não mede latência entre máquinas diferentes.

Com os builds Linux `capacity` gerados por `ControllerBuild.BuildLinuxCapacityBatch`, execute `python3 -B Scripts/capsule.py capacity-ramp --clients 2 --totals 2,10,30,100` para medir etapas com clientes reais e bots conduzidos pelo servidor. Os bots não são conexões reais: os resultados são diagnósticos e não qualificam a mesma quantidade de jogadores conectados. `python3 -B Scripts/capsule.py bot` inicia o bot de prática local com um build Linux `owner`. A sonda no Editor interativo usa `python3 -B Scripts/capsule.py editor-combat-probe --project-path <projeto> --definition <habilidade>`.

A direção dos bots de servidor usa um mundo ECS próprio, atualizado explicitamente no tick do PurrDiction. A simulação de movimento e combate dos jogadores roda em ECS, pelos adaptadores descritos no Backlog; a física (`CharacterController` e consultas PhysX) e a lag compensation do PurrNet continuam fora do ECS. Em 4 de dezembro de 2026, duas execuções diagnósticas com dois clientes reais e 98 bots mantiveram aproximadamente 60 ticks/s; o p99 do processamento foi 3,36 ms antes e 3,44 ms depois da direção ECS. Os recibos locais são `c4faa05ddc8b4624b93cc7dfaffcff7e` e `7272ae248f1f4b1e8fbd52edf00e80b0`. Uma execução por versão não estabelece uma diferença estatística nem qualifica 100 conexões.

For quick static repository integrity checks, without Unity:

```bash
python3 -B Scripts/capsule.py check
```

The Editor suites are `motor`, `combat`, `training`, `shield`, `modifier`, `authority`, `input-timing`, `input-clock-sdk`, `tooling`, `ability-example` and `ability-next` (with JUnit XML outputs in `TestResults/*-checks.xml`). `ability-example` covers the 28 ability definitions, input/state, selection and modifier commitment; `ability-next` covers piercing, emission and pass ledgers, finite cone/ring queries, channel and area lifecycles and lunge collision. Those two are custom gates: Unity Test Runner does not discover them.

Build output layout:
- **Windows:** `Build/V<Release>/{smoke,release}/{client,server}/CapsuleLab.exe` + `build-manifest.json` (schema v2 with SHA-256 inventory).
- **Linux:** `Build/Linux/V<Release>/{smoke,release}/{client,server}/CapsuleLab.x86_64` + `build-manifest.json` (release builds contain **no** `CAPSULE_SMOKE_TESTS` and **no** `CAPSULE_COMBAT_DIAGNOSTICS`).

Reports are written under `TestResults`; packaged bundles are written under `Dist` (both git-ignored). Source changes invalidate the recorded digest, so rebuild matching endpoints after editing source or settings. Note that `ControllerBuild.SourceFiles()` and `common.source_digest()` (`Scripts/capsule/common.py`) ignore `__pycache__` / `*.pyc` to prevent Python bytecode from causing source drift; always run Python helpers with `python3 -B` or `PYTHONDONTWRITEBYTECODE=1`.

## Golden master (refactoring guard)

`python3 -B Scripts/capsule.py golden` runs the deterministic simulation core (ability state machine and motor with real physics)
with fixed seeds and compares the SHA-256 chain of every tick, the network schema of each struct, the contract fingerprints and
the hot-path allocation with `Scripts/golden/golden-master.json`. It also compares the `CombatWorld` golden
(`Scripts/golden/combat-world-golden.json`): scripted fights (melee, bolts, rays with lag, channels, charges, areas, modifiers,
capacity overflow and six seeded fuzz runs) under a scripted network, with a SHA-256 chain of every tick. The fights run twice
in one process before the values are trusted. It is also one of the ten suites of `verify`.
A refactoring must leave both files identical. An intended change is regenerated with `golden --update` and reviewed as a diff.
The `CombatWorld` golden runs only in a batch workspace, because it replaces the open scenes with an empty one.
Method and coverage: [Refatoracao-Cobertura.md](Refatoracao-Cobertura.md).

## Windows validation receipt

On a Windows host, with the checkout closed in Unity, `windows-validation` runs every Windows-only validation in one command and writes one receipt to send back:

```bat
python Scripts\capsule.py windows-validation
```

The steps are: repository checks, tool tests, the Unity environment check for Windows, the same scope as `verify --target Windows` (regression, Windows `smoke` and `release` builds, assembly audit and smokes), the Windows `.zip` packaging, and the release package smoke (server and client, token, shutdown). Each step is recorded as `PASS`, `FAIL` or `SKIPPED`. A failed step is recorded and the remaining steps still run; the Unity steps are skipped when the Unity environment check fails. The command exits with `1` when any step fails.

- `--dist <folder>` skips Unity and validates the `CapsuleLab-win64-*-v*.zip` packages in that folder, for example the files downloaded from a release.
- `--skip-unity` skips the Unity steps and validates the packages already in `Dist`.
- `--editor-path '<path to Unity or Unity.exe>'` selects a nonstandard Editor, as in `verify`.
- The receipt is written to `TestResults\WindowsValidation\<runId>.json` and records the run id, UTC time, host, Python version, source commit, overall result and each step.

The receipt's own note lists two checks that remain manual: Windows and Linux over two networks, and the visual UI check (see [Guia-Sessao-Privada](Guia-Sessao-Privada.md)). `--allow-non-windows` rehearses the steps on another OS; it is not a Windows validation.

## Packaging distributables

After `release` builds exist:

```bash
python3 -B Scripts/capsule.py package --target Linux
```

```bat
python Scripts\capsule.py package --target Windows
```

- **Windows:** produces `Dist/CapsuleLab-win64-client-v<ver>.zip` and `Dist/CapsuleLab-win64-server-v<ver>.zip` with `.bat` launchers and `server-config.example.json`.
- **Linux:** produces `Dist/CapsuleLab-linux-x86_64-{client,server}-v<ver>.tar.gz` and, when `appimagetool` is found on `PATH` (or the command named by `APPIMAGETOOL`), `.AppImage` (on hosts without `libfuse2`, test/run with `--appimage-extract-and-run`).
- The shipped player launchers (`start-server.bat`, `start-server.sh`, `start-client.bat`, `start-client.sh` and the AppImage `AppRun`) are tiny launchers generated by `package`, not tooling.

On Linux, use the AppImage or `start-client.sh` to open the client. In a Wayland session with a Wayland socket, these launchers pass Unity's `-force-wayland` option for windowed clients. Run `python3 -B Scripts/capsule.py package-smoke --target Linux` on an active display to check the packaged client window and the loopback server handshake. On a headless Linux runner, provide Xvfb, xauth and Mesa with software OpenGL, and run the same command with `xvfb-run -a`. The smoke writes its report and player logs under `TestResults/Release/Linux`.

## Additional multiplayer scenarios

After matching `smoke` builds exist:

```bash
python3 -B Scripts/capsule.py authority-smoke
python3 -B Scripts/capsule.py combat-smoke --modifier-matrix
python3 -B Scripts/capsule.py input-timing-matrix --impaired-first
```

Headless standalone and load runs use the same entry point (`LAB_PIN=1` and `LAB_HIDE_INPUT=1` are optional and only for automated load runs):

```bash
python3 -B Scripts/capsule.py standalone-smoke
LAB_PIN=1 LAB_HIDE_INPUT=1 python3 -B Scripts/capsule.py combat-load --clients 8 --seconds 120 --input-trace
```

The load runner (`combat-load` / `capacity-qualification`) enforces the 768 MiB available RAM floor, fixed budgets from `Scripts/CI/qualification-profile.json`, and lossless command-journal accounting in `Qualification` mode.

## CI, runners and secrets

- `.github/workflows/pr-title.yml`: validates Conventional Commits PR titles.
- `.github/workflows/source-checks.yml`: validates `.editorconfig` formatting on the changed files (`Scripts/CI/check_formatting.py`), `git diff --check`, GitHub Actions SHA pinning and JSON syntax (`Scripts/CI/check_workflows.py`), Python syntax of every script, the repository checks (`python3 -B Scripts/capsule.py check`) and the offline tool tests (`python3 -B -m unittest discover -s Scripts/tests -t Scripts`) on `ubuntu-latest`.
- `.github/workflows/unity-build-and-smoke.yml` & `.github/workflows/pr-unity.yml`: reusable Windows & Linux matrix build, assembly audit, smoke tests, packaging, and 14-day temporary PR artifact upload. Controlled via repository variable `UNITY_EXECUTION_MODE` (`self-hosted` or `game-ci`) and optional `UNITY_BUILDER_IMAGE` (custom Docker image for `6000.6.8f1`).
- Required secrets for `game-ci`: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`. Optional secret for tag/release cross-workflow triggers: `RELEASE_PLEASE_TOKEN`.
- `.github/workflows/unity-windows.yml`: manual Windows qualification and capacity dispatch on `[self-hosted, Windows, X64, unity-6000.6.8f1]`.

Configure repository branch protections with `python3 -B Scripts/capsule.py protect-branch` (see [Governance](Governance.md)) after confirming exact status check names on a green CI run.

## Independent reproduction

Create an independent checkout of a committed revision with `checkout` (without copying `Library`, `Build`, or `TestResults`), run the full gate there, inspect reports, and verify `git status --porcelain` stays clean:

```bash
python3 -B Scripts/capsule.py checkout --source-path . --destination-path <new-folder> --revision <40-character-commit>
```

The source must be a clean Git checkout whose `HEAD` equals `--revision`, and `--destination-path` must not exist yet.
