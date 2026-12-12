#!/usr/bin/env bash
# Lanza el vertical slice nativo con los ajustes recomendados para i7-9700 + UHD 630.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="$ROOT/build/ECDS.x86_64"
[[ -x "$GAME" ]] || { echo "No existe $GAME (ejecuta build_slice.sh)"; exit 1; }

export mesa_glthread=true
export vblank_mode=0
export MESA_LOADER_DRIVER_OVERRIDE=iris
export __GL_SHADER_DISK_CACHE=1
export __GL_SHADER_DISK_CACHE_PATH="$ROOT/build/shadercache"
mkdir -p "$ROOT/build/shadercache"

if command -v gamemoderun >/dev/null 2>&1; then
  exec gamemoderun "$GAME" "$@"
fi
exec "$GAME" "$@"
