#!/usr/bin/env bash
# Package Linux release client and server builds into portable .tar.gz archives
# and AppImage bundles (when appimagetool is available or downloaded in CI).
set -euo pipefail

ROOT="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/../.." && pwd)"
RELEASE="${1:-}"
OUT_DIR="${2:-$ROOT/Dist}"
APPIMAGETOOL="${APPIMAGETOOL:-$(command -v appimagetool || true)}"

if [ -z "$RELEASE" ]; then
  RELEASE="$(sed -n 's/.*public const string Release = "\([^"]*\)".*/\1/p' "$ROOT/Assets/Game/Runtime/ControllerContract.cs" | head -n 1)"
fi
[ -n "$RELEASE" ] || { echo "Unable to resolve release version." >&2; exit 1; }

BUILD_ROOT="$ROOT/Build/Linux/V$RELEASE/release"
mkdir -p "$OUT_DIR"

package_kind() {
  local kind="$1"
  local src="$BUILD_ROOT/$kind"
  local exe="$src/CapsuleLab.x86_64"
  [ -f "$exe" ] || { echo "Missing Linux $kind executable: $exe" >&2; exit 1; }
  chmod +x "$exe"

  local bundle_name="CapsuleLab-linux-x86_64-$kind-v$RELEASE"
  local stage="$OUT_DIR/.stage-$kind"
  rm -rf "$stage"
  mkdir -p "$stage/$bundle_name"
  cp -a "$src/." "$stage/$bundle_name/"

  if [ -f "$ROOT/server-config.example.json" ]; then
    cp "$ROOT/server-config.example.json" "$stage/$bundle_name/server-config.example.json"
  elif [ -f "$ROOT/Scripts/Linux/server-config.example.json" ]; then
    cp "$ROOT/Scripts/Linux/server-config.example.json" "$stage/$bundle_name/server-config.example.json"
  fi

  if [ "$kind" = "server" ]; then
    cat > "$stage/$bundle_name/start-server.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
exec "$HERE/CapsuleLab.x86_64" -batchmode -nographics -server "$@"
EOF
    chmod +x "$stage/$bundle_name/start-server.sh"
  else
    cat > "$stage/$bundle_name/start-client.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
exec "$HERE/CapsuleLab.x86_64" -screen-fullscreen 0 "$@"
EOF
    chmod +x "$stage/$bundle_name/start-client.sh"
  fi

  local tar_path="$OUT_DIR/$bundle_name.tar.gz"
  tar -C "$stage" -czf "$tar_path" "$bundle_name"
  echo "Created portable archive: $tar_path"

  if [ -n "$APPIMAGETOOL" ] && [ -x "$APPIMAGETOOL" ]; then
    local appdir="$OUT_DIR/.AppDir-$kind"
    rm -rf "$appdir"
    mkdir -p "$appdir/usr/bin"
    cp -a "$stage/$bundle_name/." "$appdir/usr/bin/"

    if [ "$kind" = "server" ]; then
      cat > "$appdir/AppRun" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/CapsuleLab.x86_64" -batchmode -nographics -server "$@"
EOF
      cat > "$appdir/capsule-lab-server.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=CapsuleLab Server
Exec=CapsuleLab.x86_64
Icon=capsule-lab
Categories=Game;
Terminal=true
EOF
    else
      cat > "$appdir/AppRun" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/CapsuleLab.x86_64" "$@"
EOF
      cat > "$appdir/capsule-lab-client.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=CapsuleLab
Exec=CapsuleLab.x86_64
Icon=capsule-lab
Categories=Game;
EOF
    fi
    chmod +x "$appdir/AppRun"
    cp "$ROOT/Scripts/Linux/capsule-lab.svg" "$appdir/capsule-lab.svg"

    local appimage_path="$OUT_DIR/$bundle_name.AppImage"
    APPIMAGE_EXTRACT_AND_RUN=1 ARCH=x86_64 "$APPIMAGETOOL" --no-appstream "$appdir" "$appimage_path"
    chmod +x "$appimage_path"
    rm -rf "$appdir"
    echo "Created AppImage: $appimage_path"
  else
    echo "NOTE: appimagetool not found; skipped .AppImage generation (portable .tar.gz created)." >&2
  fi

  rm -rf "$stage"
}

package_kind client
package_kind server
