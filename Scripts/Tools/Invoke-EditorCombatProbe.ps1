param(
    [Parameter(Mandatory=$true)][string]$ProjectPath,
    [Parameter(Mandatory=$true)]
    [ValidateSet('Slash','ChargedSlash','Thrust','LungeThrust','WeaponSpin','ConeBreath','Grenade','SustainedBlizzard')]
    [string]$Definition,
    [ValidateRange(-1,2)][float]$HoldSeconds=-1
)
$ErrorActionPreference='Stop'
$sourceRoot=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$endpoint=(Resolve-Path -LiteralPath $ProjectPath).Path
. (Join-Path $sourceRoot 'Scripts/CI/Verification.Common.ps1')
$runRoot=Join-Path $sourceRoot ('TestResults/EditorCombatProbe/'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($runRoot)
$summary=[ordered]@{
    startedUtc=[DateTime]::UtcNow.ToString('O'); endpoint=$endpoint; definition=$Definition
    holdSeconds=$HoldSeconds; sourceDigest=Get-VerificationSourceDigest $sourceRoot
    runId=$null; authoritativeReceipt=$null; inputTrace=$null; status='INCOMPLETE'; result=$null; error=$null
}
$pollFile=Join-Path $runRoot 'poll.cs'
@'
return new { id=NetworkCombatProbe.RunId, busy=NetworkCombatProbe.Busy,
    scopeBusy=NetworkProbeScope.Busy, result=NetworkCombatProbe.Result, receipt=NetworkCombatProbe.ReceiptPath,
    inputTrace=NetworkCombatProbe.InputTracePath };
'@ | Set-Content -LiteralPath $pollFile -Encoding UTF8
function Invoke-ProbeEval([string]$File) {
    $raw=(& unity command --project-path $endpoint --format json script eval --file $File --timeout 15 | Out-String)
    $exitCode=$LASTEXITCODE
    $response=$raw | ConvertFrom-Json
    if($exitCode -ne 0 -or -not $response.success){throw "Editor eval failed: $raw"}
    return $response.result
}
try {
    $initial=Invoke-ProbeEval $pollFile
    if($initial.busy -or $initial.scopeBusy){throw 'Another probe is active; monitor that run rather than starting a new one.'}
    $hold=$HoldSeconds.ToString('R',[Globalization.CultureInfo]::InvariantCulture)
    $beginFile=Join-Path $runRoot 'begin.cs'
    "NetworkCombatProbe.BeginDefinition(CapsuleGame.Combat.AbilityDefinitionId.$Definition,${hold}f); return new { id=NetworkCombatProbe.RunId, receipt=NetworkCombatProbe.ReceiptPath, inputTrace=NetworkCombatProbe.InputTracePath };" |
        Set-Content -LiteralPath $beginFile -Encoding UTF8
    $started=Invoke-ProbeEval $beginFile
    $summary.runId=$started.id
    $summary.authoritativeReceipt=$started.receipt
    $summary.inputTrace=$started.inputTrace
    if(-not $summary.runId){throw 'Probe did not return a RunId.'}
    Write-Output "RunId=$($summary.runId); monitor=$runRoot; authoritative=$($summary.authoritativeReceipt)"
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 750
        $state=Invoke-ProbeEval $pollFile
        if($state.id -ne $summary.runId){throw 'Probe identity changed during monitoring.'}
        $summary.result=$state.result
        Write-Output $state.result
        if($state.result -match '^(PASS|FAIL|INCOMPLETE)' -and -not $state.busy -and -not $state.scopeBusy){break}
    } while([DateTime]::UtcNow -lt $deadline)
    if($state.busy -or $state.scopeBusy){
        $abortFile=Join-Path $runRoot 'abort.cs'
        "if(NetworkCombatProbe.RunId == `"$($summary.runId)`") NetworkCombatProbe.Abort(); return NetworkCombatProbe.Result;" |
            Set-Content -LiteralPath $abortFile -Encoding UTF8
        $summary.result=Invoke-ProbeEval $abortFile
        throw 'Monitoring deadline reached; this attempt was aborted and remains INCOMPLETE.'
    }
    if(-not(Test-Path -LiteralPath $summary.authoritativeReceipt)){throw 'Missing authoritative result receipt.'}
    $authoritative=Get-Content -LiteralPath $summary.authoritativeReceipt -Raw | ConvertFrom-Json
    if($authoritative.id -ne $summary.runId -or $authoritative.result -ne $summary.result){throw 'Authoritative receipt identity/result mismatch.'}
    if(-not(Test-Path -LiteralPath $summary.inputTrace)){throw 'Missing capture/input trace.'}
    $traceEnd=Get-Content -LiteralPath $summary.inputTrace -Tail 1 | ConvertFrom-Json
    if(-not $traceEnd.terminal -or $traceEnd.runId -ne $summary.runId -or $traceEnd.result -ne $summary.result -or $traceEnd.drops -ne 0){
        throw 'Input trace is incomplete, overflowed, or belongs to a different attempt.'
    }
    if((Get-VerificationSourceDigest $sourceRoot) -ne $summary.sourceDigest){throw 'Source changed during the probe.'}
    if($state.result -match '^PASS '){$summary.status='PASS'}
    elseif($state.result -match '^FAIL '){$summary.status='FAIL';throw "Probe failed: $($state.result)"}
    else {throw "Probe incomplete: $($state.result)"}
}
catch {
    $summary.error=$_.Exception.Message
    throw
}
finally {
    $summary.completedUtc=[DateTime]::UtcNow.ToString('O')
    $summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding UTF8
}
