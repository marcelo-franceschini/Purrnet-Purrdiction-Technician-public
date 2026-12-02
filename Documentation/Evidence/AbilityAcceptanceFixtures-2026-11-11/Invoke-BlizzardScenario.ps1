param(
    [ValidateSet('001','002')][string]$Owner='002',
    [ValidateSet('Blizzard','ConeBreath')][string]$Scenario='Blizzard',
    [string]$ProjectPath,
    [string]$ClientProjectPath
)
$ErrorActionPreference='Stop'
if(!$ProjectPath){$ProjectPath=Join-Path $PSScriptRoot '../../..'}
$root=(Resolve-Path -LiteralPath $ProjectPath).Path
if(!$ClientProjectPath){$ClientProjectPath=Join-Path (Split-Path $root -Parent) 'Purrnet-Purrdiction-Technician_clone_2'}
$client=(Resolve-Path -LiteralPath $ClientProjectPath).Path
. (Join-Path $root 'Scripts/CI/Verification.Common.ps1')
$group=[guid]::NewGuid().ToString('N')
$runRoot=Join-Path $root ('TestResults/AbilityScenarios/'+$group)
[void][IO.Directory]::CreateDirectory($runRoot)
$kind=if($Scenario -eq 'ConeBreath'){'cone-breath-release'}else{'blizzard-moving-cursor-release'}
$summary=[ordered]@{group=$group;owner=$Owner;scenario=$kind;status='INCOMPLETE';
    sourceDigest=(Get-VerificationSourceDigest $root);error=$null;checks=@();startedUtc=[DateTime]::UtcNow.ToString('O');
    scope='valid-cursor-follow-speed-single-area-and-release';
    excludes=@('invalid cursor/range/ground/cover negatives','visual presentation','other ability acceptance');
    recorderSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'ScenarioRecorder.cs') -Algorithm SHA256).Hash.ToLowerInvariant();
    driverSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'BlizzardInputDriver.cs') -Algorithm SHA256).Hash.ToLowerInvariant();
    runnerSha256=(Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()}
