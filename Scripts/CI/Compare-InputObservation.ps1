param(
    [Parameter(Mandatory = $true)][string]$ControlRoot,
    [Parameter(Mandatory = $true)][string]$ObservedRoot,
    [string]$ProfilePath = (Join-Path $PSScriptRoot 'qualification-profile.json')
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$output = Join-Path $ObservedRoot 'observer-comparison.json'
@{ passed = $false; status = 'INCOMPLETE' } | ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
try {
    $fields = @('passed', 'sourceDigest', 'configuration', 'clients', 'seconds', 'latency', 'jitter', 'loss', 'mode', 'recovery', 'inputTrace', 'clientFrameRate')
    $control = Read-VerificationJson (Join-Path $ControlRoot 'result.json') $fields
    $observed = Read-VerificationJson (Join-Path $ObservedRoot 'result.json') $fields
    if (-not $control.passed -or -not $observed.passed -or $control.inputTrace -or -not $observed.inputTrace) {
        throw 'Completed control-off and observer-on runs required.'
    }
    foreach ($field in $fields | Where-Object { $_ -notin @('inputTrace', 'passed') }) {
        if ($control.$field -ne $observed.$field) { throw "Observer comparison workload mismatch: $field" }
    }
    $analysis = Read-VerificationJson (Join-Path $ObservedRoot 'input-pipeline-analysis.json') @('analysisCompleted', 'cohort', 'accepted', 'journals')
    if (-not $analysis.analysisCompleted -or $analysis.cohort -le 0 -or $analysis.accepted -ne $analysis.cohort -or
        @($analysis.journals).Count -ne ($observed.clients + 1)) {
        throw 'Observer did not retain the full accepted cohort.'
    }
    $off = Read-VerificationJson (Join-Path $ControlRoot 'server.performance.json') @('forward')
    $on = Read-VerificationJson (Join-Path $ObservedRoot 'server.performance.json') @('forward')
    $meanOff = Get-VerificationNumber $off.forward.totalMs.mean 'control mean'
    $meanOn = Get-VerificationNumber $on.forward.totalMs.mean 'observed mean'
    if ($meanOff -le 0 -or $meanOn -le 0 -or $off.forward.totalMs.count -lt 1 -or $on.forward.totalMs.count -lt 1) {
        throw 'Positive forward measurements required.'
    }
    $overhead = 100 * ($meanOn / $meanOff - 1)
    $profile = Read-VerificationJson $ProfilePath @('budgets')
    if ($overhead -gt $profile.budgets.maximumObserverMeanForwardOverheadPercent) {
        throw "Observer exceeds fixed mean forward overhead: $overhead percent"
    }
    @{
        passed = $true; status = 'PASS'; sourceDigest = $observed.sourceDigest; meanForwardOverheadPercent = $overhead
        controlMeanMs = $meanOff; observedMeanMs = $meanOn; control = $ControlRoot; observed = $ObservedRoot
        scope = 'Sequential paired local experiment; scheduling noise remains. This does not establish overhead for every population.'
    } | ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
} catch {
    @{ passed = $false; status = 'FAIL'; failure = $_.Exception.Message } | ConvertTo-Json | Set-Content -LiteralPath $output -Encoding UTF8
    throw
}
"PASS bounded observer comparison: $overhead percent"
