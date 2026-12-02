param([string]$ProjectPath = (Join-Path $PSScriptRoot '..\..'), [switch]$SkipGitIndex)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectPath).Path
$problems = [Collections.Generic.List[string]]::new()
foreach ($path in @('Assets/Game/Scenes/ControllerLab.unity', 'Packages/manifest.json', 'Packages/packages-lock.json',
    'ProjectSettings/ProjectVersion.txt', 'Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs',
    'Assets/Game/Runtime/CapsuleGame.Runtime.asmdef', 'Assets/Game/Editor/CapsuleGame.Editor.asmdef',
    'Documentation/README.md', 'Documentation/GettingStarted.md', '.gitignore', '.gitattributes')) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $path))) { $problems.Add("Missing essential file: $path") }
}
$manifest = Get-Content -LiteralPath (Join-Path $root 'Packages/manifest.json') -Raw | ConvertFrom-Json
$lock = Get-Content -LiteralPath (Join-Path $root 'Packages/packages-lock.json') -Raw | ConvertFrom-Json
$network = $manifest.dependencies.'dev.purrnet.purrnet'
if ($network -notmatch '#([0-9a-f]{40})$' -or $Matches[1] -ne $lock.dependencies.'dev.purrnet.purrnet'.hash) {
    $problems.Add('PurrNet must be pinned to the full revision recorded by Package Manager.')
}
if ($lock.dependencies.'dev.purrnet.purrdiction'.source -ne 'embedded') { $problems.Add('Patched PurrDiction must remain embedded.') }
$guids = @{}
$assetCount = 0
foreach ($entry in Get-ChildItem -LiteralPath (Join-Path $root 'Assets') -Recurse -Force) {
    if ($entry.Name.StartsWith('.')) { continue }
    if ($entry.Extension -eq '.meta') {
        $guidMatches = @(Select-String -LiteralPath $entry.FullName -Pattern '^guid: ([0-9a-f]{32})$')
        $guidLines = @(Select-String -LiteralPath $entry.FullName -Pattern '^\s*guid\s*:')
        if ($guidMatches.Count -ne 1 -or $guidLines.Count -ne 1) {
            $problems.Add("Metadata must contain exactly one valid GUID: $($entry.FullName)")
        } else {
            $guid = $guidMatches[0].Matches[0].Groups[1].Value
            if ($guids.ContainsKey($guid)) { $problems.Add("Duplicate asset GUID: $($entry.FullName)") }
            $guids[$guid] = $entry.FullName
        }
        $assetPath = $entry.FullName.Substring(0, $entry.FullName.Length - '.meta'.Length)
        if (-not (Test-Path -LiteralPath $assetPath)) { $problems.Add("Orphan metadata: $($entry.FullName)") }
    } else {
        $assetCount++
        if (-not (Test-Path -LiteralPath ($entry.FullName + '.meta'))) { $problems.Add("Missing metadata: $($entry.FullName)") }
    }
}
foreach ($folder in @('Assets/Game', 'Scripts')) {
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root $folder) -Recurse -File | Where-Object { $_.Extension -in @('.cs', '.ps1') }) {
        if (Select-String -LiteralPath $file.FullName -Pattern '[A-Za-z]:\\Users\\[^\\]+\\' -Quiet) {
            $problems.Add("Machine-specific path in maintained code: $($file.FullName)")
        }
    }
}
if (-not $SkipGitIndex) {
    $files = @(& git -C $root ls-files)
    if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect Git index.' }
    if ($files.Count -eq 0) { $problems.Add('Git index contains no files.') }
    $rootFiles = @('README.md', 'CONTRIBUTING.md', 'CHANGELOG.md', 'THIRD_PARTY_NOTICES.md', 'AGENTS.md', '.codex/config.toml', '.claude/settings.json', '.gitignore', '.gitattributes', '.editorconfig')
    foreach ($file in $files) {
        if ($file -notin $rootFiles -and $file -notmatch '^(Assets|Packages|ProjectSettings|Scripts|Documentation|\.github)/') {
            $problems.Add("Unclassified tracked path: $file")
        }
        if ($file -match '(^|/)(Library|Temp|Logs|UserSettings|TestResults|Builds?|\.plastic|\.vs|[^/]*_clone_\d+)(/|$)' -and
            $file -notmatch '^Assets/' ) { $problems.Add("Generated/local output is tracked: $file") }
    }
    foreach ($required in @('Packages/manifest.json', 'Packages/packages-lock.json', 'Assets/Game/Runtime/CapsuleMotor.cs',
        'Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs', 'ProjectSettings/ProjectVersion.txt')) {
        if ($required -notin $files) { $problems.Add("Essential file missing from Git index: $required") }
    }
}
if ($problems.Count) { throw ($problems -join [Environment]::NewLine) }
[pscustomobject]@{ passed = $true; assetEntries = $assetCount; assetGuids = $guids.Count; gitIndexChecked = -not $SkipGitIndex }
