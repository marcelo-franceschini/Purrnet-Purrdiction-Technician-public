param([string]$ProjectPath = (Join-Path $PSScriptRoot '..\..'), [string]$EditorPath)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectPath).Path
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'This project currently qualifies Windows x64 client/server builds only.' }
if ($root.Length -gt 97) {
    throw "Unity Mono import/build paths require a shorter checkout for these pinned packages: project root is $($root.Length) characters; maximum 97. Use a fresh short checkout instead of changing Windows-wide path settings."
}
if ($PSVersionTable.PSVersion -lt [version]'5.1') { throw 'PowerShell 5.1 or newer is required.' }
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Install Git and add it to PATH before launching Unity.' }
$versionLine = Select-String -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$'
$version = $versionLine.Matches[0].Groups[1].Value.Trim()
if (-not $EditorPath -and (Get-Command unity -ErrorAction SilentlyContinue)) {
    $response = (& unity editors --installed --format json | Out-String) | ConvertFrom-Json
    if ($LASTEXITCODE -eq 0 -and $response.success) {
        $installation = @($response.data.items | Where-Object version -eq $version | Select-Object -First 1)
        if ($installation.Count) { $EditorPath = $installation[0].location }
    }
}
if (-not $EditorPath) {
    $candidate = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
    if (Test-Path -LiteralPath $candidate) { $EditorPath = $candidate }
}
if (-not $EditorPath -or -not (Test-Path -LiteralPath $EditorPath)) {
    throw "Install Unity $version and Windows Dedicated Server Build Support, or supply -EditorPath '<path to Unity.exe>'."
}
$EditorPath = (Resolve-Path -LiteralPath $EditorPath).Path
$editorDirectory = Split-Path $EditorPath
$playback = Join-Path $editorDirectory 'Data\PlaybackEngines\WindowsStandaloneSupport'
if (-not (Test-Path -LiteralPath (Join-Path $playback 'Variations\win64_server_development_mono'))) {
    throw "Install Windows Dedicated Server Build Support for Unity $version."
}
$installedVersion = (Get-Item -LiteralPath $EditorPath).VersionInfo.ProductVersion
if (-not $installedVersion.StartsWith($version, [StringComparison]::Ordinal)) {
    throw "Expected Unity $version, found $installedVersion at the supplied EditorPath."
}
[pscustomobject]@{ passed = $true; editorVersion = $version; editorPath = $EditorPath; platform = 'Windows x64 Mono'; powershell = $PSVersionTable.PSVersion.ToString() }
