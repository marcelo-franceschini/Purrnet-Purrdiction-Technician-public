param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [string]$ProfilePath = (Join-Path $PSScriptRoot 'qualification-profile.json')
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $projectRoot }
$buildRoot = Get-VerificationBuildRoot $projectRoot $Release 'smoke' $resolvedTarget
Assert-VerificationPeers $projectRoot $buildRoot $resolvedTarget

$profile = Read-VerificationJson $ProfilePath @('schemaVersion', 'clientFrameRate', 'progressionClients', 'reproductionSeconds', 'profileSeconds', 'profileRepetitions', 'modes', 'networkProfiles', 'soakSeconds')
if ($profile.schemaVersion -ne 1) { throw 'Unsupported qualification profile schema.' }
$runId = [guid]::NewGuid().ToString('N')
$root = Join-Path $projectRoot ("TestResults/CapacityQualification/$runId")
[void][IO.Directory]::CreateDirectory($root)
$ledgerPath = Join-Path $root 'ledger.json'
$sourceDigest = Get-VerificationSourceDigest $projectRoot
$runs = [Collections.Generic.List[object]]::new()
$failure = $null

function Save-Ledger([string]$Status) {
    [ordered]@{
        runId = $runId; target = $resolvedTarget; status = $Status; passed = ($Status -eq 'PASS')
        sourceDigest = $sourceDigest
        profileSha256 = (Get-FileHash -LiteralPath $ProfilePath -Algorithm SHA256).Hash.ToLowerInvariant()
        runs = @($runs); failure = $failure
        scope = 'Local sequential capacity qualification only; does not qualify arbitrary WAN latency, ordinary release interaction or a second physical PC.'
    } | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath $ledgerPath -Encoding UTF8
}

function Run-Case([string]$Name, [int]$Clients, [int]$Seconds, [string]$Mode, $Network) {
    $path = Join-Path $root $Name
    $entry = [pscustomobject]@{ name = $Name; reportRoot = $path; status = 'INCOMPLETE' }
    $runs.Add($entry); Save-Ledger 'RUNNING'
    try {
        & (Join-Path $PSScriptRoot 'Invoke-CombatLoad.ps1') -ProjectPath $projectRoot -Release $Release -Target $resolvedTarget -Clients $Clients -Seconds $Seconds -Mode $Mode -ClientFps $profile.clientFrameRate -Latency $Network.latencyMs -Jitter $Network.jitterMs -Loss $Network.lossPercent -ReportDirectory $path | Out-Host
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
