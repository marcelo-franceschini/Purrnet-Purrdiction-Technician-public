param([Parameter(Mandatory = $true)][string]$ReportRoot)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$root = (Resolve-Path -LiteralPath $ReportRoot).Path.TrimEnd('\', '/')
$output = Join-Path $root 'input-pipeline-analysis.json'
@{ analysisCompleted = $false; status = 'INCOMPLETE' } | ConvertTo-Json |
    Set-Content -LiteralPath $output -Encoding UTF8

$requests = @{}
foreach ($file in Get-ChildItem -LiteralPath $root -Filter '*.requests.csv' -File -Recurse) {
    foreach ($request in @(Read-VerificationCsv $file.FullName @('actor', 'life', 'sequence', 'tick', 'ability', 'modifier', 'emittedCounter'))) {
        $key = Get-VerificationCommandKey $request
        if ($requests.ContainsKey($key)) { throw "Duplicate pipeline cohort identity: $key" }
        $requests[$key] = [pscustomobject]@{
            key = $key; request = $request; stageCounts = [long[]]::new(10)
            lastStage = -1; explicitQueueDecisions = [Collections.Generic.HashSet[int]]::new()
            serializedCarriers = [Collections.Generic.HashSet[string]]::new()
            serverSanitizer = $false; serverAccepted = $false; wire = $null
        }
    }
}
if (-not $requests.Count) { throw 'Missing emitted request cohort for pipeline analysis.' }

$journalReports = [Collections.Generic.List[object]]::new()
[long]$outsideCohort = 0; [long]$windows = 0
$windowCoverage = [Collections.Generic.Dictionary[string, long]]::new()
foreach ($file in Get-ChildItem -LiteralPath $root -Filter '*.input-pipeline.csv' -File -Recurse) {
    $metadataPath = [IO.Path]::ChangeExtension($file.FullName, '.json')
    $metadata = Read-VerificationJson $metadataPath @('schemaVersion', 'role', 'report', 'frequency')
    Assert-VerificationFields $metadata.report @('enabled', 'runId', 'records', 'capacity', 'dropped', 'faults', 'nativeCallbackFailures', 'processId') 'pipeline report'
    if ($metadata.schemaVersion -ne 1 -or -not $metadata.report.enabled -or
        $metadata.report.runId -ne (Split-Path $root -Leaf) -or $metadata.report.dropped -ne 0 -or
        $metadata.report.faults -ne 0 -or $metadata.report.nativeCallbackFailures -ne 0 -or
        (Get-VerificationNumber $metadata.frequency 'pipeline frequency') -le 0) {
        throw "Invalid/incomplete pipeline collection: $metadataPath"
    }
    $reader = [IO.StreamReader]::new($file.FullName)
    [long]$records = 0
    try {
        $header = $reader.ReadLine()
        if ($header -ne 'event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,firstTick,tickCount,counter,ability,modifier,trigger,validAim,aimX,aimY,aimZ') {
            throw "Pipeline CSV schema mismatch: $($file.Name)"
        }
        while ($null -ne ($line = $reader.ReadLine())) {
            $fields = $line.Split(',')
            if ($fields.Count -ne 21) { throw 'Truncated pipeline record.' }
            $records++
            if ([long]$fields[0] -ne $records) { throw 'Missing/duplicate local pipeline event number.' }
            $stage = [int]$fields[1]; $decision = [int]$fields[2]
            if ($stage -lt 0 -or $stage -gt 9) { throw 'Unknown pipeline stage.' }
            if ($fields[3] -eq '0') {
                $windows++
                if (($stage -eq 3 -or ($stage -eq 4 -and $decision -eq 1)) -and [long]$fields[12] -le 32) {
                    for ([long]$offset = 0; $offset -lt [long]$fields[12]; $offset++) {
                        $coveredTick = [decimal]$fields[11] + $offset
                        $coverageKey = "$stage|$($fields[4])|$coveredTick"
                        if ($windowCoverage.ContainsKey($coverageKey)) { $windowCoverage[$coverageKey]++ }
                        else { $windowCoverage.Add($coverageKey, 1) }
                    }
                }
                continue
            }
            if ($fields[16] -ne '0') { continue }
            $key = $fields[5] + '|' + $fields[6] + '|' + $fields[7]
            if (-not $requests.ContainsKey($key)) { $outsideCohort++; continue }
            $item = $requests[$key]
            if ($fields[8] -ne [string]$item.request.tick) { throw "Changed original command tick in pipeline: $key" }
            $item.stageCounts[$stage]++
            if ($stage -gt $item.lastStage) { $item.lastStage = $stage }
            if ($stage -le 8) {
                $wire = @($fields[8], $fields[14], $fields[15], $fields[16], $fields[17], $fields[18], $fields[19], $fields[20]) -join '|'
                if ($null -eq $item.wire) { $item.wire = $wire }
                elseif ($wire -ne $item.wire) { throw "Frozen command changed across pipeline observations: $key" }
            }
            if ($stage -eq 2) { [void]$item.serializedCarriers.Add($fields[4] + '|' + $fields[9]) }
            if ($metadata.role -eq 'server') {
                if ($stage -eq 6 -or $stage -eq 7) { [void]$item.explicitQueueDecisions.Add($decision) }
                if ($stage -eq 8) { $item.serverSanitizer = $true }
                if ($stage -eq 9 -and $decision -eq 1) { $item.serverAccepted = $true }
            }
        }
    } finally { $reader.Dispose() }
    if ($records -ne [long]$metadata.report.records -or $records -gt [long]$metadata.report.capacity) {
        throw 'Pipeline record count/capacity mismatch.'
    }
    $relFile = $file.FullName.Substring($root.Length).TrimStart('\', '/')
    $journalReports.Add([pscustomobject]@{ file = $relFile; role = $metadata.role; processId = $metadata.report.processId; records = $records })
}

if (@($journalReports | Where-Object role -eq 'server').Count -ne 1) {
    throw 'Exactly one authoritative pipeline journal is required.'
}

$rows = @(foreach ($item in $requests.Values) {
    if ($item.stageCounts[0] -ne 1 -or $item.stageCounts[1] -lt 1) {
        throw "Incomplete generator/capture observation: $($item.key)"
    }
    if ($item.serverAccepted) {
        foreach ($requiredStage in @(2, 5, 6, 7, 8)) {
            if ($item.stageCounts[$requiredStage] -lt 1) { throw "Accepted command lacks stage $requiredStage evidence: $($item.key)" }
        }
    }
    [long]$candidateSubmissions = 0; [long]$candidateReceptions = 0
    foreach ($carrier in $item.serializedCarriers) {
        if ($windowCoverage.ContainsKey('3|' + $carrier)) { $candidateSubmissions += $windowCoverage['3|' + $carrier] }
        if ($windowCoverage.ContainsKey('4|' + $carrier)) { $candidateReceptions += $windowCoverage['4|' + $carrier] }
    }
    [pscustomobject]@{
        key = $item.key; originalTick = $item.request.tick; lastObservedStage = $item.lastStage
        stageCounts = $item.stageCounts; observedAtServerSanitizer = $item.serverSanitizer
        accepted = $item.serverAccepted; explicitQueueDecisions = @($item.explicitQueueDecisions | Sort-Object)
        candidateWindowSubmissions = $candidateSubmissions; candidateWindowReceptions = $candidateReceptions
        conclusion = if ($item.serverAccepted) { 'accepted' }
            elseif ($item.serverSanitizer) { 'reached-gameplay-see-domain-rejection-events' }
            elseif ($item.explicitQueueDecisions.Contains(4)) { 'original-external-tick-observed-old-or-pruned' }
            elseif ($item.explicitQueueDecisions.Contains(5)) { 'external-tick-observed-too-far' }
            else { 'etapa desconhecida' }
    }
})

$unknownCount = @($rows | Where-Object conclusion -eq 'etapa desconhecida').Count
$lateOrPrunedCount = @($rows | Where-Object conclusion -eq 'original-external-tick-observed-old-or-pruned').Count
$tooFarCount = @($rows | Where-Object conclusion -eq 'external-tick-observed-too-far').Count
$rejectedAtGameplayCount = @($rows | Where-Object conclusion -eq 'reached-gameplay-see-domain-rejection-events').Count
$duplicateQueueCount = @($rows | Where-Object { $_.explicitQueueDecisions -contains 3 }).Count

[ordered]@{
    analysisCompleted = $true; qualification = $false
    executionHeader = [ordered]@{
        release = Get-ProjectReleaseVersion (Join-Path $PSScriptRoot '../..')
        utc = [DateTime]::UtcNow.ToString('O')
        targetPlatform = if (Test-IsLinuxHost) { 'Linux' } else { 'Windows' }
    }
    cohort = $rows.Count
    accepted = @($rows | Where-Object accepted).Count
    rejectedAtGameplay = $rejectedAtGameplayCount
    lateOrPruned = $lateOrPrunedCount
    tooFar = $tooFarCount
    etapaDesconhecida = $unknownCount
    duplicateQueueObservations = $duplicateQueueCount
    windows = $windows
    commandObservationsOutsidePressCohort = $outsideCohort; journals = @($journalReports); requests = $rows
    scope = 'Complete emitted Press cohort retained. An observed old/pruned copy does not establish the fate of every resend. Repeated window headers are not physical packet identities; unlocalized losses without physical network observation are recorded as etapa desconhecida.'
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $output -Encoding UTF8
"Analyzed pipeline cohort: $($rows.Count) requests; retained per-identity stage coverage: $output"
