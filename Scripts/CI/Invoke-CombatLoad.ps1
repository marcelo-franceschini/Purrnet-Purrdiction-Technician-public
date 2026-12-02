param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [ValidateRange(2, 30)][int]$Clients = 30,
    [ValidateRange(30, 7200)][int]$Seconds = 600,
    [int]$Latency = 0,
    [int]$Jitter = 0,
    [int]$Loss = 0,
    [ValidateSet('mixed', 'burst')][string]$Mode = 'mixed',
    [int]$ClientFps = 30,
    [ValidateRange(1, 10)][int]$SampleSeconds = 2,
    [ValidateRange(1, 60)][int]$RampSeconds = 30,
    [switch]$Recovery,
    [switch]$SkipFullAdmission,
    [ValidateSet('Qualification', 'Diagnostic')][string]$Profile = 'Qualification',
    [switch]$InputTrace,
    [string]$ReportDirectory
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

$reportRoot = Join-Path $projectRoot ('TestResults/CombatLoad/' + [guid]::NewGuid().ToString('N'))
if ($ReportDirectory) {
    $reportRoot = [IO.Path]::GetFullPath($ReportDirectory)
    $resultsRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'TestResults')).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $comparison = if (Test-IsWindowsHost) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if (-not $reportRoot.StartsWith($resultsRoot, $comparison) -or (Test-Path -LiteralPath $reportRoot)) {
        throw 'A load report directory must be a new path inside this project TestResults.'
    }
}
New-Item -ItemType Directory -Path $reportRoot -Force | Out-Null
$port = Get-VerificationFreeUdpPort

$hardware = Get-VerificationMachineMemory
[ordered]@{
    utc = [datetime]::UtcNow.ToString('O'); target = $resolvedTarget
    logicalProcessors = [Environment]::ProcessorCount
    physicalBytes = $hardware.totalPhys; availableBytes = $hardware.availablePhys
    platform = [Environment]::OSVersion.VersionString; clientFrameRate = $ClientFps
    sampleSeconds = $SampleSeconds; jobWorkersPerProcess = 1
    concurrency = 'One dedicated server and separate full headless Unity client processes on the same PC; profiles run sequentially'
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reportRoot 'machine.json') -Encoding UTF8

$peers = @{}; $previous = @{}; $hist = [Collections.Generic.List[object]]::new()
$events = [Collections.Generic.List[object]]::new(); $failure = $null; $metrics = $null
$sampleIndex = 0; $expectedPlayers = 0
$csv = [IO.StreamWriter]::new((Join-Path $reportRoot 'timeseries.csv'))
$json = [IO.StreamWriter]::new((Join-Path $reportRoot 'timeseries.ndjson'))
$csv.WriteLine('sample,phase,elapsedSeconds,role,owner,utc,simulationTick,verifiedTick,ticksPerSecond,rttEstimateMs,inputSends,inputBytes,inputTicks,rollbackBatches,starvationJumps,minLeadSnaps,leadPauses,cpuCorePercent,cpuMachinePercent,privateMiB,workingMiB,managedMiB,nativeMiB,freePhysicalMiB,gc0,gc1,gc2,attempted,accepted,rejected,hits,damage,players,bolts,areas,queryWork,duplicateHits,overflows,payloadSent,payloadReceived,clockCounter,clockFrequency,machineCpuPercent')

function Event([string]$kind, $detail) {
    $events.Add([pscustomobject]@{ utc = [datetime]::UtcNow.ToString('O'); kind = $kind; detail = $detail })
    $events | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $reportRoot 'events.json') -Encoding UTF8
}

