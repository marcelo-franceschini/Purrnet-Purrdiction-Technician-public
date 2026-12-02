param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
if (-not $OutputPath) {
    $OutputPath = Join-Path $projectRoot ('TestResults/VerificationTools/' + [guid]::NewGuid().ToString('N'))
}
$outputRoot = [IO.Path]::GetFullPath($OutputPath)
[void][IO.Directory]::CreateDirectory($outputRoot)
$cases = [Collections.Generic.List[object]]::new()

function Write-FixtureJson([string]$Path, $Value) {
    $Value | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $Path -Encoding UTF8
}

function Test-Case([string]$Name, [bool]$ShouldPass, [scriptblock]$Action) {
    $failure = $null
    try { & $Action | Out-Null } catch { $failure = $_.Exception.Message }
    $passed = ($null -eq $failure) -eq $ShouldPass
    $cases.Add([pscustomobject]@{
        name = $Name
        passed = $passed
        detail = if ($passed) { '' } elseif ($failure) { $failure } else { 'Invalid evidence was accepted.' }
    })
}

$template = Join-Path $outputRoot 'timing-template'
[void][IO.Directory]::CreateDirectory($template)
$digest = 'a' * 64
$configuration = 'b' * 64
$frequency = 10000000
Write-FixtureJson (Join-Path $template 'result.json') @{
    completed = $true; sourceDigest = $digest; configuration = $configuration
}
Write-FixtureJson (Join-Path $template 'client1.input-probe.json') @{
    faults = 0; frequency = $frequency; trialCount = 1
    trials = @(@{
        id = 1; stallMs = 0; before = 100000; after = 100000; emitted = 100001
        actor = 3; life = 1; sequence = 1; originalTick = 100
    })
}
[pscustomobject]@{
    actor = 3; life = 1; sequence = 1; tick = 100; ability = 'Bolt'; modifier = 'None'; emittedCounter = 100000
} | Export-Csv -LiteralPath (Join-Path $template 'client1.requests.csv') -NoTypeInformation
[pscustomobject]@{
    actor = 3; life = 1; sequence = 1; trigger = 'Press'; ability = 'Bolt'; modifier = 'None'
    requestTick = 100; simulationTick = 101; counter = 100050
} | Export-Csv -LiteralPath (Join-Path $template 'server.ingress.csv') -NoTypeInformation
[pscustomobject]@{
    actor = 3; life = 1; sequence = 1; activation = 1; ability = 'Bolt'; modifier = 'None'
    requestTick = 100; serverTick = 101; acceptedCounter = 100101
} | Export-Csv -LiteralPath (Join-Path $template 'server.acceptances.csv') -NoTypeInformation
foreach ($role in @('client1', 'server')) {
    Write-FixtureJson (Join-Path $template ($role + '-final.json')) @{
        role = $role; configuration = $configuration; clockFrequency = $frequency
        clockCounter = 200000; clockRecoveredTicks = 0; clockSkippedTicks = 0
        load = @{ attempted = 1; recorded = 1; requestOverflow = $false }
        ingress = @{ commandsUnique = 1; commandOverflow = 0; conflictingCommands = 0; rejectionsByReason = @(0) }
        acceptanceAudit = @{ records = 1; dropped = 0; frequency = $frequency }
    }
}

