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
game/Assets/Gameplay/     código del remake (C#): Bootstrap, coche, cámara, HUD, menú
  game/Assets/Gameplay/BlobShadow.cs, VisualUpgrade.cs, PostProcessingSetup.cs
  game/Assets/Gameplay/Audio/      F0 audio procedural (Synth, AudioDirector, motor, derrape, impacto, ambiente)
  game/Assets/Gameplay/Meta/       F1 meta-progresión (ProgressStore en PlayerPrefs, ScoreSystem, misiones)
  game/Assets/Gameplay/PauseMenu.cs, SpectacleController.cs, PerfDirector.cs, WorldEvents.cs
game/Assets/Gameplay/Combat/  sistema de combate procedural (armas, magia, escudos, muros, enemigos, HitStop, CombatPopups)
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

# ejecutar pruebas automáticas de combate
GAME="$PWD/work/game/build/ECDS.x86_64" ./game/run_slice.sh -autoplay -magictest
# flags: -combattest -magictest -projectiletest -fxtest
#        -audiotest -juicetest -scoretest -spectacletest -worldtest
# captura y cierre automático: -capture /tmp/shot.png -capturedelay 10
# mostrar modos F3 en captura: -autoplay -cineshow|-slowshow|-photoshow [-autocapture]
# gráficos fijados: -lowgraphics (Rendimiento) / -highgraphics (Ultra)
# borrar meta-progreso de PlayerPrefs: -resetprogress; silenciar: -noaudio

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
   - `WorldColliders.Ensure()` añade `MeshCollider` a calzadas/pisos legibles y
     cajas a edificios y muros (excluye planos de ayuda, billboards, VFX, agua).
     **Importante**: en static batching `meshFilter.sharedMesh.bounds` es la malla
     combinada de toda la escena (cientos de metros). Para las cajas hay que usar
     `renderer.localBounds` / `renderer.bounds`; si no, se crean colliders gigantes
     que bloquean proyectiles y coches.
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

6. **Controles y autopilot**: las teclas son WASD + flechas, Space (freno),
   Shift (mano), C (cámara), Backspace (reset) y P (autopilot).
   - Combate: clic izq/J disparar, clic der apuntar, R recargar, Tab/rueda
     cambiar arma, 1-5 + Q escudo, F hechizo (Z/X cambia), G muro (H variante),
     Esc pausa.
   - Espectáculo (F3): V cámara cine (4 planos), T slow-mo, B modo foto
     (pausa; ratón orbita, rueda zoom, H muestra/oculta HUD, Enter guarda PNG en
     `Application.persistentDataPath/ecds_foto_*.png`, B/Esc sale). Esc en
     partida abre `PauseMenu` (Continuar / Reanudar coche / Menú).
   - `-drive`/`-autoplay` encienden autopilot (acelera 7 s; se apaga con
     cualquier tecla).
   - `-noinput` ignora el teclado (útil para capturas estáticas).
   - `-car car_023` fuerza el coche inicial.
   - `-armory` abre directamente la Armería; `-cammode 0..3` elige la vista
     inicial (Persecución, Capó, Parachoques, Volante); `-capture <ruta>` con
     `-capturedelay <s>` guarda captura y cierra el player.
   - `FollowCamera` calcula sus offsets con las cotas de la carrocería (excluye
     VFX y `ProcMesh.VisualLayer`). Capó, parachoques y volante van rígidos al
     coche (sin suavizado en espacio de mundo) para no retrasarse a velocidad.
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
   siguen activos; los materiales opacos no deben usar alpha-test. Los renderers
   `watersplash`/`waterwake` del coche quedan desactivados en `MaterialFixer`.

10. **Combate y Armería**: todo el combate está en `Assets/Gameplay/Combat/` y se
    orquesta desde `CombatRig.Attach()` (llamado en `Bootstrap.SpawnPlayer`). Los
    catálogos están en C# (`WeaponCatalog`, `MagicCatalog`), el loadout por coche
    en `PlayerPrefs` vía `LoadoutStore` y se edita en la pantalla Armería de
    `MainMenuUI`. Los proyectiles usan barrido continuo y pool; solo se interceptan
    proyectiles de equipos distintos (jugador vs. enemigo). `ProjectileManager.Update`
    itera sobre un snapshot porque las explosiones en cadena modifican la lista de
    activos. `VfxSystem`, `ExplosionSystem` y `ProjectileManager` son singletons con
    `DontDestroyOnLoad`; `Bootstrap.BackToMenu` limpia pools y estado. Las pruebas
    automáticas son `-combattest`, `-magictest`, `-projectiletest`, `-fxtest`
    (siempre junto a `-autoplay` para entrar al juego; corren en bucle hasta que
    se cierra el proceso con timeout y se revisan por excepciones y logs de estado).
    - **Apuntado**: en juego manual (`!car.lockInput`, `testKind == None`),
      `CombatRig.UpdateAim(useMouse=true)` lanza un rayo desde la cámara con
      `Input.mousePosition`; `MouseAimActive` hace visible el cursor y `SliceHud`
      dibuja la mirilla en él. Clic derecho (`adsActive`) activa `FollowCamera.aimZoom`
      (FOV ~44°, cámara más cerca, menos dispersión y asistencia de 18 px).
      Las pruebas automáticas usan apuntado determinista al centro.
    - **Hechizos dirigidos**: `SpellCaster.GroundPoint()` centra Ola de Escarcha
      (26 m) y Singularidad (48 m) en el cursor/suelo; Tormenta Encadenada prioriza
      `rig.AimedEnemy`; meteoros y orbe gravitatorio reciben `targetPoint`.
    - **Sinergias**: en `Damageable.TakeDamage`, Fuego sobre objetivo con `chill`
      multiplica ×1.35 y vaporiza; Rayo sobre objetivo con `burn` multiplica ×1.25 y
      salta al enemigo cercano (profundidad limitada con `s_synergyDepth`).
    - **Visuales de campos de fuerza**: `ECDSWorldReplacement.shader` tiene
      `_ForceField`, `_FFColor`, `_FFHexScale`, `_FFStrength`, `_HitPos`,
      `_HitStrength` y `_Dissolve`; `CombatMaterials.CreateForceFieldMaterial()`
      los configura. `ShieldSystem` y `EarthAbility`/`WallHealth` animan aparición,
      impacto, parpadeo y disolución con esos materiales (renderQueue 3100/3050).
      Cuidado: los materiales transparentes deben mantener `_Cull=0`, `_ZWrite=0`.
    - **HUD**: `SliceHud` usa `CombatStats.LastPlayerHitTime/LastPlayerKillTime` para
      hitmarker y aviso de baja, barra de vida del objetivo con estados, y muestra
      recarga/carga/ADS, vida, maná, escudo, hechizo, muro y la tira de 6 hechizos.

11. **Fases de entretenimiento (F0–F5)**: todo procedural en C#, sin assets versionados.
    - **F0 Audio** (`Audio/`): síntesis a 22.050 Hz mono con `Synth`/`AudioDirector`,
      categorías Master/Engine/Sfx/Ambience/Ui (volúmenes en `ecds.audio.*`), pool de
      16 `AudioSource` y `-noaudio`. `AudioDirector.Ensure()` se crea en `Bootstrap`;
      motor (`EngineAudio`), derrape, impactos y ambiente se alimentan del gameplay.
      `-audiotest` y `-audiotest -audiowav <ruta.wav>` (analizable con
      `ffmpeg -i <wav> -filter_complex ebur128=peak=true -f null -`).
    - **F2 Juice y pausa** (`Combat/HitStop.cs`, `Combat/CombatPopups.cs`,
      `PauseMenu.cs`): hit-stop global con `Time.unscaledTime` y guarda de intervalo
      (`HitStop.Request`, ignorado en pruebas automáticas); números flotantes con
      anillo fijo (`CombatPopups`/`ScoreLabel`); trauma² y FOV kick en `FollowCamera`;
      `PauseMenu` congela `Time.timeScale=0` + `AudioListener.pause` y se desactiva en
      pruebas automáticas. `-juicetest` valida el hit-stop y los popups.
    - **F1 Meta** (`Meta/ProgressStore.cs`, `Meta/ScoreSystem.cs`): récord y totales en
      `ecds.progress.*`; combo con multiplicador x1..x8 (ventana 3,2 s) y 3 misiones
      persistentes (`MissionKind`) que suben de nivel al completarse. Hooks en
      `Damageable`, `ProjectileManager`, `SpellCaster`, `ShieldSystem` y `EarthAbility`.
      El panel superior derecho de `SliceHud` muestra puntos, récord, combo y misiones.
      `-scoretest` prueba puntos/combo/misiones y restaura el snapshot; `-resetprogress`
      borra el progreso.
    - **F3 Espectáculo** (`SpectacleController.cs`): cámara cine (`V`), slow-mo (`T`,
      `timeScale=0.35`) y modo foto (`B`). Desactiva `FollowCamera` mientras controla la
      cámara y restaura cámara, `Time.timeScale` y `AudioListener.pause` al salir.
      `PauseMenu` ignora Esc si el modo foto está activo (`PhotoClosedFrame`).
      `-spectacletest` valida estados y pausa; `-cineshow|-slowshow|-photoshow` con
      `-autocapture` generan capturas de los modos.
    - **F5 Rendimiento** (`PerfDirector.cs`): presets Rendimiento/Equilibrado/Alta/Ultra
      (sombras, cascadas, distancia, AA, LOD, reflejos, texturas), límite de FPS
      (30/60/120/144/sin límite) y escala adaptativa si los FPS bajan de 42 durante
      1,6 s (la recupera tras 5 s por encima de 57). Persiste en `ecds.perf.*`;
      `Bootstrap` arranca con `-lowgraphics`/`-highgraphics` y `MainMenuUI` expone los
      ajustes. No interfiere con capturas ni pruebas automáticas.
    - **F4 Mundo** (`WorldEvents.cs`): ruta dinámica de checkpoints energéticos sobre la
      calzada (raycast delante del coche, anillo/pilares procedurales, bonus creciente
      por cadena de checkpoints persistente en `ProgressStore`), más maniobras
      detectadas por `ArcadeCarController.IsGrounded()`/`SlipAmount`: tiempo en el aire,
      vuelta de campana, derrape sostenido y velocidad máxima. Los stunts y checkpoints
      alimentan `ScoreSystem` y `CombatPopups`; `SliceHud` muestra la fila RUTA debajo
      del panel de misiones. `-worldtest` valida checkpoint real, siguiente checkpoint,
      bonus y maniobra, y restaura el snapshot.

## Battle Royale (B0–B5)

Modo **vehicular**: los NPC son vehículos (`TrafficCar`) que hacen lo mismo que el
jugador (conducir, disparar, usar magia/escudos/muros, recibir daño, morir).

- `game/Assets/Gameplay/BattleRoyale/`: `BattleRoyaleConfig` (bots por defecto 12,
  perfiles Agresivo/Táctico/Superviviente/Kamikaze, 4 fases de cierre), `BattleRoyaleDirector`
  (singleton: `SuppressRespawn`, `NotifyBotDestroyed`, `NotifyPlayerDefeated`,
  final de partida que registra `ecds.br.*` en `ProgressStore`), `BattleZone`
  (fases y radio), `BattleLoot` (drops al morir un bot), `BotPerception` (muestreo por
  perfil, objetivo visible, histéresis de reacción), `BotBrain` (control externo vía
  `CombatRig.externalBotControl/botTarget/botAimPoint/botFireHeld`), `BotRoute` (A* sobre
  el grafo vial), `BotDriver` (waypoints, anti-atasco), `BotCombat` (hechizo, escudo,
  muro y recarga vía `BotCastSpell/BotActivateShield/BotPlaceWall/BotReload`) y
  `BattleRoyaleHud`.
- En BR se desactivan `WorldEvents` (sin checkpoints) y `CombatRig.SpawnAmbientEnemies`
  (sin torretas/drones). Los rivales no reaparecen.
- Flags: `-brmode`, `-brbots N` (2..16, por defecto 12), `-brseed S`. Menú: botón
  "BATTLE ROYALE" (`Bootstrap.RequestBattleRoyale()`).
- En `TrafficManager` se añadieron: `Configure(..., battleBotCount)` (sobrecarga con 3
  argumentos), `IsBattleRoyale`, `GetRoadNodePoints`, `GetRoadGraph`, `SpawnBot`,
  `AliveVehicles`; `TrySpawnVehicle` en modo BR asigna los componentes de percepción,
  brain, driver y combate y engancha el control externo del rig del bot.
- `TrafficCar.SetDriveTarget` fija un punto de calzada como objetivo de conducción.
- Bases de spawn: `TryFindSpawnPoint` valida que haya superficie de calzada
  bajo el punto (`TrafficManager.TryGetRoadY`) y usa la Y real de la superficie
  como posición de spawn (evita spawn flotante, bajo el suelo o sobre edificios);
  `TrafficCar.SnapToGround()` cada frame eleva la posición Y a la superficie
  usando `body.position` (compatibilidad con la física).
- Cada bot/NPC recibe `CarSetup.EnsurePhysics` (Rigidbody + BoxCollider) para
  colisiones y física correcta.
- En `TrafficCar.Die` y `VehicleHealth.Die` no hay reaparición en BR; al morir un bot
  se deja loot (`BattleLoot`) y se notifica al director.

## Restricciones
- **Nunca** commitear APK, bundles, texturas, `dump.cs`, DLLs stub ni JSON
  extraídos del juego: material con copyright, uso estrictamente personal.
- No añadir SDKs del original (Ads, Firebase, Purchasing, Play Games, Analytics).
- Mantener el estilo del código existente: C# con namespace `ECDS`, comentarios en español.
- Versión de Unity fija: 6000.0.71f1. Cambiarla rompe la compatibilidad con los bundles.
- No hacer commit ni push hasta autorización del usuario.

## Estado actual (2026-12-16)
- Scene `LA_02_SceneCITY` carga tras parchear `m_TargetPlatform` 13→24.
- Shaders GLES3 → magenta; solucionado con `ECDSWorldReplacement.shader` + `MaterialFixer`.
- 46/46 coches del garaje con prefab funcional; pintura y física aplicadas.
- Menú completo: Main → Garaje → Pintura → Armería → Ajustes, con navegación y `Esc`.
- Combate implementado y probado: 11 armas de fuego + 6 mágicas, 6 hechizos, 5 escudos,
  6 muros, explosiones, intercepciones, torretas/drones/barriles y HUD.
- Colisiones de edificios corregidas usando `renderer.localBounds` en static batches.
- Fases F0–F5 implementadas: audio procedural, juice/pausa, meta-progresión y misiones,
  espectáculo (cine/slow-mo/foto), rendimiento adaptativo y mundo (ruta de checkpoints y
  maniobras). Pruebas `-juicetest`, `-scoretest`, `-spectacletest`, `-worldtest`,
  `-audiotest` OK; `-combattest/-magictest/-projectiletest/-fxtest` sin excepciones
  (~24–26 fps en este entorno; i7-9700 + UHD 630 ~60 fps).
- Capturas sin píxeles magenta ni shaders no Built-in; HUD con panel de puntos/misiones
  y fila de ruta sin solapes.
- **Pendiente**: diagnóstico de los materiales grandes sin textura (log "sin textura por área");
  probar pausa (Esc) y modo foto manualmente (no hay xdotool en el entorno).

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