using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ECDS
{
    /// <summary>
    /// Mejoras gráficas del mundo: texturas procedurales de hielo (con grietas
    /// y mapa normal) y conversión de los materiales de hielo en materiales
    /// translúcidos usando el shader de reemplazo de cámara.
    /// </summary>
    public static class VisualUpgrade
    {
        static Texture2D iceMain;
        static Texture2D iceBump;
        static bool initialized;

        public static void Init()
        {
            if (initialized) return;
            initialized = true;
            if (iceMain == null) iceMain = GenerateIceTexture();
            if (iceBump == null) iceBump = GenerateIceBumpTexture();
            ConvertIceMaterials();
            Debug.Log("[ECDS] VisualUpgrade: texturas de hielo generadas (" +
                      iceMain.width.ToString() + "x" + iceMain.height.ToString() + ")");
        }

        static void ConvertIceMaterials()
        {
            var checkedMats = new HashSet<string>();
            foreach (var r in Object.FindObjectsOfType<Renderer>(true))
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (!checkedMats.Add(m.name)) continue;
                    if (n.Contains("ice") || n.Contains("hielo") || n.Contains("frost") ||
                        n.Contains("helado"))
                    {
                        SetupIceMaterial(m);
                    }
                }
            }
        }

        public static void SetupIceMaterial(Material m)
        {
            Shader wr = LoadWorldReplacementShader();
            if (wr == null)
            {
                Debug.LogWarning("[ECDS] VisualUpgrade: no se encontró el shader de reemplazo.");
                return;
            }
            if (m.shader != wr) m.shader = wr;
            if (iceMain != null) m.SetTexture("_MainTex", iceMain);
            if (iceBump != null) m.SetTexture("_BumpMap", iceBump);
            m.SetFloat("_HasNormalMap", 1f);
            m.SetFloat("_BumpScale", 1f);
            // Hielo translúcido: alfa ~0.7, sin escritura de profundidad.
            m.SetColor("_Color", new Color(0.85f, 0.92f, 0.97f, 0.7f));
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_UseCutout", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            Debug.Log("[ECDS] VisualUpgrade: material de hielo convertido: " + m.name);
        }

        static Shader LoadWorldReplacementShader()
        {
            Shader wr = Resources.Load<Shader>("ECDSWorldReplacement");
            if (wr == null) wr = Shader.Find("ECDS/WorldReplacement");
            if (wr == null) wr = Shader.Find("Legacy Shaders/Diffuse");
            return wr;
        }

        static Texture2D GenerateIceTexture()
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            System.Random rnd = new System.Random(12345);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float v = 0.80f + 0.20f * (float)rnd.NextDouble();
                    px[y * size + x] = new Color(v, v + 0.10f, v + 0.16f, 1f);
                }
            }
            // Grietas: líneas oscuras dispersas.
            for (int i = 0; i < 14; i++)
            {
                float x0 = (float)rnd.NextDouble() * (size - 1);
                float y0 = (float)rnd.NextDouble() * (size - 1);
                float dx = ((float)rnd.NextDouble() * 2f - 1f) * 0.5f;
                float dy = ((float)rnd.NextDouble() * 2f - 1f) * 0.5f;
                int steps = 8 + rnd.Next(20);
                for (int s = 1; s <= steps; s++)
                {
                    float x = x0 + dx * s;
                    float y = y0 + dy * s;
                    if (x >= 0 && x < size - 1 && y >= 0 && y < size - 1)
                        px[(int)y * size + (int)x] = new Color(0.40f, 0.62f, 0.80f, 0.95f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        static Texture2D GenerateIceBumpTexture()
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)Mathf.Sin(x * 0.25f) * 0.4f;
                    float ny = (float)Mathf.Cos(y * 0.25f) * 0.4f;
                    px[y * size + x] = new Color(nx, ny, 0.9f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
