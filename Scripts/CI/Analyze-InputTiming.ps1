param([Parameter(Mandatory = $true)][string]$ReportRoot)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$root = (Resolve-Path -LiteralPath $ReportRoot).Path
# Invalidate previous output before reading evidence; a failed reanalysis must
# never leave an earlier passing result available to the matrix runner.
$analysisPath = Join-Path $root 'pipeline-analysis.json'
@{ analysisCompleted = $false; qualification = $false; status = 'INCOMPLETE' } |
    ConvertTo-Json | Set-Content -LiteralPath $analysisPath -Encoding UTF8

$result = Read-VerificationJson (Join-Path $root 'result.json') @('completed', 'sourceDigest', 'configuration')
$meta = Read-VerificationJson (Join-Path $root 'client1.input-probe.json') @('faults', 'frequency', 'trialCount', 'trials')
$sampleFields = @('role', 'configuration', 'clockFrequency', 'clockCounter', 'clockRecoveredTicks', 'clockSkippedTicks')
$client = Read-VerificationJson (Join-Path $root 'client1-final.json') $sampleFields
$server = Read-VerificationJson (Join-Path $root 'server-final.json') $sampleFields
if ($result.completed -isnot [bool] -or -not $result.completed -or
    (Get-VerificationUInt64 $meta.faults 'fixture faults') -ne 0 -or
    $result.sourceDigest -notmatch '^[0-9a-f]{64}$' -or $result.configuration -notmatch '^[0-9a-f]{64}$') {
    throw 'Completed fault-free fixture and valid source/configuration identities required.'
}
if ($client.role -ne 'client1' -or $server.role -ne 'server' -or
    $client.configuration -ne $result.configuration -or $server.configuration -ne $result.configuration) {
    throw 'Timing endpoint role/configuration mismatch.'
}
$frequency = Get-VerificationNumber $meta.frequency 'probe frequency'
if ($frequency -le 0 -or $frequency -ne (Get-VerificationNumber $client.clockFrequency 'client frequency') -or
    $frequency -ne (Get-VerificationNumber $server.clockFrequency 'server frequency')) {
    throw 'Timing evidence requires consistent positive monotonic clock frequencies.'
}
$count = Get-VerificationUInt64 $meta.trialCount 'trialCount'
if ($count -lt 1 -or $count -gt 32 -or $count -gt @($meta.trials).Count) { throw 'Invalid/empty probe trial cohort.' }
$trials = @($meta.trials | Select-Object -First $count)
$requests = @(Read-VerificationCsv (Join-Path $root 'client1.requests.csv') @(
    'actor', 'life', 'sequence', 'tick', 'ability', 'modifier', 'emittedCounter'
))
$ingress = @(Read-VerificationCsv (Join-Path $root 'server.ingress.csv') @(
    'actor', 'life', 'sequence', 'trigger', 'ability', 'modifier', 'requestTick', 'simulationTick', 'counter'
))
$accepted = @(Read-VerificationCsv (Join-Path $root 'server.acceptances.csv') @(
    'actor', 'life', 'sequence', 'activation', 'requestTick', 'serverTick', 'ability', 'modifier', 'acceptedCounter'
))
if ($requests.Count -ne $trials.Count) { throw 'Request/probe trial count mismatch.' }
$requestByKey = @{}; $ingressByKey = @{}; $acceptedByKey = @{}; $activations = @{}
foreach ($request in $requests) {
    $key = Get-VerificationCommandKey $request
    if ($requestByKey.ContainsKey($key)) { throw "Duplicate emitted request: $key" }
    $requestByKey[$key] = $request
}
foreach ($receipt in $ingress) {
    if ($receipt.trigger -ne 'Press') { continue }
    $key = Get-VerificationCommandKey $receipt
    if ($ingressByKey.ContainsKey($key)) { throw "Duplicate unique sanitizer receipt: $key" }
    $ingressByKey[$key] = $receipt
}
foreach ($entry in $accepted) {
    $key = Get-VerificationCommandKey $entry
    $activation = "$($entry.actor)|$($entry.life)|$(Get-VerificationUInt64 $entry.activation 'activation')"
    if ($acceptedByKey.ContainsKey($key) -or $activations.ContainsKey($activation)) { throw 'Duplicate authoritative acceptance/activation.' }
    if (-not $requestByKey.ContainsKey($key) -or -not $ingressByKey.ContainsKey($key)) {
        throw "Acceptance lacks its exact emission and sanitizer receipt: $key"
    }
    $request = $requestByKey[$key]; $receipt = $ingressByKey[$key]
    if ($entry.ability -ne $request.ability -or $entry.modifier -ne $request.modifier -or
        $entry.requestTick -ne $request.tick -or $receipt.ability -ne $request.ability -or
        $receipt.requestTick -ne $request.tick) { throw "Frozen command payload mismatch: $key" }
    $age = [decimal](Get-VerificationUInt64 $entry.serverTick 'serverTick') -
        [decimal](Get-VerificationUInt64 $entry.requestTick 'requestTick')
    if ($age -lt 0 -or $age -gt 6) { throw "Acceptance outside the original six-tick lifetime: $key" }
    $emitted = Get-VerificationUInt64 $request.emittedCounter 'emittedCounter'
    $received = Get-VerificationUInt64 $receipt.counter 'sanitizer counter'
    $acceptedCounter = Get-VerificationUInt64 $entry.acceptedCounter 'acceptedCounter'
    if ($emitted -eq 0 -or $received -lt $emitted -or $acceptedCounter -lt $received -or
        $acceptedCounter -gt (Get-VerificationUInt64 $server.clockCounter 'server clockCounter')) {
        throw "Inconsistent monotonic command chronology: $key"
    }
    $acceptedByKey[$key] = $entry; $activations[$activation] = $true
}