function Start-Peer([string]$role) {
    $kind = if ($role -eq 'server') { 'server' } else { 'client' }
    $exePath = Join-Path (Join-Path $buildRoot $kind) $exeName
    $args = @(
        '-batchmode', '-nographics', '-job-worker-count', '1', '-capsuleSmoke', $role,
        '-capsuleLoad', '1', '-capsuleLoadMode', $Mode, '-capsuleClientFps', [string]$ClientFps,
        '-capsuleSoakSeconds', [string]$Seconds, '-capsulePort', [string]$port,
        '-capsuleReports', (Format-PeerArgument $reportRoot), '-capsuleLatency', [string]$Latency,
        '-capsuleJitter', [string]$Jitter, '-capsuleLoss', [string]$Loss, '-capsuleTrace', '0',
        '-logFile', (Format-PeerArgument (Join-Path $reportRoot "$role.log")),
        '-capsuleInputTrace', [string]([int][bool]$InputTrace)
    )
    $startCounter = [Diagnostics.Stopwatch]::GetTimestamp()
    $process = Start-VerificationPeer $exePath $args $projectRoot -Headless
    $previous.Remove($role)
    $peers[$role] = [pscustomobject]@{ role = $role; process = $process; startCounter = $startCounter }
    Event 'process-start' @{ role = $role; pid = $process.Id }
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
    foreach ($peer in $peers.Values) {
        if ($peer.process.HasExited) { throw "Unexpected exit $($peer.role): $($peer.process.ExitCode)" }
    }
    if (@(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt').Count) {
        throw 'Unexpected runtime error; inspect retained logs'
    }
    $memory = Get-VerificationMachineMemory
    if ($memory.availablePhys -lt 768MB) {
        throw 'Host memory pressure: less than 768 MiB physically available; stop owned load processes'
    }
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$seconds = 90) {
    $deadline = [datetime]::UtcNow.AddSeconds($seconds)
    while ([datetime]::UtcNow -lt $deadline) {
        Assert-Running
        if (& $condition) { return }
        Start-Sleep -Milliseconds 200
    }
    throw "Timeout: $description"
}

function Wait-Population {
    Wait-Until {
        $s = Read-Sample 'server'
        if (-not $s -or $s.players -ne $expectedPlayers -or @($s.pawns).Count -ne $expectedPlayers) { return $false }
        foreach ($role in @($peers.Keys | Where-Object { $_ -ne 'server' -and $_ -ne 'client31' })) {
            $c = Read-Sample $role; $mine = @($c.pawns | Where-Object mine)
            if (-not $c -or $c.players -ne $expectedPlayers -or $mine.Count -ne 1 -or $mine[0].owner -notin $s.pawns.owner) { return $false }
        }
        return $true
    } 'all peers observe the admitted population and current owned pawn'
}

function Stop-Peer([string]$role) {
    $peer = $peers[$role]; if (-not $peer) { return }
    New-Item -ItemType File -Path (Join-Path $reportRoot ($role + '.quit')) -Force | Out-Null
    $cleanupTimeout = if ($InputTrace) { 60000 } else { 8000 }
    $cleanupFailure = Stop-VerificationPeer $peer.process (Join-Path $reportRoot ($role + '.quit')) $cleanupTimeout
    if ($cleanupFailure) { throw $cleanupFailure }
    Event 'process-stop' @{ role = $role; code = $peer.process.ExitCode }
    $peers.Remove($role)
}

function Distance($a, $b) {
    return [math]::Sqrt([math]::Pow($a.x - $b.x, 2) + [math]::Pow($a.y - $b.y, 2) + [math]::Pow($a.z - $b.z, 2))
}

function Observe([string]$phase, [double]$elapsed, [bool]$strict = $true) {
    Assert-Running; $server = Read-Sample 'server'; if (-not $server) { throw 'Missing server sample' }
    if ($strict -and ($server.players -ne $expectedPlayers -or @($server.pawns).Count -ne $expectedPlayers -or
        @($server.pawns.owner | Select-Object -Unique).Count -ne $expectedPlayers)) {
        throw 'Population/ownership invariant failed'
    }
    if ($server.combat.duplicateHits -gt 0 -or $server.combat.overflows -gt 0 -or
        $server.combat.bolts -gt $server.maxBolts -or $server.combat.areas -gt $server.maxAreas -or
        @($server.combat.actors).Count -gt $server.maxActors) {
        throw 'Duplicate, overflow or instance bound violation'
    }
    if ($server.acceptanceAudit.dropped -gt 0) { throw 'Authoritative acceptance journal overflowed' }
    $memory = Get-VerificationMachineMemory
    $rows = [Collections.Generic.List[object]]::new()
    $machineCpu = Get-VerificationMachineCpuPercent
    [long]$observerBytes = 0
    foreach ($role in @('server') + @(1..$Clients | ForEach-Object { "client$_" })) {
        if (-not $peers.ContainsKey($role)) { continue }
        $sample = if ($role -eq 'server') { $server } else { Read-Sample $role }
        if (-not $sample) { if ($strict) { throw "Missing sample $role" } else { continue } }
        $stamp = [datetime]::Parse($sample.utc).ToUniversalTime()
        $age = ([datetime]::UtcNow - $stamp).TotalSeconds
        if ($strict -and $age -gt 6) { throw "Stale sample ${role}: ${age}s" }
        if ($InputTrace) {
            Assert-VerificationFields $sample.inputPipeline @('enabled', 'runId', 'residentBytes', 'dropped', 'faults', 'nativeCallbackFailures') 'input pipeline'
            if (-not $sample.inputPipeline.enabled -or $sample.inputPipeline.runId -ne (Split-Path $reportRoot -Leaf) -or
                $sample.inputPipeline.dropped -ne 0 -or $sample.inputPipeline.faults -ne 0 -or $sample.inputPipeline.nativeCallbackFailures -ne 0) {
                throw "Incomplete/faulted input observation: $role"
            }
            $observerBytes += [long]$sample.inputPipeline.residentBytes
        }
        if ($strict -and $role -ne 'server' -and (@($sample.pawns | Where-Object mine).Count -ne 1 -or $sample.players -ne $expectedPlayers)) {
            throw "Client ownership/population mismatch $role"
        }
        $peer = $peers[$role]; $peer.process.Refresh()
        $cpu = $peer.process.TotalProcessorTime.TotalMilliseconds; $cpuCore = 0; $hz = 0
        if ($sample.clockFrequency -ne [Diagnostics.Stopwatch]::Frequency -or
            [long]$sample.clockCounter -lt $peer.startCounter -or
            [long]$sample.clockCounter -gt [Diagnostics.Stopwatch]::GetTimestamp()) {
            throw "Monotonic clock domain check failed $role"
        }
        if ($previous.ContainsKey($role)) {
            $prior = $previous[$role]
            $dt = ([datetime]::UtcNow - $prior.wall).TotalSeconds
            if ($dt -gt 0) { $cpuCore = ($cpu - $prior.cpu) / ($dt * 10) }
            $tickDt = ($stamp - $prior.stamp).TotalSeconds
            if ($tickDt -gt 0) { $hz = ([double]$sample.simulationTick - [double]$prior.tick) / $tickDt }
        }
        $previous[$role] = @{ cpu = $cpu; wall = [datetime]::UtcNow; stamp = $stamp; tick = $sample.simulationTick }
        $mine = @($sample.pawns | Where-Object mine)
        $owner = if ($mine.Count -eq 1) { $mine[0].owner } else { '' }
        $actor = @($sample.combat.actors | Where-Object owner -eq $owner | Select-Object -First 1)
        $a = if ($actor.Count) { $actor[0] } else { $null }
        $attempted = $sample.load.attempted
        if ($role -eq 'server') {
            $players = @($sample.combat.actors | Where-Object owner -ne '')
            $a = [pscustomobject]@{
                casts = ($players | Measure-Object casts -Sum).Sum
                rejections = ($players | Measure-Object rejections -Sum).Sum
                hits = ($players | Measure-Object hits -Sum).Sum
                dealt = ($players | Measure-Object dealt -Sum).Sum
            }
            $attempted = $null
        }
        $row = [pscustomobject][ordered]@{
            sample = $script:sampleIndex; phase = $phase; elapsedSeconds = [math]::Round($elapsed, 3); role = $role
            owner = $owner; utc = $sample.utc; simulationTick = $sample.simulationTick; verifiedTick = $sample.verifiedTick
            ticksPerSecond = $hz; rttEstimateMs = $sample.rttMilliseconds; inputSends = $sample.inputSends
            inputBytes = $sample.inputBytes; inputTicks = $sample.inputTicks; rollbackBatches = $sample.rollbackBatches
            starvationJumps = $sample.starvationJumps; minLeadSnaps = $sample.minLeadSnaps; leadPauses = $sample.leadPauses
            cpuCorePercent = $cpuCore; cpuMachinePercent = $cpuCore / [Environment]::ProcessorCount
            privateMiB = $peer.process.PrivateMemorySize64 / 1MB; workingMiB = $peer.process.WorkingSet64 / 1MB
            managedMiB = $sample.managedBytes / 1MB; nativeMiB = $sample.nativeBytes / 1MB
            freePhysicalMiB = $memory.availablePhys / 1MB; gc0 = $sample.gc0; gc1 = $sample.gc1; gc2 = $sample.gc2
            attempted = $attempted; accepted = $a.casts; rejected = $a.rejections; hits = $a.hits; damage = $a.dealt
            players = $sample.players; bolts = $sample.combat.bolts; areas = $sample.combat.areas
            queryWork = $sample.combat.queryWork; duplicateHits = $sample.combat.duplicateHits; overflows = $sample.combat.overflows
            payloadSent = $sample.transportPayloadSent; payloadReceived = $sample.transportPayloadReceived
            clockCounter = $sample.clockCounter; clockFrequency = $sample.clockFrequency; machineCpuPercent = $machineCpu
        }
        $rows.Add($row)
        if ($role -eq 'server') { $hist.Add($row) }
        else { $hist.Add([pscustomobject]@{ role = $role; phase = $phase; rttEstimateMs = $row.rttEstimateMs }) }
        $csv.WriteLine((@($row.psobject.Properties | ForEach-Object {
            if ($_.Value -is [IFormattable]) { $_.Value.ToString($null, [Globalization.CultureInfo]::InvariantCulture) }
            else { [string]$_.Value }
        }) -join ','))
    }
    if ($observerBytes -gt 512MB) { throw 'Input observer memory budget exceeded 512 MiB across the observed peers.' }
    $json.WriteLine((@($rows) | ConvertTo-Json -Compress -Depth 6))
    $csv.Flush(); $json.Flush(); $script:sampleIndex++
}

function Hold([int]$seconds, [string]$phase, [bool]$strict = $true) {
    $until = [datetime]::UtcNow.AddSeconds($seconds); $started = [datetime]::UtcNow
    while ([datetime]::UtcNow -lt $until) {
        Observe $phase ([datetime]::UtcNow - $started).TotalSeconds $strict
        Start-Sleep -Seconds $SampleSeconds
    }
}

try {
    Start-Peer 'server'; Wait-Until { $s = Read-Sample 'server'; $s -and $s.server } 'server starts'
    $joined = 0; $steps = @(2, 8, 16, $Clients) | Where-Object { $_ -le $Clients } | Sort-Object -Unique
    foreach ($count in $steps) {
        for ($i = $joined + 1; $i -le $count; $i++) {
            Start-Peer "client$i"; $expectedPlayers = $i
            Wait-Until { $s = Read-Sample 'server'; $s -and $s.players -eq $expectedPlayers } "client$i admitted"
        }
        $joined = $count; $expectedPlayers = $count; Wait-Population
        Event 'capacity-stage' @{ players = $count }; Hold $RampSeconds "ramp-$count"
    }
    Wait-Until {
        for ($i = 1; $i -le $Clients; $i++) {
            $c = Read-Sample "client$i"; if (-not $c -or -not $c.load.ready) { return $false }
        }
        return $true
    } 'all real clients ready'
    if ($Clients -eq 30 -and -not $SkipFullAdmission) {
        Start-Peer 'client31'; Hold 5 'capacity-denial'
        $s = Read-Sample 'server'; $extra = Read-Sample 'client31'
        if ($s.players -ne 30 -or @($s.pawns).Count -ne 30 -or @($extra.pawns | Where-Object mine).Count -ne 0) {
            throw '31st client was not rejected at capacity'
        }
        Event 'full-capacity-denial' @{ players = $s.players; extraConnection = $extra.connection }
        Stop-Peer 'client31'
    }
    New-Item -ItemType File -Path (Join-Path $reportRoot 'measurement.start'), (Join-Path $reportRoot 'load-start') -Force | Out-Null
    Event 'steady-start' @{ clients = $Clients; seconds = $Seconds; mode = $Mode; latency = $Latency; jitter = $Jitter; loss = $Loss }
    if ($Recovery) {
        Hold 20 'recovery-before'
        New-Item -ItemType File -Path (Join-Path $reportRoot 'client1.outage') -Force | Out-Null
        Event 'outage-start' @{ role = 'client1'; packetLoss = 100; requestedSeconds = 2 }
        Hold 2 'outage'
        Remove-Item -LiteralPath (Join-Path $reportRoot 'client1.outage')
        Event 'outage-end' @{ role = 'client1' }
        Hold 12 'outage-recovery'
        $old = Read-Sample 'server'
        $old | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot 'before-churn.json') -Encoding UTF8
        $roles = @([math]::Max(2, $Clients - 4)..$Clients | ForEach-Object { "client$_" })
        foreach ($role in $roles) { Stop-Peer $role }
        $expectedPlayers = $Clients - $roles.Count
        Wait-Until { $s = Read-Sample 'server'; $s.players -eq $expectedPlayers -and @($s.pawns).Count -eq $expectedPlayers } 'churn cleanup'
        Hold 4 'churn-removed'
        foreach ($role in $roles) {
            $folder = Join-Path $reportRoot ("Churn/$role")
            New-Item -ItemType Directory -Path $folder -Force | Out-Null
            foreach ($file in Get-ChildItem -LiteralPath $reportRoot -Filter ($role + '.*')) {
                Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $folder $file.Name) -Force
            }
            Remove-Item -LiteralPath (Join-Path $reportRoot ($role + '.quit'))
            Start-Peer $role; $expectedPlayers++
            Wait-Until { $s = Read-Sample 'server'; $s.players -eq $expectedPlayers } "rejoin $role"
        }
        Wait-Population
        Hold ([math]::Max(30, $Seconds - 40)) 'recovery-after'
    } else {
        Hold $Seconds 'steady'
    }
    New-Item -ItemType File -Path (Join-Path $reportRoot 'load-stop') -Force | Out-Null
    Hold 6 'settle'
    $server = Read-Sample 'server'; $perClient = [Collections.Generic.List[object]]::new()
    $server | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot 'server-final.json') -Encoding UTF8
    for ($i = 1; $i -le $Clients; $i++) {
        $client = Read-Sample "client$i"; $pawn = @($client.pawns | Where-Object mine)[0]
        $actor = @($server.combat.actors | Where-Object owner -eq $pawn.owner)[0]
        $authority = @($server.pawns | Where-Object owner -eq $pawn.owner)[0]
        if (-not $pawn -or -not $actor -or -not $authority -or $actor.casts -lt 2 -or
            $client.load.attempted -lt $actor.casts -or $client.load.requestOverflow -or
            (Distance $pawn.position $authority.position) -gt .08) {
            throw "client$i did not contribute legal combat or settle"
        }
        if ($Mode -eq 'mixed' -and -not $Recovery -and $Seconds -ge 120) {
            foreach ($skill in @('strike', 'bolt', 'ray', 'ground', 'channel', 'charge')) {
                if ($actor.accepted.$skill -lt 1) { throw "client$i never used $skill" }
            }
            if ($actor.dealt -lt 1) { throw "client$i never dealt actual damage" }
        }
        $client | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot ("client$i-final.json")) -Encoding UTF8
        $rate = $actor.casts / [double]$client.load.attempted
        if (-not $Recovery -and $Profile -eq 'Qualification' -and $actor.casts -ne $client.load.attempted) {
            throw "client$i has missing legal actions; qualification requires lossless delivery."
        }
        if (-not $Recovery -and $Profile -eq 'Diagnostic' -and $rate -lt .99) {
            throw "client$i diagnostic acceptance below 99%: $rate"
        }
        $samples = @($hist | Where-Object { $_.role -eq "client$i" -and $_.phase -in @('steady', 'recovery-after', 'outage-recovery', 'outage', 'recovery-before') })
        $rtt = @($samples.rttEstimateMs | Where-Object { $_ -gt 0 })
        $perClient.Add([pscustomobject]@{
            role = "client$i"; owner = $pawn.owner; attempted = $client.load.attempted
            accepted = $actor.casts; acceptanceRate = $rate; rejected = $actor.rejections
            damage = $actor.dealt; hits = $actor.hits; acceptedBySkill = $actor.accepted
            rttP50 = Get-VerificationPercentile $rtt .5; rttP95 = Get-VerificationPercentile $rtt .95
            rttP99 = Get-VerificationPercentile $rtt .99; rttMax = ($rtt | Measure-Object -Maximum).Maximum
            finalPoseError = Distance $pawn.position $authority.position
            starvationJumps = $client.starvationJumps; leadPauses = $client.leadPauses; rollbackBatches = $client.rollbackBatches
        })
    }
    if (-not $Recovery) {
        $dealt = ($server.combat.actors | Where-Object owner -ne '' | Measure-Object dealt -Sum).Sum
        $received = ($server.combat.actors | Where-Object owner -eq '' | Measure-Object received -Sum).Sum
        if ($dealt -ne $received) { throw 'Global authoritative source damage and target received damage disagree' }
    }
    $server | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $reportRoot 'server-final.json') -Encoding UTF8
    $perClient | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $reportRoot 'clients-summary.json') -Encoding UTF8
    $steady = @($hist | Where-Object { $_.role -eq 'server' -and $_.phase -in @('steady', 'recovery-after') -and $_.elapsedSeconds -gt 10 })
    $meanTickRate = ($steady.ticksPerSecond | Measure-Object -Average).Average
    if ($null -eq $meanTickRate -or $meanTickRate -lt 58.5) { throw "Sustained authoritative tick rate below target: $meanTickRate" }
    $serverRows = @($hist | Where-Object role -eq 'server')
    if ($Mode -eq 'burst' -and ($serverRows.bolts | Measure-Object -Maximum).Maximum -lt [math]::Min(90, $Clients * 3)) {
        throw 'Burst profile never reached intended projectile pressure'
    }
    $head = @($steady | Select-Object -First ([math]::Min(30, [math]::Floor($steady.Count / 2))))
    $tail = @($steady | Select-Object -Last ([math]::Min(30, [math]::Floor($steady.Count / 2))))
    $duration = if ($steady.Count -gt 1) { ([datetime]::Parse($steady[-1].utc) - [datetime]::Parse($steady[0].utc)).TotalSeconds } else { 0 }
    $allRtts = @($hist | Where-Object { $_.role -ne 'server' -and $_.phase -eq 'steady' -and $_.rttEstimateMs -gt 0 } | ForEach-Object rttEstimateMs)
    $metrics = [ordered]@{
        serverTickRateMean = $meanTickRate
        serverTickRateP01 = Get-VerificationPercentile $steady.ticksPerSecond .01
        machineCpuPercentMean = ($steady.machineCpuPercent | Measure-Object -Average).Average
        steadySamples = $steady.Count; sampledSteadySeconds = $duration
        maximumBolts = ($serverRows.bolts | Measure-Object -Maximum).Maximum
        maximumAreas = ($serverRows.areas | Measure-Object -Maximum).Maximum
        minimumFreePhysicalMiB = ($serverRows.freePhysicalMiB | Measure-Object -Minimum).Minimum
        clients = @($perClient); recovery = [bool]$Recovery
        rttEstimator = 'PurrNet TickManager RTT estimate sampled over time; not a per-packet delay or configured loss measurement'
        rttP50 = Get-VerificationPercentile $allRtts .5; rttP95 = Get-VerificationPercentile $allRtts .95
        rttP99 = Get-VerificationPercentile $allRtts .99; rttMax = ($allRtts | Measure-Object -Maximum).Maximum
        serverManagedGrowthMiB = (($tail.managedMiB | Measure-Object -Average).Average - ($head.managedMiB | Measure-Object -Average).Average)
        serverNativeGrowthMiB = (($tail.nativeMiB | Measure-Object -Average).Average - ($head.nativeMiB | Measure-Object -Average).Average)
        serverPrivateGrowthMiB = (($tail.privateMiB | Measure-Object -Average).Average - ($head.privateMiB | Measure-Object -Average).Average)
        serverPayloadSentBytesPerSecond = $(if ($duration -gt 0) { ($steady[-1].payloadSent - $steady[0].payloadSent) / $duration } else { $null })
        serverPayloadReceivedBytesPerSecond = $(if ($duration -gt 0) { ($steady[-1].payloadReceived - $steady[0].payloadReceived) / $duration } else { $null })
        measurementNote = 'Application payload counters, colocated generators and sampling overhead included; memory-window change is not a leak-freedom proof'
    }
} catch {
    $failure = $_.Exception.ToString() + "`n" + $_.ScriptStackTrace + "`n" + $_.InvocationInfo.PositionMessage
    Event 'failure' $failure
} finally {
    foreach ($role in @($peers.Keys | Where-Object { $_ -ne 'server' }) + @('server')) {
        try { Stop-Peer $role } catch {
            if (-not $failure) { $failure = $_.Exception.ToString() }
            Event 'cleanup-failure' $_.Exception.Message
        }
    }
    $csv.Dispose(); $json.Dispose()
    if (-not $failure -and @(Get-ChildItem -LiteralPath $reportRoot -Filter '*.error.txt').Count) {
        $failure = 'Runtime error recorded during cleanup; inspect retained logs'
    }
    $performancePath = Join-Path $reportRoot 'server.performance.json'
    try {
        $performance = Read-VerificationJson $performancePath @('forward', 'frameWorkMs', 'percentileMethod')
        Assert-VerificationFields $performance.forward @('totalMs') 'performance.forward'
        Assert-VerificationFields $performance.forward.totalMs @('p99') 'performance.forward.totalMs'
        $forwardP99 = Get-VerificationNumber $performance.forward.totalMs.p99 'forward p99'
        if ($forwardP99 -le 0) { throw 'Missing positive forward performance samples.' }
        if ($metrics) { $metrics.serverForward = $performance.forward.totalMs; $metrics.serverPredictionFrame = $performance.frameWorkMs; $metrics.percentileMethod = $performance.percentileMethod }
        if (-not $Recovery -and $forwardP99 -ge (1000 / 60)) { throw 'Steady forward simulation p99 exceeds 16.67 ms.' }
    } catch { if (-not $failure) { $failure = $_.Exception.ToString() } }
    if ($metrics) { $metrics | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath (Join-Path $reportRoot 'metrics.json') -Encoding UTF8 }
    try { & (Join-Path $PSScriptRoot 'Measure-LoadReliability.ps1') -ReportRoot $reportRoot -AllowUnaccepted:$Recovery -Profile $Profile }
    catch { if (-not $failure) { $failure = $_.Exception.ToString() }; Event 'journal-validation-failure' $_.Exception.Message }
    if ($InputTrace) {
        try { & (Join-Path $PSScriptRoot 'Analyze-InputPipeline.ps1') -ReportRoot $reportRoot }
        catch { if (-not $failure) { $failure = $_.Exception.ToString() }; Event 'pipeline-validation-failure' $_.Exception.Message }
    }
    $status = if ($failure -match 'memory pressure|Missing evidence:|Missing journal:|Missing server sample|Missing sample |Missing positive forward|Incomplete/faulted|Timeout:|forced termination') { 'INCOMPLETE' }
              elseif ($failure) { 'FAIL' }
              elseif ($Recovery -or $Profile -eq 'Diagnostic') { 'DIAGNOSTIC' }
              else { 'PASS' }
    [ordered]@{
        release = $Release; target = $resolvedTarget; utc = [datetime]::UtcNow.ToString('O')
        passed = ($null -eq $failure); status = $status; profile = $Profile
        qualification = ($status -eq 'PASS'); sourceDigest = $manifest.sourceDigest
        configuration = $manifest.configuration; clients = $Clients; seconds = $Seconds
        latency = $Latency; jitter = $Jitter; loss = $Loss; mode = $Mode
        recovery = [bool]$Recovery; inputTrace = [bool]$InputTrace; clientFrameRate = $ClientFps
        sampleSeconds = $SampleSeconds; failure = $failure; artifacts = $reportRoot
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $reportRoot 'result.json') -Encoding UTF8
}
if ($failure) { throw "Load run failed: $failure`n$reportRoot" }
"$status $Clients real clients,${Seconds}s,$Mode; latency/reliability evidence: $reportRoot"
[pscustomobject]@{ reportRoot = $reportRoot; passed = $true; qualification = ($status -eq 'PASS') }