$timingMutations = [ordered]@{
    'valid timing evidence' = { param($path) }
    'missing sanitizer receipt' = {
        param($path)
        'actor,life,sequence,trigger,ability,modifier,requestTick,simulationTick,counter' |
            Set-Content -LiteralPath (Join-Path $path 'server.ingress.csv')
    }
    'expired acceptance' = {
        param($path)
        $file = Join-Path $path 'server.acceptances.csv'
        $row = Import-Csv -LiteralPath $file; $row.serverTick = 500
        $row | Export-Csv -LiteralPath $file -NoTypeInformation
    }
    'fixture pause was not executed' = {
        param($path)
        $file = Join-Path $path 'client1.input-probe.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
        $value.trials[0].stallMs = 500
        Write-FixtureJson $file $value
    }
    'mismatched accepted ability' = {
        param($path)
        $file = Join-Path $path 'server.acceptances.csv'
        $row = Import-Csv -LiteralPath $file; $row.ability = 'Charge'
        $row | Export-Csv -LiteralPath $file -NoTypeInformation
    }
    'mismatched accepted modifier' = {
        param($path)
        $file = Join-Path $path 'server.acceptances.csv'
        $row = Import-Csv -LiteralPath $file; $row.modifier = 'Stun'
        $row | Export-Csv -LiteralPath $file -NoTypeInformation
    }
    'negative authoritative age' = {
        param($path)
        $file = Join-Path $path 'server.acceptances.csv'
        $row = Import-Csv -LiteralPath $file; $row.serverTick = 99
        $row | Export-Csv -LiteralPath $file -NoTypeInformation
    }
    'duplicate acceptance' = {
        param($path)
        $file = Join-Path $path 'server.acceptances.csv'
        $row = Import-Csv -LiteralPath $file
        @($row, $row) | Export-Csv -LiteralPath $file -NoTypeInformation
    }
    'zero clock frequency' = {
        param($path)
        $file = Join-Path $path 'client1.input-probe.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json; $value.frequency = 0
        Write-FixtureJson $file $value
    }
    'missing clock field' = {
        param($path)
        $file = Join-Path $path 'server-final.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
        $value.PSObject.Properties.Remove('clockRecoveredTicks')
        Write-FixtureJson $file $value
    }
    'incompatible endpoint configuration' = {
        param($path)
        $file = Join-Path $path 'server-final.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json; $value.configuration = 'c' * 64
        Write-FixtureJson $file $value
    }
}
$index = 0
foreach ($entry in $timingMutations.GetEnumerator()) {
    $index++
    $fixture = Join-Path $outputRoot ('timing-' + $index)
    [void][IO.Directory]::CreateDirectory($fixture)
    Get-ChildItem -LiteralPath $template -File | Copy-Item -Destination $fixture
    & $entry.Value $fixture
    Test-Case $entry.Key ($entry.Key -eq 'valid timing evidence') {
        & (Join-Path $projectRoot 'Scripts/CI/Analyze-InputTiming.ps1') -ReportRoot $fixture
    }
}

$repository = Join-Path $outputRoot 'repository'
$required = @(
    'Assets/Game/Scenes/ControllerLab.unity', 'Packages/manifest.json', 'Packages/packages-lock.json',
    'ProjectSettings/ProjectVersion.txt', 'Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs',
    'Assets/Game/Runtime/CapsuleGame.Runtime.asmdef', 'Assets/Game/Editor/CapsuleGame.Editor.asmdef',
    'Documentation/README.md', 'Documentation/GettingStarted.md', '.gitignore', '.gitattributes'
)
foreach ($relative in $required) {
    $file = Join-Path $repository $relative
    [void][IO.Directory]::CreateDirectory((Split-Path $file))
    [IO.File]::WriteAllText($file, '')
}
[void][IO.Directory]::CreateDirectory((Join-Path $repository 'Scripts'))
$revision = 'a' * 40
Write-FixtureJson (Join-Path $repository 'Packages/manifest.json') @{
    dependencies = @{ 'dev.purrnet.purrnet' = ('https://example.invalid/package#' + $revision) }
}
Write-FixtureJson (Join-Path $repository 'Packages/packages-lock.json') @{
    dependencies = @{ 'dev.purrnet.purrnet' = @{ hash = $revision }; 'dev.purrnet.purrdiction' = @{ source = 'embedded' } }
}
foreach ($entry in @(Get-ChildItem -LiteralPath (Join-Path $repository 'Assets') -Recurse)) {
    [IO.File]::WriteAllText(($entry.FullName + '.meta'), ('fileFormatVersion: 2' + "`nguid: " + [guid]::NewGuid().ToString('N') + "`n"))
}
$metadata = Join-Path $repository 'Assets/Game/Runtime/CapsuleGame.Runtime.asmdef.meta'
$validMetadata = [IO.File]::ReadAllText($metadata)
Test-Case 'valid repository metadata' $true {
    & (Join-Path $projectRoot 'Scripts/Tools/Test-Repository.ps1') -ProjectPath $repository -SkipGitIndex
}
foreach ($invalidMetadata in @('fileFormatVersion: 2', "guid: invalid`n", ($validMetadata + $validMetadata))) {
    [IO.File]::WriteAllText($metadata, $invalidMetadata)
    Test-Case ('invalid metadata ' + $cases.Count) $false {
        & (Join-Path $projectRoot 'Scripts/Tools/Test-Repository.ps1') -ProjectPath $repository -SkipGitIndex
    }
}
[IO.File]::WriteAllText($metadata, $validMetadata)
$orphan = Join-Path $repository 'Assets/orphan.cs.meta'
[IO.File]::WriteAllText($orphan, ('guid: ' + [guid]::NewGuid().ToString('N')))
Test-Case 'orphan metadata' $false {
    & (Join-Path $projectRoot 'Scripts/Tools/Test-Repository.ps1') -ProjectPath $repository -SkipGitIndex
}
Remove-Item -LiteralPath $orphan

