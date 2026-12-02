param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [int]$TimeoutSeconds = 75,
    [int]$Port = 0,
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $projectRoot }
$buildRoot = Get-VerificationBuildRoot $projectRoot $Release 'smoke' $resolvedTarget
Assert-VerificationPeers $projectRoot $buildRoot $resolvedTarget

$exeName = Get-VerificationExecutableName $resolvedTarget
$clientPath = Join-Path (Join-Path $buildRoot 'client') $exeName
$serverPath = Join-Path (Join-Path $buildRoot 'server') $exeName
foreach ($artifact in @($clientPath, $serverPath)) {
    if (-not (Test-Path -LiteralPath $artifact -PathType Leaf)) { throw "Missing build: $artifact" }
}
$clientManifest = Get-Content -LiteralPath (Join-Path $buildRoot 'client/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$serverManifest = Get-Content -LiteralPath (Join-Path $buildRoot 'server/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $clientManifest.smokeHooks -or -not $serverManifest.smokeHooks -or
    $clientManifest.sourceDigest -ne $serverManifest.sourceDigest -or
    $clientManifest.configuration -ne $serverManifest.configuration) {
    throw 'Artifacts must be matching smoke builds.'
}

$reportRoot = Join-Path $projectRoot ('TestResults/Standalone/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $reportRoot -Force | Out-Null
$started = [Collections.Generic.List[Diagnostics.Process]]::new()
$expectedExits = [Collections.Generic.HashSet[int]]::new()
$checks = [Collections.Generic.List[string]]::new()
if ($Port -eq 0) { $Port = Get-VerificationFreeUdpPort }
if ($Port -lt 1 -or $Port -gt 65535) { throw 'Invalid smoke-test port.' }

function Start-Peer([string]$path, [string]$role) {
    $peerArgs = @(
        '-batchmode', '-nographics', '-capsuleSmoke', $role, '-capsulePort', [string]$Port,
        '-capsuleReports', (Format-PeerArgument $reportRoot),
        '-logFile', (Format-PeerArgument (Join-Path $reportRoot ($role + '.log')))
    )
    $peer = Start-VerificationPeer $path $peerArgs $projectRoot -Headless
    $started.Add($peer)
    if ($role -like 'reject-*') { [void]$expectedExits.Add($peer.Id) }
    return $peer
}

function Read-Sample([string]$role) {
    $path = Join-Path $reportRoot ($role + '.json')
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    try { return Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json } catch { return $null }
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$seconds = $TimeoutSeconds) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        foreach ($process in $started) {
            if ($process.HasExited -and ($process.ExitCode -ne 0 -or -not $expectedExits.Contains($process.Id))) {
                throw "Unexpected peer exit $($process.Id), code $($process.ExitCode): $description"
            }
        }
        $errors = @(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt')
        if ($errors.Count) { throw ('Player runtime error: ' + $errors[0].FullName) }
        if (& $condition) { return }
        Start-Sleep -Milliseconds 200
    }
    throw "Timed out: $description; reports: $reportRoot"
}

function Distance($a, $b) {
    return [Math]::Sqrt([Math]::Pow($a.x - $b.x, 2) + [Math]::Pow($a.y - $b.y, 2) + [Math]::Pow($a.z - $b.z, 2))
}

