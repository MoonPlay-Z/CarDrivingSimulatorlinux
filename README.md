# Extreme Car Driving Simulator — remake nativo Linux (x86_64)

## Propósito del proyecto

Recrear *Extreme Car Driving Simulator* (Android, `com.aim.racing` 7.27.0) como una
aplicación **nativa para Linux x86_64**, jugable con teclado (y después con mando),
**sin emuladores y sin binarios ARM**.

- El APK original no puede ejecutarse en Linux: es Unity 6000.0.71f1 con IL2CPP compilado
  solo para `arm64-v8a` / `armeabi-v7a`. No existe binario x86_64 y el proyecto Unity no se
  incluye, así que no hay forma de recompilarlo tal cual.
- Los cuerpos de código no son recuperables (dump IL2CPP = firmas, no lógica). El gameplay
  (física de coche/moto, tráfico, IA, daños, modos, guardado, compras) se **reescribe**;
  se reutilizan los assets, la jerarquía de escenas y los datos de diseño (JSON).
- El objetivo de rendimiento es la máquina del usuario: **i7-9700 + Intel UHD 630**
  (8C/8T, ~4,3 GHz, iGPU de 24 EU, pantalla 1680×1018), con presets 1080p y 720p
  (60 fps) como punto de partida.

Este repositorio contiene: la auditoría de fase 1, el proyecto Unity de partida (el
código nuevo del remake) y esta documentación.