foreach ($loadCase in @('valid load', 'one missing command', 'missing ingress journal', 'acceptance overflow')) {
    $fixture = Join-Path $outputRoot ($loadCase.Replace(' ', '-'))
    [void][IO.Directory]::CreateDirectory($fixture)
    Get-ChildItem -LiteralPath $template -File | Copy-Item -Destination $fixture
    if ($loadCase -eq 'one missing command') {
        $emissions = @(foreach ($sequence in 1..100) {
            [pscustomobject]@{ actor = 3; life = 1; sequence = $sequence; tick = 100 + 20 * $sequence
                ability = 'Bolt'; modifier = 'None'; emittedCounter = 100000 + 1000 * $sequence }
        })
        $emissions | Export-Csv -LiteralPath (Join-Path $fixture 'client1.requests.csv') -NoTypeInformation
        $emissions | ForEach-Object {
            [pscustomobject]@{ actor = $_.actor; life = $_.life; sequence = $_.sequence; requestTick = $_.tick
                simulationTick = $_.tick + 1; ability = $_.ability; trigger = 'Press'; modifier = $_.modifier; counter = [long]$_.emittedCounter + 50 }
        } | Export-Csv -LiteralPath (Join-Path $fixture 'server.ingress.csv') -NoTypeInformation
        $emissions | Select-Object -First 99 | ForEach-Object {
            [pscustomobject]@{ actor = $_.actor; life = $_.life; sequence = $_.sequence; activation = $_.sequence
                requestTick = $_.tick; serverTick = $_.tick + 1; ability = $_.ability; modifier = $_.modifier; acceptedCounter = [long]$_.emittedCounter + 100 }
        } | Export-Csv -LiteralPath (Join-Path $fixture 'server.acceptances.csv') -NoTypeInformation
        $file = Join-Path $fixture 'server-final.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
        $value.ingress.commandsUnique = 100; $value.acceptanceAudit.records = 99; $value.clockCounter = 300000
        Write-FixtureJson $file $value
    } elseif ($loadCase -eq 'missing ingress journal') {
        Rename-Item -LiteralPath (Join-Path $fixture 'server.ingress.csv') -NewName 'missing-ingress.csv'
    } elseif ($loadCase -eq 'acceptance overflow') {
        $file = Join-Path $fixture 'server-final.json'
        $value = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json; $value.acceptanceAudit.dropped = 1
        Write-FixtureJson $file $value
    }
    Test-Case $loadCase ($loadCase -eq 'valid load') {
        & (Join-Path $projectRoot 'Scripts/CI/Measure-LoadReliability.ps1') -ReportRoot $fixture
    }
}

. (Join-Path $projectRoot 'Scripts/CI/Verification.Common.ps1')
[IO.File]::WriteAllText((Join-Path $repository 'ProjectSettings/ProjectVersion.txt'), 'm_EditorVersion: 6000.6.8f1')
foreach ($targetName in @('Windows', 'Linux')) {
    $artifact = Join-Path $outputRoot ("artifact-$targetName")
    $exe = Get-VerificationExecutableName $targetName
    $artifactFiles = @($exe, 'CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll', 'CapsuleLab_Data/Managed/PurrNet.Prediction.dll')
    $inventory = @(foreach ($relative in $artifactFiles) {
        $file = Join-Path $artifact $relative
        [void][IO.Directory]::CreateDirectory((Split-Path $file))
        [IO.File]::WriteAllText($file, 'fixture')
        @{ path = $relative; bytes = 7; sha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() }
    })
    $artifactManifest = @{
        schemaVersion = 2; status = 'completed'; target = $targetName.ToLowerInvariant(); kind = 'client'; release = '0.2.0.7'
        configuration = $configuration; sourceCommit = 'e' * 40; sourceDigest = $digest; smokeHooks = $true; diagnosticHooks = $true
        runId = 'c' * 32; unity = '6000.6.8f1'; provenanceScope = 'all-assets+scripts+project-settings+embedded-sdk-v4'; files = $inventory
    }
    $manifestFile = Join-Path $artifact 'build-manifest.json'
    Write-FixtureJson $manifestFile $artifactManifest
    Test-Case ("valid $targetName artifact inventory") $true { Assert-VerificationArtifact $repository $artifact 'client' $true $digest $targetName }
    $artifactManifest.status = 'failed'; Write-FixtureJson $manifestFile $artifactManifest
    Test-Case ("failed $targetName build cannot reuse manifest") $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest $targetName }
    $artifactManifest.status = 'completed'; Write-FixtureJson $manifestFile $artifactManifest
    Test-Case ("$targetName artifact source mismatch") $false { Assert-VerificationArtifact $repository $artifact 'client' $true ('d' * 64) $targetName }
    [IO.File]::WriteAllText((Join-Path $artifact $artifactFiles[1]), 'tampered')
    Test-Case ("changed $targetName player assembly") $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest $targetName }
    [IO.File]::WriteAllText((Join-Path $artifact $artifactFiles[1]), 'fixture')
    [IO.File]::WriteAllText((Join-Path $artifact 'unexpected.dll'), 'extra')
    Test-Case ("unmanifested $targetName player file") $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest $targetName }
}

