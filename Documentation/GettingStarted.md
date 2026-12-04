# Getting started (Windows x64 & Linux x86_64)

## Install prerequisites

Install **Git**, then **Unity Hub** and **Unity 6000.6.8f1** (`237b6593792b`). Select the Mono build modules matching your target OS:
- **Windows:** Windows Build Support (Mono) and **Windows Dedicated Server Build Support**.
- **Linux:** **Linux Build Support (Mono)** and **Linux Dedicated Server Build Support**.

Git must be on `PATH` before opening Unity Hub or the Editor; restart them after installing Git. Git LFS is needed only to retrieve historical evidence ZIPs. The source project compiles without those archives.

For command-line tooling and verification, install **Python 3.10+** (`python3` on Linux, `python` on Windows). The tooling uses only the standard library, so no extra packages are needed. On Windows, keep the tested checkout path at most **97 characters** to satisfy pinned Mono import path limits.

The Unity CLI is optional; build and verification commands can launch the Editor directly.

## Clone and open

For a regular clone with evidence, install Git LFS, run `git lfs install`, then:

```bash
git clone https://github.com/marcelo-franceschini/Purrnet-Purrdiction-Technician-public.git PurrnetPurrdiction
cd PurrnetPurrdiction
```

For a smaller source checkout, skip automatic downloads of evidence files:

```bash
GIT_LFS_SKIP_SMUDGE=1 git clone https://github.com/marcelo-franceschini/Purrnet-Purrdiction-Technician-public.git PurrnetPurrdiction
cd PurrnetPurrdiction
```

Use **Add project from disk** in Unity Hub and select the cloned directory itself. `Assets`, `Packages` and `ProjectSettings` are directly inside it. Unity restores packages and imports assets on first open; allow it to finish. Keep `packages-lock.json` under version control and do not delete it to work around a package error.

Check prerequisites with:

**Linux:**
```bash
python3 -B Scripts/capsule.py check
python3 -B Scripts/capsule.py environment --target Linux
```

**Windows:**
```bat
python Scripts\capsule.py environment --target Windows
```

If the Editor was installed in a custom path, supply `--editor-path '<path to Unity or Unity.exe>'`. This selects an installed Editor without changing machine-wide settings or installing modules.

## Run the laboratory

Open `Assets/Game/Scenes/ControllerLab.unity`, save any intended edits, and enter Play Mode. The original Editor starts a local host on UDP 5000. WASD moves, Shift runs, Ctrl dashes and Space jumps. See the [manual](UserManual.md) for combat and UI controls.

For a second Editor instance, use **ParrelSync > Clones Manager** to create a local clone. Start the host first, then the clone. Save authoring only in the original. Clones belong beside the project and never enter version control. The installed ParrelSync copies `Packages`, so stop the clone and synchronize packages after any SDK/package update before reopening it.

## Linux AppImage runtime note (`libfuse2`)

Linux release distributions ship both a portable `.tar.gz` and an `.AppImage`. Modern distributions (such as Ubuntu 22.04/24.04+) omit `libfuse2` by default. If launching the `.AppImage` fails with a FUSE error, run it with extraction mode or use the `.tar.gz` archive:

```bash
./CapsuleLab-linux-x86_64-client-v0.3.0.AppImage --appimage-extract-and-run
```

## Build and verify

Close the Editor for the checkout to be verified, then follow [BuildAndValidation](BuildAndValidation.md). Neither an old `Library` directory nor an existing build is needed. Unity downloads dependencies from their upstream registries/repositories, so the first import needs network access.

If Git LFS was skipped, evidence paths contain pointer files until you run `git lfs pull`. That does not affect gameplay, checks or builds. A GitHub source ZIP can also contain LFS pointers; prefer a Git clone for normal development.

### Windows: validation receipt

On a Windows host, with the checkout closed in Unity, one command runs every Windows-only validation and writes one receipt to send back:

```bat
python Scripts\capsule.py windows-validation
```

Without Unity, validate the release packages already downloaded to a folder (for example, the `CapsuleLab-win64-*.zip` files from a release):

```bat
python Scripts\capsule.py windows-validation --dist <downloads-folder>
```

The receipt is written to `TestResults\WindowsValidation\<runId>.json` and lists each step as `PASS`, `FAIL` or `SKIPPED`. The steps and exit codes are described in [BuildAndValidation](BuildAndValidation.md#windows-validation-receipt).