if($Scenario -eq 'ConeBreath'){
    $summary.scope='cone-cadence-spread-clear-flight-lifetime-and-release'
    $summary.excludes=@('damage/contact deduplication','visual presentation','owner death/reconciliation','other ability acceptance')
    $summary.analysisSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1') -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Invoke-ScenarioEval([string]$Endpoint,[string]$File){
    $raw=(& unity command --project-path $Endpoint --format json script eval --file $File --timeout 15|Out-String)
    $code=$LASTEXITCODE;$reply=$raw|ConvertFrom-Json
    if($code -ne 0 -or !$reply.success){throw "Scenario eval failed: $raw"}
    return $reply.result
}
function Read-ScenarioLines([string]$File){
    $stream=[IO.File]::Open($File,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
    $reader=[IO.StreamReader]::new($stream)
    try{return $reader.ReadToEnd() -split '\r?\n'|Where-Object{$_ -ne ''}}
    finally{$reader.Dispose()}
}
function Require([bool]$Condition,[string]$Message){if(!$Condition){throw $Message};$summary.checks+=$Message}
function Require-Behavior([bool]$Condition,[string]$Message){
    if(!$Condition){$summary.status='FAIL';throw $Message};$summary.checks+=$Message
}
function Distance($A,$B){
    return [Math]::Sqrt([Math]::Pow([double]$A.x-[double]$B.x,2)+[Math]::Pow([double]$A.y-[double]$B.y,2)+[Math]::Pow([double]$A.z-[double]$B.z,2))
}
try{
    $cfg='UnityEditor.SessionState.SetString("AbilityAcceptance.Scenario.owner", "'+$Owner+'"); '+
        'UnityEditor.SessionState.SetString("AbilityAcceptance.Scenario.group", "'+$group+'"); '+
        'UnityEditor.SessionState.SetString("AbilityAcceptance.Scenario.kind", "'+$kind+'"); '+
        'var pawn=CapsuleGame.CapsuleMotor.Local; var world=pawn?pawn.predictionManager:null; '+
        'var actor=CapsuleGame.Combat.CombatActor.Actors.Find(a=>a&&a.Manager==world&&a.IsPlayer&&a.Identity.owner.ToString()=="'+$Owner+'"); '+
        'return new {playing=UnityEditor.EditorApplication.isPlaying, localOwner=pawn?pawn.owner.ToString():"", '+
        'authority=PurrNet.NetworkManager.main&&PurrNet.NetworkManager.main.isServer, '+
        'clientState=PurrNet.NetworkManager.main?PurrNet.NetworkManager.main.clientState.ToString():"none", '+
        'actorId=actor?actor.ObjectId:0u, life=actor?actor.State.life:0u};'
    $cfgPath=Join-Path $runRoot 'config.cs';[IO.File]::WriteAllText($cfgPath,$cfg)
    $sessions=@{}
    foreach($entry in @(@{endpoint=$client;role='client';owner='002';authority=$false},@{endpoint=$root;role='server';owner='001';authority=$true})){
        $session=Invoke-ScenarioEval $entry.endpoint $cfgPath
        $session|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $runRoot ($entry.role+'-preflight.json')) -Encoding UTF8
        Require ($session.playing -and $session.localOwner -eq $entry.owner -and $session.authority -eq $entry.authority -and $session.clientState -eq 'Connected' -and $session.actorId -gt 0 -and $session.life -gt 0) "$($entry.role) has the expected connected owner and tested actor."
        $sessions[$entry.role]=$session
    }
    Require ($sessions.client.actorId -eq $sessions.server.actorId -and $sessions.client.life -eq $sessions.server.life) 'Peers agree on tested actor identity and life.'
    foreach($entry in @(@{endpoint=$client;role='client'},@{endpoint=$root;role='server'})){
        $started=Invoke-ScenarioEval $entry.endpoint (Join-Path $PSScriptRoot 'ScenarioRecorder.cs')
        $started|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $runRoot ($entry.role+'-start.json')) -Encoding UTF8
    }
    foreach($entry in @(@{endpoint=$client;role='client'},@{endpoint=$root;role='server'})){
        $session=Invoke-ScenarioEval $entry.endpoint $cfgPath
        $session|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $runRoot ($entry.role+'-after-recorder-load.json')) -Encoding UTF8
        Require ($session.playing -and $session.clientState -eq 'Connected' -and $session.localOwner -eq $sessions[$entry.role].localOwner -and $session.actorId -eq $sessions[$entry.role].actorId -and $session.life -eq $sessions[$entry.role].life) "$($entry.role) retained its connected session while recorders loaded."
    }
    $driverEndpoint=if($Owner -eq '001'){$root}else{$client}
    $driver=Invoke-ScenarioEval $driverEndpoint (Join-Path $PSScriptRoot 'BlizzardInputDriver.cs')
    $driver|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $runRoot 'input-start.json') -Encoding UTF8
    Write-Output ('Recording scenario: '+$runRoot)
    $timeout=[DateTime]::UtcNow.AddSeconds(28)
    do{
        $finished=$true
        foreach($role in 'server','client','input'){
            $lines=@(Read-ScenarioLines (Join-Path $runRoot ($role+'.jsonl')))
            try{if(!$lines.Count -or ($lines[-1]|ConvertFrom-Json).kind -ne 'end'){$finished=$false}}
            catch{$finished=$false} # A writer may still be completing its last JSON line.
        }
        if($finished){break};Start-Sleep -Milliseconds 400
    }while([DateTime]::UtcNow -lt $timeout)
    Require $finished 'All three recorders produced terminal footers.'
    $data=@{}
    foreach($role in 'server','client','input'){
        $entries=@((Read-ScenarioLines (Join-Path $runRoot ($role+'.jsonl')))|ForEach-Object{$_|ConvertFrom-Json})
        Require ($entries[0].group -eq $group -and $entries[-1].group -eq $group) "$role recording has matching group identity."
        if($role -eq 'client'){
            Require ($entries[0].point -eq 'editor-update-verified-snapshot-change') 'Client recorder uses verified-snapshot observations rather than a replay transcript.'
        }
        $expected=if($role -eq 'input'){'completed-input-no-acceptance-verdict'}else{'observation-completed-no-acceptance-verdict'}
        Require ($entries[-1].reason -eq $expected) "$role completed without interruption/error/overflow."
        $data[$role]=@($entries|Where-Object {$_.kind -eq 'sample' -or $_.kind -eq 'input'})
    }
    $server=@($data.server|Where-Object {!$_.replay})
    $inputs=@($data.input)
    Require ($server.Count -gt 120 -and $inputs.Count -gt 10) 'Sufficient authoritative and input observations are present.'
    $press=@($inputs|Where-Object {[uint32]$_.pressCommands -gt [uint32]$_.baselinePress})
    Require ($press.Count -gt 0) 'Real capture created a primary Press command.'
    if($Scenario -eq 'ConeBreath'){
        . (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1')
    }else{
    $channel=@($server|Where-Object {$_.definition -eq 'SustainedBlizzard' -and $_.phase -eq 'Channel'})
    Require ($channel.Count -gt 30) 'Authoritative sustained channel was observed.'
    $baseline=[uint32]$inputs[0].baselineCasts
    Require-Behavior (@($channel|Where-Object {[uint32]$_.activations -ne $baseline+1}).Count -eq 0) 'Single Press produced exactly one authoritative activation.'
    $aimDistance=($channel|ForEach-Object{Distance $_.aim $channel[0].aim}|Measure-Object -Maximum).Maximum
    Require ($aimDistance -ge 1.5) 'The server received distinct moving cursor destinations.'
    $multipleAreas=$false
    $areaRows=@(foreach($s in $server){
        $active=@($s.areas|Where-Object {$_.initialized -and $_.definition -eq 'SustainedBlizzard'})
        if($active.Count -gt 1){$multipleAreas=$true}
        foreach($a in $active){[pscustomobject]@{tick=[uint64]$s.tick;id=$a.id;position=$a.position;source=$a.source}}
    })
    Require-Behavior (!$multipleAreas) 'At most one sustained area exists per sampled authoritative tick.'
    Require ($areaRows.Count -gt 30) 'Sustained area has a measurable tick trajectory.'
    Require-Behavior (@($areaRows.id|Select-Object -Unique).Count -eq 1) 'The moving area kept one identity.'
    $maxSpeed=0.0;$travel=0.0;$missingTicks=$false
    for($i=1;$i -lt $areaRows.Count;$i++){
        $gap=[uint64]$areaRows[$i].tick-[uint64]$areaRows[$i-1].tick
        if($gap -ne 1){$missingTicks=$true}
        $distance=Distance $areaRows[$i].position $areaRows[$i-1].position
        $travel+=$distance;$maxSpeed=[Math]::Max($maxSpeed,$distance*60)
    }
    Require (!$missingTicks) 'Authoritative area trajectory has consecutive ticks.'
    Require-Behavior ($maxSpeed -le 3.006) 'Area movement respects 3 units/second with 0.0001-unit per-tick numeric tolerance.'
    Require-Behavior ($travel -ge .25) 'The area actually followed the moving cursor.'
    $releases=@($inputs|Where-Object {!$_.held -and [uint64]$_.releaseTick -gt 0})
    Require ($releases.Count -gt 0) 'The driver emitted Release before the natural channel limit.'
    $lastChannelTick=($channel|Measure-Object tick -Maximum).Maximum
    $firstChannelTick=($channel|Measure-Object tick -Minimum).Minimum
    Require-Behavior (($lastChannelTick-$firstChannelTick) -lt 150) 'The channel stopped before its natural 180-tick duration.'
    $after=@($server|Where-Object {[uint64]$_.tick -gt [uint64]$lastChannelTick+1})
    Require ($after.Count -gt 30) 'A post-channel cleanup window was recorded.'
    Require-Behavior (@($after|Where-Object {@($_.areas|Where-Object {$_.initialized -and $_.definition -eq 'SustainedBlizzard'}).Count -gt 0}).Count -eq 0) 'Release leaves no sustained area after the next late pass.'
    Require (@($data.client|Where-Object {[uint32]$_.verifiedActivations -eq $baseline+1}).Count -gt 0) 'Client acknowledged the activation.'
    Require (@($data.client|Where-Object {@($_.areas|Where-Object {$_.initialized -and $_.definition -eq 'SustainedBlizzard'}).Count -gt 0}).Count -gt 0) 'Client also observed the sustained area.'
    }
    Require ((Get-VerificationSourceDigest $root) -eq $summary.sourceDigest) 'Candidate source digest remained unchanged.'
    if($Scenario -eq 'Blizzard'){
        $summary.maximumAreaSpeed=$maxSpeed;$summary.areaTravel=$travel;$summary.authoritativeAimDisplacement=$aimDistance
    }
    $summary.status='PASS'
}catch{$summary.error=$_.Exception.Message;throw}
finally{
    if($summary.status -ne 'PASS'){
        $cancelFile=Join-Path $runRoot 'cancel.cs'
        [IO.File]::WriteAllText($cancelFile,'UnityEditor.SessionState.SetBool("AbilityAcceptance.Scenario.cancel", true); return true;')
        foreach($endpoint in @($client,$root)){try{[void](Invoke-ScenarioEval $endpoint $cancelFile)}catch{}}
    }
    $summary.completedUtc=[DateTime]::UtcNow.ToString('O')
    $summary|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding UTF8
    Write-Output ('Result: '+$summary.status+'; '+(Join-Path $runRoot 'result.json'))
}
