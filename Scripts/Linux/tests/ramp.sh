#!/usr/bin/env bash
# C5 capacity ramp (side task, December 1, 2026): REAL real clients + server bots up to each total.
#   Scripts/Linux/tests/ramp.sh <real clients> "<totals>" [extra load.py args]
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "$0")")/../../.." && pwd)"
real="$1"; totals="$2"; shift 2
export PYTHONDONTWRITEBYTECODE=1
out="$ROOT/Logs/sidetask/ramp-$(date -u +%H%M%S)"; mkdir -p "$out"
for total in $totals; do
  bots=$((total - real))
  echo "== total $total (real $real, bots $bots) $(date -u +%T)"
  timeout 1200 python3 -I "$ROOT/Scripts/Linux/tests/load.py" --variant capacity --clients "$real" --server-bots "$bots" \
    --seconds 120 --sync-probe "$@" > "$out/total-$total.json" 2>&1
  d="$(python3 -c "import json;print(json.load(open('$out/total-$total.json'))['artifacts'])" 2>/dev/null)"
  [ -n "$d" ] && python3 -I "$ROOT/Scripts/Linux/tests/sync_delay.py" "$d" client1 > "$out/total-$total.sync.json" 2>&1
  python3 - "$out/total-$total.json" <<'PY'
import json,sys
r=json.load(open(sys.argv[1]));m=r.get('metrics') or {};rel=r.get('reliability') or {};f=m.get('serverForward') or {}
print(r['status'],r['failure'] or '',r['budgetFailures'],'| acc',rel.get('acceptedUnique'),'/',rel.get('attemptedUnique'),
 '| hz %.2f p01 %.2f'%(m.get('serverTickRateMean') or 0,m.get('serverTickRateP01') or 0),'| fwd p99 %.2f max %.1f'%(f.get('p99') or 0,f.get('max') or 0),
 '| cpu %.0f%% srv %.0f%%core'%(m.get('machineCpuPercentMean') or 0,m.get('serverCpuCorePercentMean') or 0),
 '| sent %.0f KB/s, per client recv %.1f KB/s'%((m.get('serverPayloadSentBytesPerSecond') or 0)/1024,(m.get('clientPayloadReceivedBytesPerSecondMean') or 0)/1024),
 '| free %.0f MiB'%(m.get('minimumFreeMiB') or 0))
PY
  grep -q "memory pressure" "$out/total-$total.json" && { echo "stop: memory pressure"; break; }
done
echo "ramp done: $out"
