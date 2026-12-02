param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [string]$DistDirectory = '',
    [string]$ReportDirectory = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
$distDir = if ($DistDirectory) { $DistDirectory } else { Join-Path $projectRoot 'Dist' }
$reportDir = if ($ReportDirectory) { $ReportDirectory } else { Join-Path $projectRoot "TestResults/Release/$resolvedTarget" }
New-Item -ItemType Directory -Path $reportDir -Force | Out-Null

if ($resolvedTarget -eq 'Linux') {
    if (Test-IsWindowsHost) {
        throw 'Linux release package smoke must execute on a Linux host.'
    }
    $pySmoke = Join-Path $projectRoot 'Scripts/Linux/tests/release_package_smoke.py'
    & python3 -B $pySmoke --dist $distDir --reports $reportDir
    if ($LASTEXITCODE -ne 0) { throw "Linux release package smoke failed: $LASTEXITCODE" }
    return
}

$serverZips = @(Get-ChildItem -LiteralPath $distDir -Filter 'CapsuleLab-win64-server-v*.zip' -File | Sort-Object Name)
$clientZips = @(Get-ChildItem -LiteralPath $distDir -Filter 'CapsuleLab-win64-client-v*.zip' -File | Sort-Object Name)
if ($serverZips.Count -lt 1 -or $clientZips.Count -lt 1) {
    throw "Missing Windows client/server release .zip packages in $distDir"
}

$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('capsule-win-pkg-smoke-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
$serverProc = $null
try {
    $srvUnpack = Join-Path $tempRoot 'server'
    $cliUnpack = Join-Path $tempRoot 'client'
    Expand-Archive -LiteralPath $serverZips[-1].FullName -DestinationPath $srvUnpack -Force
    Expand-Archive -LiteralPath $clientZips[-1].FullName -DestinationPath $cliUnpack -Force

    $srvExe = @(Get-ChildItem -LiteralPath $srvUnpack -Filter 'CapsuleLab.exe' -File -Recurse)[0]
    $cliExe = @(Get-ChildItem -LiteralPath $cliUnpack -Filter 'CapsuleLab.exe' -File -Recurse)[0]
    if (-not $srvExe -or -not $cliExe) { throw 'Unpacked release package missing CapsuleLab.exe' }

    $port = Get-VerificationFreeUdpPort
    $token = 'release-smoke-secret-token'
    $cfgPath = Join-Path $tempRoot 'server-config.json'
    @{
        mode = 'Loopback'; bindAddress = '127.0.0.1'; remoteAddress = '127.0.0.1'; port = $port
        maxPlayers = 4; sessionName = 'ReleaseSmoke-Win64'; token = $token; allowInternet = $false; timeoutSeconds = 6
    } | ConvertTo-Json | Set-Content -LiteralPath $cfgPath -Encoding UTF8

    $srvLog = Join-Path $tempRoot 'server.log'
    $cliOkLog = Join-Path $tempRoot 'client-ok.log'
    $cliBadLog = Join-Path $tempRoot 'client-bad.log'

    $serverProc = Start-VerificationPeer -FilePath $srvExe.FullName -ArgumentList @(
        (Format-PeerArgument '-batchmode'), (Format-PeerArgument '-nographics'),
        (Format-PeerArgument '-server'), (Format-PeerArgument '-config'), (Format-PeerArgument $cfgPath),
        (Format-PeerArgument '-logFile'), (Format-PeerArgument $srvLog)
    ) -WorkingDirectory $srvExe.DirectoryName -Headless

    $deadline = [DateTime]::UtcNow.AddSeconds(25)
    $readyText = ''
    while ([DateTime]::UtcNow -lt $deadline) {
        if (Test-Path -LiteralPath $srvLog -PathType Leaf) {
            $readyText = Get-Content -LiteralPath $srvLog -Raw -ErrorAction SilentlyContinue
            if ($readyText -match '\[CapsuleServer\] Ready') { break }
        }
        Start-Sleep -Milliseconds 250
    }
    if ($readyText -notmatch '\[CapsuleServer\] Ready') { throw "Windows release server did not become ready on UDP $port." }
    if ($readyText.Contains($token)) { throw 'Secret token leaked into Windows server log.' }

    $cliOk = Start-VerificationPeer -FilePath $cliExe.FullName -ArgumentList @(
        (Format-PeerArgument '-batchmode'), (Format-PeerArgument '-nographics'),
        (Format-PeerArgument '-connect'), (Format-PeerArgument '127.0.0.1'),
        (Format-PeerArgument '-port'), (Format-PeerArgument "$port"),
        (Format-PeerArgument '-token'), (Format-PeerArgument $token),
        (Format-PeerArgument '-logFile'), (Format-PeerArgument $cliOkLog)
    ) -WorkingDirectory $cliExe.DirectoryName -Headless
    Start-Sleep -Seconds 5
    if (-not $cliOk.HasExited) { $cliOk.Kill() }
    $cliOkText = if (Test-Path -LiteralPath $cliOkLog) { Get-Content -LiteralPath $cliOkLog -Raw } else { '' }
    if ($cliOkText -match 'NullReferenceException|DllNotFoundException') { throw 'Windows release client threw startup exception.' }

    $cliBad = Start-VerificationPeer -FilePath $cliExe.FullName -ArgumentList @(
        (Format-PeerArgument '-batchmode'), (Format-PeerArgument '-nographics'),
        (Format-PeerArgument '-connect'), (Format-PeerArgument '127.0.0.1'),
        (Format-PeerArgument '-port'), (Format-PeerArgument "$port"),
        (Format-PeerArgument '-token'), (Format-PeerArgument 'wrong-smoke-token'),
        (Format-PeerArgument '-logFile'), (Format-PeerArgument $cliBadLog)
    ) -WorkingDirectory $cliExe.DirectoryName -Headless
    Start-Sleep -Seconds 4
    if (-not $cliBad.HasExited) { $cliBad.Kill() }

    $srvAfter = Get-Content -LiteralPath $srvLog -Raw
    if ($srvAfter -notmatch 'InvalidToken|Authentication failed') {
        throw 'Expected InvalidToken rejection not observed in Windows release server log.'
    }
    if ($serverProc.HasExited) { throw 'Windows release server exited unexpectedly.' }

    $serverProc.Kill()
    Copy-Item -LiteralPath $srvLog -Destination (Join-Path $reportDir 'win64-server.log') -Force
    $summary = [ordered]@{ passed = $true; target = 'Windows'; port = $port; secretLeak = $false; packages = @($serverZips[-1].Name, $clientZips[-1].Name) }
    $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $reportDir 'package-smoke.json') -Encoding UTF8
    Get-Content -LiteralPath (Join-Path $reportDir 'package-smoke.json')
} finally {
    if ($serverProc -and -not $serverProc.HasExited) {
        try { $serverProc.Kill() } catch {}
    }
    Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
