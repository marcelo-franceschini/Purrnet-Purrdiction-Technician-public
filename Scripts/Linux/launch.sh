#!/usr/bin/env bash
# Linux launcher for the PurrNet/PurrDiction lab.
# Starts the Linux dedicated server (Build/Linux/V*/release/server/CapsuleLab.x86_64)
# on UDP port 5000 (configurable via CAPSULE_PORT), waits until bound, and launches the client.
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/../.." && pwd)"
PORT="${CAPSULE_PORT:-5000}"
TIMEOUT="${TIMEOUT:-30}"

notify() {
  if command -v gdbus >/dev/null 2>&1; then
    gdbus call --session --dest org.freedesktop.Notifications --object-path /org/freedesktop/Notifications \
      --method org.freedesktop.Notifications.Notify "CapsuleLab" 0 "" "CapsuleLab" "$1" "[]" "{}" 6000 >/dev/null 2>&1 || true
  fi
  echo "$1"
}

pair="$(ls -d "$ROOT"/Build/Linux/V*/release 2>/dev/null | sort -V | tail -n 1 || true)"
if [ -z "$pair" ]; then
  pair="$(ls -d "$ROOT"/Build/Linux/V*/owner 2>/dev/null | sort -V | tail -n 1 || true)"
fi
[ -n "$pair" ] || { notify "No Linux release build found under Build/Linux."; exit 1; }

server="$pair/server/CapsuleLab.x86_64"
client="$pair/client/CapsuleLab.x86_64"
run="$ROOT/Logs/linux/run-$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$run"
exec > >(tee -a "$run/launcher.log") 2>&1

[ -x "$server" ] && [ -x "$client" ] || { notify "Executable Linux client/server binaries missing under $pair."; exit 1; }
echo "Build pair: $pair"

port_bound() {
  if command -v ss >/dev/null 2>&1; then
    ss -Hulpn "sport = :$PORT" | grep -q .
    return $?
  fi
  python3 -B -c "import socket,sys; s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.bind(('0.0.0.0',$PORT))" >/dev/null 2>&1 && return 1 || return 0
}

spid=""
if port_bound; then
  echo "UDP port $PORT already bound; launching client only"
else
  "$server" -batchmode -nographics -port "$PORT" -logFile "$run/server.log" > /dev/null 2>&1 &
  spid=$!
  for ((i = 0; i < TIMEOUT * 2; i++)); do
    if port_bound; then break; fi
    kill -0 "$spid" 2>/dev/null || { notify "The server stopped before becoming ready (see $run/server.log)."; exit 1; }
    sleep 0.5
  done
  if ! port_bound; then
    notify "Server not ready on UDP $PORT after ${TIMEOUT}s."
    kill -TERM "$spid" 2>/dev/null || true
    exit 1
  fi
  echo "Server ready (pid $spid)"
fi

w="${CAPSULE_WIDTH:-1280}"
h="${CAPSULE_HEIGHT:-720}"
echo "Client window ${w}x${h}, windowed"
"$client" -screen-fullscreen 0 -screen-width "$w" -screen-height "$h" -connect 127.0.0.1 -port "$PORT" -logFile "$run/client.log" > /dev/null 2>&1
echo "Client exited with code $?"
if [ -n "$spid" ] && kill -0 "$spid" 2>/dev/null; then
  kill -TERM "$spid"
  wait "$spid" || true
  echo "Server stopped"
fi
echo "Logs: $run"
