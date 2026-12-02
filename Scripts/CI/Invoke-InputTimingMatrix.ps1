param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [switch]$ImpairedFirst,
    [switch]$Production = $true
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
if (-not $Production) { throw 'This runner supports the shipping SDK timing fixture only.' }
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $ProjectPath }
$sourceDigest = Get-VerificationSourceDigest $ProjectPath
$runId = [guid]::NewGuid().ToString('N')
$receiptPath = Join-Path $ProjectPath ('TestResults/InputFix/matrices/' + $runId + '.json')
[void][IO.Directory]::CreateDirectory((Split-Path $receiptPath))

$summary = [Collections.Generic.List[object]]::new()
$dense = @(0, 0, 25, 50, 75, 90, 100, 110, 125, 140, 150, 175, 200, 250, 350, 500, 750, 1000, 0)
$profiles = @(
    @{ fps = 30; latency = 0; jitter = 0; loss = 0; stalls = @(0, 0, 25, 50, 75, 100, 125, 150, 200, 250, 350, 0) },
    @{ fps = 15; latency = 0; jitter = 0; loss = 0; stalls = $dense },
    @{ fps = 60; latency = 80; jitter = 20; loss = 2; stalls = @(0, 0, 50, 100, 125, 150, 250, 350, 500, 750, 1000, 0) }
)
if ($ImpairedFirst) { $profiles = @($profiles[2], $profiles[0], $profiles[1]) }

function Save-MatrixReceipt([string]$Status, [string]$Failure) {
    $result = [ordered]@{
        runId = $runId; target = $resolvedTarget; status = $Status; passed = ($Status -eq 'PASS'); sourceDigest = $sourceDigest
        expectedProfiles = $profiles.Count; expectedTrials = ($profiles | ForEach-Object { $_.stalls.Count } | Measure-Object -Sum).Sum
        completedProfiles = $summary.Count; profiles = @($summary); failure = $Failure
    }
    $json = $result | ConvertTo-Json -Depth 7
    $json | Set-Content -LiteralPath $receiptPath -Encoding UTF8
    $json | Set-Content -LiteralPath (Join-Path $ProjectPath 'TestResults/InputFix/timing-matrix.json') -Encoding UTF8
}

Save-MatrixReceipt 'INCOMPLETE' ''
try {
    foreach ($profile in $profiles) {
        $probeOutput = @(& (Join-Path $PSScriptRoot 'Invoke-InputTimingProbe.ps1') -ProjectPath $ProjectPath -Release $Release -Target $resolvedTarget -ClientFps $profile.fps -Latency $profile.latency -Jitter $profile.jitter -Loss $profile.loss -Stalls $profile.stalls -Production:$Production)
        $receipt = @($probeOutput | Where-Object { $_ -isnot [string] -and $_.reportRoot })
        if ($receipt.Count -ne 1 -or -not $receipt[0].completed) { throw 'Missing exact timing-run receipt.' }
        $run = Get-Item -LiteralPath $receipt[0].reportRoot
        if (-not $run) { throw 'Missing timing run' }
        & (Join-Path $PSScriptRoot 'Analyze-InputTiming.ps1') -ReportRoot $run.FullName
        $analysis = Get-Content -LiteralPath (Join-Path $run.FullName 'pipeline-analysis.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        if (-not $analysis.analysisCompleted -or @($analysis.trials).Count -ne $profile.stalls.Count) {
            throw 'Incomplete timing analysis/cohort.'
        }
        if ($analysis.sourceDigest -ne $sourceDigest) { throw 'Timing matrix source identity mismatch.' }
        $orderedTrials = @($analysis.trials | Sort-Object trial)
        for ($i = 0; $i -lt $profile.stalls.Count; $i++) {
            if ($orderedTrials[$i].trial -ne ($i + 1) -or $orderedTrials[$i].requestedStallMs -ne $profile.stalls[$i]) {
                throw 'Executed timing fixture does not match the requested pause sequence.'
            }
        }
        $accepted = @($analysis.trials | Where-Object accepted -eq $true).Count
        $summary.Add([pscustomobject]@{
            fps = $profile.fps; latency = $profile.latency; jitter = $profile.jitter; loss = $profile.loss
            attempted = $analysis.trials.Count; accepted = $accepted; passed = ($accepted -eq $analysis.trials.Count)
            artifacts = $run.FullName; sourceDigest = $analysis.sourceDigest
        })
        Save-MatrixReceipt 'INCOMPLETE' ''
        if ($accepted -ne $analysis.trials.Count) {
            throw 'Candidate failed controlled acceptance; keep failure and inspect pipeline'
        }
    }
    if ((Get-VerificationSourceDigest $ProjectPath) -ne $sourceDigest) { throw 'Source changed during timing matrix.' }
    Save-MatrixReceipt 'PASS' ''
} catch {
    Save-MatrixReceipt 'FAIL' $_.Exception.Message
    throw
}
$summary | Format-Table fps, latency, attempted, accepted, passed -AutoSize