$junitPath = Join-Path $outputRoot 'fixture.xml'
[IO.File]::WriteAllText($junitPath, '<testsuite name="RealNamedSuite" tests="1" failures="0"><testcase name="valid" /></testsuite>')
Test-Case 'valid JUnit case' $true { Assert-VerificationJUnit $junitPath ([datetime]::MinValue) }
[IO.File]::WriteAllText($junitPath, '<testsuite tests="1" failures="0"><testcase name="hidden failure"><failure>failed</failure></testcase></testsuite>')
Test-Case 'JUnit hidden failure node' $false { Assert-VerificationJUnit $junitPath ([datetime]::MinValue) }
[IO.File]::WriteAllText($junitPath, '<testsuite tests="2" failures="0"><testcase name="missing sibling" /></testsuite>')
Test-Case 'JUnit missing case nodes' $false { Assert-VerificationJUnit $junitPath ([datetime]::MinValue) }

$pipelineHeader = 'event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,firstTick,tickCount,counter,ability,modifier,trigger,validAim,aimX,aimY,aimZ'
foreach ($pipelineCase in @('valid pipeline', 'pipeline missing capture', 'pipeline collector drop', 'pipeline frozen payload changed')) {
    $fixture = Join-Path $outputRoot ($pipelineCase.Replace(' ', '-'))
    [void][IO.Directory]::CreateDirectory($fixture)
    Copy-Item -LiteralPath (Join-Path $template 'client1.requests.csv') -Destination $fixture
    foreach ($role in @('client1', 'server')) {
        $rows = [Collections.Generic.List[string]]::new()
        $rows.Add($pipelineHeader)
        $stages = if ($role -eq 'server') { @(5, 6, 7, 8, 9) } else { @(0, 1, 2) }
        $eventNumber = 0
        foreach ($stage in $stages) {
            if ($pipelineCase -eq 'pipeline missing capture' -and $stage -eq 0) { continue }
            $eventNumber++
            $aimX = if ($pipelineCase -eq 'pipeline frozen payload changed' -and $stage -eq 5) { 1 } else { 0 }
            $decision = if ($stage -eq 6) { 2 } else { 1 }
            $rows.Add("$eventNumber,$stage,$decision,1,1,3,1,1,100,100,101,100,1,100100,2,0,0,1,$aimX,0,0")
        }
        [IO.File]::WriteAllLines((Join-Path $fixture ($role + '.input-pipeline.csv')), $rows)
        Write-FixtureJson (Join-Path $fixture ($role + '.input-pipeline.json')) @{
            schemaVersion = 1; role = $role; frequency = $frequency
            report = @{
                enabled = $true; runId = (Split-Path $fixture -Leaf); records = $eventNumber; capacity = 100
                dropped = if ($pipelineCase -eq 'pipeline collector drop') { 1 } else { 0 }
                faults = 0; nativeCallbackFailures = 0; processId = $PID
            }
        }
    }
    Test-Case $pipelineCase ($pipelineCase -eq 'valid pipeline') {
        & (Join-Path $projectRoot 'Scripts/CI/Analyze-InputPipeline.ps1') -ReportRoot $fixture
    }
}

