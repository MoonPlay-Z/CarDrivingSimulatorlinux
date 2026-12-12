#!/usr/bin/env python3
"""Print a depth-limited hierarchy outline of a Unity AssetBundle scene / prefab set."""
import sys, json, os, collections
import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"


def load(path):
    env = UnityPy.load(path)
    types = {obj.path_id: obj.type.name for obj in env.objects}
    go, tr = {}, {}
    for obj in env.objects:
        t = obj.type.name
        if t == "GameObject":
            d = obj.read()
            go[obj.path_id] = (d.m_Name, [types.get(c.component.path_id, "?") for c in (d.m_Component or [])])
        elif t in ("Transform", "RectTransform"):
            d = obj.read()
            tr[obj.path_id] = (
                d.m_GameObject.path_id if d.m_GameObject else 0,
                d.m_Father.path_id if d.m_Father else 0,
                [c.path_id for c in (d.m_Children or [])],
            )
    return go, tr


def outline(go, tr, maxdepth=2, maxchildren=40):
    children_of = collections.defaultdict(list)
    for pid, (g, f, ch) in tr.items():
        children_of[f].append(pid)
    roots = [pid for pid, (g, f, ch) in tr.items() if f == 0 and g in go]
    lines = []

    def walk(pid, depth):
        g = tr[pid][0]
        if g not in go:
            return
        name, comps = go[g]
        interesting = [c for c in comps if c not in ("Transform", "RectTransform", "MeshFilter", "MeshRenderer")]
        lines.append(f"{'  ' * depth}{name}  [{', '.join(comps)}]")
        if depth >= maxdepth:
            k = len(children_of[pid])
            if k:
                lines.append(f"{'  ' * (depth + 1)}... {k} children")
            return
        kids = children_of[pid][:maxchildren]
        for kid in kids:
            walk(kid, depth + 1)
        if len(children_of[pid]) > maxchildren:
            lines.append(f"{'  ' * (depth + 1)}... {len(children_of[pid]) - maxchildren} more")

    for r in roots:
        walk(r, 0)
    return lines


if __name__ == "__main__":
    path = sys.argv[1]
    depth = int(sys.argv[2]) if len(sys.argv) > 2 else 2
    out = sys.argv[3] if len(sys.argv) > 3 else "/dev/stdout"
    go, tr = load(path)
    lines = outline(go, tr, depth)
    with open(out, "w") as fh:
        fh.write("\n".join(lines) + "\n")
    print(f"{os.path.basename(path)}: {len(go)} GameObjects -> {out} ({len(lines)} lines)")
