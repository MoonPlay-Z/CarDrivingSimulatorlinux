using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Personalización de pintura: sustituye los materiales de carrocería por
    /// copias con shader Built-in Standard (conservando la textura original) y
    /// aplica el color elegido. También sirve para arreglar materiales GLES3.
    /// </summary>
    public static class CarPaint
    {
        public static int Apply(GameObject car, Color color)
        {
            if (car == null) return 0;

            var targets = new List<Renderer>();

            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
            {
                bool hasBody = false;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("body") || mn.Contains("paint"))
                    {
                        hasBody = true;
                    }
                }
                if (hasBody) targets.Add(r);
            }

            var standard = Shader.Find("Standard");
            int painted = 0;
            foreach (var r in targets)
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    string mn = src.name.ToLowerInvariant();
                    if (!mn.Contains("body") && !mn.Contains("paint")) continue;

                    Material nm = null;
                    if (src.HasProperty("_Color"))
                    {
                        src.color = color;
                        nm = src;
                        painted++;
                    }
                    else if (standard != null)
                    {
                        nm = new Material(standard);
                        Texture tex = null;
                        if (src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
                        if (tex == null) tex = TextureLibrary.GetForMaterial(src.name);
                        if (tex != null) nm.mainTexture = tex;
                        nm.color = color;
                        painted++;
                    }
                    else
                    {
                        nm = src;
                    }
                    mats[i] = nm;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }

            return painted;
        }
    }
}
