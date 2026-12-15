# Proyecto Unity — vertical slice

Solo se versiona el **código propio**. El proyecto completo se genera localmente:

```bash
# 1. Exportar el APK a proyecto Unity con AssetRipper (GUI headless)
AssetRipper.GUI.Free --headless --port 12345
#    abrir http://localhost:12345 · File → Open File → el .apk
#    Export → Unity Project → ./ECDS

# 2. Copiar el código de este repo dentro del proyecto
cp -r Assets/Gameplay ECDS/Assets/
cp -r Assets/Editor   ECDS/Assets/

# 3. Bundles originales del APK a StreamingAssets
mkdir -p ECDS/Assets/StreamingAssets/Bundles
cp ../apk/assets/Bundles/*.bundle ECDS/Assets/StreamingAssets/Bundles/

# 4. Compilar
UNITY_EDITOR=/ruta/Unity UNITY_PROJECT=$PWD/ECDS ./build_slice.sh

# 5. Ejecutar
./run_slice.sh
```

## Piezas

| Archivo | Función |
|---|---|
| `Assets/Gameplay/Bootstrap.cs` | carga bundles, escena aditiva, instancia coche, cámara y HUD |
| `Assets/Gameplay/ArcadeCarController.cs` | física arcade con `WheelCollider` (sustituye a `EVP.VehicleController`) |
| `Assets/Gameplay/FollowCamera.cs` | cámara con vistas de persecución, capó, parachoques y volante; en cabina usa la cámara interior del prefab y encuadra tablero/volante; `-cammode 0..3` |
| `Assets/Gameplay/SliceHud.cs` | velocidad, FPS, cámara activa, ayuda de controles y HUD de combate |
| `Assets/Gameplay/MaterialFixer.cs` | sustituye shaders GLES incompatibles, conserva mezclas de calzada, ilumina materiales interiores y oculta anuncios sin contenido |
| `Assets/Gameplay/BlobShadow.cs` | sombra radial difuminada bajo el coche (y = 0.03) |
| `Assets/Gameplay/VisualUpgrade.cs` | texturas procedurales de hielo (grietas + bump) y materiales de hielo translúcidos |
| `Assets/Gameplay/PostProcessingSetup.cs` | Post-Processing Stack v2: Bloom (0.35/1.1/5), Color Grading (contraste 1.12) y Vignette (0.18) |
| `Assets/Gameplay/TextureLibrary.cs` | asigna texturas extraídas a materiales, mejora el detalle del asfalto y genera césped de respaldo |
| `Assets/Gameplay/WorldColliders.cs` | usa MeshCollider solo en superficies transitables y cajas aproximadas en estructuras |
| `Assets/Gameplay/TrafficManager.cs` | mantiene seis rivales usando los modelos del garaje, escala normalizada y reaparición |
| `Assets/Gameplay/TrafficCar.cs` | IA de combate, daño, colisión física y sincronización de ruedas visuales |
| `Assets/Gameplay/WeatherController.cs` | alterna cielo despejado, nublado y lluvia con `F6` |
| `Assets/Resources/ECDSWorldReplacement.shader` | renderiza materiales de mundo y mezcla de capas de calzada |
| `Assets/Resources/ECDSSky.shader` | cielo procedural con nubosidad animada |
| `Assets/Gameplay/CarGarage.cs` | carga `remotefile_garage.json` (garaje) y mapea car_id -> prefab de coche |
| `Assets/Gameplay/SliceCarMenu.cs` | menú de selección de carros (OnGUI, ratón o teclas 1..9) |
| `Assets/Gameplay/MainMenuUI.cs` | menú principal, garaje, pintura, ajustes y Armería (armas/magia/habilidades) |
| `Assets/Gameplay/Combat/CombatRig.cs` | orquestador de combate del jugador: entrada, apuntado, armas, magia, escudos, muros y pruebas |
| `Assets/Gameplay/Combat/WeaponCatalog.cs` | 11 armas de fuego (incluye lanzacohetes) y 6 armas mágicas, datos en C# |
| `Assets/Gameplay/Combat/MagicCatalog.cs` | catálogos de escudos, hechizos, muros elementales y loadout por coche |
| `Assets/Gameplay/Combat/ProjectileManager.cs` | proyectiles por barrido continuo con pool, daño e intercepción entre equipos |
| `Assets/Gameplay/Combat/ExplosionSystem.cs` | explosiones unificadas con falloff, línea de visión, empuje y detonación en cadena |
| `Assets/Gameplay/Combat/EffectsPool.cs` | `VfxSystem`: pool de efectos procedurales (explosiones, estelas, runas, escudos) |
| `Assets/Gameplay/Combat/ProcMesh.cs` | primitivas, mallas procedurales y utilidades geométricas |
| `Assets/Gameplay/Combat/CombatMaterials.cs` | texturas y materiales procedurales con `ECDS/WorldReplacement` |
| `Assets/Gameplay/Combat/SpellCaster.cs` | 6 hechizos con lanzamiento dirigido al cursor, anillos por elemento y recarga/maná |
| `Assets/Gameplay/Combat/ShieldSystem.cs` | 5 escudos con visuales de campo de fuerza (hexágonos, fresnel, ripple), placas y aros animados |
| `Assets/Gameplay/Combat/EarthAbility.cs` | muros de tierra, hielo y fuego; 6 variantes con aparición escalonada, disolución y partículas |
| `Assets/Gameplay/Combat/EnemyAI.cs` | torretas, barriles explosivos, `Damageable` y `EnemyManager` |
| `Assets/Editor/SliceSetup.cs` | crea `Boot.unity`, configura player Linux y compila |

