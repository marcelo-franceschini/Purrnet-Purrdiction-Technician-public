param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [string]$NonLoopbackAddress = ''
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
    throw 'Matching smoke artifacts required'
}

$reportRoot = Join-Path $projectRoot ('TestResults/AuthorityStandalone/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $reportRoot -Force | Out-Null
$port = Get-VerificationFreeUdpPort
$peers = [Collections.Generic.List[object]]::new()
$cases = [Collections.Generic.List[object]]::new()
$failure = $null

function Start-Peer([string]$role) {
    $kind = if ($role -eq 'server') { 'server' } else { 'client' }
    $exePath = Join-Path (Join-Path $buildRoot $kind) $exeName
    $args = @(
        '-batchmode', '-nographics', '-job-worker-count', '1', '-capsuleSmoke', $role,
        '-capsuleSecurity', '1', '-capsulePort', [string]$port,
        '-capsuleReports', (Format-PeerArgument $reportRoot), '-capsuleTrace', '0',
        '-logFile', (Format-PeerArgument (Join-Path $reportRoot "$role.log"))
    )
    if ($role -eq 'reject-local') { $args += @('-capsuleRemoteAddress', $NonLoopbackAddress) }
    $process = Start-VerificationPeer $exePath $args $projectRoot -Headless
    $peers.Add([pscustomobject]@{ role = $role; process = $process; expectedExit = ($role -like 'reject-*') })
}

function Read-Sample([string]$role) {
    for ($n = 0; $n -lt 4; $n++) {
        try {
            $r = Get-Content -LiteralPath (Join-Path $reportRoot "$role.json") -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
            if ($r -and $r.role -eq $role) { return $r }
        } catch { }
        Start-Sleep -Milliseconds 20
    }
    return $null
}

function Assert-Running {
    foreach ($peer in $peers) {
        if ($peer.process.HasExited -and -not $peer.expectedExit) { throw "Unexpected exit $($peer.role)" }
    }
    if (@(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt').Count) {
        throw 'Unexpected runtime error; inspect retained logs'
    }
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$seconds = 30) {
    $deadline = [datetime]::UtcNow.AddSeconds($seconds)
    while ([datetime]::UtcNow -lt $deadline) {
        Assert-Running
        if (& $condition) { return }
        Start-Sleep -Milliseconds 100
    }
    throw "Timeout: $description"
}

function Distance($a, $b) {
    return [math]::Sqrt([math]::Pow($a.x - $b.x, 2) + [math]::Pow($a.y - $b.y, 2) + [math]::Pow($a.z - $b.z, 2))
}

try {
    Start-Peer 'server'
    Wait-Until { $r = Read-Sample 'server'; $r -and $r.server } 'server ready'
    if ($NonLoopbackAddress) {
        New-Item -ItemType File -Path (Join-Path $reportRoot 'expected-denial.txt') -Force | Out-Null
        Start-Peer 'reject-local'
        Wait-Until { Test-Path -LiteralPath (Join-Path $reportRoot 'reject-local.result.txt') } 'non-loopback client denied'
        if ((Get-Content -LiteralPath (Join-Path $reportRoot 'reject-local.result.txt') -Raw -Encoding UTF8).Trim() -ne 'PASS LocalOnly' -or
            (Read-Sample 'server').players -ne 0) {
            throw 'Non-loopback admission policy failed'
        }
        Remove-Item -LiteralPath (Join-Path $reportRoot 'expected-denial.txt')
        'PASS actual non-loopback source denied LocalOnly without a pawn'
    }
    Start-Peer 'client1'; Wait-Until { $r = Read-Sample 'client1'; $s = Read-Sample 'server'; $s -and $s.players -eq 1 -and $r } 'innocent admitted'
    Start-Peer 'client2'; Wait-Until { $r = Read-Sample 'client2'; $s = Read-Sample 'server'; $s -and $s.players -eq 2 -and $r } 'attacker admitted'
    Wait-Until {
        $a = Read-Sample 'client2'; $i = Read-Sample 'client1'
        @($a.pawns | Where-Object mine).Count -eq 1 -and @($i.pawns | Where-Object mine).Count -eq 1
    } 'owned client actors'
    Start-Sleep -Seconds 3
    $attackerOwner = @((Read-Sample 'client2').pawns | Where-Object mine)[0].owner
    $innocentOwner = @((Read-Sample 'client1').pawns | Where-Object mine)[0].owner
    $kinds = @(
        'nan-movement', 'extreme-movement', 'malformed-trigger', 'replay-flood', 'oversized-batch',
        'nan-aim', 'infinite-aim', 'coordinate-aim', 'wrong-life', 'expired-command', 'future-command',
        'sequence-jump', 'retired-shield', 'not-equipped', 'wrong-owner', 'unknown-entity', 'outer-window',
        'outer-overflow', 'counter-burst', 'local-state', 'local-delete-other', 'local-projectile',
        'forged-server-frame', 'claimed-modifier', 'cooldown-burst', 'repeated-command', 'duplicate-roster',
        'four-presses', 'legal-control', 'outer-future'
    )
    $requestId = 0
    foreach ($kind in $kinds) {
        $before = Read-Sample 'server'
        $ownBefore = @($before.combat.actors | Where-Object owner -eq $attackerOwner)[0]
        $ownPawnBefore = @($before.pawns | Where-Object owner -eq $attackerOwner)[0]
        $innocentBefore = @($before.pawns | Where-Object owner -eq $innocentOwner)[0]
        if ($kind -eq 'forged-server-frame') {
            New-Item -ItemType File -Path (Join-Path $reportRoot 'expected-forged-frame-denial.txt') -Force | Out-Null
        }
        $requestId++
        Write-VerificationControl (Join-Path $reportRoot 'attack.json') ([ordered]@{ id = $requestId; kind = $kind } | ConvertTo-Json)
        Wait-Until {
            $c = Read-Sample 'client2'
            if ($c.authority.error) { throw $c.authority.error }
            $c.authority.requestId -eq $requestId -and $c.authority.invoked
        } "attack invokes installed wire path: $kind"
        $invoked = Read-Sample 'client2'; $wire = $invoked.authority
        if ($kind -notin @('outer-overflow', 'outer-future', 'outer-window', 'local-state', 'local-delete-other', 'local-projectile', 'forged-server-frame')) {
            $untilTick = [uint64]$wire.firstTick + [uint64]$wire.ticks + 30
            Wait-Until { $s = Read-Sample 'server'; [uint64]$s.simulationTick -ge $untilTick } "server consumes scheduled input: $kind"
        } else {
            Start-Sleep -Seconds 2
        }
        $after = Read-Sample 'server'; $client = Read-Sample 'client2'
        [ordered]@{ kind = $kind; wire = $wire; serverBefore = $before; serverAfter = $after; clientAfter = $client } |
            ConvertTo-Json -Depth 18 | Set-Content -LiteralPath (Join-Path $reportRoot 'case-current.json') -Encoding UTF8
        $own = @($after.combat.actors | Where-Object owner -eq $attackerOwner)[0]
        $innocent = @($after.pawns | Where-Object owner -eq $innocentOwner)[0]
        $victim = @($after.combat.actors | Where-Object name -eq 'Near Target B')[0]
        $expected = switch ($kind) {
            'claimed-modifier' { 1 }; 'cooldown-burst' { 3 }; 'repeated-command' { 1 }
            'duplicate-roster' { 1 }; 'four-presses' { 1 }; 'legal-control' { 1 }; default { 0 }
        }
        $delta = [long]$own.casts - [long]$ownBefore.casts
        if ($delta -ne $expected) { throw "$kind accepted $delta expected $expected" }
        if ($after.players -ne 2 -or @($after.pawns).Count -ne 2 -or
            (Distance $innocent.position $innocentBefore.position) -gt .02 -or
            $innocent.jumps -ne $innocentBefore.jumps -or $innocent.dashes -ne $innocentBefore.dashes) {
            throw "$kind changed innocent player or topology"
        }
        if ($own.health -ne 100 -or $own.shield -ne 30 -or $own.mana -gt 100 -or $own.mana -lt 0 -or
            $own.selectedModifier -ne 0 -or $own.castModifier -ne 0 -or $victim.dotNextTick -ne 0) {
            throw "$kind changed server resources/modifiers illegally"
        }
        if ($expected -eq 0 -and $own.dealt -ne $ownBefore.dealt) { throw "$kind caused unauthorized server damage" }
        if ($expected -gt 0 -and ([long]$own.dealt - [long]$ownBefore.dealt) -ne 15 * $expected) { throw "$kind damage accounting is not exact" }
        if ($after.combat.duplicateHits -ne 0 -or $after.combat.overflows -ne 0) { throw "$kind duplicate hit or query overflow" }
        $ingressField = switch ($kind) {
            'nan-movement' { 'nonfiniteMovement' }; 'extreme-movement' { 'extremeMovement' }
            'oversized-batch' { 'oversizedBatch' }; 'nan-aim' { 'nonfiniteAim' }
            'infinite-aim' { 'nonfiniteAim' }; 'coordinate-aim' { 'nonfiniteAim' }
            'claimed-modifier' { 'claimedPressModifier' }; default { $null }
        }
        if ($ingressField -and ([long]$after.ingress.$ingressField -le [long]$before.ingress.$ingressField -or $after.ingress.lastSuspiciousObject -ne $own.id)) {
            throw "$kind was not observed raw at the authoritative sanitizer"
        }
        $expectedFailure = switch ($kind) {
            'malformed-trigger' { 1 }; 'replay-flood' { 1 }; 'nan-aim' { 10 }; 'infinite-aim' { 10 }
            'coordinate-aim' { 10 }; 'wrong-life' { 3 }; 'expired-command' { 4 }; 'future-command' { 4 }
            'sequence-jump' { 2 }; 'retired-shield' { 1 }; 'not-equipped' { 16 }; default { $null }
        }
        if ($null -ne $expectedFailure -and ($own.lastFailure -ne $expectedFailure -or $own.rejections -le $ownBefore.rejections)) {
            throw "$kind did not reach the expected authoritative rejection"
        }
        if ($kind -eq 'replay-flood' -and ([long]$own.rejections - [long]$ownBefore.rejections) -ne 1) {
            throw 'Duplicate transport uploads were decoded/simulated as fresh commands'
        }
        $movementDelta = Distance $own.position $ownBefore.position
        $maximumSingleSampleMove = 6.5 * (.1 + 1.0 / 60) + .01
        if ($kind -eq 'extreme-movement' -and $movementDelta -gt $maximumSingleSampleMove) {
            throw "Extreme input exceeded bounded sample plus missing-input grace: $movementDelta > $maximumSingleSampleMove"
        }
        if ($kind -eq 'nan-movement' -and (Distance $own.position $ownBefore.position) -gt .02) {
            throw 'NaN movement moved authoritative actor'
        }
        if ($kind -eq 'counter-burst') {
            $ownPawn = @($after.pawns | Where-Object owner -eq $attackerOwner)[0]
            if ($ownPawn.jumps -ne $ownPawnBefore.jumps -or $ownPawn.dashes -ne $ownPawnBefore.dashes) {
                throw 'Oversized action counters bypassed jump/dash admission'
            }
        }
        if ($kind -eq 'local-delete-other' -and @($client.pawns | Where-Object owner -eq $innocentOwner).Count -ne 1) {
            throw 'Client-local deletion did not restore verified topology'
        }
        if ($kind -eq 'local-projectile' -and ($after.combat.bolts -ne 0 -or $client.combat.bolts -ne 0)) {
            throw 'Forged local projectile did not leave verified topology'
        }
        if ($kind -eq 'forged-server-frame') {
            if (-not (Test-Path -LiteralPath (Join-Path $reportRoot 'expected-frame-denials.log'))) {
                throw 'Forged server-frame packet did not produce the expected server-origin rejection'
            }
            Remove-Item -LiteralPath (Join-Path $reportRoot 'expected-forged-frame-denial.txt')
        }
        if ($kind -eq 'local-state') {
            $local = @($client.combat.actors | Where-Object owner -eq $attackerOwner)[0]
            if ($local.health -ne 100 -or $local.mana -gt 100 -or $local.shield -ne 30 -or
                $local.casts -ne $own.casts -or (Distance $local.position $own.position) -gt .05) {
                throw 'Client tampering did not reconcile'
            }
        }
        $cases.Add([pscustomobject]@{
            kind = $kind; passed = $true; expectedAccepts = $expected; actualAccepts = $delta
            movementDelta = $movementDelta; maximumSingleSampleMove = $maximumSingleSampleMove
            rejectionDelta = ([long]$own.rejections - [long]$ownBefore.rejections); lastFailure = $own.lastFailure
            wire = $wire; serverBefore = $before; serverAfter = $after; clientAfter = $client
        })
        $cases | ConvertTo-Json -Depth 18 | Set-Content -LiteralPath (Join-Path $reportRoot 'cases.json') -Encoding UTF8
        "PASS ${kind}: server accepts=$delta; innocent unchanged; resources/damage/topology bounded"
    }
    $warnings = Join-Path $reportRoot 'server.warnings.txt'
    if (-not (Test-Path -LiteralPath $warnings) -or -not (Select-String -LiteralPath $warnings -Pattern 'Input entry .* rejected from' -Quiet)) {
        throw 'Actual wrong-owner/unknown-entity receiver rejection evidence missing'
    }
} catch {
    $failure = $_.Exception.ToString() + "`n" + $_.ScriptStackTrace + "`n" + $_.InvocationInfo.PositionMessage
} finally {
    foreach ($peer in $peers) {
        New-Item -ItemType File -Path (Join-Path $reportRoot ($peer.role + '.quit')) -Force | Out-Null
    }
    foreach ($peer in $peers) {
        $cleanupFailure = Stop-VerificationPeer $peer.process (Join-Path $reportRoot ($peer.role + '.quit'))
        if ($cleanupFailure -and -not $failure) { $failure = $cleanupFailure }
    }
    if (-not $failure -and @(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt').Count) {
        $failure = 'Unexpected runtime error during shutdown; inspect retained logs'
    }
    [ordered]@{
        release = $Release; target = $resolvedTarget; utc = [datetime]::UtcNow.ToString('O')
        passed = ($null -eq $failure); sourceDigest = $manifest.sourceDigest; configuration = $manifest.configuration
        cases = $cases.Count; nonLoopbackTest = $(if ($NonLoopbackAddress) { 'requested; see typed denial evidence' } else { 'NOT RUN' })
        failure = $failure; artifacts = $reportRoot
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $reportRoot 'result.json') -Encoding UTF8
}
if ($failure) { throw "Authority run failed: $failure`n$reportRoot" }
"Evidence: $reportRoot"