$qualificationTemplate = Join-Path $outputRoot 'qualification-template'
[void][IO.Directory]::CreateDirectory($qualificationTemplate)
$qualificationDigest = Get-VerificationSourceDigest $repository
Write-FixtureJson (Join-Path $qualificationTemplate 'result.json') @{
    passed = $true; status = 'PASS'; qualification = $true; profile = 'Qualification'
    sourceDigest = $qualificationDigest; configuration = $configuration; clients = 2; seconds = 120
    latency = 0; jitter = 0; loss = 0; mode = 'burst'; recovery = $false; inputTrace = $false
    clientFrameRate = 15; sampleSeconds = 2
}
Write-FixtureJson (Join-Path $qualificationTemplate 'metrics.json') @{
    serverTickRateMean = 60; minimumFreePhysicalMiB = 1024; machineCpuPercentMean = 40
    steadySamples = 54; sampledSteadySeconds = 106; serverForward = @{ count = 7200; p99 = 2 }
    serverManagedGrowthMiB = 1; serverNativeGrowthMiB = 1; serverPrivateGrowthMiB = 1
    serverPayloadSentBytesPerSecond = 10000; serverPayloadReceivedBytesPerSecond = 10000
    clients = @(@{ role = 'client1'; attempted = 10; accepted = 10; finalPoseError = 0 },
        @{ role = 'client2'; attempted = 10; accepted = 10; finalPoseError = 0 })
}
Write-FixtureJson (Join-Path $qualificationTemplate 'action-reliability.json') @{
    passed = $true; qualification = $true; status = 'PASS'; attemptedUnique = 20; acceptedUnique = 20
    unacceptedUnique = 0; localEmissionToServerAcceptanceMs = @{ p95 = 50 }
}
$qualificationMutations = [ordered]@{
    'valid capacity budgets' = { param($r, $m, $a) }
    'capacity CPU budget exceeded' = { param($r, $m, $a) $m.machineCpuPercentMean = 86 }
    'capacity memory floor violated' = { param($r, $m, $a) $m.minimumFreePhysicalMiB = 767 }
    'capacity latency budget exceeded' = { param($r, $m, $a) $a.localEmissionToServerAcceptanceMs.p95 = 201 }
    'capacity missing CPU measurement' = { param($r, $m, $a) $m.PSObject.Properties.Remove('machineCpuPercentMean') }
    'capacity missing forward samples' = { param($r, $m, $a) $m.serverForward.count = 0 }
    'capacity partial duration' = { param($r, $m, $a) $m.sampledSteadySeconds = 30 }
    'capacity traced run' = { param($r, $m, $a) $r.inputTrace = $true }
    'capacity missing legal command' = { param($r, $m, $a) $a.acceptedUnique = 19; $a.unacceptedUnique = 1 }
    'capacity other source' = { param($r, $m, $a) $r.sourceDigest = 'f' * 64 }
    'capacity journal cohort omitted' = { param($r, $m, $a) $a.attemptedUnique = 10; $a.acceptedUnique = 10 }
}
$index = 0
foreach ($entry in $qualificationMutations.GetEnumerator()) {
    $index++
    $fixture = Join-Path $outputRoot ('qualification-' + $index)
    [void][IO.Directory]::CreateDirectory($fixture)
    $r = Get-Content -LiteralPath (Join-Path $qualificationTemplate 'result.json') -Raw | ConvertFrom-Json
    $m = Get-Content -LiteralPath (Join-Path $qualificationTemplate 'metrics.json') -Raw | ConvertFrom-Json
    $a = Get-Content -LiteralPath (Join-Path $qualificationTemplate 'action-reliability.json') -Raw | ConvertFrom-Json
    & $entry.Value $r $m $a
    Write-FixtureJson (Join-Path $fixture 'result.json') $r
    Write-FixtureJson (Join-Path $fixture 'metrics.json') $m
    Write-FixtureJson (Join-Path $fixture 'action-reliability.json') $a
    Test-Case $entry.Key ($entry.Key -eq 'valid capacity budgets') {
        & (Join-Path $projectRoot 'Scripts/CI/Test-LoadQualification.ps1') -ReportRoot $fixture -ProjectPath $repository
    }
}
foreach ($comparisonCase in @('valid observer comparison', 'observer overhead exceeded', 'observer workload mismatch', 'observer missing cohort')) {
    $fixture = Join-Path $outputRoot ($comparisonCase.Replace(' ', '-'))
    $offRoot = Join-Path $fixture 'off'; $onRoot = Join-Path $fixture 'on'
    [void][IO.Directory]::CreateDirectory($offRoot); [void][IO.Directory]::CreateDirectory($onRoot)
    $r = Get-Content -LiteralPath (Join-Path $qualificationTemplate 'result.json') -Raw | ConvertFrom-Json
    Write-FixtureJson (Join-Path $offRoot 'result.json') $r
    $r.inputTrace = $true
    if ($comparisonCase -eq 'observer workload mismatch') { $r.clients = 8 }
    Write-FixtureJson (Join-Path $onRoot 'result.json') $r
    Write-FixtureJson (Join-Path $offRoot 'server.performance.json') @{ forward = @{ totalMs = @{ mean = 1; count = 7200 } } }
    $mean = if ($comparisonCase -eq 'observer overhead exceeded') { 1.1 } else { 1.02 }
    Write-FixtureJson (Join-Path $onRoot 'server.performance.json') @{ forward = @{ totalMs = @{ mean = $mean; count = 7200 } } }
    Write-FixtureJson (Join-Path $onRoot 'input-pipeline-analysis.json') @{
        analysisCompleted = $true; cohort = 20; accepted = if ($comparisonCase -eq 'observer missing cohort') { 19 } else { 20 }
        journals = @(@{ role = 'server' }, @{ role = 'client1' }, @{ role = 'client2' })
    }
    Test-Case $comparisonCase ($comparisonCase -eq 'valid observer comparison') {
        & (Join-Path $projectRoot 'Scripts/CI/Compare-InputObservation.ps1') -ControlRoot $offRoot -ObservedRoot $onRoot
    }
}

