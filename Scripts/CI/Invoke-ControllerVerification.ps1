param([string]$ProjectPath=(Join-Path $PSScriptRoot '..\..'), [string]$EditorPath, [switch]$ChecksOnly, [switch]$Full)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
if ($ChecksOnly -and $Full) { throw 'ChecksOnly and Full are separate verification scopes.' }
$projectRoot=(Resolve-Path -LiteralPath $ProjectPath).Path
& (Join-Path $projectRoot 'Scripts\Tools\Test-Repository.ps1') -ProjectPath $projectRoot | Out-Host
$environment = & (Join-Path $projectRoot 'Scripts\Tools\Test-Environment.ps1') -ProjectPath $projectRoot -EditorPath $EditorPath
New-Item -ItemType Directory -Path (Join-Path $projectRoot 'TestResults') -Force | Out-Null
$started=[DateTime]::UtcNow
$runId = [guid]::NewGuid().ToString('N')
$previousRunId = $env:CAPSULE_BUILD_RUN_ID
$env:CAPSULE_BUILD_RUN_ID = $runId
$passed = $false
$failure = $null
$suites = [Collections.Generic.List[object]]::new()
$requiredSuites = @('motor','combat','training','shield','modifier','authority','input-timing','input-clock-sdk','tooling')
$receiptPath = Join-Path $projectRoot ('TestResults/Verification/' + $runId + '.json')
[void][IO.Directory]::CreateDirectory((Split-Path $receiptPath))
Push-Location -LiteralPath $projectRoot
try {
    & (Join-Path $projectRoot 'Scripts/Tests/Test-VerificationTools.ps1') -ProjectPath $projectRoot | Out-Host
    # Use a separate checkout with no Editor open. The CLI is optional for partners.
    $method = if ($ChecksOnly) { 'ControllerBuild.RunChecksBatch' } else { 'ControllerBuild.RunBatch' }
    $editorArguments = @('-batchmode', '-quit', '-projectPath', $projectRoot, '-executeMethod', $method,
        '-logFile', (Join-Path $projectRoot 'TestResults\batch-editor.log'))
    & $environment.editorPath @editorArguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Unity batch verification failed: $LASTEXITCODE" }
    foreach($suite in $requiredSuites){
        $xmlPath=Join-Path $projectRoot ("TestResults\$suite-checks.xml")
        if (-not (Test-Path -LiteralPath $xmlPath) -or (Get-Item -LiteralPath $xmlPath).LastWriteTimeUtc -lt $started) { throw "Missing/stale $suite regression report." }
        $suites.Add((Assert-VerificationJUnit $xmlPath $started))
    }
    if (-not $ChecksOnly) {
        & (Join-Path $projectRoot 'Scripts\CI\Test-ReleaseAssemblies.ps1') -ProjectPath $projectRoot
        & (Join-Path $projectRoot 'Scripts\CI\Invoke-StandaloneSmoke.ps1') -ProjectPath $projectRoot
        & (Join-Path $projectRoot 'Scripts\CI\Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot
        if ($Full) {
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-AuthoritySmoke.ps1') -ProjectPath $projectRoot
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -Latency 80 -Jitter 20 -Loss 2
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -ModifierMatrix
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot -ModifierMatrix -Latency 80 -Jitter 20 -Loss 2
            & (Join-Path $projectRoot 'Scripts/CI/Invoke-InputTimingMatrix.ps1') -ProjectPath $projectRoot -ImpairedFirst
        }
    }
    $passed = $true
}
catch { $failure = $_.Exception.ToString(); throw }
finally {
    if ($suites.Count -eq 0) {
        # A later build can fail after the Editor wrote passing regression XML.
        # Preserve those fresh results while keeping the overall run failed.
        foreach ($suite in $requiredSuites) {
            $xmlPath = Join-Path $projectRoot ("TestResults/$suite-checks.xml")
            if ((Test-Path -LiteralPath $xmlPath) -and (Get-Item -LiteralPath $xmlPath).LastWriteTimeUtc -ge $started) {
                try { $suites.Add((Assert-VerificationJUnit $xmlPath $started)) }
                catch { $suites.Add([pscustomobject]@{ suite = $suite; passed = $false; status = 'FAIL'; error = $_.Exception.Message }) }
            } else { $suites.Add([pscustomobject]@{ suite = $suite; passed = $false; status = 'NOT RUN' }) }
        }
    }
    [ordered]@{
        runId = $runId; utc = [datetime]::UtcNow.ToString('O'); passed = $passed
        status = if ($passed) { 'PASS' } else { 'FAIL' }
        scope = if ($ChecksOnly) { 'regression' } elseif ($Full) { 'functional-build-authority-modifiers-timing' } else { 'regression-build-smoke' }
        capacityQualified = $false; ordinaryReleaseInteractionQualified = $false; secondPhysicalPcQualified = $false
        suites = @($suites); failure = $failure
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding UTF8
    $env:CAPSULE_BUILD_RUN_ID = $previousRunId
    Pop-Location
}
