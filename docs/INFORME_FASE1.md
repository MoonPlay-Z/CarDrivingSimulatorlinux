# Fase 1 — Auditoría técnica y extracción
### Extreme Car Driving Simulator 7.27.0 → remake nativo Linux

**Fecha:** 12/12/2026 · **Alcance:** triaje, volcado IL2CPP, inventario de assets, mapa de sistemas y datos de diseño.
**Estado:** completada. Todo el material está en `work/out/`.

---

## 1. Resumen ejecutivo

| Hallazgo | Resultado |
|---|---|
| Motor real | **Unity 6000.0.71f1** (Unity 6), **IL2CPP**, metadata **v31**, stripping activado |
| Arquitecturas | solo **ARM64 + ARMv7**; no existe binario x86_64 |
| Código | 17.129 tipos en total; **2.817 en `Assembly-CSharp.dll`** + 514 en `firstpass` |
| Assets | 22 archivos Unity, **55.765 GameObjects**, 2.832 mallas, 972 texturas, 144 audios |
| Escenas | **4 en el build + 19 en AssetBundles** (ciudad, aeropuerto, offroad, garaje, retos, MP) |
| Datos de juego | **JSON completos y legibles**: 46 coches, 30 niveles, 100 niveles de jugador, 41+12 misiones, 57 IAP |
| Código reutilizable | **ninguno**: IL2CPP no conserva los cuerpos de método, solo firmas |

**Veredicto:** el remake nativo es **viable como proyecto personal**, y mucho más barato de lo normal porque se recuperan assets, jerarquías de escena, shaders, animaciones, audio, localización y **toda la economía/misiones en JSON**. Lo que hay que escribir de cero es el gameplay: física de vehículos, tráfico, modos de juego, UI y guardado.

> Nota: la skill de reverse engineering clasificó el APK como “Native Android (Java/Kotlin)” porque no detecta Unity. El triaje válido salió de las librerías nativas y del `global-metadata.dat`.

---

## 2. Ficha del build

| Campo | Valor |
|---|---|
| Paquete / activity | `com.aim.racing` / `com.aim.ExtremeActivity` |
| Versión | 7.27.0 (APKPure, re-firmada) |
| Unity | 6000.0.71f1 · `Build type: Release` · rama `6000.0/respin` |
| Scripting | IL2CPP, `Stripping: Enabled`, metadata v31 |
| ABIs | `arm64-v8a`, `armeabi-v7a` |
| minSdk / targetSdk | 24 / 36 (Android 7 → 16) |
| Pipeline | **Built-in Render Pipeline** (0 referencias a URP/HDRP) |
| Graphics API | OpenGL ES 3 (`m_GraphicsAPIs = [11]`) |
| Calidad | una sola calidad: **“Fastest”**, AA 0, sombras a 10 m, vSync off, LOD bias 1.2 |
| Escenas de arranque | `SplashScreen`, `LV_00Start`, `ReloadScene`, `LV_Loading` |
| Ensamblados notables | Unity.Netcode, Unity.Purchasing, Google Play Games/AssetDelivery, GoogleMobileAds (5 mediations), Firebase (Auth, Crashlytics, RemoteConfig, AppCheck), Anzu, DOTween, I2 Localization, SRDebugger, Newtonsoft.Json, Burst |

---

## 3. Artefactos generados

| Ruta | Tamaño | Contenido |
|---|---:|---|
| `work/out/il2cpp2/dump.cs` | 20 MB | 17.129 tipos con campos, firmas, RVA y atributos |
| `work/out/il2cpp2/DummyDll/` | 22 MB | 152 DLLs con metadatos (compilables como stubs) |
| `work/out/il2cpp2/il2cpp.h` | 31 MB | estructuras nativas para Ghidra/IDA |
| `work/out/il2cpp2/script.json` | 44 MB | mapa RVA/VA de cada método (para desensamblar) |
| `work/out/inventory/il2cpp_types.json` | 5 MB | tipos, namespaces, ensamblado, métricas |
| `work/out/inventory/game_types.tsv` | — | 3.331 tipos de juego ordenados por nº de métodos |
| `work/out/inventory/systems.md` | — | mapa de 11 sistemas con clases y métricas |
| `work/out/inventory/key_classes.md` | — | firmas completas de 27 clases clave |
| `work/out/inventory/asset_scan.json` | — | inventario por bundle y por tipo de objeto |
| `work/out/inventory/monoscripts.json` | — | 5.521 scripts y en qué bundle se usan |
| `work/out/export/` | 101 MB | 959 texturas, 887 sprites, 89 audios, 23 TextAssets |