$failure = $null
try {
    $server = Start-Peer $serverPath 'server'
    Wait-Until { $sample = Read-Sample 'server'; $sample -and $sample.server } 'dedicated server ready'
    $client1 = Start-Peer $clientPath 'client1'
    $client2 = Start-Peer $clientPath 'client2'
    Wait-Until {
        $a = Read-Sample 'client1'; $b = Read-Sample 'client2'; $s = Read-Sample 'server'
        $a -and $b -and $s -and $a.complete -and $b.complete -and $s.players -eq 2 -and @($s.pawns).Count -eq 2
    } 'two clients complete ordinary input sequence'
    $a = Read-Sample 'client1'; $b = Read-Sample 'client2'; $s = Read-Sample 'server'
    if ($a.server -or $b.server) { throw 'A test client became a server.' }
    $mine1 = @($a.pawns | Where-Object mine); $mine2 = @($b.pawns | Where-Object mine)
    if ($mine1.Count -ne 1 -or $mine2.Count -ne 1 -or $mine1[0].owner -eq $mine2[0].owner) { throw 'Ownership is not unique.' }
    if ((Distance $mine1[0].spawn $mine2[0].spawn) -gt .001) { throw 'Players did not receive the shared spawn.' }
    $checks.Add('PASS equal spawn positions retain distinct owned actors')
    foreach ($pawn in $s.pawns) {
        if ($pawn.jumps -ne 1 -or $pawn.dashes -ne 1 -or -not $pawn.grounded) {
            throw "Authoritative action/landing failure for $($pawn.owner)"
        }
        $displacement = $pawn.position.x - $pawn.spawn.x
        if ($displacement -lt 7.5 -or $displacement -gt 9.3 -or [Math]::Abs($pawn.position.z - $pawn.spawn.z) -gt .05) {
            throw "Walk/run/dash displacement incorrect for $($pawn.owner): $displacement"
        }
        foreach ($sample in @($a, $b)) {
            $copy = @($sample.pawns | Where-Object owner -eq $pawn.owner)
            if ($copy.Count -ne 1 -or $copy[0].jumps -ne 1 -or $copy[0].dashes -ne 1 -or (Distance $copy[0].position $pawn.position) -gt .05) {
                throw "Peer state mismatch for $($pawn.owner)"
            }
        }
    }
    $checks.Add('PASS dedicated server + two standalone clients: unique owners, movement, one jump/dash each, grounding and peer positions')
    foreach ($role in @('reject-protocol', 'reject-config', 'reject-content')) {
        Set-Content -LiteralPath (Join-Path $reportRoot 'expected-denial.txt') -Value $role -Encoding UTF8
        $peer = Start-Peer $clientPath $role
        Wait-Until { Test-Path -LiteralPath (Join-Path $reportRoot ($role + '.result.txt')) } $role
        $result = Get-Content -LiteralPath (Join-Path $reportRoot ($role + '.result.txt')) -Raw -Encoding UTF8
        $expectedReason = @{ 'reject-protocol' = 'Protocol'; 'reject-config' = 'Configuration'; 'reject-content' = 'Content' }[$role]
        if ($result.Trim() -ne "PASS $expectedReason") { throw "Wrong denial: $result" }
        $checks.Add("PASS $role denied without player/pawn")
        if ((Read-Sample 'server').players -ne 2) { throw 'Denied client changed admitted player count.' }
        Remove-Item -LiteralPath (Join-Path $reportRoot 'expected-denial.txt')
    }
    [void]$expectedExits.Add($client2.Id)
    New-Item -ItemType File -Path (Join-Path $reportRoot 'client2.quit') -Force | Out-Null
    Wait-Until { $s = Read-Sample 'server'; $s.players -eq 1 -and @($s.pawns).Count -eq 1 } 'disconnected pawn removed'
    $client3 = Start-Peer $clientPath 'client3'
    Wait-Until {
        $c = Read-Sample 'client3'; $s = Read-Sample 'server'
        $c -and $c.complete -and $s.players -eq 2 -and @($s.pawns).Count -eq 2
    } 'fresh join after disconnect'
    $checks.Add('PASS disconnect cleanup and fresh owned pawn after rejoin')
} catch {
    $failure = $_.Exception.ToString()
} finally {
    foreach ($role in @('client1', 'client2', 'client3', 'server')) {
        New-Item -ItemType File -Path (Join-Path $reportRoot ($role + '.quit')) -Force | Out-Null
    }
    foreach ($process in $started) {
        if (-not $process.HasExited) {
            if (-not $process.WaitForExit(3000)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
        }
    }
    foreach ($process in $started) {
        if ($process.HasExited -and $process.ExitCode -ne 0 -and -not $failure) {
            $failure = "Peer $($process.Id) failed during shutdown: $($process.ExitCode)"
        }
    }
    $lateError = Get-VerificationRuntimeError $reportRoot
    if ($lateError -and -not $failure) { $failure = $lateError }
    $report = [ordered]@{
        release = $clientManifest.release; target = $resolvedTarget; utc = [DateTime]::UtcNow.ToString('O'); port = $Port
        passed = ($null -eq $failure); sourceDigest = $clientManifest.sourceDigest
        configuration = $clientManifest.configuration; checks = @($checks); failure = $failure; artifacts = $reportRoot
    }
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $reportRoot 'result.json') -Encoding UTF8
}
if ($failure) { throw "Standalone smoke failed: $failure`n$reportRoot" }
$checks
Write-Output "Evidence: $reportRoot"
