param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '../..'),
    [string]$Release = '0.2.0.7'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path
$profilePath = Join-Path $PSScriptRoot 'qualification-profile.json'
$profile = Read-VerificationJson $profilePath @('clients', 'progressionClients', 'reproductionSeconds', 'profileSeconds', 'profileRepetitions', 'modes', 'networkProfiles', 'soakSeconds', 'clientFrameRate')
Assert-VerificationPeers $projectRoot (Join-Path $projectRoot "Build/V$Release/smoke")
$digest = Get-VerificationSourceDigest $projectRoot
$root = Join-Path $projectRoot ('TestResults/CapacityQualification/' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
$ledgerPath = Join-Path $root 'ledger.json'
$runs = [Collections.Generic.List[object]]::new()
$failure = $null
function Save-Ledger([string]$Status) {
    [ordered]@{
        status = $Status; qualification = ($Status -eq 'PASS'); sourceDigest = $digest
        profileSha256 = (Get-FileHash -LiteralPath $profilePath -Algorithm SHA256).Hash.ToLowerInvariant()
        utc = [datetime]::UtcNow.ToString('O'); runs = @($runs); failure = $script:failure
        scope = 'Capacity on this machine and this candidate only; does not qualify ordinary release interaction or a second physical PC.'
    } | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath $ledgerPath -Encoding UTF8
}
function Run-Case([string]$Name, [int]$Clients, [int]$Seconds, [string]$Mode, $Network) {
    $path = Join-Path $root $Name
    $entry = [pscustomobject]@{ name = $Name; reportRoot = $path; status = 'INCOMPLETE' }
    $runs.Add($entry); Save-Ledger 'RUNNING'
    try {
        & (Join-Path $PSScriptRoot 'Invoke-CombatLoad.ps1') -ProjectPath $projectRoot -Release $Release -Clients $Clients -Seconds $Seconds -Mode $Mode -ClientFps $profile.clientFrameRate -Latency $Network.latencyMs -Jitter $Network.jitterMs -Loss $Network.lossPercent -ReportDirectory $path | Out-Host
        & (Join-Path $PSScriptRoot 'Test-LoadQualification.ps1') -ProjectPath $projectRoot -ReportRoot $path -ProfilePath $profilePath | Out-Host
        $entry.status = 'PASS'; Save-Ledger 'RUNNING'
    } catch {
        $entry.status = 'FAIL'; throw
    }
}
Save-Ledger 'RUNNING'
try {
    $baseline = @($profile.networkProfiles | Where-Object name -eq 'baseline')[0]
    foreach ($clients in $profile.progressionClients) {
        Run-Case "progression-$clients" $clients $profile.reproductionSeconds 'burst' $baseline
    }
    foreach ($mode in $profile.modes) {
        foreach ($network in $profile.networkProfiles) {
            for ($repeat = 1; $repeat -le $profile.profileRepetitions; $repeat++) {
                Run-Case ("matrix-$mode-$($network.name)-$repeat") $profile.clients $profile.profileSeconds $mode $network
            }
        }
    }
    Run-Case 'soak-mixed-baseline' $profile.clients $profile.soakSeconds 'mixed' $baseline
    Save-Ledger 'PASS'
} catch {
    $failure = $_.Exception.ToString(); Save-Ledger 'FAIL'; throw
}
"PASS capacity progression, repeated matrix and soak: $ledgerPath"
