#!/usr/bin/env python3
"""Build systems map + key class signature extracts for the phase-1 report."""
import os, re, json, collections

ROOT = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(ROOT, "out", "inventory")
lines = open(os.path.join(ROOT, "out", "il2cpp2", "dump.cs"), encoding="utf-8", errors="replace").read().splitlines()
types = json.load(open(os.path.join(OUT, "il2cpp_types.json")))["types"]

game = [t for t in types if t["assembly"].startswith("Assembly-CSharp")]

GROUPS = {
    "Vehículo / física": ["Vehicle", "CarStatus", "CarController", "Wheel", "Engine", "Gear", "Nitro", "Suspension", "Drift", "Bike", "Moto", "Arcade"],
    "Tráfico / IA / mundo": ["Traffic", "Pedestrian", "Police", "AI", "Spawner", "Waypoint", "Crashable", "Hitable", "Beacon", "Environment"],
    "Misiones / modos": ["Mission", "Challenge", "Minigame", "ActionPhase", "Race", "Quest", "Chapter", "Objective", "FreeRoam", "Trial", "Radar"],
    "Garaje / coches / economía": ["Garage", "CarInfo", "Upgrade", "Skin", "Customiz", "Economy", "Currency", "Shop", "Purchase", "InApp", "Reward", "PlayerInfo", "Level"],
    "UI / HUD": ["UI", "HUD", "Menu", "Popup", "Toast", "Topbar", "Joystick", "Button", "Panel", "Screen", "Navigation", "Settings"],
    "Cámara / input": ["Camera", "Input", "Steer", "Touch", "Joystick", "Accelerometer"],
    "Guardado / datos": ["Save", "Profile", "Data", "DAO", "Serializ", "PlayerPrefs", "Cloud"],
    "Multijugador / red": ["Net", "Multiplayer", "Network", "Client", "Server", "Lobby", "Room", "Sync"],
    "Audio": ["Audio", "Sound", "Music", "Sfx"],
    "Rendimiento / bundles": ["Performance", "Quality", "LOD", "Bundle", "Asset", "Scene", "Resources", "Memory", "Pool"],
    "Monetización / SDK": ["Ad", "Analytics", "Firebase", "Sentry", "Attribution", "Consent", "Privacy"],
}

TOKEN_RE = re.compile(r"[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+")

def matches(t, kws):
    toks = [x.lower() for x in TOKEN_RE.findall(t["name"])]
    return any(tok.startswith(k.lower()) for tok in toks for k in kws)

seen = set()
md = ["# Mapa de sistemas (Assembly-CSharp)\n"]
for g, kws in GROUPS.items():
    hits = [t for t in game if matches(t, kws) and t["kind"] == "class"]
    # dedupe and rank by method count
    uniq = {}
    for t in hits:
        uniq[(t["namespace"], t["name"])] = t
    hits = sorted(uniq.values(), key=lambda t: -t["methods"])
    seen.update((t["namespace"], t["name"]) for t in hits)
    md.append(f"\n## {g}  ({len(hits)} clases)\n")
    md.append("| Clase | Namespace | Métodos | Campos |\n|---|---|---:|---:|")
    for t in hits[:40]:
        md.append(f"| {t['name']} | {t['namespace']} | {t['methods']} | {t['fields']} |")

open(os.path.join(OUT, "systems.md"), "w").write("\n".join(md) + "\n")

# --- detailed signatures -------------------------------------------------
targets = ["VehicleController", "ArcadeBikeControllerPro", "TSTrafficAI", "TSTrafficSpawner",
           "ActionPhaseLogic", "ManagerSaveGame", "EconomyManager", "InAppsManager", "UIGarage",
           "UIGameMode", "UIHUD", "Minigame", "MinigameRacing", "ManagerScenes", "PlayerInfo_DAO",
           "CarInfo_DAO", "VehicleCamera", "VehicleStatus_ActionPhase", "Customizator",
           "QuestsManager", "PerformanceManager", "NetVehicleController", "ManagerBundles",
           "CarStatus", "VehicleNitro", "TSTrafficLight", "UI_MinigameResults", "GarageCar"]
out = []
found = set()
i = 0
while i < len(lines):
    m = re.search(r"(?:class|struct) (\w+)[^\n]*?// TypeDefIndex: (\d+)", lines[i])
    if m and m.group(1) in targets and m.group(1) not in found:
        name = m.group(1)
        found.add(name)
        ns = ""
        for j in range(i, max(0, i - 10), -1):
            mm = re.match(r"// Namespace: (.*)", lines[j])
            if mm:
                ns = mm.group(1)
                break
        out.append(f"\n### {ns}.{name}  (TypeDefIndex {m.group(2)})\n```csharp")
        depth = 0
        started = False
        for k in range(i, min(len(lines), i + 600)):
            s = lines[k]
            if "{" in s:
                depth += s.count("{")
                started = True
            if "}" in s:
                depth -= s.count("}")
            st = s.strip()
            if k > i and (st.startswith("// Methods") or re.match(r"^\t(public|private|protected|internal|static).*[;{]", s)):
                if st.startswith("//"):
                    out.append(st)
                else:
                    out.append(st[:200])
            if started and depth <= 0:
                break
        out.append("```")
        i = k
    i += 1

open(os.path.join(OUT, "key_classes.md"), "w").write("# Clases clave\n" + "\n".join(out) + "\n")
print("systems.md groups:", len(GROUPS), "key classes found:", sorted(found))