Scripts reproducibles: `scan_assets.py`, `analyze_il2cpp.py`, `extract_assets.py`, `make_systems.py`.

---

## 4. Inventario de assets

### 4.1 Totales por tipo de objeto

| Tipo | Cantidad | Tipo | Cantidad |
|---|---:|---|---:|
| GameObject | 55.765 | Sprite | 929 |
| MonoBehaviour | 50.574 | Material | 640 |
| Transform | 46.273 | Shader | 286 |
| MeshFilter / Renderer | ~28.800 | ParticleSystem | 497 |
| Mesh | 2.832 | AudioClip | 144 |
| LODGroup | 2.429 | AudioSource | 215 |
| Rigidbody | 3.362 | **WheelCollider** | **170** |
| Colliders (esfera/caja/malla/cápsula) | 12.498 | Camera | 54 |
| Canvas / CanvasRenderer | 7.650 | Animator / clips | 54 / 48 |

### 4.2 Contenido por bundle

| Bundle | GameObjects | Mallas | Texturas | Audios | Contenido |
|---|---:|---:|---:|---:|---|
| `common_assets` | 4.179 | 1.123 | 258 | 34 | UI, shaders, props, tráfico, VFX |
| `common_assets_extreme` | 4.986 | 97 | 4 | 0 | prefabs de entorno/transiciones |
| `env_city` | 15.357 | 419 | 18 | 0 | ciudad + 7 retos |
| `env_airport` | 10.121 | 408 | 27 | 0 | aeropuerto + 4 retos |
| `env_offroad` | 8.265 | 275 | 13 | 0 | offroad + 1 reto |
| `car_sd_assets` | 755 | 196 | 101 | 36 | ruedas, sonidos, piezas comunes |
| `car_003…044` (10) | ~1.740 | ~180 | ~100 | 0 | 10 coches completos con skins/upgrades |
| `multiplayer_common` | 682 | 83 | 46 | 12 | MP, minijuegos, animaciones |
| `multiplayer_freeroam` | 336 | 27 | 12 | 1 | elementos de freeroam |
| `ms_common` | 11 | 0 | 9 | 2 | megaskins/VFX |
| `sd_assets` | 610 | 6 | 55 | 4 | menú de garaje |
| `sd_assets_xtreme` | 498 | 16 | 25 | 0 | escena de juego y configuración |
| `data.unity3d` | 8.216 | 6 | 308 | 55 | UI global, fuentes, datos, escenas de arranque |

### 4.3 Cobertura de contenido (importante)

La configuración del garaje lista **46 coches**, pero este APK solo contiene **~29 coches SD** (repartidos entre `data.unity3d`, `common_assets` y `sd_assets`) más **10 coches HD** en bundles propios (`car_003`…`car_044`). Los 17 restantes se entregan como **Play Asset Packs** y no están en este archivo. Para el remake: se pueden reconstruir 29 coches con lo extraído; para los 46 hay que descargar los packs desde una instalación de Play Store o desde el dispositivo.

---

## 5. Escenas y arquitectura de carga

**En el build (4):** `SplashScreen`, `LV_00Start`, `ReloadScene`, `LV_Loading`.

**En bundles (19):**

| Grupo | Escenas |
|---|---|
| Ciudad (8) | `LA_02_SceneCITY`, `LA_05_Challenge_CRASHABLE_01`, `RADAR_01`, `RADAR_04`, `TRIAL_01..04` |
| Aeropuerto (5) | `LA_02_SceneAIRPORT`, `CRASHABLE_03`, `CRASHABLE_04`, `RADAR_02`, `RADAR_03` |
| Offroad (2) | `LA_02_SceneOFFROAD`, `CRASHABLE_02` |
| Garaje / config (2) | `LA_01_GarageMenu_01`, `LA_02_SceneConfiguration_ECDS` |
| Juego / MP (2) | `LV_02Game`, `minigamesTest` |

Arquitectura: el build solo trae el arranque; el resto se carga desde AssetBundles con `ManagerBundles` (76 métodos), `ManagerScenes` (46), `BundleDownloadProcess` (20) y `LoadAdditiveSceneTrigger` (18), más `Google.Play.AssetDelivery`. Es un patrón **reutilizable tal cual** en el remake.

---

## 6. Mapa de sistemas (código de juego)

