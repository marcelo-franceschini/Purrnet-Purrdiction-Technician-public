# Dot-sourced by Invoke-BlizzardScenario.ps1 after complete, identity-checked journals.
# Uses that runner's $server/$inputs/$data/$summary and Require/Require-Behavior helpers.
$channel=@($server|Where-Object {$_.definition -eq 'ConeBreath' -and $_.phase -eq 'Channel'})
Require ($channel.Count -gt 30) 'Authoritative ConeBreath channel was observed long enough for multiple pulses.'
$baseline=[uint32]$inputs[0].baselineCasts
$activation=$baseline+1
Require-Behavior (@($channel|Where-Object {[uint32]$_.activations -ne $activation}).Count -eq 0) 'The single Press caused exactly one ConeBreath activation.'
$lastChannelTick=[uint64]($channel|Measure-Object tick -Maximum).Maximum
$release=@($server|Where-Object {[uint64]$_.tick -eq $lastChannelTick+1})
Require ($release.Count -eq 1 -and $release[0].hasInputSample -and !$release[0].channelHeld) 'Server received an explicit released channel sample at the channel exit.'
Require (@($inputs|Where-Object {!$_.held -and [uint64]$_.releaseTick -gt 0}).Count -gt 0) 'Input driver recorded its planned Release.'

function Cone-ShotKey($Shot){
    return "$($Shot.id)|$($Shot.source.id)|$($Shot.source.life)|$($Shot.activation)|$($Shot.pulse)|$($Shot.emission)"
}
function Cone-Angle($A,$B){
    $dot=[double]$A.x*[double]$B.x+[double]$A.y*[double]$B.y+[double]$A.z*[double]$B.z
    $aa=[double]$A.x*[double]$A.x+[double]$A.y*[double]$A.y+[double]$A.z*[double]$A.z
    $bb=[double]$B.x*[double]$B.x+[double]$B.y*[double]$B.y+[double]$B.z*[double]$B.z
    Require-Behavior ($aa -gt .9 -and $bb -gt .9) 'Emission direction vectors have nonzero normalized magnitude.'
    return [Math]::Acos([Math]::Max(-1,[Math]::Min(1,$dot/[Math]::Sqrt($aa*$bb))))*180/[Math]::PI
}
$tracks=@{}
foreach($sample in $server){
    foreach($shot in @($sample.shots|Where-Object {$_.initialized -and $_.definition -eq 'ConeBreath' -and [uint32]$_.activation -eq $activation})){
        $key=Cone-ShotKey $shot
        if(!$tracks.ContainsKey($key)){$tracks[$key]=[Collections.Generic.List[object]]::new()}
        $tracks[$key].Add([pscustomobject]@{tick=[uint64]$sample.tick;shot=$shot})
    }
}
Require ($tracks.Count -ge 6) 'At least two full sets of orb identities were observed.'
$births=@(foreach($entry in $tracks.GetEnumerator()){
    [pscustomobject]@{key=$entry.Key;tick=$entry.Value[0].tick;shot=$entry.Value[0].shot;pulse=$entry.Value[0].shot.pulse}
})
$pulses=@($births|Group-Object pulse|Sort-Object {[uint32]$_.Name})
Require ($pulses.Count -ge 2) 'Multiple separate pulse identities were recorded.'
$previousPulseTick=$null
foreach($pulse in $pulses){
    $orbs=@($pulse.Group|Sort-Object {[int]$_.shot.emission})
    Require-Behavior ($orbs.Count -eq 3 -and (@($orbs|ForEach-Object{$_.shot.emission}) -join ',') -eq '0,1,2') 'Each pulse created exactly three distinct emissions.'
    Require-Behavior (@($orbs.tick|Select-Object -Unique).Count -eq 1) 'The three emissions share a birth tick.'
    $tick=[uint64]$orbs[0].tick
    if($null -eq $previousPulseTick){
        Require-Behavior ($tick -eq [uint64]$channel[0].startTick+18) 'First emission pulse occurs eighteen ticks after channel start.'
    }else{
        Require-Behavior ($tick-$previousPulseTick -eq 18) 'Successive pulses are eighteen ticks apart.'
    }
    $previousPulseTick=$tick
    $spread=Cone-Angle $orbs[0].shot.direction $orbs[2].shot.direction
    $left=Cone-Angle $orbs[0].shot.direction $orbs[1].shot.direction
    $right=Cone-Angle $orbs[1].shot.direction $orbs[2].shot.direction
    Require-Behavior ([Math]::Abs($spread-70) -le .01 -and [Math]::Abs($left-35) -le .01 -and [Math]::Abs($right-35) -le .01) 'Orb directions span 70 degrees symmetrically around the center emission.'
}
Require-Behavior (@($births|Where-Object {[uint64]$_.tick -ge $lastChannelTick+1}).Count -eq 0) 'Release prevents all new orb emissions.'
$survivors=0
foreach($entry in $tracks.GetEnumerator()){
    $observations=@($entry.Value|Sort-Object tick)
    $firstTick=[uint64]$observations[0].tick
    Require ([int]$observations[0].shot.left -eq 24) 'Orb birth was captured with its complete 24-tick lifetime.'
    Require-Behavior ($observations.Count -eq 24) 'Clear-flight orb has exactly 24 observed simulation states.'
    for($i=0;$i -lt $observations.Count;$i++){
        $observation=$observations[$i]
        Require ([uint64]$observation.tick -eq $firstTick+$i) 'Orb lifetime journal contains consecutive authoritative ticks.'
        Require-Behavior ([int]$observation.shot.left -eq 24-$i) 'Orb lifetime decreases exactly once per simulation tick.'
        Require-Behavior ([double]$observation.shot.travelled -ge 0 -and [double]$observation.shot.travelled -le 6.0001) 'Orb travel stays within six units.'
    }
    $endTick=$firstTick+24
    $endSample=@($server|Where-Object {[uint64]$_.tick -eq $endTick})
    Require ($endSample.Count -eq 1) 'Authoritative observation continues through orb expiry.'
    $key=$entry.Key
    Require-Behavior (@($endSample[0].shots|Where-Object {$_.initialized -and (Cone-ShotKey $_) -eq $key}).Count -eq 0) 'Orb is no longer initialized/active at its lifetime deadline.'
    if($firstTick -le $lastChannelTick -and @($observations|Where-Object {[uint64]$_.tick -gt $lastChannelTick}).Count -gt 0){$survivors++}
}
Require-Behavior ($survivors -gt 0) 'Already emitted orbs survive Release until their own expiry.'
Require (@($data.client|Where-Object {[uint32]$_.verifiedActivations -eq $activation}).Count -gt 0) 'Client acknowledged the ConeBreath activation.'
Require (@($data.client|Where-Object {@($_.shots|Where-Object {$_.initialized -and $_.definition -eq 'ConeBreath'}).Count -gt 0}).Count -gt 0) 'Client also observed emitted orbs.'
$summary.orbCount=$tracks.Count
$summary.pulseCount=$pulses.Count
$summary.orbsSurvivingRelease=$survivors
