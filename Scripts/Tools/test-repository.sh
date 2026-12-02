#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
if command -v pwsh >/dev/null 2>&1; then
  exec pwsh -NoProfile -File "$ROOT/Scripts/Tools/Test-Repository.ps1" -ProjectPath "$ROOT" "$@"
fi
exec python3 -B "$ROOT/Scripts/Tools/verify_repo.py" --project-path "$ROOT" "$@"
