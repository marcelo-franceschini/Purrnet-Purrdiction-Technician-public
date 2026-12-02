param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [switch]$SkipGitIndex
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$problems = [Collections.Generic.List[string]]::new()

foreach ($path in @(
    'Assets/Game/Scenes/ControllerLab.unity',
    'Packages/manifest.json',
    'Packages/packages-lock.json',
    'ProjectSettings/ProjectVersion.txt',
    'Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs',
    'Assets/Game/Runtime/CapsuleGame.Runtime.asmdef',
    'Assets/Game/Editor/CapsuleGame.Editor.asmdef',
    'Documentation/README.md',
    'Documentation/GettingStarted.md',
    '.gitignore',
    '.gitattributes'
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $path))) {
        $problems.Add("Missing essential file: $path")
    }
}

$manifest = Get-Content -LiteralPath (Join-Path $root 'Packages/manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$lock = Get-Content -LiteralPath (Join-Path $root 'Packages/packages-lock.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$network = $manifest.dependencies.'dev.purrnet.purrnet'
if ($network -notmatch '#([0-9a-f]{40})$' -or $Matches[1] -ne $lock.dependencies.'dev.purrnet.purrnet'.hash) {
    $problems.Add('PurrNet must be pinned to the full revision recorded by Package Manager.')
}
if ($lock.dependencies.'dev.purrnet.purrdiction'.source -ne 'embedded') {
    $problems.Add('Patched PurrDiction must remain embedded.')
}

$runtimeAsmdefPath = Join-Path $root 'Assets/Game/Runtime/CapsuleGame.Runtime.asmdef'
if (Test-Path -LiteralPath $runtimeAsmdefPath) {
    $runtimeAsmdef = Get-Content -LiteralPath $runtimeAsmdefPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if (@($runtimeAsmdef.references) -contains 'CapsuleGame.Editor' -or @($runtimeAsmdef.references) -contains 'ParrelSync') {
        $problems.Add('Runtime asmdef must not reference Editor assemblies.')
    }
}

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

foreach ($folder in @('Assets/Game', 'Scripts', '.github')) {
    $folderPath = Join-Path $root $folder
    if (-not (Test-Path -LiteralPath $folderPath)) { continue }
    foreach ($file in Get-ChildItem -LiteralPath $folderPath -Recurse -File -ErrorAction SilentlyContinue) {
        $normalized = $file.FullName.Replace('\', '/')
        if ($normalized -match '/__pycache__/' -or $file.Extension -in @('.pyc', '.pyo')) {
            $problems.Add("Python bytecode artifact in maintained directory: $($file.FullName)")
            continue
        }
        if ($file.Extension -in @('.cs', '.ps1', '.py', '.sh', '.yml', '.yaml')) {
            if (Select-String -LiteralPath $file.FullName -Pattern '([A-Za-z]:\\Users\\[A-Za-z0-9._ -]+\\|/home/[A-Za-z0-9._-]+/|/Users/[A-Za-z0-9._-]+/)' -Quiet) {
                $problems.Add("Machine-specific path in maintained code: $($file.FullName)")
            }
        }
    }
}

if (-not $SkipGitIndex) {
    $files = @(& git -C $root ls-files)
    if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect Git index.' }
    if ($files.Count -eq 0) { $problems.Add('Git index contains no files.') }
    $rootFiles = @('README.md', 'CONTRIBUTING.md', 'CHANGELOG.md', 'THIRD_PARTY_NOTICES.md', '.gitignore', '.gitattributes', '.editorconfig', 'release-please-config.json', '.release-please-manifest.json', 'server-config.example.json')
    foreach ($file in $files) {
        if ($file -notin $rootFiles -and $file -notmatch '^(Assets|Packages|ProjectSettings|Scripts|Documentation|\.github)/') {
            $problems.Add("Unclassified tracked path: $file")
        }
        if ($file -match '(^|/)(Library|Temp|Logs|UserSettings|TestResults|Builds?|\.plastic|\.vs|__pycache__|[^/]*_clone_\d+)(/|$)' -and
            $file -notmatch '^Assets/') {
            $problems.Add("Generated/local output is tracked: $file")
        }
        if ($file -match '\.(pyc|pyo)$') {
            $problems.Add("Compiled Python cache tracked: $file")
        }
    }
    foreach ($required in @(
        'Packages/manifest.json',
        'Packages/packages-lock.json',
        'Assets/Game/Runtime/CapsuleMotor.cs',
        'Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs',
        'ProjectSettings/ProjectVersion.txt'
    )) {
        if ($required -notin $files) { $problems.Add("Essential file missing from Git index: $required") }
    }

    $rpManifestPath = Join-Path $root '.release-please-manifest.json'
    $rpConfigPath = Join-Path $root 'release-please-config.json'
    if ((Test-Path -LiteralPath $rpManifestPath -PathType Leaf) -and (Test-Path -LiteralPath $rpConfigPath -PathType Leaf)) {
        $rpManifest = Get-Content -LiteralPath $rpManifestPath -Raw | ConvertFrom-Json
        $null = Get-Content -LiteralPath $rpConfigPath -Raw | ConvertFrom-Json
        $rpVersion = [string]$rpManifest.'.'
        if ($rpVersion -notmatch '^\d+\.\d+\.\d+$') {
            $problems.Add("Invalid SemVer in .release-please-manifest.json: $rpVersion")
        }
        $contractPath = Join-Path $root 'Assets/Game/Runtime/ControllerContract.cs'
        if (Test-Path -LiteralPath $contractPath -PathType Leaf) {
            $contractText = [IO.File]::ReadAllText($contractPath)
            $contractMatch = [regex]::Match($contractText, 'public const string Release = "([^"]+)"[^\r\n]*')
            if (-not $contractMatch.Success) {
                $problems.Add('Missing ControllerContract.Release constant.')
            } else {
                if ($contractMatch.Groups[1].Value -ne $rpVersion) {
                    $problems.Add("Version mismatch: ControllerContract.Release=$($contractMatch.Groups[1].Value) vs manifest=$rpVersion")
                }
                if ($contractMatch.Value -notmatch 'x-release-please-version') {
                    $problems.Add('ControllerContract.Release line missing x-release-please-version marker.')
                }
            }
        }
        $psPath = Join-Path $root 'ProjectSettings/ProjectSettings.asset'
        if (Test-Path -LiteralPath $psPath -PathType Leaf) {
            $psText = [IO.File]::ReadAllText($psPath)
            $psMatch = [regex]::Match($psText, '(?m)^\s*bundleVersion:\s*([^\s#\r\n]+)([^\r\n]*)$')
            if (-not $psMatch.Success) {
                $problems.Add('Missing bundleVersion in ProjectSettings/ProjectSettings.asset.')
            } else {
                if ($psMatch.Groups[1].Value -ne $rpVersion) {
                    $problems.Add("Version mismatch: ProjectSettings bundleVersion=$($psMatch.Groups[1].Value) vs manifest=$rpVersion")
                }
                if ($psMatch.Groups[2].Value -notmatch 'x-release-please-version') {
                    $problems.Add('ProjectSettings/ProjectSettings.asset bundleVersion missing x-release-please-version marker.')
                }
            }
        }
    }
}

if ($problems.Count) { throw ($problems -join [Environment]::NewLine) }
[pscustomobject]@{ passed = $true; assetEntries = $assetCount; assetGuids = $guids.Count; gitIndexChecked = -not $SkipGitIndex }
