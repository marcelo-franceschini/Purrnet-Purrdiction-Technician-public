#!/usr/bin/env bash
set -euo pipefail
if [ "$#" -lt 1 ]; then
  echo "Usage: $0 <script.ps1> [args...]" >&2
  exit 2
fi
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRIPT="$1"
shift
if [[ "$SCRIPT" != /* ]]; then
  SCRIPT="$ROOT/$SCRIPT"
fi
if ! command -v pwsh >/dev/null 2>&1; then
  echo "PowerShell Core (pwsh) 7+ is not installed on this machine." >&2
  echo "Install pwsh (https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-linux) to run: $SCRIPT" >&2
  exit 127
fi
exec pwsh -NoProfile -File "$SCRIPT" "$@"