## Sistema de combate vehicular

El combate es una capa procedural en `Assets/Gameplay/Combat/`; toda la
geometría y los efectos se generan en código y usan `ECDS/WorldReplacement`.
No se versionan `.asset`, `.mat`, `.prefab` ni JSON de armas: los catálogos
viven en C# y el loadout en `PlayerPrefs`.

- **Armas**: 10 armas de fuego + lanzacohetes (`pistol` a `rocket_launcher`) y
  6 armas mágicas que ocupan los mismos dos slots. Las armas mágicas consumen
  maná y los hechizos van en su propio botón.
- **Proyectiles**: simulación por barrido continuo con pool (máximo 256) y
  `SphereCastAll` contra mundo, coches, muros y torretas. Los proyectiles de
  equipos distintos (jugador vs. enemigo) que se cruzan se anulan con una
  explosión en el punto de contacto y pueden detonar en cadena a otros
  proyectiles explosivos. Los disparos del mismo equipo no se interceptan.
- **Explosiones**: `ExplosionSystem` unifica cohetes, granadas, meteoros,
  hechizos ofensivos, barriles y colisiones proyectil-proyectil; aplica daño
  con caída por distancia, comprueba línea de visión, empuja `Rigidbody`s,
  sacude la cámara y recicla VFX del pool.
- **Escudos y muros**: 5 escudos activos (frontal, burbuja total, blindaje de
  chasis, pulso repulsor/EMP y égida reparadora). Sus visuales procedurales usan
  `_ForceField` en `ECDSWorldReplacement` (fresnel, hexágonos animados, flujo y
  ripple localizado `_HitPos`/`_HitStrength` al absorber impactos), además de
  placas, aros y runas; aparecen con rebote, parpadean con poca capacidad y se
  disuelven con `_Dissolve` en lugar de desaparecer de golpe. `EarthAbility` crea
  hasta 3 muros entre 6 variantes de tierra, hielo y fuego: cada pieza aparece
  escalonada, el muro parpadea al agotarse y se disuelve con polvo o chispas.
  Al activar un escudo, el controlador estabiliza temporalmente el balanceo del coche.
- **Apuntado con ratón y feedback**: en juego manual un rayo desde
  `Camera.main.ScreenPointToRay(Input.mousePosition)` fija `AimPoint` y la
  asistencia suave (30 px, 18 px con ADS) marca `AimedEnemy`; las pruebas
  automáticas usan el centro de pantalla para ser deterministas. El clic derecho
  (ADS) reduce FOV, acerca la cámara y la dispersión. Los hechizos dirigidos
  (Ola de Escarcha, Singularidad, Tormenta Encadenada, meteoros) usan el punto
  del cursor. El HUD dibuja mirilla en el cursor, barra de vida del objetivo,
  hitmarker/baja, estado de recarga/carga y la tira de 6 hechizos con maná y
  recarga. Sinergias elementales: Fuego sobre congelado (×1.35) y Rayo sobre
  quemado (×1.25 con descarga encadenada).
