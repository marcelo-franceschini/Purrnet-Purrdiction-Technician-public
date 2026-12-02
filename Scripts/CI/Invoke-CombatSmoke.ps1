param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [int]$Latency = 0,
    [int]$Jitter = 0,
    [int]$Loss = 0,
    [int]$SoakSeconds = 0,
    [ValidateRange(1, 30)][int]$Clients = 2,
    [switch]$TraceOff,
    [switch]$ModifierMatrix
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $projectRoot }
$buildRoot = Get-VerificationBuildRoot $projectRoot $Release 'smoke' $resolvedTarget
Assert-VerificationPeers $projectRoot $buildRoot $resolvedTarget

$exeName = Get-VerificationExecutableName $resolvedTarget
$manifest = Get-Content -LiteralPath (Join-Path $buildRoot 'client/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$serverManifest = Get-Content -LiteralPath (Join-Path $buildRoot 'server/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $manifest.smokeHooks -or -not $serverManifest.smokeHooks -or
    $manifest.sourceDigest -ne $serverManifest.sourceDigest -or
    $manifest.configuration -ne $serverManifest.configuration) {
    throw 'Matching smoke artifacts required.'
}

$reportRoot = Join-Path $projectRoot ('TestResults/CombatStandalone/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $reportRoot -Force | Out-Null
$port = Get-VerificationFreeUdpPort
$peers = [Collections.Generic.List[object]]::new()
$checks = [Collections.Generic.List[string]]::new()

function Read-Sample([string]$role) {
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        try {
            $sample = Get-Content -LiteralPath (Join-Path $reportRoot "$role.json") -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
            if ($sample -and $sample.role -eq $role -and $sample.utc) { return $sample }
        } catch { }
        Start-Sleep -Milliseconds 20
    }
    return $null
}

function Start-Peer([string]$role) {
    $kind = if ($role -eq 'server') { 'server' } else { 'client' }
    $exePath = Join-Path (Join-Path $buildRoot $kind) $exeName
    $arguments = @(
        '-batchmode', '-nographics', '-capsuleSmoke', $role, '-capsuleCombat', '1',
        '-capsuleCapacityLoad', [string]([int]($Clients -gt 2)), '-capsulePort', [string]$port,
        '-capsuleReports', (Format-PeerArgument $reportRoot), '-capsuleLatency', [string]$Latency,
        '-capsuleJitter', [string]$Jitter, '-capsuleLoss', [string]$Loss,
        '-capsuleSoakSeconds', [string]$SoakSeconds, '-capsuleTrace', [string]([int](-not $TraceOff)),
        '-logFile', (Format-PeerArgument (Join-Path $reportRoot "$role.log"))
    )
    if ($ModifierMatrix) { $arguments += @('-capsuleModifierMatrix', '1') }
    $process = Start-VerificationPeer $exePath $arguments $projectRoot -Headless
    $peers.Add([pscustomobject]@{ role = $role; process = $process })
}