$seenTrials = @{}; $seenIds = @{}
$rows = @(foreach ($trial in $trials) {
    Assert-VerificationFields $trial @('id', 'stallMs', 'before', 'after', 'emitted', 'originalTick') 'trial'
    $key = Get-VerificationCommandKey $trial
    $id = Get-VerificationUInt64 $trial.id 'trial id'
    if ($id -eq 0 -or $seenIds.ContainsKey($id) -or $seenTrials.ContainsKey($key) -or -not $requestByKey.ContainsKey($key)) {
        throw 'Duplicate/unknown probe trial identity.'
    }
    $seenIds[$id] = $true; $seenTrials[$key] = $true
    $request = $requestByKey[$key]
    $before = Get-VerificationUInt64 $trial.before 'trial before'
    $after = Get-VerificationUInt64 $trial.after 'trial after'
    $emitted = Get-VerificationUInt64 $trial.emitted 'trial emitted'
    $requestCounter = Get-VerificationUInt64 $request.emittedCounter 'request emitted'
    $stall = Get-VerificationUInt64 $trial.stallMs 'stallMs'
    if ($stall -gt 1000 -or $before -gt $after -or $after -gt $requestCounter -or $requestCounter -gt $emitted -or
        $emitted -eq 0 -or $emitted -gt (Get-VerificationUInt64 $client.clockCounter 'client clockCounter') -or
        $request.tick -ne $trial.originalTick) { throw 'Invalid captured request identity or trial chronology.' }
    $actualPauseMs = ([decimal]$after - [decimal]$before) * 1000.0 / $frequency
    if ($actualPauseMs -lt [math]::Max(0, $stall - 2)) { throw 'Recorded client pause is shorter than the requested fixture pause.' }
    [pscustomobject]@{
        trial = $id; requestedStallMs = $stall; actualPauseMs = $actualPauseMs
        actor = $trial.actor; life = $trial.life; sequence = $trial.sequence; originalTick = $trial.originalTick
        sanitizerReceipts = [int]$ingressByKey.ContainsKey($key); accepted = $acceptedByKey.ContainsKey($key)
        freshAvailabilityToCaptureMs = ([decimal]$emitted - [decimal]$after) * 1000.0 / $frequency
        captureToAcceptanceMs = if ($acceptedByKey.ContainsKey($key)) {
            ([decimal]$acceptedByKey[$key].acceptedCounter - [decimal]$emitted) * 1000.0 / $frequency
        } else { $null }
    }
})
if ((Get-VerificationUInt64 $server.clockRecoveredTicks 'server recovered') -ne 0 -or
    (Get-VerificationUInt64 $server.clockSkippedTicks 'server skipped') -ne 0) { throw 'Client-only clock recovery appeared on server.' }
if (@($rows | Where-Object requestedStallMs -ge 150).Count -and
    (Get-VerificationUInt64 $client.clockRecoveredTicks 'client recovered') -eq 0) { throw 'No measured skipped-client-clock recovery.' }
$rows | Export-Csv -LiteralPath (Join-Path $root 'pipeline-trials.csv') -NoTypeInformation -Encoding UTF8
[ordered]@{
    sourceDigest = $result.sourceDigest; configuration = $result.configuration
    analysisCompleted = $true; qualification = $false; status = 'ANALYZED'
    method = 'Exact emission/sanitizer/acceptance identity, payload, lifetime and monotonic chronology checks; missing requests remain in cohort.'
    clockSkippedTicks = $client.clockSkippedTicks; clockRecoveredTicks = $client.clockRecoveredTicks; trials = $rows
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $analysisPath -Encoding UTF8
$rows | Select-Object trial, requestedStallMs, sanitizerReceipts, accepted, captureToAcceptanceMs | Format-Table -AutoSize