| Sistema | Clases | Clases clave (métodos) |
|---|---:|---|
| Vehículo / física | 123 | `ArcadeBikeControllerPro` (114), `EVP.VehicleController` (82), `VehicleStatus_ActionPhase` (75), `MotoController` (36), `VehicleCamera` (29) |
| Tráfico / IA / mundo | 125 | `TSTrafficAI` (72), `TSTrafficSpawner` (51), `AIMInputGetTrafficAILow` (32), `AIM_CrashableObject` (28) |
| Misiones / modos | 223 | `ActionPhaseLogic` (84), `UI_MinigameResults` (80), `QuestsManager` (58), `Minigame` (51), `MinigameRacing` (44) |
| Garaje / economía | 261 | `UIGarage` (79), `EconomyManager` (53), `Customizator` (47), `InAppsManager` (54), `CarInfo` (84) |
| UI / HUD | 266 | `UINavigationManager` (106), `UISettings` (66), `UIHUD` (53), `UIGameMode` (51) |
| Cámara / input | 73 | `Joystick` (29), `VehicleCamera` (29), `GarageCamera` (25), `AIM_SteeringWheel` (19) |
| Guardado / datos | 138 | `PlayerInfo_DAO` (113), `CarInfo_DAO` (98), `Quest_DAO` (37), `ManagerSaveGame` (37), `CloudManager` (34) |
| Multijugador / red | 61 | `NetVehicleController` (65), `UIMultiplayerAccess` (45), `NetRigidbodyController` (41), `ClientMultiplayEntryPoint` (40) |
| Audio | 53 | `ManagerAudio` (49), `AIMVehicleAudio` (27), `VehicleAudio` (25) |
| Rendimiento / bundles | 158 | `ManagerBundles` (76), `PerformanceManager` (51), `ManagerScenes` (46) |
| Monetización / SDK | 133 | `ExtremeAds` (125), `ManagerAnalytics` (93), `ManagerAds` (85), `ImmersiveAdManager` (56) |

Física: 170 `WheelCollider` y 3.362 `Rigidbody` confirman vehículos basados en física real. Coches con `EVP.VehicleController`; motos con `ArcadeBikeControllerPro`.

---

## 7. Datos de diseño reutilizables (el hallazgo más valioso)

Los `TextAsset` del APK son **JSON en claro** con toda la economía y progresión. Se pueden usar directamente en el remake (carpeta `work/out/export/data/text/`):

| Archivo | Contenido |
|---|---|
| `remotefile_garage.bytes` | 46 coches: id, nombre, precio, activo, propiedad, XP + 75 metadatos |
| `remotefile_upgrades.bytes` | 46 coches con incrementos por nivel + 5 tablas de precios |
| `remotefile_career_mode.bytes` | 3 capítulos, 30 niveles, 30 ajustes de nivel, recompensas |
| `remotefile_customization.bytes` | 45 coches de inventario, 10 tiers de precio, skins, desbloqueos |
| `remotefile_quests.bytes` | 41 misiones diarias, 12 semanales, listas D1, recompensas MP/fest |
| `remotefile_player_levels.bytes` | 100 niveles de jugador |
| `remotefile_store.bytes` | 57 productos IAP, packs duros/blandos/upgrades, 167 días de calendario |
| `remotefile_engagement.bytes` | 12 retos, 6 tipos de tablero, config multijugador |
| `remotefile_minigames.bytes` | 4 carreras, 2 stunt, 1 survivor, 2 sets de recompensa |
| `remotefile_ads.bytes`, `live_ops`, `popups`, `user_configuration` | reglas de anuncios, recompensas diarias, popups, modos de juego |

Esto ahorra semanas de diseño y permite replicar la progresión original con fidelidad.

---

## 8. Qué se reutiliza y qué se pierde

| Elemento | ¿Se recupera? | Notas |
|---|---|---|
| Mallas, texturas, materiales, shaders | ✅ | 2.832 mallas, 972 texturas, 286 shaders Built-in |
| Jerarquía de escenas y prefabs | ✅ | vía AssetRipper (Fase 2) |
| Animaciones, audio, fuentes, localización | ✅ | 48 clips, 144 audios, Orbitron + I2 Loc |
| Datos de economía/misiones | ✅ | JSON completos |
| Firma de clases y campos | ✅ | `dump.cs` (útil como especificación) |
| **Cuerpos de método / lógica** | ❌ | IL2CPP compilado a ARM64; irrecuperable |
| Física de coche/moto, tráfico, IA | ❌ | reimplementar (o relicenciar los assets originales) |
| Guardado, UI, modos, compras | ❌ | reimplementar; quitar SDKs |
| Multijugador online | ❌ | depende de backend propio; dejar fuera del MVP |

---

## 9. Fase 2 — Reconstrucción del proyecto Unity

**Herramientas ya descargadas:** `work/tools/assetripper/` (AssetRipper 2.0, modo headless con UI web) y `work/tools/dotnet/`.