function Assert-Running {
    foreach ($peer in $peers) {
        if ($peer.process.HasExited) { throw "Unexpected exit: $($peer.role), code $($peer.process.ExitCode)" }
    }
    $errors = @(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt')
    if ($errors.Count) { throw "Runtime error: $($errors[0].FullName)" }
    foreach ($peer in $peers) {
        $sample = Read-Sample $peer.role
        if ($sample -and $sample.combat.failure) { throw "$($peer.role): $($sample.combat.failure)" }
    }
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$seconds = 100) {
    $deadline = [datetime]::UtcNow.AddSeconds($seconds)
    while ([datetime]::UtcNow -lt $deadline) {
        Assert-Running
        if (& $condition) { return }
        Start-Sleep -Milliseconds 250
    }
    throw "Timeout: $description"
}

function Distance($a, $b) {
    return [math]::Sqrt([math]::Pow($a.x - $b.x, 2) + [math]::Pow($a.y - $b.y, 2) + [math]::Pow($a.z - $b.z, 2))
}

$failure = $null
try {
    Start-Peer 'server'
    Wait-Until { $s = Read-Sample 'server'; $s -and $s.server } 'server starts'
    for ($i = 1; $i -le $Clients; $i++) {
        Start-Peer "client$i"
        if ($i -le 2) {
            $expectedPlayers = $i
            Wait-Until { $s = Read-Sample 'server'; $s -and $s.players -eq $expectedPlayers } "principal client$i admitted"
        }
    }
    Wait-Until {
        $s = Read-Sample 'server'; if (-not $s -or $s.players -ne $Clients) { return $false }
        for ($i = 1; $i -le $Clients; $i++) {
            $c = Read-Sample "client$i"; if (-not $c -or -not $c.combat.complete) { return $false }
        }
        return $true
    } 'skills/modifiers complete through ordinary input' $(if ($ModifierMatrix) { 420 } else { 100 })
    Wait-Until {
        $s = Read-Sample 'server'
        for ($i = 1; $i -le $Clients; $i++) {
            $c = Read-Sample "client$i"; $mine = @($c.pawns | Where-Object mine)
            if ($mine.Count -ne 1) { return $false }
            $authority = @($s.pawns | Where-Object owner -eq $mine[0].owner)
            if ($authority.Count -ne 1 -or (Distance $mine[0].position $authority[0].position) -gt .05) { return $false }
        }
        return $true
    } 'settled client/server poses agree'
    $s = Read-Sample 'server'
    for ($i = 1; $i -le $Clients; $i++) {
        $c = Read-Sample "client$i"; if ($c.server) { throw "Client role failure: client$i" }
        $mine = @($c.pawns | Where-Object mine)[0]
        $actor = @($s.combat.actors | Where-Object owner -eq $mine.owner)
        if ($actor.Count -ne 1) { throw 'Missing authoritative actor' }
        if ($ModifierMatrix) {
            $matrix = $c.combat.matrix
            if (-not $matrix.complete -or @($matrix.cases).Count -ne 33 -or
                @($matrix.cases | Where-Object { -not $_.passed -or $_.damage -ne $_.expected -or -not $_.selectionChanged -or $_.unexpectedStatus }).Count) {
                throw "Modifier matrix failed: client$i"
            }
            $sum = 0; foreach ($case in $matrix.cases) { $sum += $case.damage }
            $accepted = 0; foreach ($skill in @('strike', 'bolt', 'ray', 'ground', 'channel', 'charge')) { $accepted += $actor[0].accepted.$skill }
            if ($actor[0].dealt -ne $sum + $matrix.preparationDamage -or $actor[0].casts -ne 36 + $matrix.preparationCasts -or $accepted -ne $actor[0].casts) {
                throw "Extra/missing damage or activations in client$i matrix"
            }
            $c | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot ("client$i-verified.json")) -Encoding UTF8
            $checks.Add("PASS client${i}:30 skill/modifier pairs +3 overlapping casts, frozen payloads, exact global damage/activation accounting")
            continue
        }
        if ($i -gt 2) {
            $checks.Add("PASS capacity peer client${i}: unique owned actor and settled pose; sustained legal Bolt input begins with soak")
            continue
        }
        if (-not $c.combat.shieldObserved) { throw "Shield failure: client$i" }
        if (-not $TraceOff -and ($c.combat.serverRecords -lt 1 -or $c.combat.predictedRecords -lt 1 -or $c.combat.historicalServerRecords -lt 1)) {
            throw "Missing labelled diagnostic/history feed: client$i"
        }
        foreach ($skill in @('strike', 'bolt', 'ray', 'ground', 'channel', 'charge')) {
            if ($actor[0].accepted.$skill -ne 1) { throw "Exactly-once acceptance failed: client$i $skill = $($actor[0].accepted.$skill)" }
        }
        if ($actor[0].dealt -lt 75 -or $actor[0].pulses -lt 1 -or $actor[0].pulses -gt 7) {
            throw "Insufficient combat effects/pulse count: client$i"
        }
        if ($actor[0].shield -ne 30) { throw "Passive shield missing: client$i" }
        $checks.Add("PASS client${i}: six exactly-once server accepts, damage, channel pulses, passive shield30, settled pose")
    }
    if ($s.combat.overflows -ne 0) { throw 'Unexpected query/hit budget overflow' }
    if ($s.combat.duplicateHits -ne 0) { throw 'Legal scenario staged duplicate hits; investigate' }
    $s | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot 'server-verified.json') -Encoding UTF8
    $checks.Add('PASS no runtime errors or query/effect budget overflow')
    if ($SoakSeconds -gt 0) {
        New-Item -ItemType File -Path (Join-Path $reportRoot 'combat-soak.start') -Force | Out-Null
        $deadline = [datetime]::UtcNow.AddSeconds($SoakSeconds)
        $history = [Collections.Generic.List[object]]::new()
        while ([datetime]::UtcNow -lt $deadline) {
            Assert-Running; $sample = Read-Sample 'server'
            if (-not $sample -or ([datetime]::UtcNow - [datetime]::Parse($sample.utc).ToUniversalTime()).TotalSeconds -gt 3) {
                throw 'Missing/stale sustained server report'
            }
            if ($sample.players -ne $Clients -or $sample.combat.overflows -gt 0 -or
                $sample.combat.bolts -gt $sample.maxBolts -or $sample.combat.areas -gt $sample.maxAreas) {
                throw 'Sustained session exceeded its population/instance/query bounds'
            }
            $clientSamples = @(for ($i = 1; $i -le $Clients; $i++) {
                $c = Read-Sample "client$i"
                if (-not $c -or $c.players -ne $Clients -or ([datetime]::UtcNow - [datetime]::Parse($c.utc).ToUniversalTime()).TotalSeconds -gt 3) {
                    throw "Missing/stale/disconnected sustained client$i"
                }
                $c
            })
            $history.Add([pscustomobject]@{ server = $sample; clients = $clientSamples })
            Start-Sleep -Seconds 1
        }
        $history | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $reportRoot 'soak-history.json') -Encoding UTF8
        $checks.Add("PASS $SoakSeconds seconds of legal sustained Bolt input; retained memory/timing are measurements, not a leak-proof certification")
    }
} catch {
    $failure = $_.Exception.ToString()
} finally {
    foreach ($peer in $peers) {
        New-Item -ItemType File -Path (Join-Path $reportRoot ($peer.role + '.quit')) -Force | Out-Null
    }
    foreach ($peer in $peers) {
        $cleanupFailure = Stop-VerificationPeer $peer.process (Join-Path $reportRoot ($peer.role + '.quit'))
        if ($cleanupFailure -and -not $failure) { $failure = $cleanupFailure }
    }
    $lateError = Get-VerificationRuntimeError $reportRoot
    if ($lateError -and -not $failure) { $failure = $lateError }
    [ordered]@{
        release = $Release; target = $resolvedTarget; utc = [datetime]::UtcNow.ToString('O'); passed = ($null -eq $failure)
        sourceDigest = $manifest.sourceDigest; configuration = $manifest.configuration; clients = $Clients
        latency = $Latency; jitter = $Jitter; loss = $Loss; soakSeconds = $SoakSeconds
        modifierMatrix = [bool]$ModifierMatrix; traceEnabled = (-not $TraceOff); checks = @($checks)
        failure = $failure; artifacts = $reportRoot
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $reportRoot 'result.json') -Encoding UTF8
}
if ($failure) { throw "Combat standalone failed: $failure`n$reportRoot" }
$checks
Write-Output "Evidence: $reportRoot"
