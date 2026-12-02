param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $projectRoot }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $projectRoot 'Dist' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$releaseRoot = Get-VerificationBuildRoot $projectRoot $Release 'release' $resolvedTarget
foreach ($kind in @('client', 'server')) {
    $null = Assert-VerificationArtifact $projectRoot (Join-Path $releaseRoot $kind) $kind $false '' $resolvedTarget
}

if ($resolvedTarget -eq 'Linux') {
    $script = Join-Path $projectRoot 'Scripts/Linux/package-appimage.sh'
    if (Test-IsWindowsHost) {
        throw 'Linux AppImage/tar.gz packaging must execute on a Linux host.'
    }
    & bash $script $Release $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw "Linux packaging failed: $LASTEXITCODE" }
} else {
    $exampleConfig = Join-Path $projectRoot 'server-config.example.json'
    if (-not (Test-Path -LiteralPath $exampleConfig -PathType Leaf)) {
        $exampleConfig = Join-Path $projectRoot 'Scripts/Linux/server-config.example.json'
    }
    foreach ($kind in @('client', 'server')) {
        $src = Join-Path $releaseRoot $kind
        $bundleName = "CapsuleLab-win64-$kind-v$Release"
        $stageDir = Join-Path $OutputDirectory ".stage-$kind"
        $bundleDir = Join-Path $stageDir $bundleName
        if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
        New-Item -ItemType Directory -Path $bundleDir -Force | Out-Null
        Copy-Item -Path (Join-Path $src '*') -Destination $bundleDir -Recurse -Force
        if (Test-Path -LiteralPath $exampleConfig -PathType Leaf) {
            Copy-Item -LiteralPath $exampleConfig -Destination (Join-Path $bundleDir 'server-config.example.json') -Force
        }
        if ($kind -eq 'server') {
            $bat = "@echo off`r`nsetlocal`r`n`"%~dp0CapsuleLab.exe`" -batchmode -nographics -server %*`r`n"
            [IO.File]::WriteAllText((Join-Path $bundleDir 'start-server.bat'), $bat, [Text.Encoding]::ASCII)
        } else {
            $bat = "@echo off`r`nsetlocal`r`n`"%~dp0CapsuleLab.exe`" -screen-fullscreen 0 %*`r`n"
            [IO.File]::WriteAllText((Join-Path $bundleDir 'start-client.bat'), $bat, [Text.Encoding]::ASCII)
        }
        $zipPath = Join-Path $OutputDirectory "$bundleName.zip"
        if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
        Compress-Archive -Path $bundleDir -DestinationPath $zipPath -CompressionLevel Optimal
        Remove-Item -LiteralPath $stageDir -Recurse -Force
        Write-Output "Created portable Windows package: $zipPath"
    }
}
