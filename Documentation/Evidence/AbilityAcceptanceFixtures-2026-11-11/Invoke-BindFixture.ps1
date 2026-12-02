param(
    [ValidateSet('001','002')][string]$Owner='002',
    [ValidateSet('expiry','reapply','respawn')][string]$Plan='expiry',
    [ValidateSet('none','movement','melee','lunge','spell')][string]$Interaction='none',
    [string]$ProjectPath,
    [string]$ClientProjectPath
)
$ErrorActionPreference='Stop'
if(!$ProjectPath){$ProjectPath=Join-Path $PSScriptRoot '../../..'}
if($Interaction -ne 'none' -and $Plan -ne 'expiry'){throw 'Input interactions require the expiry plan.'}
$root=(Resolve-Path -LiteralPath $ProjectPath).Path
if(!$ClientProjectPath){$ClientProjectPath=Join-Path (Split-Path $root -Parent) 'Purrnet-Purrdiction-Technician_clone_2'}
$client=(Resolve-Path -LiteralPath $ClientProjectPath).Path
. (Join-Path $root 'Scripts/CI/Verification.Common.ps1')
$digest=Get-VerificationSourceDigest $root
$group=[guid]::NewGuid().ToString('N')
$runRoot=Join-Path $root ('TestResults/BindFixture/'+$group)
[void][IO.Directory]::CreateDirectory($runRoot)
$fixture=Join-Path $PSScriptRoot 'BindFixture.cs'
$summary=[ordered]@{group=$group;owner=$Owner;plan=$Plan;interaction=$Interaction;sourceDigest=$digest;
    fixtureSha256=(Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash.ToLowerInvariant();
    runnerSha256=(Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant();
    status='INCOMPLETE';scope='injected-bind-replication-lifetime';error=$null;checks=@();
    excludes=@('modifier delivery','movement/actions while bound','other ability acceptance');
    directory=$runRoot;startedUtc=[DateTime]::UtcNow.ToString('O')}
if($Interaction -ne 'none'){
    $summary.scope='injected-bind-real-owner-input'
    $summary.excludes=@('modifier delivery by attack','other ability acceptance')
    $summary.inputDriverSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'BindInputDriver.cs') -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Invoke-FixtureEval([string]$Endpoint,[string]$File){
    $raw=(& unity command --project-path $Endpoint --format json script eval --file $File --timeout 15 | Out-String)
    $code=$LASTEXITCODE
    $reply=$raw|ConvertFrom-Json
    if($code -ne 0 -or !$reply.success){throw "Fixture eval failed: $raw"}
    return $reply.result
}
function Require([bool]$Condition,[string]$Message){
    if(!$Condition){throw $Message}
    $summary.checks += $Message
}
function Require-Behavior([bool]$Condition,[string]$Message){
    if(!$Condition){$summary.status='FAIL';throw $Message}
    $summary.checks += $Message
}
function Read-FixtureLines([string]$File){
    $stream=[IO.File]::Open($File,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
    $reader=[IO.StreamReader]::new($stream)
    try { return $reader.ReadToEnd() -split '\r?\n' | Where-Object {$_ -ne ''} }
    finally { $reader.Dispose() }
}
try {
    $cfg='UnityEditor.SessionState.SetString("AbilityAcceptance.BindFixture.owner", "'+$Owner+'"); '+
        'UnityEditor.SessionState.SetString("AbilityAcceptance.BindFixture.plan", "'+$Plan+'"); '+
        'UnityEditor.SessionState.SetString("AbilityAcceptance.BindFixture.group", "'+$group+'"); '+
        'UnityEditor.SessionState.SetString("AbilityAcceptance.BindFixture.interaction", "'+$Interaction+'"); '+
        'var pawn=CapsuleGame.CapsuleMotor.Local; var world=pawn?pawn.predictionManager:null; '+
        'var actor=CapsuleGame.Combat.CombatActor.Actors.Find(a=>a&&a.Manager==world&&a.IsPlayer&&a.Identity.owner.ToString()=="'+$Owner+'"); '+
        'return new {playing=UnityEditor.EditorApplication.isPlaying, localOwner=pawn?pawn.owner.ToString():"", '+
        'authority=PurrNet.NetworkManager.main&&PurrNet.NetworkManager.main.isServer, '+
        'clientState=PurrNet.NetworkManager.main?PurrNet.NetworkManager.main.clientState.ToString():"none", '+
        'actorId=actor?actor.ObjectId:0u, life=actor?actor.State.life:0u};'
    $cfgPath=Join-Path $runRoot 'config.cs'
    [IO.File]::WriteAllText($cfgPath,$cfg)
    $sessions=@{}
    foreach($entry in @(@{endpoint=$client;role='client';owner='002';authority=$false},@{endpoint=$root;role='server';owner='001';authority=$true})){
        $session=Invoke-FixtureEval $entry.endpoint $cfgPath
        $session|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $runRoot ($entry.role+'-preflight.json')) -Encoding UTF8
        Require ($session.playing -and $session.localOwner -eq $entry.owner -and $session.authority -eq $entry.authority -and $session.clientState -eq 'Connected' -and $session.actorId -gt 0 -and $session.life -gt 0) "$($entry.role) has the expected connected owner and tested actor."
        $sessions[$entry.role]=$session
    }
    Require ($sessions.client.actorId -eq $sessions.server.actorId -and $sessions.client.life -eq $sessions.server.life) 'Peers agree on tested actor identity and life.'
    if($Interaction -ne 'none'){
        $driverEndpoint=if($Owner -eq '001'){$root}else{$client}
        $driver=Invoke-FixtureEval $driverEndpoint (Join-Path $PSScriptRoot 'BindInputDriver.cs')
        $driver|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $runRoot 'input-start.json') -Encoding UTF8
        Write-Output ('Input driver recording: '+$driver.path)
    }
    foreach($entry in @(@{endpoint=$client;role='client'},@{endpoint=$root;role='server'})){
        $started=Invoke-FixtureEval $entry.endpoint $fixture
        $started|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $runRoot ($entry.role+'-start.json')) -Encoding UTF8
        Write-Output ($entry.role+' recording: '+$started.path)
    }
    $timeout=[DateTime]::UtcNow.AddSeconds(25)
    do {
        $finished=$true
        $recorders=@('server','client')
        if($Interaction -ne 'none'){$recorders+='input'}
        foreach($role in $recorders){
            $lines=@(Read-FixtureLines (Join-Path $runRoot ($role+'.tsv')))
            if(!$lines.Length -or $lines[-1] -notlike '# end;*'){$finished=$false}
        }
        if($finished){break}
        Start-Sleep -Milliseconds 400
    }while([DateTime]::UtcNow -lt $timeout)
    Require $finished 'Both recorders produced terminal footers.'
    $rows=@{}
    foreach($role in 'server','client'){
        $lines=@(Read-FixtureLines (Join-Path $runRoot ($role+'.tsv')))
        Require ($lines[-1] -match 'reason=(completed-no-acceptance-verdict|observation-completed-no-acceptance-verdict);') "$role recorder completed without interruption/error/overflow."
        $rows[$role]=@($lines|Where-Object {$_ -notlike '#*'}|ConvertFrom-Csv -Delimiter "`t")
    }
    $applications=@($rows.server|Where-Object event -eq 'apply')
    Require ($rows.client.Count -gt 0 -and @($rows.client|Where-Object {$_.event -ne 'verified-snapshot' -or $_.replay -ne 'False'}).Count -eq 0) 'Client evidence consists of acknowledged snapshots rather than replay samples.'
    Require ($applications.Count -eq 1) 'Exactly one initial authoritative application.'
    $first=[uint64]$applications[0].tick
    $until=[uint64]$applications[0].bindUntil
    $life=[uint32]$applications[0].life
    Require ($until -eq $first+121) 'Initial deadline is application tick + 1 + 120 movement ticks.'
    Require (@($rows.client|Where-Object {[uint64]$_.verifiedBindUntil -eq $until -and [uint32]$_.verifiedLife -eq $life}).Count -gt 0) 'Client acknowledged the initial Bind deadline and life.'
    $samples=@($rows.server|Where-Object {$_.event -eq 'sample' -and $_.replay -eq 'False'})
    if($Interaction -ne 'none'){
        $inputLines=@(Read-FixtureLines (Join-Path $runRoot 'input.tsv'))
        Require ($inputLines[-1] -match 'reason=completed-input-no-acceptance-verdict;') 'Real input driver completed without interruption/error/overflow.'
        $inputRows=@($inputLines|Where-Object {$_ -notlike '#*'}|ConvertFrom-Csv -Delimiter "`t")
        $driven=@($inputRows|Where-Object event -eq 'input')
        Require ($driven.Count -gt 0 -and @($driven|Where-Object {$_.focused -ne 'True' -or $_.keyboardBlocked -eq 'True'}).Count -eq 0) 'Input was driven while focused and keyboard was unblocked.'
        $bound=@($samples|Where-Object {[uint64]$_.tick -gt $first -and [uint64]$_.tick -lt $until})
        Require ($bound.Count -gt 0) 'Authoritative bound-window samples are present.'
        if($Interaction -eq 'movement'){
            Require (@($driven|Where-Object moveHeld -eq 'True').Count -gt 0) 'Driver issued the movement/jump/dash gesture.'
            $jumpBase=[uint32]$applications[0].jumpConsumed
            $dashBase=[uint32]$applications[0].dashConsumed
            Require (@($bound|Where-Object {[uint32]$_.jumpConsumed -gt $jumpBase -and [uint32]$_.dashConsumed -gt $dashBase -and ([Math]::Abs([double]$_.moveX)+[Math]::Abs([double]$_.moveY)) -gt .5}).Count -gt 0) 'Server consumed new jump/dash sequences and a nonzero movement vector under Bind.'
            Require-Behavior (@($bound|Where-Object {$_.jumps -ne $applications[0].jumps -or $_.dashes -ne $applications[0].dashes}).Count -eq 0) 'Bind prevented jump and dash activations after input consumption.'
        }else{
            $captured=@($driven|Where-Object {[uint32]$_.pressCommands -gt [uint32]$driven[0].pressCommands})
            Require ($captured.Count -gt 0) 'The real input capture created a primary Press command.'
            $sequence=[uint32]$captured[0].pressSequence
            Require (@($bound|Where-Object {[uint32]$_.consumed -ge $sequence}).Count -gt 0) 'Server consumed through the captured primary sequence while Bind was active.'
            $expectedDefinition=switch($Interaction){'melee'{'Slash'}'lunge'{'LungeThrust'}'spell'{'ArcaneBolt'}}
            Require-Behavior (@($bound|Where-Object {[uint32]$_.activations -eq [uint32]$applications[0].activations+1 -and $_.definition -eq $expectedDefinition}).Count -gt 0) 'The requested attack or spell was accepted while Bind was active.'
            Require-Behavior (@($bound|Where-Object {[uint32]$_.activations -gt [uint32]$applications[0].activations+1}).Count -eq 0) 'The single gesture caused no duplicate activation.'
        }
        if($Interaction -eq 'movement' -or $Interaction -eq 'lunge'){
            $x=[double]$applications[0].x;$z=[double]$applications[0].z
            $maxDistance=($bound|ForEach-Object {[Math]::Sqrt([Math]::Pow([double]$_.x-$x,2)+[Math]::Pow([double]$_.z-$z,2))}|Measure-Object -Maximum).Maximum
            Require-Behavior ($maxDistance -le .02) 'Horizontal displacement under Bind stayed within 0.02 units.'
            $summary.maximumBoundHorizontalDisplacement=$maxDistance
        }
    }
    if($Plan -eq 'reapply'){
        $again=@($rows.server|Where-Object event -eq 'reapply')
        Require ($again.Count -eq 1) 'Exactly one authoritative reapplication.'
        $tick=[uint64]$again[0].tick
        $until=[uint64]$again[0].bindUntil
        Require ($tick -eq $first+90 -and $until -eq $tick+121) 'Reapplication extends one deadline from its own tick, without stacking durations.'
        Require (@($rows.client|Where-Object {[uint64]$_.verifiedBindUntil -eq $until -and [uint32]$_.verifiedLife -eq $life}).Count -gt 0) 'Client acknowledged the extended deadline.'
    }
    if($Plan -eq 'respawn'){
        $deaths=@($rows.server|Where-Object event -eq 'fixture-death')
        Require ($deaths.Count -eq 1 -and [int]$deaths[0].health -eq 0 -and [uint64]$deaths[0].bindUntil -eq 0) 'Injected lethal damage clears Bind immediately.'
        Require (@($samples|Where-Object {[uint32]$_.life -eq $life+1 -and [int]$_.health -gt 0 -and [uint64]$_.bindUntil -eq 0}).Count -gt 0) 'Server respawn creates a new life without Bind.'
        Require (@($rows.client|Where-Object {[uint32]$_.verifiedLife -eq $life+1 -and [int]$_.verifiedHealth -gt 0 -and [uint64]$_.verifiedBindUntil -eq 0}).Count -gt 0) 'Client acknowledged the new living state without Bind.'
    }else{
        $active=@($samples|Where-Object {[uint64]$_.tick -gt $first -and [uint64]$_.tick -lt $until})
        Require ($active.Count -eq $until-$first-1 -and @($active.tick|Select-Object -Unique).Count -eq $active.Count) 'Authoritative journal covers each affected movement tick exactly once.'
        Require (@($active|Where-Object bound -ne 'True').Count -eq 0) 'Bind remains active for the entire expected movement window.'
        Require (@($samples|Where-Object {[uint64]$_.tick -eq $until -and [uint64]$_.bindUntil -eq 0}).Count -eq 1) 'Server clears Bind exactly at its deadline.'
        Require (@($rows.client|Where-Object {[uint64]$_.tick -ge $until -and [uint64]$_.verifiedTick -ge $until -and [uint64]$_.verifiedBindUntil -eq 0}).Count -gt 0) 'Client acknowledged the expired Bind state.'
    }
    Require ((Get-VerificationSourceDigest $root) -eq $digest) 'Candidate source digest remained unchanged.'
    $summary.status='PASS'
}catch{
    $summary.error=$_.Exception.Message
    throw
}finally{
    if($summary.status -ne 'PASS'){
        $cancelFile=Join-Path $runRoot 'cancel.cs'
        [IO.File]::WriteAllText($cancelFile,'UnityEditor.SessionState.SetBool("AbilityAcceptance.BindFixture.cancel", true); return true;')
        foreach($endpoint in @($client,$root)){try{[void](Invoke-FixtureEval $endpoint $cancelFile)}catch{}}
    }
    $summary.completedUtc=[DateTime]::UtcNow.ToString('O')
    $summary|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding UTF8
    Write-Output ('Result: '+$summary.status+'; '+(Join-Path $runRoot 'result.json'))
}
