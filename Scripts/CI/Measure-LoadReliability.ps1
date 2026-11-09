param([Parameter(Mandatory=$true)][string]$ReportRoot,[switch]$AllowUnaccepted)
$ErrorActionPreference='Stop'
$requests=@{};$accepted=@{};$activations=@{};$latencies=[Collections.Generic.List[double]]::new();$joined=[Collections.Generic.List[object]]::new();$problems=[Collections.Generic.List[string]]::new()
$server=Get-Content -LiteralPath (Join-Path $ReportRoot 'server-final.json') -Raw|ConvertFrom-Json
$frequency=[double]$server.clockFrequency;if($frequency -le 0){throw 'Missing validated monotonic clock frequency'}
$ingress=@{}
foreach($entry in Import-Csv -LiteralPath (Join-Path $ReportRoot 'server.ingress.csv')){$key=$entry.actor+'|'+$entry.life+'|'+$entry.sequence;if($ingress.ContainsKey($key)){throw 'Duplicate unique server ingress identity'};$ingress[$key]=$entry}
if($server.ingress.commandOverflow -gt 0 -or $server.ingress.conflictingCommands -gt 0){$problems.Add('Server ingress journal overflow or conflicting command identity')}
foreach($file in Get-ChildItem -LiteralPath $ReportRoot -Filter '*.requests.csv' -File -Recurse){foreach($request in Import-Csv -LiteralPath $file.FullName){
    if(-not $request.actor -or -not $request.emittedCounter){throw 'Request journal schema mismatch'}
    $key=$request.actor+'|'+$request.life+'|'+$request.sequence
    if($requests.ContainsKey($key)){$problems.Add('Duplicate emitted identity '+$key);continue}
    $requests[$key]=[pscustomobject]@{data=$request;role=$file.BaseName.Replace('.requests','');source=$file.FullName.Substring($ReportRoot.Length).TrimStart('\')}
}}
foreach($entry in Import-Csv -LiteralPath (Join-Path $ReportRoot 'server.acceptances.csv')){
    $key=$entry.actor+'|'+$entry.life+'|'+$entry.sequence;$activationKey=$entry.actor+'|'+$entry.life+'|'+$entry.activation
    if($accepted.ContainsKey($key)){$problems.Add('Duplicate authoritative command acceptance '+$key);continue}
    if($activations.ContainsKey($activationKey)){$problems.Add('Duplicate authoritative activation '+$activationKey);continue}
    $accepted[$key]=$true;$activations[$activationKey]=$true
    if(-not $requests.ContainsKey($key)){$problems.Add('Authoritative acceptance without an emitted request '+$key);continue}
    $request=$requests[$key];$r=$request.data
    if(-not $ingress.ContainsKey($key) -or $ingress[$key].trigger -ne 'Press' -or $ingress[$key].ability -ne $r.ability -or $ingress[$key].requestTick -ne $r.tick){$problems.Add('Accepted action lacks matching raw owned-input sanitizer receipt '+$key)}
    if($entry.ability -ne $r.ability -or $entry.modifier -ne $r.modifier -or $entry.requestTick -ne $r.tick){$problems.Add('Frozen request payload mismatch '+$key)}
    $age=[long]$entry.serverTick-[long]$entry.requestTick
    if($age -lt 0 -or $age -gt 6){$problems.Add('Authoritative acceptance outside original request lifetime '+$key)}
    $delay=([long]$entry.acceptedCounter-[long]$r.emittedCounter)*1000.0/$frequency
    if($delay -lt 0){$problems.Add('Negative delay: clock/correlation mismatch '+$key)}else{$latencies.Add($delay)}
    $joined.Add([pscustomobject]@{role=$request.role;actor=$entry.actor;life=$entry.life;sequence=$entry.sequence;ability=$entry.ability;modifier=$entry.modifier;requestTick=$entry.requestTick;acceptedTick=$entry.serverTick;schedulingTicks=$age;localEmissionToServerAcceptanceMs=$delay;requestSource=$request.source})
}
if($requests.Count -eq 0 -or $accepted.Count -eq 0){$problems.Add('Missing request/acceptance evidence')}
$rate=if($requests.Count){$accepted.Count/[double]$requests.Count}else{0}
if(-not $AllowUnaccepted -and $rate -lt .99){$problems.Add('Unique legal action acceptance below99%')}
function Percentile($values,[double]$fraction){$v=@($values|Sort-Object);if(-not $v.Count){return $null};return $v[[math]::Max(0,[math]::Ceiling($v.Count*$fraction)-1)]}
$unaccepted=@($requests.GetEnumerator()|Where-Object{-not $accepted.ContainsKey($_.Key)}|ForEach-Object{$item=$_.Value.data;$receipt=$ingress[$_.Key];[pscustomobject]@{actor=$item.actor;life=$item.life;sequence=$item.sequence;tick=$item.tick;ability=$item.ability;modifier=$item.modifier;emittedCounter=$item.emittedCounter;observedAtServerSanitizer=($null -ne $receipt);observedTrigger=$receipt.trigger;observedTick=$receipt.simulationTick;observedOriginalTick=$receipt.requestTick}})
$result=[ordered]@{passed=($problems.Count -eq 0);attemptedUnique=$requests.Count;acceptedUnique=$accepted.Count;unacceptedUnique=($requests.Count-$accepted.Count);unacceptedObservedAtSanitizer=@($unaccepted|Where-Object observedAtServerSanitizer).Count;unacceptedNotObservedAtSanitizer=@($unaccepted|Where-Object{-not $_.observedAtServerSanitizer}).Count;serverRejectionsByReason=$server.ingress.rejectionsByReason;acceptanceRate=$rate;localEmissionToServerAcceptanceMs=[ordered]@{p50=Percentile $latencies .5;p95=Percentile $latencies .95;p99=Percentile $latencies .99;maximum=($latencies|Measure-Object -Maximum).Maximum;minimum=($latencies|Measure-Object -Minimum).Minimum};counterFrequency=$frequency;scope='Same-host monotonic counters validated against parent-process bounds during collection; generator emission to server acceptance, including scheduling. Raw sanitizer receipts distinguish owned inputs observed there from requests not observed there;absence is not proof of network packet loss. This is not hardware-input latency, client-visible acknowledgment delay, arbitrary-WAN one-way delay or a packet delivery ratio.';problems=@($problems)}
$joined|Export-Csv -LiteralPath (Join-Path $ReportRoot 'action-latency.csv') -NoTypeInformation -Encoding UTF8
$unaccepted|Export-Csv -LiteralPath (Join-Path $ReportRoot 'unaccepted-requests.csv') -NoTypeInformation -Encoding UTF8
$result|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $ReportRoot 'action-reliability.json') -Encoding UTF8
if($problems.Count){throw ($problems -join '; ')}
"PASS exact request/acceptance identities: $($accepted.Count)/$($requests.Count)"
