param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$EditorPath,
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = '',
    [switch]$ChecksOnly,
    [switch]$Full,
    [switch]$EditorAllocationDiagnostics,
    [string]$NonLoopbackAddress
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

if ($ChecksOnly -and $Full) { throw 'ChecksOnly and Full are separate verification scopes.' }
$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
$release = Get-ProjectReleaseVersion $projectRoot

Assert-VerificationRunner $projectRoot
& (Join-Path $projectRoot 'Scripts/Tools/Test-Repository.ps1') -ProjectPath $projectRoot | Out-Host
$environment = & (Join-Path $projectRoot 'Scripts/Tools/Test-Environment.ps1') -ProjectPath $projectRoot -EditorPath $EditorPath -Target $resolvedTarget
New-Item -ItemType Directory -Path (Join-Path $projectRoot 'TestResults') -Force | Out-Null

$started = [DateTime]::UtcNow
$runId = [guid]::NewGuid().ToString('N')
$previousRunId = $env:CAPSULE_BUILD_RUN_ID
$env:CAPSULE_BUILD_RUN_ID = $runId
$passed = $false
$failure = $null
$suites = [Collections.Generic.List[object]]::new()
$requiredSuites = @('motor', 'combat', 'training', 'shield', 'modifier', 'authority', 'input-timing', 'input-clock-sdk', 'session-network')
$receiptPath = Join-Path $projectRoot ("TestResults/Verification/$runId.json")
[void][IO.Directory]::CreateDirectory((Split-Path $receiptPath))
$editorLogPath = Join-Path $projectRoot ("TestResults/Verification/$runId.editor.log")
$sourceDigest = Get-VerificationSourceDigest $projectRoot
$sourceCommit = (& git -C $projectRoot rev-parse HEAD | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $sourceCommit -notmatch '^[a-f0-9]{40}$') { throw 'Cannot determine verification source revision.' }
$phase = 'verification-tools'
@{ runId = $runId; target = $resolvedTarget; status = 'INCOMPLETE'; passed = $false; sourceDigest = $sourceDigest; sourceCommit = $sourceCommit } |
    ConvertTo-Json | Set-Content -LiteralPath $receiptPath -Encoding UTF8

Push-Location -LiteralPath $projectRoot
try {
    if ($Full) {
        $phase = 'local-network-address-discovery'
        $localAddresses = @([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
            Where-Object OperationalStatus -eq 'Up' | ForEach-Object { $_.GetIPProperties().UnicastAddresses } |
            ForEach-Object Address | Where-Object {
                $_.AddressFamily -eq [Net.Sockets.AddressFamily]::InterNetwork -and
                -not [Net.IPAddress]::IsLoopback($_) -and $_.ToString() -notlike '169.254.*'
            } | ForEach-Object ToString | Sort-Object -Unique)
        if (-not $NonLoopbackAddress -and $localAddresses.Count) { $NonLoopbackAddress = $localAddresses[0] }
        if (-not $NonLoopbackAddress -or $NonLoopbackAddress -notin $localAddresses) {
            throw 'Full verification requires an active non-loopback IPv4 address belonging to this machine; no remote host is probed.'
        }
    }
    $phase = 'verification-tools'
    & (Join-Path $projectRoot 'Scripts/Tests/Test-VerificationTools.ps1') -ProjectPath $projectRoot | Out-Host

    $method = if ($ChecksOnly) { 'ControllerBuild.RunChecksBatch' }
              elseif ($resolvedTarget -eq 'Linux') { 'ControllerBuild.RunLinuxBatch' }
              else { 'ControllerBuild.RunBatch' }
    $phase = 'unity-regression-and-build'
    $editorArguments = @('-batchmode', '-quit', '-projectPath', $projectRoot, '-executeMethod', $method, '-logFile', $editorLogPath)
    if ($EditorAllocationDiagnostics) {
        $editorArguments += @('-diag-temp-memory-leak-validation', '-diag-job-temp-memory-leak-validation')
    }
    & $environment.editorPath @editorArguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Unity batch verification failed: $LASTEXITCODE" }

    $phase = 'regression-report-validation'
    foreach ($suite in $requiredSuites) {
        $xmlPath = Join-Path $projectRoot "TestResults/$suite-checks.xml"
        if (-not (Test-Path -LiteralPath $xmlPath) -or (Get-Item -LiteralPath $xmlPath).LastWriteTimeUtc -lt $started) {
            throw "Missing/stale $suite regression report."
        }
        $suites.Add((Assert-VerificationJUnit $xmlPath $started))
    }

    if (-not $ChecksOnly) {
        $phase = 'release-assembly-inspection'
        & (Join-Path $projectRoot 'Scripts/CI/Test-ReleaseAssemblies.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget
        $phase = 'standalone-movement-and-lifecycle'
        & (Join-Path $projectRoot 'Scripts/CI/Invoke-StandaloneSmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget
        $phase = 'combat-baseline'
        & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget
        if ($Full) {
            $phase = 'authority'
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-AuthoritySmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget -NonLoopbackAddress $NonLoopbackAddress
            $phase = 'combat-impaired'
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget -Latency 80 -Jitter 20 -Loss 2
            $phase = 'modifiers-baseline'
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget -ModifierMatrix
            $phase = 'modifiers-impaired'
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget -ModifierMatrix -Latency 80 -Jitter 20 -Loss 2
            $phase = 'input-timing-matrix'
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-InputTimingMatrix.ps1') -ProjectPath $projectRoot -Release $release -Target $resolvedTarget -ImpairedFirst
        }
    }
    $phase = 'final-source-integrity'
    if ((Get-VerificationSourceDigest $projectRoot) -ne $sourceDigest) { throw 'Source changed during verification.' }
    $phase = 'completed'
    $passed = $true
} catch {
    $failure = $_.Exception.ToString() + "`n" + $_.ScriptStackTrace + "`n" + $_.InvocationInfo.PositionMessage
    throw
} finally {
    if ($suites.Count -lt $requiredSuites.Count) {
        $suites.Clear()
        foreach ($suite in $requiredSuites) {
            $xmlPath = Join-Path $projectRoot "TestResults/$suite-checks.xml"
            if ((Test-Path -LiteralPath $xmlPath) -and (Get-Item -LiteralPath $xmlPath).LastWriteTimeUtc -ge $started) {
                try { $suites.Add((Assert-VerificationJUnit $xmlPath $started)) }
                catch { $suites.Add([pscustomobject]@{ suite = $suite; passed = $false; status = 'FAIL'; error = $_.Exception.Message }) }
            } else {
                $suites.Add([pscustomobject]@{ suite = $suite; passed = $false; status = 'NOT RUN' })
            }
        }
    }
    [ordered]@{
        runId = $runId; target = $resolvedTarget; utc = [datetime]::UtcNow.ToString('O'); passed = $passed
        sourceCommit = $sourceCommit; sourceDigest = $sourceDigest; phase = $phase; editorLog = $editorLogPath
        editorAllocationDiagnostics = [bool]$EditorAllocationDiagnostics
        nonLoopbackAddress = $NonLoopbackAddress
        status = if ($passed) { 'PASS' } else { 'FAIL' }
        scope = if ($ChecksOnly) { 'regression' } elseif ($Full) { 'functional-build-authority-modifiers-timing' } else { 'regression-build-smoke' }
        capacityQualified = $false; ordinaryReleaseInteractionQualified = $false; secondPhysicalPcQualified = $false
        suites = @($suites); failure = $failure
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding UTF8
    $env:CAPSULE_BUILD_RUN_ID = $previousRunId
    Pop-Location
}
