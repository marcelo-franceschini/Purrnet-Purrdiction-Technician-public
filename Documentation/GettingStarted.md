# Getting started on another PC

## Install prerequisites

Install Git, then Unity Hub and **Unity 6000.6.8f1**. Select **Windows Dedicated Server Build Support** for that Editor. The supported workflow produces Windows x64 Mono client and dedicated-server builds. A licensed Editor must be available to your user account.

Git must be on PATH before opening Unity Hub or the Editor; restart them after installing Git. Git LFS is needed only to retrieve historical evidence ZIPs. The source project compiles without those archives. PowerShell 5.1+ is required for the supplied Windows process runners. The Unity CLI is optional and was used for this migration; normal build scripts can launch the Editor directly.

## Clone and open

For a regular clone with evidence, install Git LFS, run `git lfs install`, then:

```powershell
git clone https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician.git PurrnetPurrdiction
cd PurrnetPurrdiction
```

For a smaller source checkout, skip automatic downloads of evidence files:

```powershell
$env:GIT_LFS_SKIP_SMUDGE = '1'
try {
    git clone https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician.git PurrnetPurrdiction
} finally {
    Remove-Item Env:GIT_LFS_SKIP_SMUDGE -ErrorAction SilentlyContinue
}
cd PurrnetPurrdiction
```

Use **Add project from disk** in Unity Hub and select the cloned directory itself. `Assets`, `Packages` and `ProjectSettings` are directly inside it. Unity restores packages and imports assets on first open; allow it to finish. Keep `packages-lock.json` under version control and do not delete it to work around a package error.

Check prerequisites with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\Tools\Test-Environment.ps1
```

If the Editor was installed elsewhere, add `-EditorPath 'D:\Unity\6000.6.8f1\Editor\Unity.exe'`. This only selects an installed Editor; it does not change a machine-wide setting or install modules.

## Run the laboratory

Open `Assets/Game/Scenes/ControllerLab.unity`, save any intended edits, and enter Play Mode. The original Editor starts a local host on UDP 5000. WASD moves, Shift runs, Ctrl dashes and Space jumps. See the [manual](UserManual.md) for combat and UI controls.

For a second Editor instance, use **ParrelSync > Clones Manager** to create a local clone. Start the host first, then the clone. Save authoring only in the original. Clones belong beside the project and never enter version control. The installed ParrelSync copies `Packages`, so stop the clone and synchronize packages after any SDK/package update before reopening it.

Client and server admission currently accepts loopback only. Giving another developer the repository lets them run the lab on their own machine; it does not enable a cross-machine public match.

## Build and verify

Close the Editor for the checkout to be verified, then follow [BuildAndValidation](BuildAndValidation.md). Neither an old `Library` directory nor an existing build is needed. Unity downloads dependencies from their upstream registries/repositories, so the first import needs network access.

If Git LFS was skipped, evidence paths contain pointer files until you run `git lfs pull`. That does not affect gameplay, checks or builds. A GitHub source ZIP can also contain LFS pointers; prefer a Git clone for normal development.

The former UVCS workspace, temporary helper scripts and external verification folders from the historical documents are not prerequisites. Use commands in this guide and the maintained `Scripts` directory.
