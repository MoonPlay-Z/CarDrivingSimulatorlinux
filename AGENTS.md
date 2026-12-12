# AGENTS.md

Guía para agentes que trabajen en este repositorio.

## Qué es este proyecto

Remake **nativo x86_64 para Linux** del juego Android *Extreme Car Driving Simulator*
(Unity 6000.0.71f1, IL2CPP). No es un port: los cuerpos de método IL2CPP no son
recuperables, así que el gameplay se reescribe. Los assets se reutilizan desde los
AssetBundles originales.

## Estructura

```
analysis/                 scripts Python (UnityPy) de extracción y análisis
  scan_assets.py          inventario por bundle y tipo de objeto
  analyze_il2cpp.py       parsea dump.cs → tipos, namespaces, métricas
  extract_assets.py       exporta texturas, sprites, audio y TextAssets
  make_systems.py         mapa de sistemas + firmas de clases clave
  scene_outline.py        jerarquía de una escena/prefab de un bundle
  scene_data_dump.py      datos de gameplay (traffic, waypoints, …) a JSON
  patch_bundles.py        intento de cambiar la plataforma destino del bundle
docs/INFORME_FASE1.md     auditoría técnica completa de la fase 1
game/Assets/Gameplay/     código del remake (C#): Bootstrap, coche, cámara, HUD
game/Assets/Editor/       SliceSetup: crea Boot.unity, configura player, compila
game/build_slice.sh       build batchmode del player Linux
game/run_slice.sh         ejecución con ajustes para Intel UHD 630
```

El proyecto Unity completo **no** está versionado: se genera con AssetRipper a partir de
tu propio APK y se colocan encima `Assets/Gameplay` y `Assets/Editor` de este repo.

## Entorno

- Unity **6000.0.71f1** en `work/tools/unity/Editor/Unity` (fuera del repo).
- Licencia Unity Personal en `~/.config/unity3d/Unity/licenses/`.
- Python con UnityPy en `work/tools/venv/bin/python` (UnityPy 1.25.4).
- dotnet 8, Il2CppDumper y AssetRipper 2.0 en `work/tools/`.

## Comandos

```bash
# compilar (batchmode; sin licencia falla)
UNITY_EDITOR=/ruta/Unity ./game/build_slice.sh

# ejecutar
./game/run_slice.sh

# análisis
python3 analysis/scan_assets.py
python3 analysis/scene_data_dump.py <bundle> <out.json>
```

## Estado y siguiente paso

Compila y arranca, pero **la escena de la ciudad no carga**: los bundles son de Android
(build target 13) y Unity los rechaza en Linux. Ver README → “Bloqueo actual”.
Prioridad: parche byte a byte de `m_TargetPlatform` en los `SerializedFile` de cada
bundle, o reconstruir bundles/escenas para Linux.

## Restricciones

- **Nunca** commitear APK, bundles, texturas, `dump.cs`, DLLs stub ni JSON extraídos del
  juego: material con copyright, uso estrictamente personal.
- No añadir SDKs del original (Ads, Firebase, Purchasing, Play Games, Analytics).
- Mantener el estilo del código existente: C# con namespace `ECDS`, comentarios en español.
- Versión de Unity fija: 6000.0.71f1. Cambiarla rompe la compatibilidad con los bundles.
