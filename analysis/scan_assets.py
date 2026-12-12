#!/usr/bin/env python3
"""Inventory scan of Unity assets in the APK (bundles + data.unity3d)."""
import os, sys, json, glob, collections, traceback
import UnityPy
UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"

ROOT = os.path.dirname(os.path.abspath(__file__))
APK = os.path.join(ROOT, "apk")
OUT = os.path.join(ROOT, "out", "inventory")
os.makedirs(OUT, exist_ok=True)

files = [os.path.join(APK, "assets/bin/Data/data.unity3d")]
files += sorted(glob.glob(os.path.join(APK, "assets/Bundles/*.bundle")))

report = {}
overall = collections.Counter()
name_index = collections.defaultdict(lambda: collections.Counter())

for path in files:
    rel = os.path.relpath(path, APK)
    entry = {"objects": {}, "containers": [], "errors": 0, "names": {}}
    try:
        env = UnityPy.load(path)
    except Exception as e:
        report[rel] = {"error": str(e)}
        continue
    # containers (asset paths exposed by the bundle)
    try:
        for k in env.container:
            entry["containers"].append(k)
    except Exception:
        pass
    try:
        for obj in env.objects:
            t = obj.type.name
            entry["objects"][t] = entry["objects"].get(t, 0) + 1
            overall[t] += 1
            if t in ("GameObject", "Texture2D", "Mesh", "Material", "AudioClip",
                     "AnimationClip", "Shader", "MonoBehaviour", "Sprite",
                     "SceneAsset", "Font", "TextAsset"):
                try:
                    data = obj.read()
                    name = getattr(data, "m_Name", None) or getattr(data, "name", None)
                    if name:
                        entry["names"].setdefault(t, [])
                        if len(entry["names"][t]) < 1000:
                            entry["names"][t].append(name)
                        name_index[t][name] += 1
                except Exception:
                    entry["errors"] += 1
    except Exception:
        entry["fatal"] = traceback.format_exc(limit=3)
    report[rel] = entry

summary = {
    "files": len(report),
    "object_types_total": dict(overall.most_common()),
    "per_file": report,
    "unique_names": {t: len(c) for t, c in name_index.items()},
}
with open(os.path.join(OUT, "asset_scan.json"), "w") as f:
    json.dump(summary, f, indent=1, ensure_ascii=False)

with open(os.path.join(OUT, "asset_names.json"), "w") as f:
    json.dump({t: sorted(c) for t, c in name_index.items()}, f, indent=1, ensure_ascii=False)

print("files:", len(report))
print("top object types:", overall.most_common(15))
print("unique names:", summary["unique_names"])
for rel, e in report.items():
    if "error" in e or "fatal" in e:
        print("ERR", rel, e.get("error") or e.get("fatal", "")[:200])
