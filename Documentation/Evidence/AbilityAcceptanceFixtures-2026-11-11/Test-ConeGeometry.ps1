# Offline numeric regression controls. Does not start or control Unity.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$id=[guid]::NewGuid().ToString('N')
$dir=Join-Path $root ('TestResults/AnalysisControls/'+$id)
[void][IO.Directory]::CreateDirectory($dir)
$report=[ordered]@{kind='offline-analyser-controls';status='INCOMPLETE';checks=@();error=$null;
    analyzerSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1') -Algorithm SHA256).Hash.ToLowerInvariant()}
function Require-Behavior([bool]$Condition,[string]$Message){if(!$Condition){throw $Message}}
function Require([bool]$Condition,[string]$Message){if(!$Condition){throw $Message}}
function Assert-Angle($A,$B,[double]$Expected,[string]$Name){
    [double]$actual=Cone-Angle $A $B
    if([double]::IsNaN($actual) -or [Math]::Abs($actual-$Expected) -gt 0.00000001){throw "$Name expected $Expected degrees, got $actual"}
    $report.checks+=$Name
}
try{
    . (Join-Path $PSScriptRoot 'Analyze-ConeSamples.ps1') -FunctionsOnly
    $x=[pscustomobject]@{x=1.0;y=0.0;z=0.0}
    Assert-Angle $x $x 0 'Parallel vectors'
    Assert-Angle $x ([pscustomobject]@{x=0.5;y=([Math]::Sqrt(3)/2);z=0.0}) 60 'Fractional positive cosine stays fractional'
    Assert-Angle $x ([pscustomobject]@{x=-0.5;y=([Math]::Sqrt(3)/2);z=0.0}) 120 'Fractional negative cosine stays fractional'
    Assert-Angle $x ([pscustomobject]@{x=0.0;y=1.0;z=0.0}) 90 'Perpendicular vectors'
    Assert-Angle $x ([pscustomobject]@{x=-1.0;y=0.0;z=0.0}) 180 'Opposite vectors'
    Assert-Angle ([pscustomobject]@{x=2.0;y=0.0;z=0.0}) ([pscustomobject]@{x=1.0;y=[Math]::Sqrt(3);z=0.0}) 60 'Vector scale does not change angle'
    $rejected=$false
    try{[void](Cone-Angle $x ([pscustomobject]@{x=0.0;y=0.0;z=0.0}))}catch{$rejected=$true}
    if(!$rejected){throw 'Zero direction must be rejected.'}
    $report.checks+='Zero direction rejected'
    $shot=[pscustomobject]@{id=210;source=[pscustomobject]@{id=11;life=1};activation=146;pulse=117;emission=0}
    if((Cone-ShotKey $shot) -ne '210|11|1|146|117|0'){throw 'Numeric orb identity changed.'}
    $report.checks+='Numeric orb identity'
    $shot.id=[pscustomobject]@{instanceId=[pscustomobject]@{value=210}}
    if((Cone-ShotKey $shot) -ne '210|11|1|146|117|0'){throw 'Legacy SDK orb identity changed.'}
    $report.checks+='Legacy SDK identity retains its exact numeric value'
    $report.status='PASS'
}catch{$report.error=$_.Exception.Message;throw}
finally{
    $report.utc=[DateTime]::UtcNow.ToString('O')
    $report|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $dir 'result.json') -Encoding UTF8
    Write-Output ('Controls: '+$report.status+'; '+$report.checks.Count+'; '+(Join-Path $dir 'result.json'))
}
