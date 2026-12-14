#!/usr/bin/env bash
# Lanza el vertical slice nativo con los ajustes recomendados para i7-9700 + UHD 630.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="${GAME:-$ROOT/build/ECDS.x86_64}"
[[ -x "$GAME" ]] || { echo "No existe $GAME (ejecuta build_slice.sh)"; exit 1; }

export mesa_glthread=true
export vblank_mode=0
export MESA_LOADER_DRIVER_OVERRIDE=iris
export __GL_SHADER_DISK_CACHE=1
BUILD_DIR="$(dirname "$GAME")"
export __GL_SHADER_DISK_CACHE_PATH="$BUILD_DIR/shadercache"
mkdir -p "$BUILD_DIR/shadercache"

if command -v gamemoderun >/dev/null 2>&1; then
  exec gamemoderun "$GAME" -logFile - "$@"
fi
exec "$GAME" -logFile - "$@"
