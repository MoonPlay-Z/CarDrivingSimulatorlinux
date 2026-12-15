using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ECDS
{
    /// <summary>
    /// Personalización de pintura: sustituye los materiales de carrocería por
    /// copias con shader Built-in Standard (conservando la textura original) y
    /// aplica el color elegido. También sirve para arreglar materiales GLES3.
    /// </summary>
    public static class CarPaint
    {
        static Texture2D brandBadgeTexture;
        static Material brandBadgeBacking;
        static Material brandBadgeFace;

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
                        // Acabado de carrocería: metálico suave + glossiness alta.
                        nm.SetFloat("_Metallic", 0.2f);
                        nm.SetFloat("_Glossiness", 0.75f);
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

        public static void AttachBranding(GameObject car)
        {
            if (car == null || car.transform.Find("ECDS_RearBrandBadge") != null) return;

            Transform plate = FindRearLicensePlate(car.transform);
            if (plate == null)
            {
                Debug.LogWarning("[ECDS] No se encontró una placa trasera para colocar el emblema.");
                return;
            }

            MeshFilter plateMesh = plate.GetComponent<MeshFilter>();
            Bounds plateBounds = plateMesh != null && plateMesh.sharedMesh != null
                ? plateMesh.sharedMesh.bounds
                : new Bounds(Vector3.zero, new Vector3(0.30f, 0.14f, 0.03f));
            float width = Mathf.Clamp(plateBounds.size.x * 0.9f, 0.22f, 0.42f);
            float height = width * 0.27f;
            float thickness = 0.012f;
            Vector3 rear = -plate.forward;
            Vector3 badgePosition = plate.position +
                                    plate.up * (plateBounds.extents.y + height * 0.72f + 0.022f) +
                                    rear * (plateBounds.extents.z + thickness * 0.5f + 0.006f);

            GameObject badge = new GameObject("ECDS_RearBrandBadge");
            badge.transform.SetParent(car.transform, true);
            badge.transform.position = badgePosition;
            badge.transform.rotation = plate.rotation;

            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "ECDS_BadgeBacking";
            backing.transform.SetParent(badge.transform, false);
            backing.transform.localScale = new Vector3(width, height, thickness);
            backing.transform.localPosition = Vector3.zero;
            backing.layer = plate.gameObject.layer;
            Collider backingCollider = backing.GetComponent<Collider>();
            if (backingCollider != null) Object.Destroy(backingCollider);
            var backingRenderer = backing.GetComponent<MeshRenderer>();
            backingRenderer.sharedMaterial = GetBrandBadgeBacking();
            backingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            backingRenderer.receiveShadows = false;

            GameObject face = new GameObject("ECDS_BadgeMark");
            face.transform.SetParent(badge.transform, false);
            face.transform.localPosition = Vector3.back * (thickness * 0.5f + 0.001f);
            face.transform.localRotation = Quaternion.identity;
            face.layer = plate.gameObject.layer;
            var meshFilter = face.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = CreateBadgeQuad(width * 0.88f, height * 0.78f);
            var faceRenderer = face.AddComponent<MeshRenderer>();
            faceRenderer.sharedMaterial = GetBrandBadgeFace();
            faceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            faceRenderer.receiveShadows = false;

            Debug.Log("[ECDS] Emblema trasero ECDS aplicado a " + car.name +
                      " usando " + plate.name);
        }

        static Transform FindRearLicensePlate(Transform root)
        {
            Transform rearPlate = null;
            float rearZ = float.PositiveInfinity;
            bool foundModelPlate = false;
            foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (!candidate.name.ToLowerInvariant().Contains("licenseplate")) continue;
                Renderer plateRenderer = candidate.GetComponent<Renderer>();
                if (!candidate.gameObject.activeInHierarchy || plateRenderer == null ||
                    !plateRenderer.enabled) continue;
                bool modelPlate = candidate.name.StartsWith("M_Car", System.StringComparison.OrdinalIgnoreCase);
                float localZ = root.InverseTransformPoint(candidate.position).z;
                if (rearPlate == null || localZ < rearZ - 0.001f ||
                    (Mathf.Abs(localZ - rearZ) <= 0.001f && modelPlate && !foundModelPlate))
                {
                    rearPlate = candidate;
                    rearZ = localZ;
                    foundModelPlate = modelPlate;
                }
            }
            return rearPlate;
        }

        static Material GetBrandBadgeBacking()
        {
            if (brandBadgeBacking != null) return brandBadgeBacking;
            Shader shader = Shader.Find("ECDS/WorldReplacement");
            if (shader == null) shader = Shader.Find("Standard");
            brandBadgeBacking = new Material(shader) { name = "ECDS Brand Badge Backing" };
            if (brandBadgeBacking.HasProperty("_Color"))
                brandBadgeBacking.SetColor("_Color", new Color(0.055f, 0.075f, 0.09f, 1f));
            if (brandBadgeBacking.HasProperty("_EmissionColor"))
                brandBadgeBacking.SetColor("_EmissionColor", new Color(0.10f, 0.19f, 0.23f, 1f));
            if (brandBadgeBacking.HasProperty("_EmissionStrength"))
                brandBadgeBacking.SetFloat("_EmissionStrength", 0.22f);
            if (brandBadgeBacking.HasProperty("_Cull"))
                brandBadgeBacking.SetFloat("_Cull", 0f);
            return brandBadgeBacking;
        }

        static Material GetBrandBadgeFace()
        {
            if (brandBadgeFace != null) return brandBadgeFace;
            if (brandBadgeTexture == null) brandBadgeTexture = CreateBrandBadgeTexture();
            Shader shader = Shader.Find("ECDS/WorldReplacement");
            if (shader == null) shader = Shader.Find("Standard");
            brandBadgeFace = new Material(shader) { name = "ECDS Original Rear Emblem" };
            if (brandBadgeFace.HasProperty("_MainTex"))
                brandBadgeFace.SetTexture("_MainTex", brandBadgeTexture);
            if (brandBadgeFace.HasProperty("_Color"))
                brandBadgeFace.SetColor("_Color", new Color(1f, 1f, 1f, 0.98f));
            if (brandBadgeFace.HasProperty("_Cull"))
                brandBadgeFace.SetFloat("_Cull", 0f);
            if (brandBadgeFace.HasProperty("_ZWrite"))
                brandBadgeFace.SetFloat("_ZWrite", 0f);
            if (brandBadgeFace.HasProperty("_EmissionColor"))
                brandBadgeFace.SetColor("_EmissionColor", Color.white);
            if (brandBadgeFace.HasProperty("_EmissionStrength"))
                brandBadgeFace.SetFloat("_EmissionStrength", 0.18f);
            brandBadgeFace.renderQueue = (int)RenderQueue.Transparent;
            return brandBadgeFace;
        }

        static Mesh CreateBadgeQuad(float width, float height)
        {
            var mesh = new Mesh { name = "ECDS Rear Emblem Quad" };
            mesh.vertices = new[]
            {
                new Vector3(-width * 0.5f, -height * 0.5f, 0f),
                new Vector3(width * 0.5f, -height * 0.5f, 0f),
                new Vector3(width * 0.5f, height * 0.5f, 0f),
                new Vector3(-width * 0.5f, height * 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D CreateBrandBadgeTexture()
        {
            const int width = 256;
            const int height = 64;
            var pixels = new Color32[width * height];
            Color32 cyan = new Color32(80, 207, 220, 255);
            Color32 silver = new Color32(230, 239, 239, 255);
            Color32 gold = new Color32(235, 177, 69, 255);

            DrawLine(pixels, width, height, 9, 15, 25, 7, cyan, 3);
            DrawLine(pixels, width, height, 25, 7, 42, 15, cyan, 3);
            DrawLine(pixels, width, height, 42, 15, 42, 47, cyan, 3);
            DrawLine(pixels, width, height, 42, 47, 25, 56, cyan, 3);
            DrawLine(pixels, width, height, 25, 56, 9, 47, cyan, 3);
            DrawLine(pixels, width, height, 9, 47, 9, 15, cyan, 3);
            DrawGlyph(pixels, width, height, 'E', 17, 24, 3, silver);

            DrawText(pixels, width, height, "ECDS", 61, 19, 6, silver);
            DrawText(pixels, width, height, "MOTORSPORT", 105, 5, 2, gold);
            DrawLine(pixels, width, height, 61, 13, 239, 13, cyan, 1);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, false)
            {
                name = "ECDS Original Brand Emblem",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        static void DrawText(Color32[] pixels, int width, int height, string text,
                             int x, int y, int scale, Color32 color)
        {
            for (int i = 0; i < text.Length; i++)
                DrawGlyph(pixels, width, height, text[i], x + i * (6 * scale), y, scale, color);
        }

        static void DrawGlyph(Color32[] pixels, int width, int height, char glyph,
                              int x, int y, int scale, Color32 color)
        {
            string[] rows;
            switch (glyph)
            {
                case 'E': rows = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" }; break;
                case 'C': rows = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" }; break;
                case 'D': rows = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" }; break;
                case 'S': rows = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" }; break;
                case 'M': rows = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" }; break;
                case 'O': rows = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" }; break;
                case 'T': rows = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }; break;
                case 'R': rows = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" }; break;
                case 'P': rows = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" }; break;
                default: return;
            }

            for (int row = 0; row < rows.Length; row++)
            {
                for (int column = 0; column < rows[row].Length; column++)
                {
                    if (rows[row][column] != '1') continue;
                    FillRect(pixels, width, height, x + column * scale,
                             y + (rows.Length - 1 - row) * scale, scale, scale, color);
                }
            }
        }

        static void DrawLine(Color32[] pixels, int width, int height, int x0, int y0,
                             int x1, int y1, Color32 color, int thickness)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                FillRect(pixels, width, height, x0 - thickness / 2,
                         y0 - thickness / 2, thickness, thickness, color);
                if (x0 == x1 && y0 == y1) break;
                int twiceError = error * 2;
                if (twiceError >= dy) { error += dy; x0 += sx; }
                if (twiceError <= dx) { error += dx; y0 += sy; }
            }
        }

        static void FillRect(Color32[] pixels, int width, int height, int x, int y,
                             int rectWidth, int rectHeight, Color32 color)
        {
            int minX = Mathf.Clamp(x, 0, width);
            int maxX = Mathf.Clamp(x + rectWidth, 0, width);
            int minY = Mathf.Clamp(y, 0, height);
            int maxY = Mathf.Clamp(y + rectHeight, 0, height);
            for (int py = minY; py < maxY; py++)
                for (int px = minX; px < maxX; px++)
                    pixels[py * width + px] = color;
        }
    }
}
