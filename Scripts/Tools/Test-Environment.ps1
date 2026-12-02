param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$EditorPath,
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = ''
)

$ErrorActionPreference = 'Stop'
$isWindowsHost = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
$isLinuxHost = (-not $isWindowsHost) -and ($IsLinux -or [IO.File]::Exists('/proc/meminfo'))

if (-not $isWindowsHost -and -not $isLinuxHost) {
    throw "Unsupported host platform $([Environment]::OSVersion.Platform); Windows x64 or Linux x86_64 is required."
}

if (-not $Target) {
    $Target = if ($isLinuxHost) { 'Linux' } else { 'Windows' }
}

$root = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
if ($isWindowsHost -and $root.Length -gt 97) {
    throw "Unity Mono import/build paths require a shorter checkout for these pinned packages: project root is $($root.Length) characters; maximum 97. Use a fresh short checkout instead of changing Windows-wide path settings."
}

if ($isWindowsHost -and $PSVersionTable.PSVersion -lt [version]'5.1') {
    throw 'PowerShell 5.1 or newer is required.'
}
if ($isLinuxHost -and $PSVersionTable.PSVersion -lt [version]'7.0') {
    throw 'PowerShell Core (pwsh) 7.0 or newer is required on Linux.'
}
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Install Git and add it to PATH before launching Unity.'
}

$versionLine = Select-String -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$'
if (-not $versionLine) { throw 'Cannot parse ProjectSettings/ProjectVersion.txt.' }
$version = $versionLine.Matches[0].Groups[1].Value.Trim()

if (-not $EditorPath -and (Get-Command unity -ErrorAction SilentlyContinue)) {
    try {
        $response = (& unity editors --installed --format json 2>$null | Out-String) | ConvertFrom-Json
        if ($LASTEXITCODE -eq 0 -and $response -and $response.success) {
            $installation = @($response.data.items | Where-Object version -eq $version | Select-Object -First 1)
            if ($installation.Count) { $EditorPath = $installation[0].location }
        }
    } catch { }
}

if (-not $EditorPath) {
    $candidates = if ($isLinuxHost) {
        @(
            (Join-Path $HOME "Unity/Hub/Editor/$version/Editor/Unity"),
            "/opt/unity/Editor/$version/Editor/Unity",
            "/opt/Unity/Hub/Editor/$version/Editor/Unity",
            '/opt/unity/Editor/Unity'
        )
    } else {
        @(
            (Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"),
            (Join-Path ${env:ProgramFiles(x86)} "Unity/Hub/Editor/$version/Editor/Unity.exe")
        )
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            $EditorPath = $candidate
            break
        }
    }
}

if (-not $EditorPath -or -not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) {
    $expectedBinary = if ($isLinuxHost) { 'Unity' } else { 'Unity.exe' }
    throw "Install Unity $version with $Target Dedicated Server Build Support, or supply -EditorPath '<path to $expectedBinary>'."
}

$EditorPath = (Resolve-Path -LiteralPath $EditorPath).Path
$editorDirectory = Split-Path $EditorPath
$dataRoot = Join-Path $editorDirectory 'Data'
if (-not (Test-Path -LiteralPath $dataRoot)) {
    $dataRoot = Join-Path (Split-Path $editorDirectory) 'Data'
}

if ($Target -eq 'Linux') {
    $playback = Join-Path $dataRoot 'PlaybackEngines/LinuxStandaloneSupport'
    $devVariation = Join-Path $playback 'Variations/linux64_server_development_mono'
    $relVariation = Join-Path $playback 'Variations/linux64_server_nondevelopment_mono'
    if (-not (Test-Path -LiteralPath $playback) -or
        (-not (Test-Path -LiteralPath $devVariation) -and -not (Test-Path -LiteralPath $relVariation))) {
        throw "Install Linux Build Support (Mono) and Linux Dedicated Server Build Support for Unity $version."
    }
} else {
    $playback = Join-Path $dataRoot 'PlaybackEngines/WindowsStandaloneSupport'
    $devVariation = Join-Path $playback 'Variations/win64_server_development_mono'
    $relVariation = Join-Path $playback 'Variations/win64_server_nondevelopment_mono'
    if (-not (Test-Path -LiteralPath $playback) -or
        (-not (Test-Path -LiteralPath $devVariation) -and -not (Test-Path -LiteralPath $relVariation))) {
        throw "Install Windows Dedicated Server Build Support for Unity $version."
    }
}

$installedVersion = $null
if ($isWindowsHost) {
    $installedVersion = (Get-Item -LiteralPath $EditorPath).VersionInfo.ProductVersion
} else {
    $parentName = Split-Path (Split-Path $EditorPath) -Leaf
    if ($parentName -match '^\d+\.\d+\.\d+') { $installedVersion = $parentName }
    elseif (Test-Path -LiteralPath (Join-Path $dataRoot 'PlaybackEngines')) { $installedVersion = $version }
}
if ($installedVersion -and -not $installedVersion.StartsWith($version, [StringComparison]::Ordinal)) {
    throw "Expected Unity $version, found $installedVersion at the supplied EditorPath."
}

[pscustomobject]@{
    passed = $true
    editorVersion = $version
    editorPath = $EditorPath
    hostPlatform = if ($isLinuxHost) { 'Linux' } else { 'Windows' }
    target = $Target
    platform = if ($Target -eq 'Linux') { 'Linux x86_64 Mono' } else { 'Windows x64 Mono' }
    powershell = $PSVersionTable.PSVersion.ToString()
}
