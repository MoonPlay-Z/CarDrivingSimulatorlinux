#!/usr/bin/env python3
"""Extract textures, sprites, audio, text assets and the MonoScript map."""
import os, re, json, glob, collections, traceback
import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.71f1"

ROOT = os.path.dirname(os.path.abspath(__file__))
APK = os.path.join(ROOT, "apk")
OUT = os.path.join(ROOT, "out")
EXP = os.path.join(OUT, "export")
INV = os.path.join(OUT, "inventory")
os.makedirs(INV, exist_ok=True)

ONLY = os.environ.get("ONLY_BUNDLE")  # optional filter for testing
files = [os.path.join(APK, "assets/bin/Data/data.unity3d")]
files += sorted(glob.glob(os.path.join(APK, "assets/Bundles/*.bundle")))
if ONLY:
    files = [f for f in files if ONLY in f]

safe = lambda s: re.sub(r'[^A-Za-z0-9._ -]+', '_', s)[:120]
scripts = collections.defaultdict(lambda: {"class": "", "namespace": "", "assembly": ""})
mono_rows = []
counts = collections.Counter()

for path in files:
    bundle = os.path.splitext(os.path.basename(path))[0]
    bdir = os.path.join(EXP, bundle)
    try:
        env = UnityPy.load(path)
    except Exception as e:
        print("LOAD FAIL", bundle, e)
        continue
    for obj in env.objects:
        t = obj.type.name
        try:
            if t == "MonoScript":
                d = obj.read()
                cls = getattr(d, "m_ClassName", "") or ""
                ns = getattr(d, "m_Namespace", "") or ""
                asm = getattr(d, "m_AssemblyName", "") or ""
                if cls:
                    mono_rows.append({"bundle": bundle, "class": cls, "namespace": ns, "assembly": asm})
                    counts["monoscript"] += 1
            elif t in ("Texture2D", "Sprite"):
                d = obj.read()
                name = d.m_Name or f"{t}_{obj.path_id}"
                ext = "png"
                sub = "sprites" if t == "Sprite" else "textures"
                outdir = os.path.join(bdir, sub)
                os.makedirs(outdir, exist_ok=True)
                img = d.image
                if img:
                    fp = os.path.join(outdir, safe(name) + "." + ext)
                    if not os.path.exists(fp):
                        img.save(fp)
                        counts[t.lower()] += 1
            elif t == "AudioClip":
                d = obj.read()
                name = d.m_Name or f"audio_{obj.path_id}"
                outdir = os.path.join(bdir, "audio")
                os.makedirs(outdir, exist_ok=True)
                try:
                    samples = d.samples
                except Exception:
                    samples = {}
                for sname, sdata in samples.items():
                    fp = os.path.join(outdir, safe(name) + ".wav")
                    if not os.path.exists(fp):
                        with open(fp, "wb") as f:
                            f.write(sdata)
                        counts["audio"] += 1
            elif t == "TextAsset":
                d = obj.read()
                name = d.m_Name or f"text_{obj.path_id}"
                outdir = os.path.join(bdir, "text")
                os.makedirs(outdir, exist_ok=True)
                raw = getattr(d, "m_Script", None)
                if isinstance(raw, str):
                    raw = raw.encode("utf-8", "surrogatepass")
                if raw:
                    ext = "bytes"
                    head = raw[:400].decode("utf-8", "ignore")
                    if not any(ord(c) < 9 for c in head) and head.isprintable():
                        ext = "txt"
                    fp = os.path.join(outdir, safe(name) + "." + ext)
                    if not os.path.exists(fp):
                        open(fp, "wb").write(raw)
                        counts["text"] += 1
        except Exception:
            counts["errors"] += 1
    print("done", bundle, dict(counts))

with open(os.path.join(INV, "monoscripts.json"), "w") as f:
    json.dump(mono_rows, f, indent=1, ensure_ascii=False)
print("TOTAL", dict(counts))
