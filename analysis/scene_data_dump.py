#!/usr/bin/env python3
"""Exporta los MonoBehaviour con datos de gameplay de un bundle a JSON legible.

Uso: python scene_data_dump.py <bundle> <out.json> [Clase1 Clase2 ...]
"""
import sys, json, collections
import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"

DEFAULT_CLASSES = [
    "TSTrafficSpawner", "TSTrafficAI", "TSTrafficLight", "AIM_WaypointElement",
    "AIM_TrialSpawnSensor", "AIM_CrashableObject", "SetLightmapsManually",
    "ImmersiveAd", "LodSwitcherSpawner", "PropParkingPositionLogic",
]


def clean(v, depth=0):
    if depth > 6:
        return "..."
    if isinstance(v, dict):
        return {k: clean(x, depth + 1) for k, x in v.items() if not k.startswith("m_")}
    if isinstance(v, list):
        return [clean(x, depth + 1) for x in v[:200]]
    if isinstance(v, (int, float, str, bool)) or v is None:
        return v
    return str(v)


def main():
    bundle, out = sys.argv[1], sys.argv[2]
    wanted = sys.argv[3:] or DEFAULT_CLASSES
    env = UnityPy.load(bundle)
    scripts = {}
    for o in env.objects:
        if o.type.name == "MonoScript":
            try:
                d = o.read()
                scripts[o.path_id] = d.m_ClassName
            except Exception:
                pass

    result = collections.defaultdict(list)
    for o in env.objects:
        if o.type.name != "MonoBehaviour":
            continue
        try:
            tree = o.read_typetree()
        except Exception:
            continue
        cls = scripts.get(tree.get("m_Script", {}).get("m_PathID"), "?")
        if cls not in wanted:
            continue
        result[cls].append(clean(tree))

    with open(out, "w") as fh:
        json.dump({k: v for k, v in result.items()}, fh, indent=1, ensure_ascii=False)
    print({k: len(v) for k, v in result.items()})


if __name__ == "__main__":
    main()
