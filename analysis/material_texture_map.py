#!/usr/bin/env python3
"""Extrae el mapeado real de texturas de Unity desde los AssetBundles.

En Unity cada Material guarda en `m_SavedProperties.m_TexEnvs` las referencias
(PPtr) a sus texturas. Este script las resuelve y escribe un JSON con el mapeo
exacto material -> texturas difusas, normales y capas de calzada, para que el
remake asigne las mismas texturas que el juego original en vez de adivinar.

Uso:
    python3 analysis/material_texture_map.py <dir_bundles> <salida.json>
"""
import json
import os
import sys

import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"

# Propiedades de textura que interesan (orden de preferencia para la difusa).
MAIN_PROPS = ["_MainTex", "_BaseMap", "_BaseColorMap", "_Albedo", "_Diffuse"]
NORMAL_PROPS = ["_BumpMap", "_NormalMap", "_DetailNormalMap"]
NON_DIFFUSE_MARKERS = (
    "bump", "normal", "mask", "lm_", "lightmap", "occlusion", "blend",
    "flowmap", "brush", "skybox", "cubemap", "reflection", "environment",
    "noise", "font", "sdf",
)

# Este shader guarda el albedo de la carrocería en _OcclusionTex.
MANUAL_MAIN_TEXTURES = {
    "MTL_Car_043_Body_DMW_N3_01": "TL_Car_043_Body_DMW_N3_D",
}


def is_diffuse(prop, texture):
    """Reject data maps that a simple diffuse replacement shader cannot use."""
    low_prop = prop.lower()
    low_texture = texture.lower().rsplit(".", 1)[0]
    if any(marker in low_prop for marker in NON_DIFFUSE_MARKERS):
        return False
    if low_texture == "tl_terrain_offroad_01_d":
        return False
    if any(marker in low_texture for marker in (
        "skybox", "cubemap", "reflection", "environment", "envmap",
        "noise", "font", "sdf",
    )):
        return False
    if any(low_texture.endswith(suffix) for suffix in
           ("_m", "_mask", "_n", "_normal", "_lm", "_soem", "_spec")):
        return False
    return "flowmap" not in low_texture


def prop_name(key):
    """UnityPy devuelve las claves de m_TexEnvs como (hash, nombre)."""
    if isinstance(key, (tuple, list)) and len(key) >= 2:
        return key[1]
    return str(key)


def resolve(pptr):
    if pptr is None:
        return None
    try:
        if getattr(pptr, "m_PathID", 0) == 0:
            return None
        obj = pptr.read()
        return getattr(obj, "m_Name", None)
    except Exception:
        return None


def read_material(obj):
    mat = obj.read()
    envs = {}
    sp = getattr(mat, "m_SavedProperties", None)
    if sp is not None and getattr(sp, "m_TexEnvs", None):
        for key, value in sp.m_TexEnvs:
            name = prop_name(key)
            tex = resolve(getattr(value, "m_Texture", None))
            if tex:
                envs[name] = tex

    main = None
    for p in MAIN_PROPS:
        if p in envs and is_diffuse(p, envs[p]):
            main = envs[p]
            break
    if main is None and envs:
        # Cualquier textura de color que no sea un mapa de datos puede servir de difusa.
        for k, v in envs.items():
            if is_diffuse(k, v):
                main = v
                break

    normal = None
    for p in NORMAL_PROPS:
        if p in envs:
            normal = envs[p]
            break

    colors = {}
    if sp is not None and getattr(sp, "m_Colors", None):
        for key, value in sp.m_Colors:
            name = prop_name(key)
            if name in ("_RColor", "_GColor", "_BColor"):
                colors[name] = {
                    "r": float(value.r),
                    "g": float(value.g),
                    "b": float(value.b),
                    "a": float(value.a),
                }

    result = {
        "main": main,
        "normal": normal,
        "blend": envs.get("_BlendTex"),
        "decals": envs.get("_Decals"),
        "queue": getattr(mat, "m_CustomRenderQueue", -1),
    }
    if all(name in colors for name in ("_RColor", "_GColor", "_BColor")):
        result.update({
            "hasRoadColors": True,
            "rColor": colors["_RColor"],
            "gColor": colors["_GColor"],
            "bColor": colors["_BColor"],
        })
    return result


def scan(bundle_dir):
    mapping = {}
    bundles = sorted(f for f in os.listdir(bundle_dir) if f.endswith(".bundle"))
    for bundle in bundles:
        path = os.path.join(bundle_dir, bundle)
        try:
            env = UnityPy.load(path)
        except Exception as exc:  # bundle corrupto o formato no soportado
            print(f"  ! {bundle}: {exc}")
            continue
        found = 0
        for obj in env.objects:
            if obj.type.name != "Material":
                continue
            try:
                info = read_material(obj)
            except Exception:
                continue
            try:
                mat = obj.read()
                name = getattr(mat, "m_Name", None)
            except Exception:
                continue
            if not name:
                continue
            if info["main"] or info["normal"] or info["blend"] or info["decals"]:
                mapping[name] = info
                found += 1
        print(f"  {bundle}: {found} materiales con textura")

    for material, texture in MANUAL_MAIN_TEXTURES.items():
        info = mapping.setdefault(material, {
                "main": None,
                "normal": None,
                "blend": None,
                "decals": None,
                "queue": -1,
        })
        info["main"] = texture

    return mapping


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 1
    bundle_dir, out_path = sys.argv[1], sys.argv[2]
    mapping = scan(bundle_dir)
    # Formato consumible por JsonUtility: objeto con una lista de entradas.
    entries = [{"name": k, **v} for k, v in sorted(mapping.items())]
    with open(out_path, "w", encoding="utf-8") as fh:
        json.dump({"materials": entries}, fh, ensure_ascii=False, indent=1)
    with_main = sum(1 for v in mapping.values() if v["main"])
    print(f"OK: {len(mapping)} materiales ({with_main} con textura difusa) -> {out_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
