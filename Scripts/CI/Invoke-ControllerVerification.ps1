param([string]$ProjectPath=(Join-Path $PSScriptRoot '..\..'), [string]$EditorPath, [switch]$ChecksOnly)
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path -LiteralPath $ProjectPath).Path
& (Join-Path $projectRoot 'Scripts\Tools\Test-Repository.ps1') -ProjectPath $projectRoot | Out-Host
$environment = & (Join-Path $projectRoot 'Scripts\Tools\Test-Environment.ps1') -ProjectPath $projectRoot -EditorPath $EditorPath
New-Item -ItemType Directory -Path (Join-Path $projectRoot 'TestResults') -Force | Out-Null
$started=[DateTime]::UtcNow
Push-Location -LiteralPath $projectRoot
try {
    # Use a separate checkout with no Editor open. The CLI is optional for partners.
    $method = if ($ChecksOnly) { 'ControllerBuild.RunChecksBatch' } else { 'ControllerBuild.RunBatch' }
    $editorArguments = @('-batchmode', '-quit', '-projectPath', $projectRoot, '-executeMethod', $method,
        '-logFile', (Join-Path $projectRoot 'TestResults\batch-editor.log'))
    & $environment.editorPath @editorArguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Unity batch verification failed: $LASTEXITCODE" }
    foreach($suite in @('motor','combat','training','shield','modifier','authority','input-timing','input-clock-sdk')){
        $xmlPath=Join-Path $projectRoot ("TestResults\$suite-checks.xml")
        if (-not (Test-Path -LiteralPath $xmlPath) -or (Get-Item -LiteralPath $xmlPath).LastWriteTimeUtc -lt $started) { throw "Missing/stale $suite regression report." }
        [xml]$report=Get-Content -LiteralPath $xmlPath -Raw
        if ([int]$report.DocumentElement.GetAttribute("tests") -lt 1 -or [int]$report.DocumentElement.GetAttribute("failures") -gt 0 -or [int]$report.DocumentElement.GetAttribute("errors") -gt 0) { throw "$suite regression report failed/empty." }
    }
    if (-not $ChecksOnly) {
        & (Join-Path $projectRoot 'Scripts\CI\Test-ReleaseAssemblies.ps1') -ProjectPath $projectRoot
        & (Join-Path $projectRoot 'Scripts\CI\Invoke-StandaloneSmoke.ps1') -ProjectPath $projectRoot
        & (Join-Path $projectRoot 'Scripts\CI\Invoke-CombatSmoke.ps1') -ProjectPath $projectRoot
    }
}
finally { Pop-Location }
