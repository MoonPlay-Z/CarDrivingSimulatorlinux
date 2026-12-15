using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ECDS
{
    /// <summary>
    /// Los shaders de los bundles son GLES3 y el player Linux no los compila
    /// (todo se ve magenta) y sus texturas son ETC, que el player de escritorio
    /// no decodifica. Este componente:
    ///   1. Asigna a cada material original la textura PNG extraída del APK que
    ///      Unity guarda en su mapeado (TextureLibrary).
    ///   2. Sustituye el material por una copia con shader compatible con el
    ///      player Linux, conservando las capas de mezcla de calzadas.
    /// </summary>
    public static class MaterialFixer
    {
        static int s_textures, s_noTexture, s_withMainTex, s_withoutMainTex;
        static readonly List<string> s_noMainTexNames = new List<string>();
        static readonly Dictionary<string, float> s_noTextureArea = new Dictionary<string, float>();

        public static int Fix()
        {
            return Fix(null);
        }

        /// <summary>Arregla los materiales de todo el mundo o solo de un objeto.</summary>
        public static int Fix(GameObject root)
        {
            var diffuse = Shader.Find("Legacy Shaders/Diffuse");
            var transparent = Shader.Find("Legacy Shaders/Transparent/Diffuse");
            if (diffuse == null) diffuse = Shader.Find("Standard");
            if (transparent == null) transparent = diffuse;
            var cutout = Resources.Load<Shader>("ECDSCutout");
            if (cutout == null) cutout = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse");
            if (cutout == null) cutout = transparent;
            var worldReplacement = Resources.Load<Shader>("ECDSWorldReplacement");
            if (worldReplacement == null) worldReplacement = Shader.Find("ECDS/WorldReplacement");

            var cache = new Dictionary<string, Material>();
            int scanned = 0, replaced = 0, renderersChanged = 0, skyDomes = 0, hidden = 0, textured = 0;
            s_textures = 0;
            s_noTexture = 0;
            s_withMainTex = 0;
            s_withoutMainTex = 0;
            s_noMainTexNames.Clear();
            s_noTextureArea.Clear();

            IEnumerable<Renderer> renderers = root != null
                ? (IEnumerable<Renderer>)root.GetComponentsInChildren<Renderer>(true)
                : Object.FindObjectsOfType<Renderer>(true);

            foreach (var r in renderers)
            {
                if (r == null) continue;

                // Mallas de apoyo del coche: sombra falsa y casco de colisión.
                // El original las usa como ayudas y aquí se veían como una caja
                // negra bajo la carrocería.
                if (root != null)
                {
                    string goName = r.gameObject.name.ToLowerInvariant();
                    if (goName.Contains("shadowform") || goName.Contains("shadowplane") ||
                        goName.Contains("blobshadow") || goName.Contains("collider") ||
                        goName.Contains("flare") || goName.Contains("watersplash") ||
                        goName.Contains("waterwake"))
                    {
                        r.enabled = false;
                        continue;
                    }
                }

                // Planos "fade" de los LODGroup y fondos inmersivos: el juego
                // original los difumina por script (no recuperable). Sin script
                // se veían como enormes triángulos negros y blancos sobre las
                // fachadas, así que se ocultan.
                string objName = r.gameObject.name.ToLowerInvariant();
                bool largeMinimapOverlay = r.bounds.size.sqrMagnitude > 400f;
                bool immersiveAd = false;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    if (t.name.ToLowerInvariant().Contains("immersivead"))
                    {
                        immersiveAd = true;
                        break;
                    }
                }
                bool hide = immersiveAd || objName.Contains("fade") ||
                            objName.Contains("immersive_activebackground") ||
                            IsUnsupportedMobileAdName(objName) ||
                            (root == null && (objName.StartsWith("m_minimap_") ||
                             (objName == "sprites-minimap-overlay" && largeMinimapOverlay)));
                if (!hide)
                {
                    foreach (var mm in r.sharedMaterials)
                    {
                        if (mm == null) continue;
                        string materialName = mm.name.ToLowerInvariant();
                        if (materialName.Contains("fade") ||
                            materialName.Contains("immersive_activebackground") ||
                            IsUnsupportedMobileAdName(materialName) ||
                            (root == null && (materialName.StartsWith("mt_minimap_") ||
                             (materialName == "sprites-minimap-overlay" && largeMinimapOverlay))))
                        {
                            hide = true;
                            break;
                        }
                    }
                }
                if (hide)
                {
                    hidden++;
                    r.enabled = false;
                    r.forceRenderingOff = true;
                    // Los renderers están dentro de batches estáticos cocidos en
                    // el bundle: desactivarlos no basta. Se hace invisible su
                    // material (alfa 0 + textura transparente), que es lo único
                    // que afecta al batch ya combinado.
                    foreach (var mm in r.sharedMaterials) HideMaterial(mm);
                    continue;
                }

                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    scanned++;

                    string lowName = src.name.ToLowerInvariant();
                    string shName = src.shader != null ? src.shader.name.ToLowerInvariant() : "";

                    // Cielo: mejor desactivar el domo que pintarlo de gris.
                    if (!src.name.EndsWith("(Built-in)") &&
                        (lowName.Contains("sky") || shName.Contains("sky")))
                    {
                        r.enabled = false;
                        HideMaterial(src);
                        skyDomes++;
                        changed = true;
                        break;
                    }

                    // Planos de sombra falsos del coche: no deben renderizarse.
                    if (lowName.Contains("invisibleshadow") || lowName.Contains("shadowcaster"))
                    {
                        r.enabled = false;
                        HideMaterial(src);
                        changed = true;
                        break;
                    }

                    if (src.name.EndsWith("(Built-in)")) continue;

                    bool interior = root != null && IsInteriorName(r.gameObject.name + " " + src.name);
                    bool hasMainTex = src.HasProperty("_MainTex");
                    if (hasMainTex) s_withMainTex++;
                    else
                    {
                        s_withoutMainTex++;
                        if (s_noMainTexNames.Count < 10) s_noMainTexNames.Add(src.name);
                    }

                    var libTex = TextureLibrary.GetForMaterial(src.name);
                    var blendTex = TextureLibrary.GetForMaterialProperty(src.name, "_BlendTex");
                    var decalsTex = TextureLibrary.GetForMaterialProperty(src.name, "_Decals");
                    if (libTex != null)
                    {
                        if (hasMainTex) src.SetTexture("_MainTex", libTex);
                        else src.mainTexture = libTex;
                        textured++;
                    }
                    else
                    {
                        float area = Mathf.Max(1f, r.bounds.size.x * r.bounds.size.z);
                        s_noTextureArea.TryGetValue(src.name, out float acc);
                        s_noTextureArea[src.name] = acc + area;
                    }

                    if (blendTex != null && src.HasProperty("_BlendTex"))
                        src.SetTexture("_BlendTex", blendTex);
                    if (decalsTex != null && src.HasProperty("_Decals"))
                        src.SetTexture("_Decals", decalsTex);

                    string key = src.name + (interior ? " (Interior)" : "");
                    bool staticBatch = root == null && r.isPartOfStaticBatch;
                    if (!cache.TryGetValue(key, out var nm))
                    {
                        nm = Build(src, diffuse, transparent, cutout, worldReplacement,
                                   libTex, blendTex, decalsTex, interior);
                        cache[key] = nm;
                    }
                    if (staticBatch && worldReplacement != null)
                    {
                        // El batch cocido conserva la referencia al material original,
                        // no a la copia asignada en sharedMaterials.
                        src.shader = worldReplacement;
                        src.CopyPropertiesFromMaterial(nm);
                    }
                    mats[i] = nm;
                    changed = true;
                    replaced++;
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    renderersChanged++;
                }
            }

            if (root == null)
            {
                var top = new List<KeyValuePair<string, float>>(s_noTextureArea);
                top.Sort((a, b) => b.Value.CompareTo(a.Value));
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < top.Count && i < 12; i++)
                    sb.Append(top[i].Key).Append("(").Append((int)top[i].Value).Append("m2) ");
                Debug.Log("[ECDS] MaterialFixer: " + scanned + " materiales, " + replaced +
                          " reemplazados en " + renderersChanged + " renderers, " + cache.Count +
                          " únicos | ocultos " + hidden + " | con PNG " + textured + " | _MainTex " + s_withMainTex +
                          "/" + s_withoutMainTex + " | cielos off " + skyDomes +
                          " | sin textura por área: " + sb);
                if (s_noMainTexNames.Count > 0)
                    Debug.Log("[ECDS] MaterialFixer sin _MainTex: " + string.Join(", ", s_noMainTexNames));
                TextureLibrary.LogStats();
            }
            else
            {
                Debug.Log("[ECDS] MaterialFixer coche: " + scanned + " materiales, " + replaced +
                          " reemplazados, " + cache.Count + " únicos | con PNG " + textured);
            }
            return replaced;
        }

        static bool IsUnsupportedMobileAdName(string name)
        {
            return name.Contains("anzuad") || name.Contains("gadsme") ||
                   name.Contains("unregisteredoverlay") || name.Contains("video 16:9");
        }

        static bool IsInteriorName(string value)
        {
            string low = value.ToLowerInvariant();
            return low.Contains("interior") || low.Contains("dashboard") ||
                   low.Contains("dash") || low.Contains("seat") ||
                   low.Contains("steering") || low.Contains("cockpit") ||
                   low.Contains("carpet") || low.Contains("leather") ||
                   low.Contains("console") || low.Contains("instrument");
        }

        static Texture2D transparentTex;

        /// <summary>Hace invisible un material incluso dentro de un batch estático.</summary>
        static void HideMaterial(Material m)
        {
            if (m == null) return;
            Color c = Color.clear;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_MainTex"))
            {
                if (transparentTex == null)
                {
                    transparentTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    transparentTex.SetPixel(0, 0, Color.clear);
                    transparentTex.Apply();
                }
                m.SetTexture("_MainTex", transparentTex);
            }
        }

        static Material Build(Material src, Shader diffuse, Shader transparent, Shader cutout,
                              Shader worldReplacement, Texture libTex, Texture blendTex,
                              Texture decalsTex, bool interior)
        {
            string low = src.name.ToLowerInvariant();
            // Transparencia SOLO por nombre: la cola de render de los bundles no
            // es fiable (ruedas y piezas opacas venían en cola transparente y se
            // veían como plástico azulado translúcido).
            bool glass = low.Contains("glass") || low.Contains("window");
            bool alpha = glass ||
                         low.Contains("alpha") || low.Contains("transpar") ||
                         low.Contains("leaf") || low.Contains("foliage") ||
                         low.Contains("fence") || low.Contains("railing") ||
                         low.Contains("chain") || low.Contains("flag") ||
                         low.Contains("water") || low.Contains("smoke") ||
                         low.Contains("shadow") || low.Contains("reflection") ||
                         low.Contains("decal");
            bool cut = TextureLibrary.IsCutout(src.name) && !low.Contains("glass") && !low.Contains("window");
            bool useWorldReplacement = worldReplacement != null;
            var shader = useWorldReplacement ? worldReplacement : (cut ? cutout : (alpha ? transparent : diffuse));
            var nm = new Material(shader)
            {
                name = src.name + " (Built-in)"
            };

            Texture tex = libTex;
            if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
            if (tex != null && !TextureLibrary.IsDiffuseTextureName(tex.name)) tex = null;
            if (tex != null)
            {
                nm.SetTexture("_MainTex", tex);
                if (src.HasProperty("_MainTex"))
                {
                    nm.mainTextureScale = src.GetTextureScale("_MainTex");
                    nm.mainTextureOffset = src.GetTextureOffset("_MainTex");
                }
                if (TextureLibrary.IsCityRoadMaterial(src.name) &&
                    tex.name == "ECDS_Road_Asphalt")
                    nm.mainTextureScale = src.HasProperty("_MainTex")
                        ? src.GetTextureScale("_MainTex") * 4f
                        : Vector2.one * 80f;
                s_textures++;
            }
            else
            {
                s_noTexture++;
            }

            Color color = Color.white;
            if (src.HasProperty("_Color")) color = src.color;
            else if (src.HasProperty("_BaseColor")) color = src.GetColor("_BaseColor");
            else if (alpha) color = new Color(0.30f, 0.34f, 0.38f, 0.42f);

            // Terreno del parque: la textura de máscara es gris, se tinta de
            // verde para que no se vea rosada.
            if (TextureLibrary.IsParkTerrain(src.name))
                color = TextureLibrary.UsesPbrParkGrass
                    ? Color.white
                    : new Color(0.39f, 0.46f, 0.34f, 1f);

            // Planos de sombra falsos (suelo/manchas): negro con alfa de la textura.
            // Sin esto se veían como triángulos blancos y negros opacos.
            if (low.Contains("shadow"))
            {
                color = new Color(0f, 0f, 0f, 0.55f);
                if (src.HasProperty("_Color")) src.color = color;
            }

            // Cristales: tinte oscuro semitransparente si no hay color propio.
            if (glass)
            {
                if (color.r + color.g + color.b > 2.4f)
                    color = new Color(0.08f, 0.10f, 0.12f, 0.78f);
                else
                    color.a = Mathf.Min(color.a, 0.78f);

                // También en el material original: los renderers batcheados usan
                // este material y el shader de reemplazo lee de aquí el alfa.
                if (src.HasProperty("_Color")) src.color = color;
            }

            nm.color = color;

            if (useWorldReplacement)
            {
                if (interior)
                {
                    bool instrument = low.Contains("instrument") || low.Contains("gauge") ||
                                     low.Contains("meter") || low.Contains("display") ||
                                     low.Contains("screen");
                    nm.SetColor("_EmissionColor", instrument
                        ? new Color(0.18f, 0.30f, 0.38f)
                        : new Color(0.24f, 0.25f, 0.27f));
                    nm.SetFloat("_EmissionStrength", instrument ? 0.7f : 0.5f);
                    nm.SetFloat("_InteriorDetail", 1f);
                    nm.SetFloat("_InteriorSpecular", instrument ? 0.2f : 0.12f);
                }

                // Normal y roughness para cualquier material que los tenga
                // disponible (parque, asfalto, edificios, etc.).
                Texture2D normal = TextureLibrary.GetNormalForMaterial(src.name);
                Texture2D roughness = TextureLibrary.GetRoughnessForMaterial(src.name);
                if (TextureLibrary.IsParkTerrain(src.name) &&
                    (normal == null || roughness == null))
                    Debug.LogWarning("[ECDS] Pack PBR de césped incompleto para " + src.name +
                                     "; se esperaba albedo, normal y roughness.");

                if (normal != null)
                {
                    nm.SetTexture("_BumpMap", normal);
                    nm.SetTextureScale("_BumpMap", nm.GetTextureScale("_MainTex"));
                    nm.SetTextureOffset("_BumpMap", nm.GetTextureOffset("_MainTex"));
                    nm.SetFloat("_HasNormalMap", 1f);
                }
                if (roughness != null)
                {
                    nm.SetTexture("_RoughnessMap", roughness);
                    nm.SetTextureScale("_RoughnessMap", nm.GetTextureScale("_MainTex"));
                    nm.SetTextureOffset("_RoughnessMap", nm.GetTextureOffset("_MainTex"));
                    nm.SetFloat("_HasRoughnessMap", 1f);
                }

                nm.SetFloat("_UseCutout", cut ? 1f : 0f);
                nm.SetFloat("_Cull", 0f);
                nm.SetFloat("_ZWrite", glass ? 0f : 1f);
                if (glass) nm.renderQueue = (int)RenderQueue.Transparent;
                bool useWheelColorMask = low.Contains("carwheel");
                nm.SetFloat("_UseColorMask", useWheelColorMask ? 1f : 0f);
                nm.SetFloat("_WheelSpecular", useWheelColorMask ? 0.22f : 0f);
                if (useWheelColorMask)
                {
                    nm.SetColor("_RColor", src.GetColor("_ColorR"));
                    Color wheelColorG = src.GetColor("_ColorG");
                    if (!low.Contains("brake"))
                    {
                        wheelColorG.r = Mathf.Max(wheelColorG.r, 0.32f);
                        wheelColorG.g = Mathf.Max(wheelColorG.g, 0.36f);
                        wheelColorG.b = Mathf.Max(wheelColorG.b, 0.42f);
                    }
                    nm.SetColor("_GColor", wheelColorG);
                    nm.SetColor("_BColor", src.GetColor("_ColorB"));
                }
                if (blendTex != null)
                {
                    nm.SetTexture("_BlendTex", blendTex);
                    bool useDecals = decalsTex != null &&
                                     low != "mtl_road_01" &&
                                     !low.StartsWith("mtl_road_01 (");
                    if (useDecals) nm.SetTexture("_Decals", decalsTex);
                    nm.SetFloat("_HasDecals", useDecals ? 1f : 0f);
                    var entry = TextureLibrary.GetEntry(src.name);
                    if (entry != null && entry.hasRoadColors)
                    {
                        nm.SetColor("_RColor", entry.rColor);
                        nm.SetColor("_GColor", entry.gColor);
                        nm.SetColor("_BColor", entry.bColor);
                    }
                    if (src.HasProperty("_BlendTex"))
                    {
                        nm.SetTextureScale("_BlendTex", src.GetTextureScale("_BlendTex"));
                        nm.SetTextureOffset("_BlendTex", src.GetTextureOffset("_BlendTex"));
                    }
                    if (src.HasProperty("_Decals"))
                    {
                        nm.SetTextureScale("_Decals", src.GetTextureScale("_Decals"));
                        nm.SetTextureOffset("_Decals", src.GetTextureOffset("_Decals"));
                    }
                }
            }
            return nm;
        }
    }
}
