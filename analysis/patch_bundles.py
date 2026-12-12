#!/usr/bin/env python3
"""Reescribe la plataforma destino de los AssetBundles Android (13) a Linux (24).

Unity rechaza cargar bundles construidos para otro build target. El contenido
(mallas, texturas, materiales) es el mismo; solo hay que corregir la cabecera
del SerializedFile para poder probar la carga en el player Linux.

Uso: patch_bundles.py <dir_entrada> <dir_salida>
"""
import os
import sys
import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"
TARGET_LINUX64 = 24  # BuildTarget.StandaloneLinux64


def patch_bundle(src, dst):
    env = UnityPy.load(src)
    patched = 0
    for name, f in env.files.items():
        inner = getattr(f, "files", None)
        if inner is None:
            continue
        for sf_name, sf in inner.items():
            try:
                if sf.target_platform != TARGET_LINUX64:
                    sf.target_platform = TARGET_LINUX64
                    patched += 1
            except Exception as exc:
                print("  ! no se pudo parchear", sf_name, exc)
        # Environment.save solo escribe los ficheros marcados como cambiados
        if hasattr(f, "mark_changed"):
            f.mark_changed()
        else:
            f.is_changed = True
    os.makedirs(os.path.dirname(dst) or ".", exist_ok=True)
    env.save(pack="lz4", out_path=os.path.dirname(dst) or ".")
    # env.save usa el nombre original del archivo; se renombra si hace falta
    produced = os.path.join(os.path.dirname(dst) or ".", os.path.basename(src))
    if produced != dst and os.path.exists(produced):
        os.replace(produced, dst)
    return patched


def main():
    src_dir, dst_dir = sys.argv[1], sys.argv[2]
    total = 0
    for name in sorted(os.listdir(src_dir)):
        if not name.endswith(".bundle"):
            continue
        src = os.path.join(src_dir, name)
        dst = os.path.join(dst_dir, name)
        n = patch_bundle(src, dst)
        total += n
        print(f"{name:34s} serialized files parcheados: {n}")
    print("total:", total)


if __name__ == "__main__":
    main()