- **Batalla campal**: `TrafficManager` despliega seis modelos del garaje en
  carreteras repartidas por el mapa y los mantiene activos; los coches se
  normalizan a unos 4,5 m de largo y reaparecen 8 s después de ser destruidos.
  Al iniciar, muestrea las superficies de carretera en una cuadrícula con altura
  por nodo; conecta solo tramos vecinos con desnivel compatible, separando
  calzadas superpuestas y pasos a distinto nivel. Los spawns y los destinos de
  patrulla se asignan sobre esa red conectada. La visualización y sus métricas
  son solo de desarrollo (Editor/Development Build): inicia con `-roadmap` y
  usa `F7` para mostrarla u ocultarla; código de dibujo, shader y malla de debug
  no se incluyen en builds de producción.
  Cada rival regenera 5 puntos de vida/s, busca oponentes cercanos y usa armas,
  hechizos, escudos y muros del sistema del jugador. Pueden dañarse entre sí
  mediante proyectiles, explosiones y colisiones. Las torretas se colocan sobre
  edificios cuando hay superficies válidas y atacan objetivos hostiles,
  incluidos los coches rivales. Los coches usan sus ruedas del prefab original
  o cuatro ruedas visuales de respaldo, escaladas al radio físico y animadas
  con el movimiento; el log informa si falta alguna. No se generan drones.
  El HUD muestra los rivales activos y reaparecidos.
- **Armería y pruebas**: en el menú se elige loadout por coche con las pestañas
  Armas/Magia/Habilidades. Las pruebas automáticas se activan con
  `-combattest`, `-magictest`, `-projectiletest` o `-fxtest` (combinables con
  `-autoplay`), y `-capture <ruta> -capturedelay <s>` guarda una captura y cierra
  el player para verificar HUD y renderizado sin magenta.

## Culling de cámara

La cámara no usa oclusión horneada: los datos de los bundles Android pueden no
corresponder a las mallas/materiales reemplazados y ocultar zonas visibles. El
shader `ECDSWorldReplacement` dibuja ambas caras para evitar huecos en mallas con
normales o winding inconsistente; la profundidad sigue resolviendo las superficies
opacas. Unity conserva el frustum culling.

En **Ajustes**, **Gráficos máximos (GPU)** activa la calidad disponible más alta,
sombras y cascadas máximas, antialiasing 8x, texturas completas, filtrado
anisotrópico y LOD alto. Está activo por defecto y puede reducir los FPS,
especialmente en una GPU integrada; **Calidad** permite volver a un nivel menor.
El player Linux usa OpenGL Core por defecto porque el driver Intel Vulkan del UHD
630 puede fallar nativamente al activar efectos de escudo. Para probar Vulkan:
`ECDS_GRAPHICS_API=vulkan make run`; `ECDS_GRAPHICS_API=auto` deja que Unity elija.

Para bajar el coste de fill rate sin reducir la resolución de las texturas,
ejecuta `make run ARGS="-screen-width 1280 -screen-height 720"`; es opcional y
reduce aproximadamente un 48% los píxeles respecto a 1680×1050.

Al iniciar, los objetos publicitarios móviles conocidos se desactivan y sus
materiales se ocultan también dentro de static batches. `WorldColliders` evita
cocinar mallas no legibles: reserva `MeshCollider` para superficies transitables
legibles, aproxima las planas con una caja fina y las estructuras/LOD con cajas.
El registro informa cuántos colliders de cada tipo se añadieron. El aviso
`Desired shader compiler platform 18 is not available` viene de blobs Android;
por sí solo no significa que el reemplazo de shader de Linux haya fallado.

## Bloqueo conocido (resuelto para la carga)

Los bundles originales son de Android (target 13) y Unity Linux los rechaza. Antes de
ejecutar, parchea los bundles con `work/patch_bundles.py` (campo `m_TargetPlatform` 13→24
en cada `SerializedFile`); tras eso los bundles cargan y la escena `LA_02_SceneCITY` se
carga.

Los shaders GLES3 de los bundles se reemplazan con `ECDSWorldReplacement`; `MaterialFixer`
asigna a cada material el PNG extraído y conserva las mezclas de calzada. El shader solo
recorta el alfa de hojas y rejas: el alfa de atlas opacos no se debe usar para descartar
fachadas o carrocerías. En el registro de inicio se informa de los materiales que siguen
sin textura por área. El menú de selección de carros (garaje) funciona: lista los coches
del `remotefile_garage.json`, y al pulsar uno (o tecla 1..9) reinstancia el coche
seleccionado en el StartPoint. La customización por módulos (skins, llantas, spoilers)
está pendiente.

