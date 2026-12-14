using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Mapeado de texturas tal y como lo guarda Unity en cada material.
    /// El JSON (`material_textures.json`) se extrae de los bundles con
    /// analysis/material_texture_map.py leyendo `m_SavedProperties.m_TexEnvs`
    /// (material -> textura difusa/normal/mezcla). Así cada material recibe
    /// exactamente las texturas que usa el juego original, sin adivinar por nombre.
    ///
    /// Las texturas se cargan desde los PNG extraídos del APK
    /// (StreamingAssets/Textures): las de los bundles son ETC (formato móvil) y
    /// el player Linux no las decodifica bien.
    /// </summary>
    public static class TextureLibrary
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public string main;
            public string normal;
            public string blend;
            public string decals;
            public bool hasRoadColors;
            public Color rColor;
            public Color gColor;
            public Color bColor;
            public int queue;
        }

        [Serializable]
        public class FileData
        {
            public List<Entry> materials;
        }

        static Dictionary<string, Entry> map;              // material (minúsculas) -> entrada
        static Dictionary<string, string> index;           // textura (minúsculas) -> ruta PNG
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> dataCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> normalCache = new Dictionary<string, Texture2D>();
        static int missingTextures, mappedMaterials, totalLookups, overrideTextures, ignoredDataTextures;
        static int heuristicMaterials, unresolvedMaterials, ignoredMinimapMaterials;
        static bool roadAsphaltWarningLogged;

        public static void Init()
        {
            if (index != null) return;
            index = new Dictionary<string, string>();
            map = new Dictionary<string, Entry>();

            string dir = Path.Combine(Application.streamingAssetsPath, "Textures");
            if (Directory.Exists(dir))
            {
                foreach (string p in Directory.GetFiles(dir, "*.png"))
                {
                    string b = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                    if (!index.ContainsKey(b)) index[b] = p;
                }
            }
            else
            {
                Debug.LogWarning("[ECDS] TextureLibrary: no existe " + dir);
            }

            string mapPath = Path.Combine(Application.streamingAssetsPath, "Data/material_textures.json");
            if (File.Exists(mapPath))
            {
                try
                {
                    var data = JsonUtility.FromJson<FileData>(File.ReadAllText(mapPath));
                    if (data != null && data.materials != null)
                    {
                        foreach (var e in data.materials)
                        {
                            if (string.IsNullOrEmpty(e.name)) continue;
                            map[e.name.ToLowerInvariant()] = e;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ECDS] TextureLibrary: JSON inválido: " + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("[ECDS] TextureLibrary: falta " + mapPath);
            }

            Debug.Log("[ECDS] TextureLibrary: " + index.Count + " PNG del APK, " +
                      map.Count + " materiales mapeados desde Unity");
        }

        /// <summary>Entrada de mapeado del material (o null si no está).</summary>
        public static Entry GetEntry(string materialName)
        {
            Init();
            string key = CleanName(materialName);
            if (key.Length == 0) return null;
            if (map.TryGetValue(key, out var e)) return e;
            return null;
        }

        public static Texture2D GetTexture(string textureName)
        {
            Init();
            return Load(textureName);
        }

        /// <summary>Devuelve la textura difusa que Unity asigna al material.</summary>
        public static Texture2D GetForMaterial(string materialName)
        {
            Init();
            totalLookups++;

            if (IsWorldMinimapMaterial(materialName))
            {
                ignoredMinimapMaterials++;
                return null;
            }

            // Los materiales del FBX conservan sus texturas y UV originales;
            // no deben sustituirse por heurísticas del APK.
            if (!string.IsNullOrEmpty(materialName) &&
                materialName.StartsWith("CityOrtho_", StringComparison.OrdinalIgnoreCase))
                return null;

            if (IsCityRoadMaterial(materialName))
            {
                var asphalt = Load("ECDS_Road_Asphalt");
                if (asphalt != null)
                {
                    overrideTextures++;
                    return asphalt;
                }
                if (!roadAsphaltWarningLogged)
                {
                    Debug.LogWarning("[ECDS] TextureLibrary: ECDS_Road_Asphalt no está disponible; " +
                                     "se conserva la textura original de la calzada.");
                    roadAsphaltWarningLogged = true;
                }
            }

            var entry = GetEntry(materialName);
            if (entry != null && !string.IsNullOrEmpty(entry.main))
            {
                if (IsDiffuseTextureName(entry.main))
                {
                    mappedMaterials++;
                    var tex = Load(entry.main);
                    if (tex != null) return tex;
                    missingTextures++;
                    // Si el PNG no existe, intenta emparejado aproximado por nombre.
                }
                else
                {
                    ignoredDataTextures++;
                }
            }

            if (IsParkTerrain(materialName))
            {
                overrideTextures++;
                return GetParkTerrainTexture();
            }

            // Terreno y calzada de tierra usan shaders de mezcla (splat): sus
            // mapas _BrushesABC/_MaskText_ABC no son texturas difusas.
            string ov = OverrideTexture(materialName);
            if (ov != null)
            {
                var t = Load(ov);
                if (t != null)
                {
                    overrideTextures++;
                    return t;
                }
            }

            var guessed = GetByHeuristic(materialName);
            if (guessed != null) heuristicMaterials++;
            else unresolvedMaterials++;
            return guessed;
        }

        public static Texture2D GetForMaterialProperty(string materialName, string propertyName)
        {
            if (IsCityRoadMaterial(materialName)) return null;

            var entry = GetEntry(materialName);
            if (entry == null) return null;

            string textureName = null;
            if (propertyName == "_BlendTex") textureName = entry.blend;
            else if (propertyName == "_Decals") textureName = entry.decals;
            return Load(textureName);
        }

        public static bool IsCityRoadMaterial(string materialName)
        {
            return CleanName(materialName) == "mtl_road_01";
        }

        public static bool IsParkTerrain(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return false;
            string low = materialName.ToLowerInvariant();
            return low.Contains("terrain") &&
                   (low.Contains("park") || low == "mtl_terrain" || low == "mtl_terrain (built-in)");
        }

        static Texture2D parkTerrainTexture;
        public static bool UsesPbrParkGrass { get; private set; }

        static Texture2D GetParkTerrainTexture()
        {
            if (parkTerrainTexture != null) return parkTerrainTexture;

            parkTerrainTexture = Load("01_Cesped_Parque_Cortado_2K_Albedo");
            if (parkTerrainTexture != null)
            {
                UsesPbrParkGrass = true;
                return parkTerrainTexture;
            }

            const int size = 512;
            parkTerrainTexture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            parkTerrainTexture.name = "ECDS_TerrainGrass";
            parkTerrainTexture.wrapMode = TextureWrapMode.Repeat;
            parkTerrainTexture.filterMode = FilterMode.Trilinear;
            parkTerrainTexture.anisoLevel = 8;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x * (Mathf.PI * 2f / size);
                    float v = y * (Mathf.PI * 2f / size);
                    float broad = Mathf.Sin(u * 3f + Mathf.Cos(v * 2f)) *
                                  Mathf.Sin(v * 4f + Mathf.Cos(u * 2f));
                    float detail = Mathf.Sin(u * 17f + v * 11f) *
                                   Mathf.Sin(v * 19f - u * 7f);
                    float grain = Mathf.Sin(u * 71f + Mathf.Cos(v * 53f)) *
                                  Mathf.Sin(v * 67f + Mathf.Cos(u * 47f));
                    float value = 0.78f + broad * 0.10f + detail * 0.045f + grain * 0.018f;
                    pixels[y * size + x] = new Color(value, value, value, 1f);
                }
            }

            parkTerrainTexture.SetPixels(pixels);
            parkTerrainTexture.Apply(true, false);
            return parkTerrainTexture;
        }

        static string OverrideTexture(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return null;
            string low = materialName.ToLowerInvariant();
            if (low.Contains("terrain") && (low.Contains("offroad") || low.Contains("off-road")))
                return "TL_Road_Offroad_01_D";
            if (low.Contains("road") && (low.Contains("offroad") || low.Contains("off-road")))
                return "TL_Road_Offroad_01_D";
            if (low.Contains("terrain")) return "TL_Road_Offroad_01_D";
            return null;
        }

        /// <summary>Normal map Unity del material, si existe el PNG.</summary>
        public static Texture2D GetNormalForMaterial(string materialName)
        {
            Init();
            if (IsParkTerrain(materialName))
                return LoadData("01_Cesped_Parque_Cortado_2K_Normal");

            var entry = GetEntry(materialName);
            if (entry == null || string.IsNullOrEmpty(entry.normal)) return null;
            if (normalCache.TryGetValue(entry.normal, out var cached) && cached != null) return cached;
            var tex = LoadData(entry.normal);
            if (tex != null) normalCache[entry.normal] = tex;
            return tex;
        }

        public static Texture2D GetRoughnessForMaterial(string materialName)
        {
            Init();
            return IsParkTerrain(materialName)
                ? LoadData("01_Cesped_Parque_Cortado_2K_Roughness")
                : null;
        }

        /// <summary>true si el material parece requerir transparencia/cutout.</summary>
        public static bool IsAlpha(string materialName)
        {
            var entry = GetEntry(materialName);
            if (entry != null && entry.queue >= 2000) return true;
            string low = (materialName ?? "").ToLowerInvariant();
            return low.Contains("glass") || low.Contains("window") || low.Contains("alpha") ||
                   low.Contains("leaf") || low.Contains("leaves") || low.Contains("foliage") ||
                   low.Contains("tree") || low.Contains("grass") || low.Contains("bush") ||
                   low.Contains("impostor") || low.Contains("billboard") || low.Contains("fence") ||
                   low.Contains("railing") || low.Contains("chain") || low.Contains("flag") ||
                   low.Contains("light_") || low.Contains("lamp_");
        }

        /// <summary>true si el material es de tipo cutout (vegetación, vallas, etc.).</summary>
        public static bool IsCutout(string materialName)
        {
            string low = (materialName ?? "").ToLowerInvariant();
            return low.Contains("leaf") || low.Contains("leaves") || low.Contains("foliage") ||
                   low.Contains("tree") || low.Contains("grass") || low.Contains("bush") ||
                   low.Contains("impostor") || low.Contains("billboard") || low.Contains("fence") ||
                   low.Contains("railing") || low.Contains("chain") || low.Contains("flag");
        }

        public static bool IsDiffuseTextureName(string textureName)
        {
            if (string.IsNullOrEmpty(textureName)) return false;
            string name = Path.GetFileNameWithoutExtension(textureName).ToLowerInvariant();
            return !(name.EndsWith("_m") || name.EndsWith("_mask") ||
                     name.EndsWith("_n") || name.EndsWith("_normal") ||
                     name.EndsWith("_lm") || name.EndsWith("_soem") ||
                     name.EndsWith("_spec") || name.Contains("flowmap") ||
                     name.Contains("brush") || name.Contains("skybox") ||
                     name.Contains("cubemap") || name.Contains("reflection") ||
                     name.Contains("environment") || name.Contains("envmap") ||
                     name.Contains("noise") || name.Contains("font") ||
                     name.Contains("sdf") ||
                     name == "tl_terrain_offroad_01_d");
        }

        public static void LogStats()
        {
            Debug.Log("[ECDS] TextureLibrary: " + totalLookups + " consultas, " + mappedMaterials +
                      " resueltas por el mapa de Unity, " + missingTextures + " PNG ausentes, " +
                      ignoredDataTextures + " mapas de datos descartados, overrides " +
                      overrideTextures + ", " + heuristicMaterials + " heurísticas confiables, " +
                      unresolvedMaterials + " sin mapeo y " + ignoredMinimapMaterials +
                      " minimapas ignorados, " +
                      cache.Count + " texturas de color y " + dataCache.Count +
                      " mapas lineales cargados");
        }

        static Texture2D Load(string textureName)
        {
            return Load(textureName, false);
        }

        static Texture2D LoadData(string textureName)
        {
            return Load(textureName, true);
        }

        static Texture2D Load(string textureName, bool linear)
        {
            if (string.IsNullOrEmpty(textureName)) return null;
            string key = textureName.ToLowerInvariant();
            var targetCache = linear ? dataCache : cache;
            if (targetCache.TryGetValue(key, out var tex) && tex != null) return tex;
            if (!index.TryGetValue(key, out string path)) return null;
            try
            {
                var bytes = File.ReadAllBytes(path);
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
                if (!t.LoadImage(bytes))
                {
                    UnityEngine.Object.Destroy(t);
                    return null;
                }
                if (key == "tl_road_asphalt_01_d" && t.width < 512)
                {
                    var detailed = EnhanceAsphalt(t);
                    UnityEngine.Object.Destroy(t);
                    t = detailed;
                }
                t.name = textureName;
                t.wrapMode = key == "ecds_road_asphalt"
                    ? TextureWrapMode.Mirror
                    : TextureWrapMode.Repeat;
                // Calidad: filtrado trilineal + anisotrópico y mipmaps generados.
                // Sin mipmaps las texturas parpadean en cuanto la cámara se mueve,
                // y con filtrado bilineal el asfalto y las fachadas se ven borrosos.
                t.filterMode = FilterMode.Trilinear;
                t.anisoLevel = 8;
                t.Apply(true, false);
                targetCache[key] = t;
                return t;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ECDS] TextureLibrary: fallo cargando " + path + ": " + e.Message);
                return null;
            }
        }

        static Texture2D EnhanceAsphalt(Texture2D source)
        {
            const int size = 512;
            var result = new Texture2D(size, size, TextureFormat.RGBA32, false);
            result.name = source.name + "_Detailed";
            result.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    Color color = source.GetPixelBilinear(u, v);
                    float broad = Mathf.Sin(u * Mathf.PI * 2f * 13f) *
                                  Mathf.Sin(v * Mathf.PI * 2f * 11f);
                    float grain = Mathf.Sin(u * Mathf.PI * 2f * 127f +
                                            Mathf.Cos(v * Mathf.PI * 2f * 83f)) *
                                  Mathf.Sin(v * Mathf.PI * 2f * 139f +
                                            Mathf.Cos(u * Mathf.PI * 2f * 97f));
                    float variation = broad * 0.018f + grain * 0.035f;
                    float luminance = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
                    float asphalt = Mathf.Clamp01(luminance + variation);
                    pixels[y * size + x] = new Color(asphalt * 0.96f, asphalt * 0.98f, asphalt, color.a);
                }
            }

            result.SetPixels(pixels);
            result.Apply(false, false);
            return result;
        }

        /// <summary>
        /// Emparejado aproximado cuando el material no está en el mapa de Unity:
        /// compara palabras del nombre del material ("challenge_containers_03")
        /// con las del nombre de la textura ("tl_challenge_props-containers_01_d").
        /// </summary>
        static Texture2D GetByHeuristic(string materialName)
        {
            string token = Normalize(materialName);
            if (token.Length < 3) return null;

            var words = Words(token);
            if (words.Count < 2) return null;

            string best = null;
            int bestScore = int.MinValue;
            foreach (var kv in index)
            {
                string name = kv.Key;
                if (name.StartsWith("t_fx_") || name.StartsWith("t_ui") ||
                    name.StartsWith("minimap_") || name.Contains("_icon"))
                    continue;

                int hits = 0;
                foreach (string w in words)
                {
                    if (name.Contains(w)) hits++;
                }
                if (hits < 2 || !IsDiffuseTextureName(name)) continue;

                int score = hits * 30;
                if (hits == words.Count) score += 40;
                if (name.EndsWith("_d")) score += 20;
                else if (name.EndsWith("_m") || name.EndsWith("_mask")) score -= 30;
                if (name.StartsWith("tl_" + words[0])) score += 10;
                score -= Mathf.Min(10, name.Length / 24);
                if (score > bestScore) { bestScore = score; best = name; }
            }

            if (best == null || bestScore < 80) return null;
            return Load(best);
        }

        static List<string> Words(string token)
        {
            var result = new List<string>();
            foreach (string part in token.Split(new[] { '_', '-', ' ', '.' },
                                                StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Length < 4 || int.TryParse(part, out _)) continue;
                if (part == "mtl" || part == "lod" || part == "mat") continue;
                if (!result.Contains(part)) result.Add(part);
            }
            return result;
        }

        static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.ToLowerInvariant().Trim();
            int paren = s.IndexOf(" (");
            if (paren > 0) s = s.Substring(0, paren);
            if (s.EndsWith(".mat")) s = s.Substring(0, s.Length - 4);
            int suffixStart = s.LastIndexOf(' ');
            if (suffixStart > 0 && int.TryParse(s.Substring(suffixStart + 1), out _))
                s = s.Substring(0, suffixStart);
            return s;
        }

        static bool IsWorldMinimapMaterial(string name)
        {
            string low = CleanName(name);
            return low.StartsWith("mt_minimap_") || low.StartsWith("m_minimap_") ||
                   low == "sprites-minimap-overlay";
        }

        static string Normalize(string name)
        {
            string s = CleanName(name);
            if (s.StartsWith("mtl_")) s = s.Substring(4);
            else if (s.StartsWith("mt_")) s = s.Substring(3);
            else if (s.StartsWith("m_")) s = s.Substring(2);
            int lod = s.LastIndexOf("_lod");
            if (lod > 0) s = s.Substring(0, lod);
            return s;
        }
    }
}
