using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Fábrica de materiales y texturas procedurales. Todo usa ECDS/WorldReplacement
    /// para integrarse con la capa de reemplazo de cámara del remake.
    /// </summary>
    public static class CombatMaterials
    {
        static Shader s_shader;
        static readonly Dictionary<string, Material> s_solid = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> s_textures = new Dictionary<string, Texture2D>();

        public static readonly Color ColFire = new Color(1.0f, 0.42f, 0.08f);
        public static readonly Color ColFrost = new Color(0.35f, 0.85f, 1.0f);
        public static readonly Color ColLightning = new Color(0.65f, 0.80f, 1.0f);
        public static readonly Color ColArcane = new Color(0.72f, 0.32f, 1.0f);
        public static readonly Color ColEarth = new Color(0.48f, 0.32f, 0.18f);
        public static readonly Color ColEnemy = new Color(1.0f, 0.15f, 0.22f);
        public static readonly Color ColPlayer = new Color(0.25f, 0.85f, 1.0f);
        public static readonly Color ColShield = new Color(0.25f, 0.70f, 1.0f);
        public static readonly Color ColHeal = new Color(0.35f, 1.0f, 0.45f);

        public static Shader WorldShader
        {
            get
            {
                if (s_shader == null)
                {
                    s_shader = Resources.Load<Shader>("ECDSWorldReplacement");
                    if (s_shader == null) s_shader = Shader.Find("ECDS/WorldReplacement");
                    if (s_shader == null) s_shader = Shader.Find("Legacy Shaders/Diffuse");
                }
                return s_shader;
            }
        }

        public static Color ElementColor(Element element)
        {
            switch (element)
            {
                case Element.Fire: return ColFire;
                case Element.Frost: return ColFrost;
                case Element.Lightning: return ColLightning;
                case Element.Arcane: return ColArcane;
                case Element.Earth: return ColEarth;
                case Element.Enemy: return ColEnemy;
                case Element.Heal: return ColHeal;
                case Element.Shield: return ColShield;
                case Element.Intercept: return new Color(1f, 0.9f, 0.35f);
                default: return new Color(1f, 0.85f, 0.45f);
            }
        }

        public static Color TeamColor(Team team)
        {
            return team == Team.Enemy ? ColEnemy : ColPlayer;
        }

        /// <summary>Material opaco con emisión/rim, reutilizable por clave.</summary>
        public static Material Solid(string key, Color color, Color? emission = null,
                                     float emissionStrength = 0f, float rimStrength = 0.6f)
        {
            Material m;
            if (s_solid.TryGetValue(key, out m) && m != null) return m;
            m = CreateBaseMaterial(null, color, 1f, 1f, 2f);
            Color em = emission ?? color;
            m.SetColor("_EmissionColor", em);
            m.SetFloat("_EmissionStrength", emissionStrength);
            m.SetColor("_RimColor", em);
            m.SetFloat("_RimPower", 2.4f);
            m.SetFloat("_RimStrength", rimStrength);
            m.name = key;
            s_solid[key] = m;
            return m;
        }

        public static Material CreateBaseMaterial(Texture texture, Color color, float alpha,
                                                  float zWrite, float cull)
        {
            var sh = WorldShader;
            var m = new Material(sh) { name = "ECDS_Combat" };
            m.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
            color.a = alpha;
            m.SetColor("_Color", color);
            m.SetFloat("_UseCutout", 0f);
            m.SetFloat("_UseColorMask", 0f);
            m.SetFloat("_HasDecals", 0f);
            m.SetFloat("_HasNormalMap", 0f);
            m.SetFloat("_HasRoughnessMap", 0f);
            m.SetFloat("_ZWrite", zWrite);
            m.SetFloat("_Cull", cull);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_EmissionStrength", 0f);
            m.SetColor("_RimColor", Color.white);
            m.SetFloat("_RimPower", 3f);
            m.SetFloat("_RimStrength", 0f);
            m.SetVector("_UvScroll", Vector4.zero);
            m.SetFloat("_Dissolve", 0f);
            m.SetFloat("_ForceField", 0f);
            m.SetColor("_FFColor", color);
            m.SetFloat("_FFHexScale", 8f);
            m.SetFloat("_FFStrength", 0f);
            m.SetVector("_HitPos", Vector4.zero);
            m.SetFloat("_HitStrength", 0f);
            m.renderQueue = zWrite > 0.5f ? 2000 : 3000;
            return m;
        }

        /// <summary>Material de campo de fuerza con fresnel, hexágonos animados y ripple de impacto.</summary>
        public static Material CreateForceFieldMaterial(Color color, float alpha, float hexScale, float strength)
        {
            var m = CreateBaseMaterial(Texture2D.whiteTexture, color, Mathf.Clamp(alpha, 0.02f, 0.95f), 0f, 0f);
            ConfigureForceField(m, color, hexScale, strength);
            m.renderQueue = 3100;
            return m;
        }

        public static void ConfigureForceField(Material m, Color color, float hexScale, float strength)
        {
            if (m == null) return;
            m.SetFloat("_ForceField", 1f);
            m.SetColor("_FFColor", new Color(color.r, color.g, color.b, 1f));
            m.SetFloat("_FFHexScale", Mathf.Max(0.5f, hexScale));
            m.SetFloat("_FFStrength", strength);
            m.SetVector("_HitPos", Vector4.zero);
            m.SetFloat("_HitStrength", 0f);
        }

        /// <summary>Material de efecto individual (alpha + emisión animables).</summary>
        public static Material CreateFxMaterial(Texture texture, Color color, float alpha)
        {
            var m = CreateBaseMaterial(texture, color, Mathf.Clamp(alpha, 0f, 0.98f), 0f, 0f);
            m.SetColor("_EmissionColor", color);
            m.SetFloat("_EmissionStrength", 1.4f);
            m.SetColor("_RimColor", color);
            m.SetFloat("_RimStrength", 0.8f);
            return m;
        }

        // ------------------------------------------------------------------
        // Texturas procedurales
        // ------------------------------------------------------------------
        public static Texture2D GetTexture(string kind)
        {
            Texture2D t;
            if (s_textures.TryGetValue(kind, out t) && t != null) return t;
            switch (kind)
            {
                case "glow": t = BuildGlow(64, false); break;
                case "soft": t = BuildGlow(64, true); break;
                case "ring": t = BuildRing(64); break;
                case "smoke": t = BuildSmoke(64); break;
                case "rune": t = BuildRune(128); break;
                case "streak": t = BuildStreak(32, 128); break;
                case "bubble": t = BuildBubble(128); break;
                case "flame": t = BuildFlame(64); break;
                default: t = BuildGlow(64, false); break;
            }
            t.name = "ECDS_Fx_" + kind;
            s_textures[kind] = t;
            return t;
        }

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static Texture2D BuildGlow(int size, bool soft)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = soft ? a * a : Mathf.Pow(a, 1.6f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildRing(int size)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Abs(d - 0.78f);
                float a = Mathf.Clamp01(1f - band / 0.14f);
                a = Mathf.Pow(a, 1.5f) * Mathf.Clamp01((1f - d) / 0.1f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildSmoke(int size)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.11f + 7.3f, y * 0.11f + 3.1f);
                float a = Mathf.Clamp01(1f - d / (0.62f + n * 0.35f));
                a = Mathf.Clamp01(a * (0.55f + n * 0.7f));
                float shade = 0.55f + n * 0.45f;
                px[y * size + x] = new Color(shade, shade, shade, a * 0.85f);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildRune(int size)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float outer = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.05f);
                float inner = Mathf.Clamp01(1f - Mathf.Abs(d - 0.52f) / 0.035f);
                float spokes = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(ang * 4f)) / 0.12f) *
                               Mathf.Clamp01(1f - d / 0.55f) * Mathf.Clamp01((d - 0.18f) / 0.1f);
                float star = Mathf.Clamp01(1f - Mathf.Abs(d - 0.34f) / 0.04f);
                float a = Mathf.Clamp01(outer + inner + spokes * 0.8f + star);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildStreak(int w, int h)
        {
            var t = NewTex(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x - (w - 1) * 0.5f) / ((w - 1) * 0.5f);
                float v = y / (float)(h - 1);
                float lateral = Mathf.Clamp01(1f - Mathf.Abs(u));
                float along = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
                float a = lateral * lateral * Mathf.Pow(along, 0.7f);
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildBubble(int size)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float rim = Mathf.Pow(Mathf.Clamp01(d), 3f);
                float grid = Mathf.Abs(Mathf.Sin(x * 0.35f) * Mathf.Sin(y * 0.35f));
                float a = Mathf.Clamp01(rim * 1.2f + grid * 0.12f);
                a *= Mathf.Clamp01((1f - d) * 8f + 0.4f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        static Texture2D BuildFlame(int size)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float v = y / (float)(size - 1);
                float n = Mathf.PerlinNoise(x * 0.14f + 2.7f, y * 0.14f + 9.2f + v * 2f);
                float width = Mathf.Lerp(0.55f, 0.12f, v) * (0.7f + n * 0.6f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(u) / Mathf.Max(0.05f, width));
                a *= Mathf.Clamp01(1f - v) * Mathf.Pow(v + 0.25f, 0.5f);
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * (0.6f + n * 0.6f)));
            }
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }
    }

    /// <summary>Anima propiedades del material (emisión, disolución, scroll) de forma procedural.</summary>
    public class MaterialAnimator : MonoBehaviour
    {
        public Material material;
        public float baseEmission = 1.5f;
        public float pulseSpeed = 3f;
        public float pulseAmp = 0.6f;
        public float dissolveStart;
        public float dissolveSpeed;
        public Vector2 scroll;
        public float lifetime;
        public bool destroyOnEnd;
        float age;

        public void Configure(Material mat, float emission, float pulseSpd, float pulseA, float scrollX, float scrollY)
        {
            material = mat;
            baseEmission = emission;
            pulseSpeed = pulseSpd;
            pulseAmp = pulseA;
            scroll = new Vector2(scrollX, scrollY);
        }

        void Update()
        {
            if (material == null) return;
            age += Time.deltaTime;
            float p = ProcTween.Pulse(Time.time, pulseSpeed);
            material.SetFloat("_EmissionStrength", baseEmission + (p - 0.5f) * 2f * pulseAmp);
            if (scroll.sqrMagnitude > 0f)
                material.SetVector("_UvScroll", new Vector4(scroll.x, scroll.y, 0f, 0f));
            if (dissolveSpeed > 0f)
                material.SetFloat("_Dissolve", Mathf.Clamp01(dissolveStart + age * dissolveSpeed));
            if (lifetime > 0f && age >= lifetime)
            {
                if (destroyOnEnd) Destroy(gameObject);
                else enabled = false;
            }
        }

        void OnDestroy()
        {
            if (material != null && material.HasProperty("_Dissolve")) Destroy(material);
        }
    }
}
