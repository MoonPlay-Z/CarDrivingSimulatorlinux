#!/usr/bin/env bash
# Compila el vertical slice con Unity 6000.0.71f1 en batchmode.
#
# El proyecto Unity completo se genera con AssetRipper a partir de tu APK y se
# colocan encima Assets/Gameplay y Assets/Editor de este repositorio.
#   UNITY_EDITOR  ruta al binario Unity (por defecto: ../work/tools/unity/Editor/Unity)
#   UNITY_PROJECT ruta al proyecto Unity (por defecto: ./ECDS)
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
UNITY="${UNITY_EDITOR:-$ROOT/../work/tools/unity/Editor/Unity}"
PROJECT="${UNITY_PROJECT:-$ROOT/ECDS}"
LOG="$ROOT/build_unity.log"

[[ -x "$UNITY" ]] || { echo "No existe el editor: $UNITY (define UNITY_EDITOR)"; exit 1; }
[[ -d "$PROJECT/Assets" ]] || { echo "No existe el proyecto: $PROJECT (define UNITY_PROJECT)"; exit 1; }

set +e
"$UNITY" \
  -batchmode -nographics -quit \
  -projectPath "$PROJECT" \
  -executeMethod ECDS.EditorTools.SliceSetup.SetupAndBuild \
  -logFile "$LOG"
code=$?
set -e
echo "exit=$code  (log: $LOG)"
grep -aE "\[ECDS\]|error CS|Error|Exception" "$LOG" | tail -40 || true
exit $code
