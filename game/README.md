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
| `Assets/Gameplay/FollowCamera.cs` | cámara de persecución con FOV dinámico |
| `Assets/Gameplay/SliceHud.cs` | velocidad, FPS y ayuda de teclas |
| `Assets/Editor/SliceSetup.cs` | crea `Boot.unity`, configura player Linux y compila |

## Bloqueo conocido

Los bundles son de Android (target 13); Unity Linux los rechaza. Mientras no se resuelva,
`Bootstrap` termina sin escena (pantalla negra + mensaje en log). Ver README principal.
