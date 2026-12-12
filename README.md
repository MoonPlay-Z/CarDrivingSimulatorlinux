# Extreme Car Driving Simulator — port nativo a Linux

Remake nativo **x86_64** de *Extreme Car Driving Simulator* (Android, `com.aim.racing` 7.27.0),
sin emuladores ni traducción de binarios ARM. Objetivo: correr en Linux con teclado/mando,
optimizado para **i7-9700 + Intel UHD 630**.

> **Estado:** Fase 1 completada (auditoría + extracción + datos de diseño).
> Fase 2 en curso: proyecto Unity 6 con los assets originales; el player Linux compila y
> arranca, pero las escenas aún no cargan por el bloqueo de plataforma de los AssetBundles
> (ver [Bloqueo actual](#-bloqueo-actual)).

---

## Por qué un remake y no un port literal

El APK es **Unity 6000.0.71f1 con IL2CPP**, compilado solo para `arm64-v8a`/`armeabi-v7a`:

- No existe binario x86_64 y no se puede recompilar sin el proyecto Unity.
- `global-metadata.dat` (v31) contiene **firmas** de clases y métodos, no los cuerpos.
- `libil2cpp.so` está stripped y es ARM64: la lógica no es portable sin reescribirla.

Lo que **sí** se recupera: mallas, texturas, materiales, shaders, animaciones, audio,
jerarquía de escenas (vía bundles), tipografías, localización y **toda la economía/misiones
en JSON**.

---

## Estado actual

| Área | Estado |
|---|---|
| Triaje, ficha de build, extracción APK | ✅ |
| Volcado IL2CPP (17.129 tipos, 152 DLLs stub, `dump.cs`, `script.json`) | ✅ |
| Inventario de assets (22 archivos, 55.765 GameObjects) | ✅ |
| Export de texturas/sprites/audio/TextAssets (101 MB) | ✅ |
| Datos de diseño en JSON (46 coches, 30 niveles, 41 quests, 57 IAP…) | ✅ |
| Export AssetRipper → proyecto Unity (4 escenas de arranque, 219 prefabs, 1.357 scripts stub) | ✅ |
| Editor Unity 6000.0.71f1 instalado + licencia Personal activada | ✅ |
| Player Linux x86_64 compilado (150 MB, Mono, Vulkan/GL) | ✅ |
| Coche jugable (WheelCollider propio), cámara y HUD | ✅ |
| Escena de la ciudad cargada desde AssetBundle | ⚠️ bloqueada por plataforma del bundle |
| Tráfico, daños, modos de juego, garaje, menús | ❌ fase 3 |

### Lo que ya funciona en el build

`Bootstrap` carga los bundles desde `StreamingAssets`, carga `LA_02_SceneCITY` en modo
aditivo, instancia el coche `car_043` y coloca cámara y HUD. La lógica de conducción está
escrita desde cero (`ArcadeCarController`), porque `EVP.VehicleController` no es recuperable.

---

## Hallazgos técnicos

| Campo | Valor |
|---|---|
| Paquete / activity | `com.aim.racing` / `com.aim.ExtremeActivity` |
| Unity | 6000.0.71f1, Release, IL2CPP, metadata v31, stripping **on** |
| ABIs | `arm64-v8a`, `armeabi-v7a` |
| Pipeline | **Built-in** (0 referencias a URP/HDRP), OpenGL ES 3 |
| Calidad | una sola: "Fastest", AA 0, sombras 10 m, vSync off, LOD bias 1.2 |
| Escenas | 4 en el build + 19 en AssetBundles (ciudad, aeropuerto, offroad, garaje, 12 retos, MP) |
| Assets | 22 archivos Unity: 55.765 GameObjects, 2.832 mallas, 972 texturas, 286 shaders, 144 audios |
| Física original | 170 `WheelCollider`, 3.362 `Rigidbody` (EVP + ArcadeBP_Pro para motos) |
| Tráfico | `TSTrafficAI` / `TSTrafficSpawner`: 1 spawner, 9 coches, 6 tipos, 32 waypoints en la ciudad |

**Datos de diseño reutilizables** (JSON en claro dentro del APK): `remotefile_garage`,
`remotefile_upgrades`, `remotefile_career_mode`, `remotefile_quests`, `remotefile_store`,
`remotefile_player_levels`, `remotefile_customization`, `remotefile_minigames`,
`remotefile_engagement`, `remotefile_ads`, `remotefile_live_ops`…

Mapa de sistemas y firmas de las 27 clases clave: `docs/INFORME_FASE1.md`.

---

## 🚧 Bloqueo actual

Los AssetBundles del APK están construidos para **Android (build target 13)**. Unity
rechaza cargarlos en un player de Linux:

```
The AssetBundle 'env_city.bundle' can't be loaded because it was not built with
the right version or build target.
File's Build target is: 13
```

Se probó reescribir la cabecera `m_TargetPlatform` de cada `SerializedFile` a 24
(StandaloneLinux64) con UnityPy (`analysis/patch_bundles.py`): el fichero se reescribe pero
Unity sigue rechazándolo (el `SerializedFile` no se re-serializa igual). Opciones abiertas:

1. **Parche byte a byte** de la cabecera dentro de los bloques del bundle (sin pasar por
   UnityPy), manteniendo el resto del fichero intacto.
2. **Reconstruir bundles para Linux** desde los assets exportados por AssetRipper
   (escenas incluidas → hay que reconstruir la jerarquía de las 19 escenas).
3. **Importar los assets como nativos** y reconstruir la escena de la ciudad con un
   conversor propio (glTF/JSON de jerarquía → `GameObject`s en runtime).

Nota adicional: aunque se resuelva la plataforma, los shaders de los bundles son GLES3 y
las texturas ASTC/ETC2; habrá que remapear materiales a shaders Built-in si el player no
los acepta.

---

## Cómo reproducir

Requisitos: Linux x86_64, ~20 GB libres, Unity **6000.0.71f1** (Linux editor), licencia
Unity Personal, y **tu propia copia del APK**.

```bash
# 1. Extraer el APK y volcar IL2CPP
mkdir -p work/apk && unzip -o "Extreme+Car+Driving+Simulator_7.27.0_APKPure.apk" -d work/apk
# Il2CppDumper sobre work/apk/assets/bin/Data/Managed/Metadata/global-metadata.dat
#   y work/apk/lib/arm64-v8a/libil2cpp.so

# 2. Inventario y análisis
python3 analysis/scan_assets.py
python3 analysis/analyze_il2cpp.py
python3 analysis/make_systems.py
python3 analysis/scene_data_dump.py work/apk/assets/Bundles/env_city.bundle out/city_gameplay_data.json

# 3. Export a proyecto Unity con AssetRipper (GUI headless)
#    AssetRipper.GUI.Free --headless --port 12345  →  http://localhost:12345

# 4. Compilar el slice
UNITY_EDITOR=/ruta/a/Unity ./game/build_slice.sh
./game/run_slice.sh
```

---

## Estructura del repositorio

```
analysis/            scripts de extracción y análisis (Python + UnityPy)
docs/                informe técnico de la fase 1
game/Assets/Gameplay/    código nuevo del remake (C#)
game/Assets/Editor/      automatización de escena/player/build
game/ProjectSettings/    versión de Unity
game/build_slice.sh      build batchmode
game/run_slice.sh        ejecución con ajustes para UHD 630
```

**No se incluye** (uso personal, material con copyright): APK, AssetBundles, texturas,
scripts stub generados por AssetRipper, `dump.cs` ni los JSON de datos del juego.

---

## Rendimiento objetivo (i7-9700 + UHD 630)

| Ajuste | 1080p | 720p |
|---|---|---|
| FPS | 60 | 60 |
| Triángulos visibles | ≤ 1,0 M | ≤ 1,5 M |
| Draw calls | ≤ 1.200 | ≤ 1.500 |
| Sombras | 1 dir., 1024, 30–45 m | 1024, 20 m |
| MSAA | off | off |
| Tráfico activo | 15–25 | 20–30 |

El cuello de botella esperado es el ancho de banda de la iGPU, no la CPU. Con 720p y LODs
ajustados el juego (arte de 2016) debería sostenerse a 60 fps.

---

## Legal

Proyecto **personal y educativo**. No se redistribuye ningún asset, binario ni dato del
juego original. Varios sistemas son assets de Asset Store (EVP, TSTrafficAI, ArcadeBP_Pro,
I2 Localization, DOTween) con licencias propias: no se pueden publicar ni reutilizar
comercialmente. Necesitas tu propia licencia del juego para generar los assets.

---

## Roadmap

- [ ] Desbloquear la carga de escenas (parche de cabecera o reconstrucción de bundles).
- [ ] Remapear materiales/shaders y validar lightmaps en la ciudad.
- [ ] Tráfico con waypoints del bundle (9 coches, 32 waypoints).
- [ ] Daños y objetos rompibles (`AIM_CrashableObject`).
- [ ] Modos: carrera, radar, trial, crashable, minijuegos.
- [ ] Garaje y economía desde los JSON originales.
- [ ] Menús/HUD definitivos (prefabs ya exportados).
- [ ] IL2CPP + perfilado en UHD 630, presets 1080p/720p.
