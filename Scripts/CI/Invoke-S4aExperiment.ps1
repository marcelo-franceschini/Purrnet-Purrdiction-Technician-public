param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [int[]]$ClientFrameRates = @(15, 60, 120),
    [int]$Clients = 2,
    [int]$Seconds = 120,
    [switch]$Quick,
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
$release = Get-ProjectReleaseVersion $projectRoot
$outRoot = if ($OutputDirectory) { $OutputDirectory } else { Join-Path $projectRoot 'TestResults/S4a' }
New-Item -ItemType Directory -Path $outRoot -Force | Out-Null

if ($Quick) { $Seconds = 30 }

$profiles = @(
    @{ name = 'baseline'; latency = 0; jitter = 0; loss = 0 },
    @{ name = 'moderate'; latency = 80; jitter = 20; loss = 2 },
    @{ name = 'severe'; latency = 150; jitter = 50; loss = 5 }
)

$runs = [Collections.Generic.List[object]]::new()
$overheadChecks = [Collections.Generic.List[object]]::new()

foreach ($fps in $ClientFrameRates) {
    foreach ($net in $profiles) {
        $pairResults = @{}
        foreach ($trace in @($false, $true)) {
            $traceTag = if ($trace) { 'obs-on' } else { 'obs-off' }
            $cellId = "fps$fps-$($net.name)-$traceTag"
            $cellDir = Join-Path $outRoot $cellId
            New-Item -ItemType Directory -Path $cellDir -Force | Out-Null

            Write-Output "=== S4-a Cell: $cellId (target=$resolvedTarget, clients=$Clients, seconds=$Seconds) ==="

            $passed = $false
            $errorMsg = ''
            try {
                if ($resolvedTarget -eq 'Linux') {
                    $pyLoad = Join-Path $projectRoot 'Scripts/Linux/tests/load.py'
                    $pyArgs = @(
                        '-B', $pyLoad,
                        '--clients', "$Clients",
                        '--seconds', "$Seconds",
                        '--fps', "$fps",
                        '--latency', "$($net.latency)",
                        '--jitter', "$($net.jitter)",
                        '--loss', "$($net.loss)",
                        '--variant', 'smoke',
                        '--stages', "$Clients"
                    )
                    if ($trace) { $pyArgs += '--input-trace' }
                    $loadStart = [DateTime]::UtcNow
                    & python3 @pyArgs
                    $loadExit = $LASTEXITCODE
                    # load.py writes TestResults/Linux/Load-<variant>/<runId>; harvest it even when the
                    # run reports lost actions, because those lost actions are what S4-a measures.
                    $loadRoot = Join-Path $projectRoot 'TestResults/Linux/Load-smoke'
                    $latestDir = @(Get-ChildItem -LiteralPath $loadRoot -Directory -ErrorAction SilentlyContinue |
                        Where-Object { $_.LastWriteTimeUtc -ge $loadStart } | Sort-Object LastWriteTimeUtc -Descending)[0]
                    if ($latestDir) {
                        Copy-Item -Path (Join-Path $latestDir.FullName '*') -Destination $cellDir -Recurse -Force
                    }
                    if ($loadExit -ne 0) { throw "Linux load.py exited with $loadExit (artifacts harvested: $([bool]$latestDir))" }
                } else {
                    $invokeArgs = @{
                        ProjectPath = $projectRoot
                        Release = $release
                        Target = 'Windows'
                        Clients = $Clients
                        Seconds = $Seconds
                        ClientFrameRate = $fps
                        Latency = $net.latency
                        Jitter = $net.jitter
                        Loss = $net.loss
                        Profile = if ($trace) { 'Diagnostic' } else { 'Qualification' }
                        ReportRoot = $cellDir
                        AllowUnaccepted = $true
                    }
                    if ($trace) { $invokeArgs.InputTrace = $true }
                    & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatLoad.ps1') @invokeArgs | Out-Null
                    & (Join-Path $projectRoot 'Scripts/CI/Measure-LoadReliability.ps1') -ReportRoot $cellDir -AllowUnaccepted -Profile Diagnostic | Out-Null
                    if ($trace) {
                        & (Join-Path $projectRoot 'Scripts/CI/Analyze-InputPipeline.ps1') -ReportRoot $cellDir | Out-Null
                    }
                }
                $passed = $true
            } catch {
                $errorMsg = $_.Exception.Message
            }

            $metrics = if (Test-Path (Join-Path $cellDir 'metrics.json')) { Get-Content -LiteralPath (Join-Path $cellDir 'metrics.json') -Raw | ConvertFrom-Json } else { $null }
            $reliability = if (Test-Path (Join-Path $cellDir 'action-reliability.json')) { Get-Content -LiteralPath (Join-Path $cellDir 'action-reliability.json') -Raw | ConvertFrom-Json } else { $null }
            $pipeline = if (Test-Path (Join-Path $cellDir 'input-pipeline-analysis.json')) { Get-Content -LiteralPath (Join-Path $cellDir 'input-pipeline-analysis.json') -Raw | ConvertFrom-Json } else { $null }

            $p95LatencyMs = if ($reliability -and $reliability.localEmissionToServerAcceptanceMs) { [double]$reliability.localEmissionToServerAcceptanceMs.p95 } elseif ($reliability -and $reliability.emissionToAcceptanceMs) { [double]$reliability.emissionToAcceptanceMs.p95 } else { $null }
            $minFreeMiB = if ($metrics -and $null -ne $metrics.minimumFreePhysicalMiB) { [double]$metrics.minimumFreePhysicalMiB } elseif ($metrics -and $null -ne $metrics.minimumFreeMiB) { [double]$metrics.minimumFreeMiB } else { $null }
            $cpuMean = if ($metrics) { [double]$metrics.machineCpuPercentMean } else { $null }
            $fwdP99 = if ($metrics -and $metrics.serverForward) { [double]$metrics.serverForward.p99 } else { $null }

            $row = [ordered]@{
                cellId = $cellId
                fps = $fps
                network = $net.name
                latencyMs = $net.latency
                jitterMs = $net.jitter
                lossPercent = $net.loss
                inputTrace = $trace
                passed = $passed
                error = $errorMsg
                cpuMeanPercent = $cpuMean
                minimumFreePhysicalMiB = $minFreeMiB
                memoryFloor768Ok = ($null -ne $minFreeMiB -and $minFreeMiB -ge 768)
                serverForwardP99Ms = $fwdP99
                emissionToAcceptanceP95Ms = $p95LatencyMs
                attemptedUnique = if ($reliability) { $reliability.attemptedUnique } else { $null }
                acceptedUnique = if ($reliability) { $reliability.acceptedUnique } else { $null }
                etapaDesconhecida = if ($pipeline) { $pipeline.etapaDesconhecida } else { $null }
            }
            $pairResults[$traceTag] = $row
            $runs.Add($row)
        }

        $off = $pairResults['obs-off']
        $on = $pairResults['obs-on']
        if ($off -and $on -and $off.cpuMeanPercent -gt 0 -and $null -ne $on.cpuMeanPercent) {
            $cpuDeltaPct = (($on.cpuMeanPercent - $off.cpuMeanPercent) / $off.cpuMeanPercent) * 100.0
            $latDeltaPct = if ($off.emissionToAcceptanceP95Ms -gt 0 -and $null -ne $on.emissionToAcceptanceP95Ms) {
                (($on.emissionToAcceptanceP95Ms - $off.emissionToAcceptanceP95Ms) / $off.emissionToAcceptanceP95Ms) * 100.0
            } else { 0.0 }
            $overheadChecks.Add([ordered]@{
                fps = $fps
                network = $net.name
                cpuDeltaPercent = [math]::Round($cpuDeltaPct, 2)
                latencyP95DeltaPercent = [math]::Round($latDeltaPct, 2)
                withinFivePercentBudget = ($cpuDeltaPct -le 5.0 -and $latDeltaPct -le 5.0)
            })
        }
    }
}

$summary = [ordered]@{
    experiment = 'S4-a'
    release = $release
    target = $resolvedTarget
    utc = [DateTime]::UtcNow.ToString('O')
    clients = $Clients
    seconds = $Seconds
    runs = @($runs)
    observerOverhead = @($overheadChecks)
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $outRoot 's4a-summary.json') -Encoding UTF8
Write-Output "S4-a summary written to $(Join-Path $outRoot 's4a-summary.json')"
