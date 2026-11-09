param([Parameter(Mandatory=$true)][string]$ReportRoot)
$ErrorActionPreference='Stop'
$result=Get-Content -LiteralPath (Join-Path $ReportRoot 'result.json') -Raw|ConvertFrom-Json
$meta=Get-Content -LiteralPath (Join-Path $ReportRoot 'client1.input-probe.json') -Raw|ConvertFrom-Json
if(-not $result.completed -or $meta.faults -ne 0){throw 'Completed fault-free timing fixture required'}
$requests=@(Import-Csv -LiteralPath (Join-Path $ReportRoot 'client1.requests.csv'))
$san=@(Import-Csv -LiteralPath (Join-Path $ReportRoot 'server.ingress.csv')|Where-Object trigger -eq Press)
$accepted=@(Import-Csv -LiteralPath (Join-Path $ReportRoot 'server.acceptances.csv'))
function Key($r){[string]$r.actor+'|'+$r.life+'|'+$r.sequence}
$seen=@{};foreach($r in $accepted){$key=Key $r;if($seen.ContainsKey($key)){throw 'Duplicate authoritative activation'};$seen[$key]=$r}
$trials=@($meta.trials|Select-Object -First $meta.trialCount)
if($requests.Count -ne $trials.Count){throw 'Request/probe trial count mismatch'}
$rows=@(foreach($trial in $trials){
 $key=Key $trial;$request=@($requests|Where-Object{(Key $_) -eq $key})
 if($request.Count -ne 1 -or $trial.emitted -eq 0 -or $request[0].tick -ne $trial.originalTick){throw 'Missing exact captured request identity'}
 $receipts=@($san|Where-Object{(Key $_) -eq $key})
 [pscustomobject]@{trial=$trial.id;requestedStallMs=$trial.stallMs;actualPauseMs=([double]$trial.after-$trial.before)/$meta.frequency*1000;actor=$trial.actor;life=$trial.life;sequence=$trial.sequence;originalTick=$trial.originalTick;sanitizerReceipts=$receipts.Count;accepted=$seen.ContainsKey($key);freshAvailabilityToCaptureMs=([double]$trial.emitted-$trial.after)/$meta.frequency*1000;captureToAcceptanceMs=$(if($seen.ContainsKey($key)){([double]$seen[$key].acceptedCounter-$trial.emitted)/$meta.frequency*1000}else{$null})}
})
if($accepted.Count -ne @($rows|Where-Object accepted -eq $true).Count){throw 'Unexpected acceptance not attributable to one captured probe'}
$client=Get-Content -LiteralPath (Join-Path $ReportRoot 'client1-final.json') -Raw|ConvertFrom-Json
$server=Get-Content -LiteralPath (Join-Path $ReportRoot 'server-final.json') -Raw|ConvertFrom-Json
if($server.clockRecoveredTicks -ne 0 -or $server.clockSkippedTicks -ne 0){throw 'Client-only clock recovery appeared on server'}
if(@($rows|Where-Object requestedStallMs -ge 150).Count -and $client.clockRecoveredTicks -le 0){throw 'No measured skipped-client-clock recovery'}
$rows|Export-Csv -LiteralPath (Join-Path $ReportRoot 'pipeline-trials.csv') -NoTypeInformation
[ordered]@{sourceDigest=$result.sourceDigest;configuration=$result.configuration;analysisCompleted=$true;qualification=$false;method='Final clean SDK:exact client request identities joined to server ingress/acceptance;no native SDK observer hooks';clockSkippedTicks=$client.clockSkippedTicks;clockRecoveredTicks=$client.clockRecoveredTicks;trials=$rows}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $ReportRoot 'pipeline-analysis.json') -Encoding UTF8
$rows|Select-Object trial,requestedStallMs,sanitizerReceipts,accepted,captureToAcceptanceMs|Format-Table -AutoSize