> **Estado:** Fase 1 completada (auditoría + extracción + datos de diseño).
> Fase 2 en curso: proyecto Unity 6 con los assets originales; el player Linux compila y
> arranca; las escenas cargan tras parchear la plataforma de los AssetBundles
> (`analysis/patch_bundles.py`), aunque los shaders GLES3 de los bundles siguen sin
> compilar (ver [Bloqueo actual](#-bloqueo-actual)).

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
| Bundles parcheados a Linux (target 24) | ✅ (`analysis/patch_bundles.py`) |
| Escena de la ciudad cargada desde AssetBundle | ✅ (tras parche de plataforma; shaders GLES3 no compatibles) |
| Tráfico, daños, modos de juego, garaje, menús | ❌ fase 3 |

### Lo que ya funciona en el build

`Bootstrap` carga los bundles desde `StreamingAssets`, carga `LA_02_SceneCITY` en modo
aditivo, instancia el coche `car_043` y coloca cámara y HUD. La lógica de conducción está
escrita desde cero (`ArcadeCarController`), porque `EVP.VehicleController` no es recuperable.

### Sistema visual (shaders GLES3 + static batching)

Los bundles están **cocos para static batching**, así que 1.355 renderers conservan el
shader GLES3 aunque se sustituye su material (de ahí el magenta al acercarse).
La solución que funciona es la **capa de reemplazo de cámara**:

- `Assets/Resources/ECDSWorldReplacement.shader` — un único subshader que lee
  `_MainTex` y `_Color` del material original (las PNG ya están asignadas) y
  soporta recorte (`clip` para hojas/vallas) y mezcla de alfa (cristales,
  planos de sombra) según el alfa del material.
- `Assets/Resources/ECDSCutout.shader` y `ECDSSky.shader` — cutout propio para
  vegetación y cielo procedural (los domos de cielo de los bundles no compilan).
- `MaterialFixer` oculta, también en los batches: planos `fade` de los LODGroup,
  domos de cielo, masillas de apoyo del coche (`ShadowForm`, casco de colisión,
  flares) y aplica tintes (cristales oscuros, terreno del parque en verde).

### Colisiones

- `WorldColliders.Ensure()` añade `MeshCollider` a las mallas grandes de la escena
  (calzada, pisos, edificios, muros) que no tengan colisión: sin esto el coche
  pasaba por encima de la calzada y caía del mundo.
- `CarSetup` garantiza `Rigidbody` + `BoxCollider` al coche y lo aleja del
  spawn para no empezar dentro de una estructura.
- Si el coche cae del mundo, reaparece en el `StartPoint` (`Respawn`/`ResetCar`).

### Controles

- Teclas WASD + flechas, Space (freno), R (reset). Sin input el coche queda
  frenado (no rueda solo) y, prácticamente parado, se congela.
- `-drive` prueba de conducción automática (se apaga con cualquier tecla).
- `-noinput` ignora el teclado (para capturas estáticas).
- `-car car_023` fuerza el coche inicial.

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
rechaza cargarlos en un player de Linux. Error real del log del player:

```
The AssetBundle 'car_043.bundle' can't be loaded because it was not built with
the right version or build target.
The file can not be loaded because it was created for another build target that
is not compatible with this platform.
File's Build target is: 13
```

La tentativa con UnityPy (`analysis/patch_bundles.py`) ahora **sí** funciona: el
valor se escribe en `_m_target_platform` (que es el que usa el re-escritor), y los
bundles parcheados cargan en el player Linux. Resultado de la prueba: los 21
bundles cargan (`[ECDS] Bundles cargados: 21`), la escena `LA_02_SceneCITY` se
carga y el coche se instancia en el StartPoint (`[ECDS] Coche en (480.00, 3.00, 38.00)`).
Aún quedan problemas de visualización (ver abajo). Lo que sigue abierto:

1. ~~Parche byte a byte~~ → **hecho** con `analysis/patch_bundles.py` (campo
   `m_TargetPlatform` 13 → 24 en cada `SerializedFile`).
2. **Remapear materiales/shaders**: los shaders de los bundles son GLES3 y no
   se aceptan por el player Linux (Vulkan o GLCore).
3. **Reconstruir bundles para Linux** desde los assets exportados por
   AssetRipper (las 19 escenas y su jerarquía habrán de reconstruirse).

Nota adicional: los shaders de los bundles son GLES3 y no se aceptan por el
player Linux (Vulkan o GLCore): el log muestra 51 veces
`Desired shader compiler platform 18 is not available in shader blob` y varios
`WARNING: Shader Unsupported`. Los materiales que usan esos shaders quedarán en
estado pink/error. Habrá que remapear materiales a shaders Built-in o recompilar
los shaders, o reconstruir los bundles para Linux. También hay que comprobar
las texturas (formato ASTC/ETC2 en el bundle Android vs lo que acepta la iGPU).

## Herramientas usadas

| Área | Herramienta | Uso |
|---|---|---|
| Extracción IL2CPP | **Il2CppDumper** (net7) | `dump.cs`, `il2cpp.h`, `DummyDll` (152 DLLs stub), `script.json` (RVAs) |
| Inventario/escenas | **UnityPy 1.25.4** (venv `work/tools/venv`) | lectura de typetrees (`read_typetree`), export de gameplay (`city_gameplay_data.json`) |
| Export a proyecto Unity | **AssetRipper 2.0** (headless web UI en `:12345`) | exporta prefabs, mallas, materiales, stubs de scripts, ProjectSettings |
| Unity Editor | **Unity 6000.0.71f1** (Linux, instalado en `work/tools/unity/Editor`) | batchmode: importa, compila, crea `Boot.unity`, build Linux |
| Licencia | Unity Hub + licencia Personal | activación de la edición |
| Linting/rebuild | bash, python3, curl | scripts en `analysis/` y `game/` |

## Repos utilizados (GitHub)

| Repo | Uso |
|---|---|
| [SimoneAvogadro/android-reverse-engineering-skill](https://github.com/SimoneAvogadro/android-reverse-engineering-skill) | skill de triaje / reverse engineering usado en la fase 0 |
| [AssetRipper](https://github.com/AssetRipper/AssetRipper) | export a proyecto Unity (modo headless en `:12345`) |
| [Perfare/Il2CppDumper](https://github.com/Perfare/Il2CppDumper) | volcado IL2CPP → `dump.cs`, `il2cpp.h`, `DummyDll`, `script.json` |
| [UnityPy](https://github.com/UnityPy/UnityPy) | lectura de typetrees, jerarquías de escena, export de gameplay |
| [Unity Editor](https://unity.com/) | editor 6000.0.71f1 (Linux, Mono); Unity Hub para la licencia |
| Unity Package Registry | paquetes de módulo (`com.unity.ugui`, etc.) |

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
