# Read-only analysis of completed recordings. Writes a new report, never result.json.
param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [string]$ProjectPath
)
$ErrorActionPreference='Stop'
if(!$ProjectPath){$ProjectPath=Join-Path $PSScriptRoot '../../..'}
$root=(Resolve-Path -LiteralPath $ProjectPath).Path
$run=(Resolve-Path -LiteralPath $RunDirectory).Path
. (Join-Path $root 'Scripts/CI/Verification.Common.ps1')
$originalPath=Join-Path $run 'result.json'
$original=Get-Content -LiteralPath $originalPath -Raw|ConvertFrom-Json
$analysisPath=Join-Path $run ('cone-reanalysis-'+[guid]::NewGuid().ToString('N')+'.json')
$files=@('result.json','server.jsonl','client.jsonl','input.jsonl')
$hashes=[ordered]@{}
foreach($file in $files){$hashes[$file]=(Get-FileHash -LiteralPath (Join-Path $run $file) -Algorithm SHA256).Hash.ToLowerInvariant()}
$currentDigest=Get-VerificationSourceDigest $root
$summary=[ordered]@{kind='recorded-evidence-reanalysis';group=$original.group;owner=$original.owner;
    originalReceipt=$originalPath;originalStatus=$original.status;sourceDigest=$original.sourceDigest;
    currentSourceDigest=$currentDigest;appliesToCurrentSource=($currentDigest -eq $original.sourceDigest);
    originalArtifactsSha256=$hashes;status='INCOMPLETE';checks=@();error=$null;
    scope='cone-cadence-spread-clear-flight-lifetime-and-release';excludes=$original.excludes;
    analyzerSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1') -Algorithm SHA256).Hash.ToLowerInvariant();
    reanalysisToolSha256=(Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant();
    startedUtc=[DateTime]::UtcNow.ToString('O')}
function Require([bool]$Condition,[string]$Message){if(!$Condition){throw $Message};$summary.checks+=$Message}
function Require-Behavior([bool]$Condition,[string]$Message){if(!$Condition){$summary.status='FAIL';throw $Message};$summary.checks+=$Message}
try{
    Require ($original.scenario -eq 'cone-breath-release') 'Original receipt identifies a ConeBreath scenario.'
    $data=@{};$headers=@{}
    foreach($role in 'server','client','input'){
        $entries=@([IO.File]::ReadAllLines((Join-Path $run ($role+'.jsonl')))|Where-Object{$_ -ne ''}|ForEach-Object{$_|ConvertFrom-Json})
        Require ($entries.Count -gt 2 -and $entries[0].kind -eq 'header' -and $entries[-1].kind -eq 'end') "$role journal has header and terminal footer."
        Require ($entries[0].group -eq $original.group -and $entries[-1].group -eq $original.group -and $entries[0].owner -eq $original.owner) "$role journal matches the original run and tested owner."
        $headers[$role]=$entries[0]
        $expected=if($role -eq 'input'){'completed-input-no-acceptance-verdict'}else{'observation-completed-no-acceptance-verdict'}
        Require ($entries[-1].reason -eq $expected) "$role completed without interruption, overflow or error."
        $all=@($entries|Where-Object {$_.kind -in 'sample','input','warmup'})
        $expectedCount=if($role -eq 'input'){$entries[-1].samples}else{$entries[-1].records}
        Require ($all.Count -eq $expectedCount) "$role row count matches its footer."
        $data[$role]=@($entries|Where-Object {$_.kind -in 'sample','input'})
    }
    Require ($headers.server.role -eq 'server' -and $headers.client.role -eq 'client') 'Peer journals have the expected roles.'
    Require ($headers.server.actorId -eq $headers.client.actorId -and $headers.server.configuration -eq $headers.client.configuration) 'Peers agree on actor identity and configuration.'
    Require ($headers.client.point -eq 'editor-update-verified-snapshot-change') 'Client journal uses verified-snapshot observations.'
    Require ($headers.input.scenario -eq 'cone-breath-release') 'Input journal identifies the same scenario.'
    $server=@($data.server|Where-Object {!$_.replay})
    $inputs=@($data.input)
    Require ($server.Count -gt 120 -and $inputs.Count -gt 10) 'Sufficient authoritative and input observations are present.'
    Require (@($server|Where-Object {$_.id -ne $headers.server.actorId}).Count -eq 0) 'Server observations retain the tested actor identity.'
    Require (@($inputs|Where-Object {[uint32]$_.pressCommands -gt [uint32]$_.baselinePress}).Count -gt 0) 'Real capture created a primary Press command.'
    . (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1')
    foreach($file in $files){
        Require ((Get-FileHash -LiteralPath (Join-Path $run $file) -Algorithm SHA256).Hash.ToLowerInvariant() -eq $hashes[$file]) "$file remained byte-for-byte unchanged."
    }
    Require ((Get-VerificationSourceDigest $root) -eq $currentDigest) 'Current candidate source remained unchanged during offline analysis.'
    $summary.status='PASS'
}catch{$summary.error=$_.Exception.Message;throw}
finally{
    $summary.originalArtifactsUnchanged=$true
    foreach($file in $files){
        if((Get-FileHash -LiteralPath (Join-Path $run $file) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hashes[$file]){$summary.originalArtifactsUnchanged=$false}
    }
    $summary.completedUtc=[DateTime]::UtcNow.ToString('O')
    $writer=[IO.StreamWriter]::new([IO.File]::Open($analysisPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read))
    try{$writer.WriteLine(($summary|ConvertTo-Json -Depth 6))}finally{$writer.Dispose()}
    Write-Output ('Reanalysis: '+$summary.status+'; original '+$original.status+' preserved; '+$analysisPath)
}
