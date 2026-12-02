param(
    [Parameter(Mandatory = $true)][string]$ReportRoot,
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$ProfilePath = (Join-Path $PSScriptRoot 'qualification-profile.json')
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$root = (Resolve-Path -LiteralPath $ReportRoot).Path.TrimEnd('\', '/')
$output = Join-Path $root 'qualification.json'
@{ passed = $false; status = 'INCOMPLETE'; qualification = $false } |
    ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
$problems = [Collections.Generic.List[string]]::new()

try {
    $profile = Read-VerificationJson $ProfilePath @('schemaVersion', 'clientFrameRate', 'budgets', 'networkProfiles')
    if ($profile.schemaVersion -ne 1) { throw 'Unsupported qualification profile schema.' }
    $result = Read-VerificationJson (Join-Path $root 'result.json') @(
        'passed', 'status', 'qualification', 'profile', 'sourceDigest', 'configuration',
        'clients', 'seconds', 'latency', 'jitter', 'loss', 'mode', 'recovery', 'inputTrace', 'clientFrameRate', 'sampleSeconds'
    )
    if (-not $result.passed -or $result.status -ne 'PASS' -or -not $result.qualification -or
        $result.profile -ne 'Qualification' -or $result.recovery -or $result.inputTrace) {
        throw 'Qualification requires an untraced, completed, lossless Qualification run.'
    }
    if ($result.sourceDigest -ne (Get-VerificationSourceDigest (Resolve-Path -LiteralPath $ProjectPath).Path)) {
        throw 'Qualification report does not match the current candidate source.'
    }
    if ($result.configuration -notmatch '^[a-f0-9]{64}$' -or $result.clientFrameRate -ne $profile.clientFrameRate -or
        $result.clients -notin $profile.progressionClients -or $result.mode -notin $profile.modes) {
        throw 'Run identity or workload does not match the fixed qualification profile.'
    }
    $network = @($profile.networkProfiles | Where-Object {
        $_.latencyMs -eq $result.latency -and $_.jitterMs -eq $result.jitter -and $_.lossPercent -eq $result.loss
    })
    if ($network.Count -ne 1) { throw 'Unknown qualification network profile.' }
    $metrics = Read-VerificationJson (Join-Path $root 'metrics.json') @(
        'serverTickRateMean', 'minimumFreePhysicalMiB', 'machineCpuPercentMean', 'steadySamples', 'sampledSteadySeconds',
        'serverForward', 'serverManagedGrowthMiB', 'serverNativeGrowthMiB', 'serverPrivateGrowthMiB',
        'serverPayloadSentBytesPerSecond', 'serverPayloadReceivedBytesPerSecond', 'clients'
    )
    $reliability = Read-VerificationJson (Join-Path $root 'action-reliability.json') @(
        'passed', 'qualification', 'status', 'attemptedUnique', 'acceptedUnique', 'unacceptedUnique', 'localEmissionToServerAcceptanceMs'
    )
    if (-not $reliability.passed -or -not $reliability.qualification -or $reliability.status -ne 'PASS' -or
        $reliability.attemptedUnique -le 0 -or $reliability.acceptedUnique -ne $reliability.attemptedUnique -or $reliability.unacceptedUnique -ne 0) {
        throw 'Incomplete or non-lossless action evidence.'
    }
    if (@($metrics.clients).Count -ne $result.clients -or
        @($metrics.clients.role | Select-Object -Unique).Count -ne $result.clients) { throw 'Incomplete client cohort.' }
    foreach ($client in $metrics.clients) {
        Assert-VerificationFields $client @('attempted', 'accepted', 'finalPoseError') 'client summary'
        if ($client.attempted -le 0 -or $client.accepted -ne $client.attempted -or $client.finalPoseError -gt .08) {
            throw 'Per-client action or settled-pose invariant failed.'
        }
    }
    $expectedRoles = @(1..$result.clients | ForEach-Object { 'client' + $_ })
    if (@($metrics.clients | Where-Object { $_.role -notin $expectedRoles }).Count -or
        ($metrics.clients | Measure-Object attempted -Sum).Sum -ne $reliability.attemptedUnique -or
        ($metrics.clients | Measure-Object accepted -Sum).Sum -ne $reliability.acceptedUnique) {
        throw 'Request journals and the full per-client telemetry cohort disagree.'
    }
    function Check-Bound($Value, [string]$Name, [double]$Limit, [switch]$Minimum, [switch]$Exclusive) {
        $number = Get-VerificationNumber $Value $Name
        $failed = if ($Minimum) { $number -lt $Limit } elseif ($Exclusive) { $number -ge $Limit } else { $number -gt $Limit }
        if ($failed) { $problems.Add("$Name outside fixed budget: $number (limit $Limit)") }
    }
    $b = $profile.budgets
    Assert-VerificationFields $b @(
        'minimumMeanServerHz', 'minimumFreePhysicalMiB', 'maximumMeanMachineCpuPercent', 'maximumForwardP99Ms',
        'maximumManagedWindowGrowthMiB', 'maximumNativeWindowGrowthMiB', 'maximumPrivateWindowGrowthMiB',
        'maximumServerPayloadSentMiBPerSecond', 'maximumServerPayloadReceivedMiBPerSecond'
    ) 'qualification budgets'
    Assert-VerificationFields $metrics.serverForward @('count', 'p99') 'server forward'
    Assert-VerificationFields $reliability.localEmissionToServerAcceptanceMs @('p95') 'acceptance latency'
    Assert-VerificationFields $network[0] @('acceptanceP95BudgetMs') 'network budget'
    Check-Bound $metrics.serverTickRateMean 'server mean Hz' $b.minimumMeanServerHz -Minimum
    Check-Bound $metrics.minimumFreePhysicalMiB 'minimum available RAM MiB' $b.minimumFreePhysicalMiB -Minimum
    Check-Bound $metrics.machineCpuPercentMean 'whole-machine mean CPU percent' $b.maximumMeanMachineCpuPercent
    Check-Bound $metrics.serverForward.p99 'server forward p99 ms' $b.maximumForwardP99Ms -Exclusive
    if ($metrics.serverForward.count -le 0 -or $metrics.serverForward.p99 -le 0) { throw 'Missing forward simulation samples.' }
    Check-Bound $metrics.serverManagedGrowthMiB 'managed window growth MiB' $b.maximumManagedWindowGrowthMiB
    Check-Bound $metrics.serverNativeGrowthMiB 'native window growth MiB' $b.maximumNativeWindowGrowthMiB
    Check-Bound $metrics.serverPrivateGrowthMiB 'private window growth MiB' $b.maximumPrivateWindowGrowthMiB
    Check-Bound ($metrics.serverPayloadSentBytesPerSecond / 1MB) 'server sent payload MiB/s' $b.maximumServerPayloadSentMiBPerSecond
    Check-Bound ($metrics.serverPayloadReceivedBytesPerSecond / 1MB) 'server received payload MiB/s' $b.maximumServerPayloadReceivedMiBPerSecond
    Check-Bound $reliability.localEmissionToServerAcceptanceMs.p95 'local emission/acceptance p95 ms' $network[0].acceptanceP95BudgetMs
    if ($metrics.steadySamples -lt 5 -or $metrics.sampledSteadySeconds -lt ($result.seconds - 12 - 2 * $result.sampleSeconds)) {
        throw 'Insufficient steady measurement coverage.'
    }
    if ($problems.Count) { throw ($problems -join '; ') }
    [ordered]@{
        passed = $true; status = 'PASS'; qualification = $true; sourceDigest = $result.sourceDigest
        configuration = $result.configuration; clients = $result.clients; seconds = $result.seconds
        mode = $result.mode; networkProfile = $network[0].name
        profileSha256 = (Get-FileHash -LiteralPath $ProfilePath -Algorithm SHA256).Hash.ToLowerInvariant()
        scope = 'One run only; progression, repetitions and soak require a completed capacity ledger.'
    } | ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
} catch {
    @{ passed = $false; status = 'FAIL'; qualification = $false; failure = $_.Exception.Message } |
        ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
    throw
}
"PASS fixed load budgets: $root"
