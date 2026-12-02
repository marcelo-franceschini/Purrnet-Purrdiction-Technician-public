param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [ValidateRange(15, 120)][int]$ClientFps = 30,
    [int]$Latency = 0,
    [int]$Jitter = 0,
    [int]$Loss = 0,
    [int[]]$Stalls = @(0, 0, 25, 50, 75, 100, 125, 150, 200, 250, 350, 0),
    [switch]$Production = $true
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
if (-not $Production) { throw 'This runner supports the shipping SDK timing fixture only.' }
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $ProjectPath }
$build = Get-VerificationBuildRoot $ProjectPath $Release 'smoke' $resolvedTarget
Assert-VerificationPeers $ProjectPath $build $resolvedTarget

$exeName = Get-VerificationExecutableName $resolvedTarget
$one = Get-Content -LiteralPath (Join-Path $build 'client/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$two = Get-Content -LiteralPath (Join-Path $build 'server/build-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($one.status -ne 'completed' -or $two.status -ne 'completed' -or -not $one.smokeHooks -or -not $two.smokeHooks -or
    $one.sourceDigest -ne $two.sourceDigest -or $one.configuration -ne $two.configuration) {
    throw 'Two completed matching diagnostic endpoints required'
}

$root = Join-Path $ProjectPath ('TestResults/InputFix/Controlled/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force | Out-Null
$port = Get-VerificationFreeUdpPort
$peers = @{}; $failure = $null; $trials = [Collections.Generic.List[object]]::new()

function Read-Sample([string]$role) {
    try { Get-Content -LiteralPath (Join-Path $root ($role + '.json')) -Raw -Encoding UTF8 | ConvertFrom-Json }
    catch { return $null }
}

function Running {
    foreach ($p in $peers.Values) { if ($p.HasExited) { throw 'Unexpected owned diagnostic process exit' } }
    if (@(Get-ChildItem -LiteralPath $root -Filter '*.error.txt').Count) { throw 'Runtime error; inspect retained logs' }
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$seconds = 30) {
    $until = [datetime]::UtcNow.AddSeconds($seconds)
    while ([datetime]::UtcNow -lt $until) {
        Running
        if (& $condition) { return }
        Start-Sleep -Milliseconds 100
    }
    throw ('Timeout: ' + $description)
}

function Start-Peer([string]$role) {
    $kind = if ($role -eq 'server') { 'server' } else { 'client' }
    $exe = Join-Path (Join-Path $build $kind) $exeName
    $args = @(
        '-batchmode', '-nographics', '-job-worker-count', '1', '-capsuleSmoke', $role,
        '-capsuleLoad', '1', '-capsuleLoadMode', 'burst', '-capsuleClientFps', [string]$ClientFps,
        '-capsuleLatency', [string]$Latency, '-capsuleJitter', [string]$Jitter, '-capsuleLoss', [string]$Loss,
        '-capsuleInputProbe', '1', '-capsuleSoakSeconds', '180', '-capsuleTrace', '0', '-capsulePort', [string]$port,
        '-capsuleReports', (Format-PeerArgument $root),
        '-logFile', (Format-PeerArgument (Join-Path $root ($role + '.log')))
    )
    $peers[$role] = Start-VerificationPeer $exe $args $ProjectPath -Headless
}

try {
    Start-Peer 'server'; Wait-Until { $s = Read-Sample 'server'; $s -and $s.server } 'server ready'
    Start-Peer 'client1'
    Wait-Until { $a = Read-Sample 'client1'; @($a.pawns | Where-Object { $_.mine -and $_.owner -eq '001' }).Count -eq 1 } 'traced client1 connected as owner 001'
    Start-Peer 'client2'
    Wait-Until { $a = Read-Sample 'client2'; @($a.pawns | Where-Object { $_.mine -and $_.owner -eq '002' }).Count -eq 1 } 'control client2 connected as owner 002'
    Wait-Until {
        $s = Read-Sample 'server'; $a = Read-Sample 'client1'; $b = Read-Sample 'client2'
        $s.players -eq 2 -and @($s.pawns).Count -eq 2 -and
        @($a.pawns | Where-Object { $_.mine -and $_.owner -eq '001' }).Count -eq 1 -and
        @($b.pawns | Where-Object { $_.mine -and $_.owner -eq '002' }).Count -eq 1
    } 'two actual owned clients with verified trace identities'
    New-Item -ItemType File -Path (Join-Path $root 'load-start'), (Join-Path $root 'measurement.start') -Force | Out-Null
    Start-Sleep -Seconds 4
    $index = 0
    foreach ($stall in $Stalls) {
        $index++; $before = Read-Sample 'client1'; $expected = $before.load.attempted + 1
        Write-VerificationControl (Join-Path $root ('client1.probe-request-' + $index.ToString('000'))) ($index.ToString() + ',' + $stall)
        Wait-Until { $sample = Read-Sample 'client1'; $sample.load.attempted -ge $expected } ('one emitted Press for trial' + $index) 12
        Start-Sleep -Seconds 2; Running
        $s = Read-Sample 'server'; $a = @($s.combat.actors | Where-Object owner -eq '001')[0]
        $trials.Add([pscustomobject]@{
            trial = $index; requestedStallMs = $stall
            clientAttempted = (Read-Sample 'client1').load.attempted
            serverAccepted = $a.casts; serverRejections = $a.rejections
            serverLastFailure = $a.lastFailure; serverTick = $s.simulationTick
            utc = [datetime]::UtcNow.ToString('O')
        })
        $trials | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $root 'trial-observations.json') -Encoding UTF8
    }
    New-Item -ItemType File -Path (Join-Path $root 'load-stop') -Force | Out-Null
    Start-Sleep -Seconds 3
    foreach ($role in @('server', 'client1', 'client2')) {
        $s = Read-Sample $role
        $s | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath (Join-Path $root ($role + '-final.json')) -Encoding UTF8
    }
} catch {
    $failure = $_.Exception.ToString()
} finally {
    foreach ($role in @('client2', 'client1', 'server')) {
        if ($peers.ContainsKey($role)) {
            $cleanupFailure = Stop-VerificationPeer $peers[$role] (Join-Path $root ($role + '.quit'))
            if ($cleanupFailure -and -not $failure) { $failure = $cleanupFailure }
        }
    }
    $lateError = Get-VerificationRuntimeError $root
    if ($lateError -and -not $failure) { $failure = $lateError }
    if (-not $failure) {
        try {
            $meta = Get-Content -LiteralPath (Join-Path $root 'client1.input-probe.json') -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($meta.faults -ne 0 -or $meta.trialCount -ne $Stalls.Count) {
                throw 'Production timing fixture fault/count mismatch'
            }
        } catch {
            $failure = $_.Exception.ToString()
        }
    }
    [ordered]@{
        completed = ($null -eq $failure); target = $resolvedTarget
        sourceDigest = $one.sourceDigest; configuration = $one.configuration
        clientFps = $ClientFps; latency = $Latency; jitter = $Jitter; loss = $Loss
        failure = $failure; artifacts = $root; trials = $trials.ToArray()
        scope = 'Controlled intentional stalls in client1 only; validation of application-side input capture timing'
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $root 'result.json') -Encoding UTF8
}
if ($failure) { throw ($failure + "`n" + $root) }
"Completed controlled input pipeline experiment: $root"
[pscustomobject]@{ reportRoot = $root; completed = $true }