$atomicPath = Join-Path $outputRoot 'atomic-control.json'
Test-Case 'verification tools match their candidate checkout' $true { Assert-VerificationRunner $projectRoot }
Test-Case 'foreign verification tools cannot qualify players' $false { Assert-VerificationRunner $repository }
$firstControl = '{"id":1,"kind":"legal-control"}'
$secondControl = '{"id":2,"kind":"expired-command"}'
Test-Case 'atomic control creation and replacement' $true {
    Write-VerificationControl $atomicPath $firstControl
    Write-VerificationControl $atomicPath $secondControl
    if ([IO.File]::ReadAllText($atomicPath) -cne $secondControl) { throw 'Control content changed.' }
}
if (-not ('VerificationControlReader' -as [type])) {
    Add-Type @'
using System;
using System.IO;
using System.Threading;
public sealed class VerificationControlReader : IDisposable {
    volatile bool active = true;
    readonly Thread worker;
    public int valid, invalid;
    public VerificationControlReader(string path, string first, string second) {
        worker = new Thread(() => {
            while (active) {
                try {
                    string text = File.ReadAllText(path);
                    if (text == first || text == second) Interlocked.Increment(ref valid);
                    else Interlocked.Increment(ref invalid);
                } catch (IOException) { }
                Thread.Sleep(1);
            }
        });
        worker.IsBackground = true; worker.Start();
    }
    public void Dispose() {
        active = false;
        if (!worker.Join(5000)) throw new InvalidOperationException("Control reader did not stop.");
    }
}
'@
}
Test-Case 'concurrent reader never sees a partial control' $true {
    $reader = [VerificationControlReader]::new($atomicPath, $firstControl, $secondControl)
    try {
        for ($i = 0; $i -lt 100; $i++) {
            $text = if ($i % 2) { $firstControl } else { $secondControl }
            Write-VerificationControl $atomicPath $text
        }
        Start-Sleep -Milliseconds 20
    } finally { $reader.Dispose() }
    if ($reader.valid -lt 1 -or $reader.invalid -ne 0) { throw 'Incomplete concurrent control publication.' }
}

$failures = @($cases | Where-Object { -not $_.passed })
$xml = [Xml.XmlWriter]::Create((Join-Path $outputRoot 'verification-tools.xml'), [Xml.XmlWriterSettings]@{ Indent = $true })
try {
    $xml.WriteStartElement('testsuite')
    $xml.WriteAttributeString('name', 'VerificationTools')
    $xml.WriteAttributeString('tests', [string]$cases.Count)
    $xml.WriteAttributeString('failures', [string]$failures.Count)
    foreach ($case in $cases) {
        $xml.WriteStartElement('testcase'); $xml.WriteAttributeString('name', $case.name)
        if (-not $case.passed) { $xml.WriteElementString('failure', $case.detail) }
        $xml.WriteEndElement()
    }
    $xml.WriteEndElement()
} finally { $xml.Dispose() }
Write-FixtureJson (Join-Path $outputRoot 'result.json') @{
    passed = ($failures.Count -eq 0); cases = @($cases); artifacts = $outputRoot
}
$cases | Format-Table name, passed -AutoSize
if ($failures.Count) { throw ("Verification tool regressions failed: $($failures.Count). Reports: $outputRoot") }
"PASS $($cases.Count) verifier controls: $outputRoot"
