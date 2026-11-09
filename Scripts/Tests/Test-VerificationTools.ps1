param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\..'),
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path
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
        # Rename only this owned fixture file; do not touch a real run journal.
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
$artifact = Join-Path $outputRoot 'artifact'
$artifactFiles = @('CapsuleLab.exe', 'CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll', 'CapsuleLab_Data/Managed/PurrNet.Prediction.dll')
$inventory = @(foreach ($relative in $artifactFiles) {
    $file = Join-Path $artifact $relative
    [void][IO.Directory]::CreateDirectory((Split-Path $file))
    [IO.File]::WriteAllText($file, 'fixture')
    @{ path = $relative; bytes = 7; sha256 = (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() }
})
[IO.File]::WriteAllText((Join-Path $repository 'ProjectSettings/ProjectVersion.txt'), 'm_EditorVersion: 6000.6.8f1')
$artifactManifest = @{
    schemaVersion = 2; status = 'completed'; kind = 'client'; release = '0.2.0.7'; configuration = $configuration; sourceCommit = 'e' * 40
    sourceDigest = $digest; smokeHooks = $true; diagnosticHooks = $true; runId = 'c' * 32
    unity = '6000.6.8f1'; provenanceScope = 'all-assets+scripts+project-settings+embedded-sdk-v4'; files = $inventory
}
$manifestFile = Join-Path $artifact 'build-manifest.json'
Write-FixtureJson $manifestFile $artifactManifest
Test-Case 'valid artifact inventory' $true { Assert-VerificationArtifact $repository $artifact 'client' $true $digest }
$artifactManifest.status = 'failed'; Write-FixtureJson $manifestFile $artifactManifest
Test-Case 'failed build cannot reuse a manifest' $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest }
$artifactManifest.status = 'completed'; Write-FixtureJson $manifestFile $artifactManifest
Test-Case 'artifact source mismatch' $false { Assert-VerificationArtifact $repository $artifact 'client' $true ('d' * 64) }
[IO.File]::WriteAllText((Join-Path $artifact $artifactFiles[1]), 'tampered')
Test-Case 'changed player assembly' $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest }
[IO.File]::WriteAllText((Join-Path $artifact $artifactFiles[1]), 'fixture')
[IO.File]::WriteAllText((Join-Path $artifact 'unexpected.dll'), 'extra')
Test-Case 'unmanifested player file' $false { Assert-VerificationArtifact $repository $artifact 'client' $true $digest }

$junitPath = Join-Path $outputRoot 'fixture.xml'
[IO.File]::WriteAllText($junitPath, '<testsuite tests="1" failures="0"><testcase name="valid" /></testsuite>')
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
