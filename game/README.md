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
| `Assets/Gameplay/FollowCamera.cs` | cámara con vistas de persecución, capó, parachoques e interior |
| `Assets/Gameplay/SliceHud.cs` | velocidad, FPS, cámara activa y ayuda de controles |
| `Assets/Gameplay/MaterialFixer.cs` | sustituye shaders GLES incompatibles, conserva mezclas de calzada y oculta anuncios sin contenido |
| `Assets/Gameplay/TextureLibrary.cs` | asigna texturas extraídas a materiales, mejora el detalle del asfalto y genera césped de respaldo |
| `Assets/Gameplay/WorldColliders.cs` | usa MeshCollider solo en superficies transitables y cajas aproximadas en estructuras |
| `Assets/Gameplay/WeatherController.cs` | alterna cielo despejado, nublado y lluvia con `F6` |
| `Assets/Resources/ECDSWorldReplacement.shader` | renderiza materiales de mundo y mezcla de capas de calzada |
| `Assets/Resources/ECDSSky.shader` | cielo procedural con nubosidad animada |
| `Assets/Gameplay/CarGarage.cs` | carga `remotefile_garage.json` (garaje) y mapea car_id -> prefab de coche |
| `Assets/Gameplay/SliceCarMenu.cs` | menú de selección de carros (OnGUI, ratón o teclas 1..9) |
| `Assets/Editor/SliceSetup.cs` | crea `Boot.unity`, configura player Linux y compila |

## Culling de cámara

Unity ya descarta mallas fuera del frustum y el shader `ECDSWorldReplacement` usa
`Cull Back` para no dibujar caras traseras en materiales opacos; solo cristales e
interiores son de doble cara. La cámara fuerza `useOcclusionCulling` para usar los
datos de oclusión horneados si la escena del bundle los incluye. El culling por
oclusores necesita datos horneados en el Editor; no se genera en tiempo de juego.
No se añaden raycasts por renderer porque duplicarían el culling nativo y podrían
costar más CPU que lo que ahorran.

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
`C` para alternar cámara y `R` para volver al punto de aparición. En mando:
`A` freno de mano, `B` freno, `LB` cámara y `Start` reinicio. `P` activa o
desactiva el piloto automático; cualquier control de conducción lo cancela.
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
