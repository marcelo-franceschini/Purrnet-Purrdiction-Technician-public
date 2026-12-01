#!/usr/bin/env bash
# Owner practice bot for the PurrNet/PurrDiction lab (December 1, 2026), like the FishNet
# "MMORPG Bot". Start "Purrdiction MMORPG" first. Opens one ordinary client in a small window
# (960x540) with -labBot: it walks a square lap (2 s per side) through the normal input path
# and quits when the server goes away.
#
#   Scripts/Linux/bot.sh               menu entry "Purrdiction MMORPG BOT"
#
# Logs: Logs/owner/bot-<UTC time>.log (git-ignored).
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/../.." && pwd)"
PORT=5000; WAIT="${WAIT:-60}"
notify() {
  gdbus call --session --dest org.freedesktop.Notifications --object-path /org/freedesktop/Notifications \
    --method org.freedesktop.Notifications.Notify "Purrdiction" 0 "" "Purrdiction bot" "$1" "[]" "{}" 6000 >/dev/null 2>&1 || true
  echo "$1"
}
client="$(ls -d "$ROOT"/Build/Linux/V*/owner 2>/dev/null | sort -V | tail -n 1)/client/CapsuleLab.x86_64"
[ -x "$client" ] || { notify "No Linux build found under Build/Linux."; exit 1; }
for ((i = 0; i < WAIT * 2; i++)); do
  ss -Hulpn "sport = :$PORT" | grep -q . && break
  [ "$i" = 0 ] && notify "Waiting up to ${WAIT} s for the server. Start Purrdiction MMORPG first."
  sleep 0.5
done
ss -Hulpn "sport = :$PORT" | grep -q . || { notify "No server on port $PORT. Start Purrdiction MMORPG first."; exit 1; }
log="$ROOT/Logs/owner/bot-$(date -u +%Y%m%dT%H%M%SZ).log"; mkdir -p "$(dirname "$log")"
notify "Bot joining in its own window. It walks a square lap and leaves when the game closes."
mode=("$client" -screen-fullscreen 0 -screen-width 960 -screen-height 540)
"${mode[@]}" -labBot -logFile "$log" > /dev/null 2>&1
echo "bot exit $? (log $log)"
