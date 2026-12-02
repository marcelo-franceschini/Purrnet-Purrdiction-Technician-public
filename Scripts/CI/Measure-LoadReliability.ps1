param(
    [Parameter(Mandatory = $true)][string]$ReportRoot,
    [switch]$AllowUnaccepted,
    [ValidateSet('Qualification', 'Diagnostic')][string]$Profile = 'Qualification'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$ReportRoot = (Resolve-Path -LiteralPath $ReportRoot).Path.TrimEnd('\', '/')
@{ passed = $false; status = 'INCOMPLETE'; qualification = $false } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $ReportRoot 'action-reliability.json') -Encoding UTF8

$requests = @{}; $accepted = @{}; $activations = @{}
$latencies = [Collections.Generic.List[double]]::new()
$joined = [Collections.Generic.List[object]]::new()
$problems = [Collections.Generic.List[string]]::new()

$server = Read-VerificationJson (Join-Path $ReportRoot 'server-final.json') @('clockFrequency', 'clockCounter', 'ingress', 'acceptanceAudit')
Assert-VerificationFields $server.ingress @('commandsUnique', 'commandOverflow', 'conflictingCommands', 'rejectionsByReason') 'server.ingress'
Assert-VerificationFields $server.acceptanceAudit @('records', 'dropped', 'frequency') 'server.acceptanceAudit'
$frequency = Get-VerificationNumber $server.clockFrequency 'server clock frequency'
if ($frequency -le 0 -or $frequency -ne (Get-VerificationNumber $server.acceptanceAudit.frequency 'acceptance clock frequency')) {
    throw 'Missing or inconsistent positive monotonic clock frequency.'
}

$ingress = @{}
$ingressRows = @(Read-VerificationCsv (Join-Path $ReportRoot 'server.ingress.csv') @(
    'actor', 'life', 'sequence', 'trigger', 'ability', 'modifier', 'requestTick', 'simulationTick', 'counter'
))
foreach ($entry in $ingressRows) {
    $key = Get-VerificationCommandKey $entry
    if ($ingress.ContainsKey($key)) { throw 'Duplicate unique server ingress identity' }
    $ingress[$key] = $entry
}
if ($ingressRows.Count -ne (Get-VerificationUInt64 $server.ingress.commandsUnique 'ingress commandsUnique') -or
    (Get-VerificationUInt64 $server.acceptanceAudit.dropped 'acceptance dropped') -ne 0) {
    throw 'Incomplete/overflowed authoritative journals.'
}
if ((Get-VerificationUInt64 $server.ingress.commandOverflow 'commandOverflow') -gt 0 -or
    (Get-VerificationUInt64 $server.ingress.conflictingCommands 'conflictingCommands') -gt 0) {
    $problems.Add('Server ingress journal overflow or conflicting command identity')
}

foreach ($file in Get-ChildItem -LiteralPath $ReportRoot -Filter '*.requests.csv' -File -Recurse) {
    foreach ($request in @(Read-VerificationCsv $file.FullName @('actor', 'life', 'sequence', 'tick', 'ability', 'modifier', 'emittedCounter'))) {
        if (-not $request.actor -or -not $request.emittedCounter) { throw 'Request journal schema mismatch' }
        $key = Get-VerificationCommandKey $request
        if ($requests.ContainsKey($key)) { $problems.Add('Duplicate emitted identity ' + $key); continue }
        $requests[$key] = [pscustomobject]@{
            data = $request
            role = $file.BaseName.Replace('.requests', '')
            source = $file.FullName.Substring($ReportRoot.Length).TrimStart('\', '/')
        }
    }
}

$acceptanceRows = @(Read-VerificationCsv (Join-Path $ReportRoot 'server.acceptances.csv') @(
    'actor', 'life', 'sequence', 'activation', 'requestTick', 'serverTick', 'ability', 'modifier', 'acceptedCounter'
))
if ($acceptanceRows.Count -ne (Get-VerificationUInt64 $server.acceptanceAudit.records 'acceptance records')) {
    throw 'Acceptance journal count mismatch.'
}

foreach ($entry in $acceptanceRows) {
    $key = Get-VerificationCommandKey $entry
    $activationKey = $entry.actor + '|' + $entry.life + '|' + (Get-VerificationUInt64 $entry.activation 'activation')
    if ($accepted.ContainsKey($key)) { $problems.Add('Duplicate authoritative command acceptance ' + $key); continue }
    if ($activations.ContainsKey($activationKey)) { $problems.Add('Duplicate authoritative activation ' + $activationKey); continue }
    $accepted[$key] = $true; $activations[$activationKey] = $true
    if (-not $requests.ContainsKey($key)) { $problems.Add('Authoritative acceptance without an emitted request ' + $key); continue }
    $request = $requests[$key]; $r = $request.data
    if (-not $ingress.ContainsKey($key) -or $ingress[$key].trigger -ne 'Press' -or $ingress[$key].ability -ne $r.ability -or $ingress[$key].requestTick -ne $r.tick) {
        $problems.Add('Accepted action lacks matching raw owned-input sanitizer receipt ' + $key)
    }
    if ($entry.ability -ne $r.ability -or $entry.modifier -ne $r.modifier -or $entry.requestTick -ne $r.tick) {
        $problems.Add('Frozen request payload mismatch ' + $key)
    }
    $age = [decimal](Get-VerificationUInt64 $entry.serverTick 'serverTick') - [decimal](Get-VerificationUInt64 $entry.requestTick 'requestTick')
    if ($age -lt 0 -or $age -gt 6) { $problems.Add('Authoritative acceptance outside original request lifetime ' + $key) }
    $emittedCounter = Get-VerificationUInt64 $r.emittedCounter 'emittedCounter'
    $acceptedCounter = Get-VerificationUInt64 $entry.acceptedCounter 'acceptedCounter'
    if ($ingress.ContainsKey($key)) {
        $receivedCounter = Get-VerificationUInt64 $ingress[$key].counter 'sanitizer counter'
        if ($receivedCounter -lt $emittedCounter -or $receivedCounter -gt $acceptedCounter) {
            $problems.Add('Inconsistent sanitizer chronology ' + $key)
        }
    }
    if ($acceptedCounter -gt (Get-VerificationUInt64 $server.clockCounter 'server clockCounter')) {
        $problems.Add('Acceptance exceeds final clock ' + $key)
    }
    $delay = ([decimal]$acceptedCounter - [decimal]$emittedCounter) * 1000.0 / $frequency
    if ($delay -lt 0) { $problems.Add('Negative delay: clock/correlation mismatch ' + $key) } else { $latencies.Add($delay) }
    $joined.Add([pscustomobject]@{
        role = $request.role; actor = $entry.actor; life = $entry.life; sequence = $entry.sequence
        ability = $entry.ability; modifier = $entry.modifier; requestTick = $entry.requestTick
        acceptedTick = $entry.serverTick; schedulingTicks = $age; localEmissionToServerAcceptanceMs = $delay
        requestSource = $request.source
    })
}

if ($requests.Count -eq 0 -or $accepted.Count -eq 0) { $problems.Add('Missing request/acceptance evidence') }
$rate = if ($requests.Count) { $accepted.Count / [double]$requests.Count } else { 0 }
if (-not $AllowUnaccepted) {
    if ($Profile -eq 'Qualification' -and $accepted.Count -ne $requests.Count) {
        $problems.Add('Qualification requires every legal emitted request to have one valid authoritative acceptance.')
    } elseif ($Profile -eq 'Diagnostic' -and $rate -lt .99) {
        $problems.Add('Diagnostic unique legal action acceptance below 99%.')
    }
}

$unaccepted = @($requests.GetEnumerator() | Where-Object { -not $accepted.ContainsKey($_.Key) } | ForEach-Object {
    $item = $_.Value.data; $receipt = $ingress[$_.Key]
    [pscustomobject]@{
        actor = $item.actor; life = $item.life; sequence = $item.sequence; tick = $item.tick
        ability = $item.ability; modifier = $item.modifier; emittedCounter = $item.emittedCounter
        observedAtServerSanitizer = ($null -ne $receipt); observedTrigger = $receipt.trigger
        observedTick = $receipt.simulationTick; observedOriginalTick = $receipt.requestTick
    }
})

$result = [ordered]@{
    passed = ($problems.Count -eq 0)
    executionHeader = [ordered]@{
        release = Get-ProjectReleaseVersion (Join-Path $PSScriptRoot '../..')
        utc = [DateTime]::UtcNow.ToString('O')
        targetPlatform = if (Test-IsLinuxHost) { 'Linux' } else { 'Windows' }
        profile = $Profile
        rttVsActionDistinction = 'localEmissionToServerAcceptanceMs measures generator-to-authoritative acceptance, separate from Transport RTT (ping) and visible UI prediction.'
    }
    attemptedUnique = $requests.Count
    acceptedUnique = $accepted.Count
    unacceptedUnique = ($requests.Count - $accepted.Count)
    unacceptedObservedAtSanitizer = @($unaccepted | Where-Object observedAtServerSanitizer).Count
    unacceptedNotObservedAtSanitizer = @($unaccepted | Where-Object { -not $_.observedAtServerSanitizer }).Count
    serverRejectionsByReason = $server.ingress.rejectionsByReason
    acceptanceRate = $rate
    localEmissionToServerAcceptanceMs = [ordered]@{
        p50 = Get-VerificationPercentile $latencies .5
        p95 = Get-VerificationPercentile $latencies .95
        p99 = Get-VerificationPercentile $latencies .99
        maximum = ($latencies | Measure-Object -Maximum).Maximum
        minimum = ($latencies | Measure-Object -Minimum).Minimum
    }
    counterFrequency = $frequency
    scope = 'Same-host monotonic counters validated against parent-process bounds during collection; generator emission to server acceptance, including scheduling. Raw sanitizer receipts distinguish owned inputs observed there from requests not observed there; absence is not proof of network packet loss. This is not hardware-input latency, client-visible acknowledgment delay, arbitrary-WAN one-way delay or a packet delivery ratio.'
    problems = @($problems)
}
$result.profile = $Profile
$result.qualification = $Profile -eq 'Qualification' -and -not $AllowUnaccepted -and $problems.Count -eq 0
$result.status = if ($problems.Count) { 'FAIL' } elseif ($AllowUnaccepted -or $Profile -eq 'Diagnostic') { 'DIAGNOSTIC' } else { 'PASS' }

$joined | Export-Csv -LiteralPath (Join-Path $ReportRoot 'action-latency.csv') -NoTypeInformation -Encoding UTF8
$unaccepted | Export-Csv -LiteralPath (Join-Path $ReportRoot 'unaccepted-requests.csv') -NoTypeInformation -Encoding UTF8
$result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ReportRoot 'action-reliability.json') -Encoding UTF8
if ($problems.Count) { throw ($problems -join '; ') }
"$($result.status) unique request/acceptance identities: $($accepted.Count)/$($requests.Count)"
