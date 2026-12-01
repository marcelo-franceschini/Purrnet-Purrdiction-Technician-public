#!/usr/bin/env bash
# Owner launcher for the PurrNet/PurrDiction lab on Linux (December 1, 2026).
# Starts the ordinary Linux dedicated server, waits until it listens on UDP 5000, then opens
# the client. Closing the client stops the server. A second launch while the server runs
# joins it (a two-window test). The ordinary builds use the lab's fixed port 5000 (loopback only).
#
#   Scripts/Linux/launch.sh            menu entry "Purrdiction MMORPG"
#
# Builds: Build/Linux/V<release>/owner/{client,server}/CapsuleLab.x86_64 (built by
#   Unity -executeMethod ControllerBuild.BuildLinuxOwnerBatch).
# Logs: Logs/owner/run-<UTC time>/{launcher,server,client}.log (git-ignored).
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/../.." && pwd)"
PORT=5000; TIMEOUT="${TIMEOUT:-30}"
notify() {
  gdbus call --session --dest org.freedesktop.Notifications --object-path /org/freedesktop/Notifications \
    --method org.freedesktop.Notifications.Notify "Purrdiction" 0 "" "Purrdiction MMORPG" "$1" "[]" "{}" 6000 >/dev/null 2>&1 || true
  echo "$1"
}
pair="$(ls -d "$ROOT"/Build/Linux/V*/owner 2>/dev/null | sort -V | tail -n 1)"
server="$pair/server/CapsuleLab.x86_64"; client="$pair/client/CapsuleLab.x86_64"
run="$ROOT/Logs/owner/run-$(date -u +%Y%m%dT%H%M%SZ)"; mkdir -p "$run"
exec > >(tee -a "$run/launcher.log") 2>&1
[ -x "$server" ] && [ -x "$client" ] || { notify "No Linux build found under Build/Linux."; exit 1; }
echo "Build pair: $pair"
spid=""
if ss -Hulpn "sport = :$PORT" | grep -q .; then
  if ss -Hulpn "sport = :$PORT" | grep -q 'CapsuleLab'; then echo "Joining the running server (second window)"
  else notify "UDP port $PORT is in use by another program."; ss -Hulpn "sport = :$PORT"; exit 1; fi
else
  "$server" -batchmode -nographics -logFile "$run/server.log" > /dev/null 2>&1 &
  spid=$!
  for ((i = 0; i < TIMEOUT * 2; i++)); do
    ss -Hulpn "sport = :$PORT" | grep -q . && break
    kill -0 "$spid" 2>/dev/null || { notify "The server stopped before it was ready (see $run/server.log)."; exit 1; }
    sleep 0.5
  done
  ss -Hulpn "sport = :$PORT" | grep -q . || { notify "Server not ready after ${TIMEOUT} s."; kill "$spid"; exit 1; }
  echo "Server ready (pid $spid)"
fi
# Window like the FishNet MMORPG (owner request, December 1, 2026): never fullscreen, and the size
# the FishNet game last saved (its default is 1280x720 when it has none).
fish="$HOME/.config/unity3d/MMORPG/MMORPG/prefs"
pref() { sed -n "s/.*name=\"Screenmanager $1\" type=\"int\">\([0-9]*\)<.*/\1/p" "$fish" 2>/dev/null; }
w="$(pref 'Resolution Width')"; h="$(pref 'Resolution Height')"
w="${w:-1280}"; h="${h:-720}"
echo "Client window ${w}x${h}, windowed"
"$client" -screen-fullscreen 0 -screen-width "$w" -screen-height "$h" -logFile "$run/client.log" > /dev/null 2>&1
echo "Client exited with code $?"
if [ -n "$spid" ] && kill -0 "$spid" 2>/dev/null; then kill -TERM "$spid"; wait "$spid"; echo "Server stopped (code $?)"; fi
echo "Logs: $run"
