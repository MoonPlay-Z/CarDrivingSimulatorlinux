using UnityEngine;
using UnityEngine.Rendering;

namespace ECDS
{
    /// <summary>
    /// Sombra radial difuminada (blob shadow) bajo el coche: un quad plano en
    /// el suelo (y = 0.03) con textura radial negra difuminada. Ancla
    /// visualmente al asfalto sin costos de sombra de luz.
    /// </summary>
    public static class BlobShadow
    {
        public static void Setup(Transform car)
        {
            if (car == null) return;
            Debug.Log("[ECDS] BlobShadow: creando sombra bajo el coche");
            GameObject go = new GameObject("BlobShadow");
            go.transform.position = new Vector3(car.position.x, 0.03f, car.position.z);
            Mesh mesh = new Mesh();
            mesh.vertices = new Vector3[]
            {
                new Vector3(-4f, 0f, -4f),
                new Vector3(4f, 0f, -4f),
                new Vector3(4f, 0f, 4f),
                new Vector3(-4f, 0f, 4f)
            };
            mesh.RecalculateNormals();
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.mesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.material = CreateShadowMaterial();
        }

        static Material CreateShadowMaterial()
        {
            Shader wr = LoadWorldReplacementShader();
            if (wr == null) return null;
            Material m = new Material(wr);
            m.name = "BlobShadow";
            Texture2D radial = GenerateRadialTexture();
            if (radial != null) m.SetTexture("_MainTex", radial);
            // _Color.a < 0.99 mantiene la transparencia del _MainTex.
            m.SetColor("_Color", new Color(0f, 0f, 0f, 0.5f));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Texture2D GenerateRadialTexture()
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - (size - 1) * 0.5f;
                    float dy = y - (size - 1) * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((size * 0.5f - d) * 2f);
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        static Shader LoadWorldReplacementShader()
        {
            Shader wr = Resources.Load<Shader>("ECDSWorldReplacement");
            if (wr == null) wr = Shader.Find("ECDS/WorldReplacement");
            if (wr == null) wr = Shader.Find("Legacy Shaders/Diffuse");
            return wr;
        }
    }
}
