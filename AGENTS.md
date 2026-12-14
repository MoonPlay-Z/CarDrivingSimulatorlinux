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
  patch_bundles.py        parchea m_TargetPlatform en los bundles (13→24)
docs/INFORME_FASE1.md     auditoría técnica completa de la fase 1
game/Assets/Gameplay/     código del remake (C#): Bootstrap, coche, cámara, HUD
game/Assets/Editor/       SliceSetup: crea Boot.unity, configura player, compila
game/build_slice.sh       build batchmode del player Linux
game/run_slice.sh         ejecución con ajustes para Intel UHD 630
```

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

## Flujo de trabajo habitual (lo que un agente suele perder)

1. **Cargar los bundles**: el bundle `m_TargetPlatform` pasa de Android (13) a
   Linux (24) con `analysis/patch_bundles.py`. Sin parchear, Unity los rechaza.
   Los bundles parcheados se copian a `work/game/build/ECDS_Data/StreamingAssets/Bundles/`.

2. **Materiales y shaders**: los bundles usan shaders GLES3 que el player Linux no
   compila (todo sale magenta). La solución es la capa de reemplazo de cámara:
   - `Assets/Resources/ECDSWorldReplacement.shader` cubre *todos* los renderers
     (incluidos los static batches), con texturas PNG, color, iluminación y mezclas
     de calzada.
   - `MaterialFixer` crea materiales compatibles con ese shader y asigna los PNG
     del mapeo extraído de `m_SavedProperties.m_TexEnvs`. Solo hojas y rejas usan
     alpha-test; los materiales opacos no deben recortar el alfa de sus atlas.
     Los materiales sin textura por área se loguean.

3. **Suelo y colisiones**: los bundles no siempre traen collider.
   - `WorldColliders.Ensure()` añade `MeshCollider` a calzadas, pisos y edificios
     grandes (excluye planos de ayuda, billboards, VFX, agua).
   - `CarSetup.EnsurePhysics` garantiza `Rigidbody` + `BoxCollider` al coche.
   - Si el coche cae del mundo (`y < respawnPos.y - 20`), reaparece en el
     StartPoint (`ResetCar`).

4. **Ruedas visuales**: algunos prefabs solo traen `WheelCollider` y anclas vacías.
   - `Bootstrap` carga `P_CarWheel_D01`; `ArcadeCarController.AttachWheelVisuals()`
     crea el conjunto completo donde falta geometría y lo escala al radio físico.
   - Se conservan las mallas del preset (neumático, radios y disco); no eliminar
     submallas repetidas, pues forman partes intencionales de la llanta.
   - `WheelCollider.GetWorldPose()` sincroniza las ruedas con suspensión, dirección
     y giro.

5. **Cielo y ambient lighting**: los domos de cielo de los bundles usan GLES3.
   - `Bootstrap.SetupLighting()` crea una luz direccional, cielo procedural
     (`ECDSSky.shader`) y una luz ambiental plana.
   - `cam.SetReplacementShader(repl, null)` cubre todo lo que el batch no
     alcance (1355 renderers).

6. **Controles y autopilot**: las teclas son WASD + flechas, Space (freno), R
   (reset).
   - `-drive` enciende autopilot (acelera 7 s; se apaga con cualquier tecla).
   - `-noinput` ignora el teclado (útil para capturas estáticas).
   - `-car car_023` fuerza el coche inicial.
   - Si el coche está casi parado y no hay input, el rig se congela (no rueda
     solo cuesta abajo).

7. **Terreno y carretera**: los materiales splat (`_BrushesABC`, `_MaskText`,
   `_BlendTex`) no tienen `_MainTex`. `TextureLibrary.OverrideTexture()` los
   mapea a `TL_Terrain-Park_01_M` (parque, verde) y
   `TL_Terrain_OFFroad_01_D` / `TL_Road_Offroad_01_D` (offroad).
   No uses el emparejamiento heurístico para estos materiales.

8. **Garaje y pintura**: `CarGarage` lee `remotefile_garage.json` (46 coches).
   `CarPaint.Apply()` pinta la carrocería usando el JSON de texturas y los
   colores guardados en `PlayerPrefs` (`ecds.paintR/G/B`).
   - Índice 0 = Negro.

9. **Diagnóstico rápido**: al arrancar, `Bootstrap` imprime los conteos de renderers
   activos, static batch y shaders no Built-in. Si ves magenta, revisa los shaders que
   siguen activos; los materiales opacos no deben usar alpha-test.

## Restricciones
- **Nunca** commitear APK, bundles, texturas, `dump.cs`, DLLs stub ni JSON
  extraídos del juego: material con copyright, uso estrictamente personal.
- No añadir SDKs del original (Ads, Firebase, Purchasing, Play Games, Analytics).
- Mantener el estilo del código existente: C# con namespace `ECDS`, comentarios en español.
- Versión de Unity fija: 6000.0.71f1. Cambiarla rompe la compatibilidad con los bundles.
- No hacer commit ni push hasta autorización del usuario.

## Bloqueo actual (2026-12-14)
- Scene `LA_02_SceneCITY` carga tras parchear `m_TargetPlatform` 13→24.
- Shaders GLES3 → magenta; solucionado con `ECDSWorldReplacement.shader` + `MaterialFixer`.
- Coche estable en StartPoint con colisiones y respawn.
- 4 ruedas visuales desde el preset; pintura aplicada.
- Sin pixels magenta en captura; 60 fps en i7-9700 + UHD 630 a 1680×1018.
- **Pendiente**: 37 de 46 coches del garaje requieren placeholder prefabs (9 tienen bundle directo) - los placeholder P-car-*.prefab en StreamingAssets no son detectados por AllAssetNames() automaticamente, requiriendo integración manual o sistema de carga alternativo.
- **Pendiente**: diagnosticar materiales grandes sin textura (log "sin textura por área").
- **Pendiente**: navegación del menú (garaje/pintura/Jugar/Esc) y colisiones contra estructuras.

## Mejoras de física implementadas (ArcadeCarController.cs)
- **Transferencia de peso dinámica**: El peso se traslada entre ejes durante aceleración y frenado, afectando la rigidez de fricción de los WheelCollider.
- **Resistencia aerodinámica**: `Fdrag = 0.5 * rho * Cd * A * v²` con `rho = 1.2 kg/m³` y `Cd*A ≈ 0.7 m²`, opuesta a la dirección del velocity.
- **Curva de torque del motor**: El torque máximo se reduce progresivamente según el RPM del motor (`rpmFactor = 1 - (RPM - idle)/(maxRPM - idle)`), simulando la caída de potencia al régimen alto.
- **Freno motor**: Al soltar el acelerador a velocidad > 0.5 m/s, el motor frena suavemente. Al retroceder a baja velocidad, también frena el motor.
- **Freno de mano**: Bloquea los ejes traseros cuando se frena y se gira fuerte (|steer| > 3°), provocando derrapes controlados.
- **Antivuelco (anti-roll bar)**: Fuerza proporcional a la diferencia de compresión entre suspensiones delanteras y traseras, reduciendo el balanceo en curvas.
- **Limitador de velocidad**: A 55 m/s (198 km/h), la resistencia aerodinámica iguala la fuerza del motor, alcanzando velocidad terminal.
- **Fricción Pacejka aproximada**: `stiffness` de los WheelCollider se ajusta dinámicamente basado en la carga sobre cada rueda (efecto Hooke's Law), dando más agarre cuando el coche está cargado.
- **RPM realista**: El régimen del motor varía entre 800 RPM (al ralentí) y 6500 RPM (rojo), interpolado basándose en la velocidad del coche.