Controles de conducción: `W/S` o stick izquierdo para acelerar/reversa, `A/D` o
stick izquierdo para girar, `Espacio` para frenar, `Shift` para freno de mano,
`C` para alternar cámara y `Retroceso` (Backspace) para volver al punto de
aparición. En mando: `A` freno de mano, `B` freno, `LB` cámara y `Start`
reinicio. `P` activa o desactiva el piloto automático; cualquier control de
conducción lo cancela.

Controles de combate: el ratón apunta la mirilla en pantalla, clic izquierdo
o `J` dispara, clic derecho mantenido apunta en modo ADS (zoom y menos
dispersión), `R` recarga, `Tab` o rueda del ratón cambia de arma, `1-5`
selecciona escudo y `Q` lo activa, `F` lanza el hechizo seleccionado (con
`Z/X` para cambiarlo), `G` coloca un muro elemental (con `H` para cambiar de
variante) y `Escape` vuelve al menú. El equipamiento se elige en la pantalla
**Armería** del menú principal y se guarda por coche en `PlayerPrefs`
(`ecds.loadout.<carId>`).
Durante la conducción, pulsa `F6` para alternar entre clima despejado, nublado y
lluvia. Las texturas de calles, concreto y vegetación se asignan desde los PNG
locales extraídos; el asfalto de baja resolución recibe detalle procedural y el
terreno del parque usa una textura de césped de respaldo.

Si existe `texturas nuevas/texturas_cesped_PBR_unity/`, el build copia localmente
los mapas de albedo, normal y roughness del césped de parque a
`StreamingAssets/Textures`. El shader usa normal y roughness en espacio lineal;
si el paquete no está disponible, se mantiene el césped de respaldo procedural.
Estos mapas no se versionan ni se incluyen en el repositorio.

La calzada urbana usa un recorte de asfalto agrietado del atlas
`texturas nuevas/texturas_calles_europa_unity/01_paso_peatonal_alcantarilla_adoquin_flechas.png`,
con repetición en espejo para evitar costuras. Genéralo antes de compilar:

```bash
python3 analysis/prepare_road_texture.py \
  --input "texturas nuevas/texturas_calles_europa_unity/01_paso_peatonal_alcantarilla_adoquin_flechas.png" \
  --output work/game/ECDS/Assets/StreamingAssets/Textures/ECDS_Road_Asphalt.png
```

En `MTL_Road_01` no se aplican las máscaras ni el atlas de marcas: la malla de
carretera no comparte una UV compatible con esas capas y al mezclarlas la superficie
se teñía de verde/rojo. Para la escena urbana sin `StartPoint`, el remake añade
una superposición local de carril bus/ciclovía (del atlas
`03_carril_bus_ciclovia.png`) y un cruce peatonal geométrico, alineados con el eje
de `M_Road-City_New`. Es una composición de prueba cerca del spawn, no un decal
autorado para todas las intersecciones; la acera táctil y la colocación final
siguen pendientes de ajustar en el Player.

El paquete `texturas_edificios_rampas_accesorios_4K_unity/` contiene atlas de albedo,
normales y roughness, pero no incluye las mallas ni sus UV. Se conservan fuera de
`StreamingAssets` hasta asociarlos con geometría compatible: asignarlos a los materiales
actuales sin remapeo deformaría fachadas, rampas y accesorios.

El paquete `texturas_vehiculo_4K_unity/` es un atlas E30 con albedo, normales y
smoothness. El coche `car_043` usa mapas separados de carrocería, detalles, flares e
interior; no se sustituye su material por el atlas completo mientras no se confirme que
sus UV coinciden.

## Ciudad ortogonal opcional

El archivo Blender `ciudadortogonal.26.blend` se exporta como un modelo FBX con
sus texturas empaquetadas y un `StartPoint` en una calle. Esto conserva las UV
originales de calles, veredas, fachadas y objetos; no se reutilizan sus atlas
sobre las mallas del mapa original, donde podrían quedar mal alineados.

```bash
blender --background --python ../analysis/export_city_orthogonal.py -- \
  --input /ruta/ciudadortogonal.26.blend \
  --output ../work/game/ECDS/Assets/Resources/CityOrtogonal
```

Recompila el player y ejecuta el modo opcional con:

```bash
./build_slice.sh
./run_slice.sh -cityortho
```

Sin `-cityortho`, el juego sigue cargando `LA_02_SceneCITY` desde los bundles.
El modelo alternativo utiliza los vehículos, controles, cámara y shaders
compatibles del remake.
