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

GRAPHICS_API="${ECDS_GRAPHICS_API:-glcore}"
case "$GRAPHICS_API" in
  glcore) GRAPHICS_ARGS=(-force-glcore) ;;
  vulkan) GRAPHICS_ARGS=(-force-vulkan) ;;
  auto) GRAPHICS_ARGS=() ;;
  *)
    echo "ECDS_GRAPHICS_API debe ser glcore, vulkan o auto (recibido: $GRAPHICS_API)"
    exit 2
    ;;
esac

if command -v gamemoderun >/dev/null 2>&1; then
  exec gamemoderun "$GAME" "${GRAPHICS_ARGS[@]}" -logFile - "$@"
fi
exec "$GAME" "${GRAPHICS_ARGS[@]}" -logFile - "$@"
