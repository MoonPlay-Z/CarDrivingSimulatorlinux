#!/usr/bin/env python3
"""Parse Il2CppDumper dump.cs into structured stats for the remake inventory."""
import os, re, json, collections, sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DUMP = os.path.join(ROOT, "out", "il2cpp2", "dump.cs")
OUT = os.path.join(ROOT, "out", "inventory")
os.makedirs(OUT, exist_ok=True)

text = open(DUMP, encoding="utf-8", errors="replace").read()
lines = text.splitlines()

# --- image table -------------------------------------------------------
images = []
for ln in lines[:200]:
    m = re.match(r"// Image (\d+): (\S+) - (\d+)", ln)
    if m:
        images.append((int(m.group(1)), m.group(2), int(m.group(3))))
    elif images and not ln.startswith("//"):
        break
images.sort(key=lambda x: x[2])

def assembly_for(idx):
    cur = images[0][1] if images else "?"
    for _, name, start in images:
        if idx >= start:
            cur = name
        else:
            break
    return cur

# --- types -------------------------------------------------------------
decl_re = re.compile(
    r"^(?P<indent>\s*)(?P<mods>(?:public|internal|private|protected|sealed|abstract|static|partial|readonly|ref|unsafe|\s)*)"
    r"(?P<kind>class|struct|enum|interface)\s+(?P<name>[^\s:{(]+)")
ns_re = re.compile(r"^// Namespace: (.*)$")
idx_re = re.compile(r"// TypeDefIndex: (\d+)")

types = []
ns = ""
pending_decl = None
for i, ln in enumerate(lines):
    m = ns_re.match(ln)
    if m:
        ns = m.group(1).strip()
        continue
    if "// TypeDefIndex:" in ln and pending_decl is None:
        pending_decl = ln
        # declaration may be the same line (normal) or previous lines (multi-line generics)
        j = i
        decl = ln
        while not decl_re.search(decl) and j > 0:
            j -= 1
            decl = lines[j] + " " + decl
        dm = decl_re.search(decl)
        im = idx_re.search(ln)
        if dm and im:
            types.append({
                "index": int(im.group(1)),
                "namespace": ns,
                "kind": dm.group("kind"),
                "name": dm.group("name"),
                "decl": decl.strip()[:300],
                "start_line": j,
                "end_line": i,
            })
        pending_decl = None

# assign body ranges: from declaration line to next type start
types.sort(key=lambda t: t["start_line"])
for k, t in enumerate(types):
    t["end"] = types[k + 1]["start_line"] if k + 1 < len(types) else len(lines)

method_re = re.compile(r"^[\t ]+(?:public|private|protected|internal|static|virtual|override|sealed|extern|unsafe|\s)+[\w<>\[\],\.\?&@]+\s+[\w<>\[\],\.]+\([^;{}]*\)\s*(?:\{\s*\}|\{|;)\s*$")
field_re = re.compile(r"^[\t ]+(?:public|private|protected|internal|static|readonly|volatile|\s)+[\w<>\[\],\.\?&@]+\s+[\w<>\[\],\.]+\s*;\s*(?://.*)?$")

for t in types:
    body = lines[t["start_line"]:t["end"]]
    methods = 0
    fields = 0
    props = 0
    for ln in body:
        if method_re.match(ln):
            methods += 1
        elif field_re.match(ln):
            fields += 1
        elif re.match(r"^[\t ]+(?:public|private|protected|internal).*\bget\b", ln):
            props += 1
    t["methods"] = methods
    t["fields"] = fields
    t["props"] = props
    t["assembly"] = assembly_for(t["index"])

by_ns = collections.Counter()
meth_ns = collections.Counter()
by_asm = collections.Counter()
for t in types:
    by_ns[t["namespace"] or "(global)"] += 1
    meth_ns[t["namespace"] or "(global)"] += t["methods"]
    by_asm[t["assembly"]] += 1

# --- export ------------------------------------------------------------
data = {
    "images": images,
    "type_count": len(types),
    "namespaces": by_ns.most_common(),
    "namespaces_by_methods": meth_ns.most_common(40),
    "assemblies": by_asm.most_common(),
    "types": [{k: t[k] for k in ("index", "namespace", "kind", "name", "methods", "fields", "props", "assembly")}
              for t in types],
}
json.dump(data, open(os.path.join(OUT, "il2cpp_types.json"), "w"), indent=1, ensure_ascii=False)

# full markdown index of game (Assembly-CSharp*) types
game = [t for t in types if t["assembly"].startswith("Assembly-CSharp")]
with open(os.path.join(OUT, "game_types.tsv"), "w") as f:
    f.write("namespace\tname\tkind\tmethods\tfields\tassembly\n")
    for t in sorted(game, key=lambda x: (-x["methods"], x["namespace"], x["name"])):
        f.write(f"{t['namespace']}\t{t['name']}\t{t['kind']}\t{t['methods']}\t{t['fields']}\t{t['assembly']}\n")

print("types:", len(types))
print("assemblies:", by_asm.most_common(10))
print("top namespaces by methods:", meth_ns.most_common(12))
print("Assembly-CSharp types:", len(game))