1. **Exportar a proyecto Unity** (1–2 días)
   - Lanzar `AssetRipper.GUI.Free --headless --port 12345`, abrir `http://localhost:12345`, cargar `work/apk/` y exportar.
   - Resultado esperado: escenas, prefabs, mallas, materiales, texturas y `MonoBehaviour` como stubs vacíos.
   - Problemas previsibles: materiales/shader que no resuelven, scripts sin cuerpo, `PlayerSettings` con typetree incompleto.
2. **Proyecto Unity 6.0.71f1, Built-in RP** (2–3 días)
   - Crear proyecto con la versión exacta, importar el export, restaurar las 23 escenas, tags/layers, `InputManager`, `QualitySettings` y `BuildSettings`.
3. **Reimplementación por vertical slice** (recomendado)
   - Orden: guardado/perfil → coche + cámara + input → una escena (ciudad) → tráfico y colisiones → HUD → misiones → garaje/economía → quitar ads/IAP/analytics.
   - Reutilizar el JSON de economía tal cual, con un `ManagerSaveGame` local.
   - Estimar **8–12 semanas** para un slice jugable (1 coche, 1 ciudad, 20 coches de tráfico, 5 retos) y **6–12 meses** para paridad razonable en solitario.
4. **Build Linux**
   - Target Linux x86_64, IL2CPP, Vulkan; escenas en bundles o Addressables.

---

## 10. Optimización para i7-9700 + UHD 630

**Hardware:** 8 núcleos / 8 hilos a 3,0–4,7 GHz; iGPU UHD 630 (24 EU); 11 GB visibles (probable 8+4 GB). El UHD 630 depende del **ancho de banda de memoria**: si la RAM no está en dual channel simétrico, se pierde 30–50 % de rendimiento. Verificar y, si se puede, pasar a 2×8 GB.

**Presupuesto objetivo del remake:**

| Ajuste | 1080p | 720p |
|---|---|---|
| FPS objetivo | 60 | 60 |
| Triángulos visibles | ≤ 1,0 M | ≤ 1,5 M |
| Draw calls | ≤ 1.200 | ≤ 1.500 |
| Sombras | 1 direccional, 1024, 30 m | 1024, 20 m |
| MSAA | off | off |
| Texturas | ASTC/BC7, streaming, 1,5 GB | 1,0 GB |
| Tráfico activo | 15–25 coches | 20–30 |

**Ajustes de proyecto:** Built-in forward, una sola luz en tiempo real, `shadowDistance` 20–40, LOD groups + bias 1.2, occlusion culling, GPU instancing para tráfico y props, `fixedDeltaTime` 0.02 (50 Hz), `Application.targetFrameRate = 60`, sin GI en tiempo real ni reflection probes (el original ya las tenía desactivadas).

**Sistema operativo:**
```bash
sudo cpupower frequency-set -g performance
gamemoderun ./ECDS
MESA_LOADER_DRIVER_OVERRIDE=iris mesa_glthread=true vblank_mode=0 ./ECDS
gamescope -W 1280 -H 720 -w 1920 -h 1080 -f --fsr ./ECDS
```
Kernel: `i915.enable_fbc=1 i915.enable_guc=3`. Vulkan por ANV.

**Cuello de botella esperado:** CPU en tráfico/IA y física (no la GPU). El i7-9700 tiene margen; el límite real será el ancho de banda de la iGPU. Con 720p y LODs bien ajustados, este juego (arte de 2016) debe mantenerse a 60 fps.

---

## 11. Riesgos y límites

- **Legal:** uso estrictamente personal. No redistribuir assets, JSON ni binarios. Varios sistemas son assets de Asset Store (EVP, TSTrafficAI, ArcadeBP_Pro, I2 Loc, DOTween) con licencias propias: no se pueden publicar ni reutilizar comercialmente.
- El APK de APKPure está re-firmado y el volcado avisó de posibles protecciones; conviene validar el dump contra la versión de Play Store si aparece algo raro.
- IL2CPP no es decompilación: es una **especificación** de clases y firmas para reescribir, no código fuente.
- El multijugador depende de backend y Netcode propios: fuera del alcance inicial.

---

## 12. Siguiente paso recomendado

**Vertical slice (2–4 semanas):** exportar con AssetRipper, montar Unity 6 Built-in, cargar `LA_02_SceneCITY`, un coche (`car_043`), cámara y HUD, y circulación básica con 20 coches de tráfico. Ese slice valida el pipeline completo (assets → escena → física → build Linux) antes de invertir meses en paridad.

Alternativa inmediata: exportar todo el proyecto con AssetRipper y entregar el `.unitypackage`/carpeta lista para abrir en Unity.
