using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ECDS
{
    public enum FxStyle { Flash, Ring, Smoke, Trail, Spark, Beam, Rune, Shockwave, Flame }

    /// <summary>Instancia reutilizable del pool de VFX procedurales.</summary>
    public class PooledFx
    {
        public GameObject go;
        public Transform tr;
        public MeshRenderer mr;
        public MeshFilter mf;
        public Material mat;
        public bool active;
        public FxStyle style;
        public float age, life;
        public Color color;
        public float startScale, endScale;
        public float alphaStart, alphaEnd;
        public float emissionStart, emissionEnd;
        public float dissolveStart, dissolveEnd;
        public Vector3 velocity;
        public Vector3 spin;
        public float gravity;
        public Vector3 baseScale = Vector3.one;
        public Vector3 lookTarget;
        public bool alignedBeam;
        public Texture2D flipbookTexture;
        public int flipbookColumns, flipbookRows, flipbookFrames;
        public int flipbookTileWidth, flipbookTileHeight, flipbookPadding;
        public float flipbookFadeStart;
        public bool faceCamera, alignBillboardAxis;
        public Vector3 billboardAxis;
    }

    /// <summary>
    /// Pool central de VFX: explosiones, fogonazos, impactos, estelas, runas y rayos.
    /// Todos los efectos son mallas simples con materiales de ECDS/WorldReplacement.
    /// </summary>
    public class VfxSystem : MonoBehaviour
    {
        class FlipbookAtlas
        {
            public Texture2D texture;
            public int columns, rows, frames;
            public int tileWidth, tileHeight, padding;
        }

        static VfxSystem s_instance;
        public static VfxSystem Instance
        {
            get
            {
                if (s_instance == null)
                {
                    var go = new GameObject("ECDS_VfxSystem");
                    DontDestroyOnLoad(go);
                    s_instance = go.AddComponent<VfxSystem>();
                }
                return s_instance;
            }
        }

        const int PoolSize = 110;
        readonly List<PooledFx> pool = new List<PooledFx>(PoolSize);
        int cursor;
        Mesh sphereMesh, cubeMesh, quadMesh, cylinderMesh, capsuleMesh;
        Texture2D texGlow, texRing, texSmoke, texRune, texStreak, texBubble, texFlame, texSoft;
        FlipbookAtlas earthAttackAtlas, lightningFlashAtlas;
        Transform vfxCamera;

        void Awake()
        {
            if (s_instance == null) s_instance = this;
            sphereMesh = ProcMesh.GetPrimitive(PrimitiveType.Sphere);
            cubeMesh = ProcMesh.GetPrimitive(PrimitiveType.Cube);
            quadMesh = ProcMesh.GetPrimitive(PrimitiveType.Quad);
            cylinderMesh = ProcMesh.GetPrimitive(PrimitiveType.Cylinder);
            capsuleMesh = ProcMesh.GetPrimitive(PrimitiveType.Capsule);
            texGlow = CombatMaterials.GetTexture("glow");
            texRing = CombatMaterials.GetTexture("ring");
            texSmoke = CombatMaterials.GetTexture("smoke");
            texRune = CombatMaterials.GetTexture("rune");
            texStreak = CombatMaterials.GetTexture("streak");
            texBubble = CombatMaterials.GetTexture("bubble");
            texFlame = CombatMaterials.GetTexture("flame");
            texSoft = CombatMaterials.GetTexture("soft");
            earthAttackAtlas = LoadFlipbook("EarthBendingFlipbook.png", 15, 8, 119);
            lightningFlashAtlas = LoadFlipbook("FlashPassFlipbook.png", 4, 2, 8);
            Camera mainCamera = Camera.main;
            if (mainCamera != null) vfxCamera = mainCamera.transform;
            for (int i = 0; i < PoolSize; i++) CreateItem(i);
        }

        FlipbookAtlas LoadFlipbook(string fileName, int columns, int rows, int frames)
        {
            string path = Path.Combine(Application.streamingAssetsPath,
                Path.Combine("DownloadedVfx", fileName));
            if (!File.Exists(path))
            {
                Debug.LogWarning("[ECDS] No se encontró el atlas VFX: " + path);
                return null;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            texture.name = "ECDS_" + Path.GetFileNameWithoutExtension(fileName);
            if (!texture.LoadImage(File.ReadAllBytes(path), true))
            {
                Debug.LogError("[ECDS] No se pudo cargar el atlas VFX: " + path);
                Destroy(texture);
                return null;
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 0;
            return new FlipbookAtlas
            {
                texture = texture,
                columns = columns,
                rows = rows,
                frames = frames,
                tileWidth = 256,
                tileHeight = 144,
                padding = 2
            };
        }

        void CreateItem(int i)
        {
            var go = new GameObject("Fx_" + i);
            go.layer = ProcMesh.VisualLayer;
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mat = CombatMaterials.CreateFxMaterial(texGlow, Color.white, 0.8f);
            mr.sharedMaterial = mat;
            go.SetActive(false);
            pool.Add(new PooledFx
            {
                go = go, tr = go.transform, mr = mr, mf = mf, mat = mat, active = false
            });
        }

        PooledFx Next()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                int idx = (cursor + i) % pool.Count;
                if (!pool[idx].active)
                {
                    cursor = (idx + 1) % pool.Count;
                    return pool[idx];
                }
            }
            // Reciclar el más antiguo si el pool está saturado.
            var oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
                if (pool[i].age / Mathf.Max(0.01f, pool[i].life) > oldest.age / Mathf.Max(0.01f, oldest.life))
                    oldest = pool[i];
            cursor = (pool.IndexOf(oldest) + 1) % pool.Count;
            return oldest;
        }

        PooledFx Launch(FxStyle style, Mesh mesh, Texture tex, Vector3 pos, Color color,
                        float life, float startScale, float endScale,
                        float alphaStart, float alphaEnd, float emissionStart, float emissionEnd)
        {
            var fx = Next();
            fx.active = true;
            fx.style = style;
            fx.age = 0f;
            fx.life = Mathf.Max(0.03f, life);
            fx.color = color;
            fx.startScale = startScale;
            fx.endScale = endScale;
            fx.alphaStart = alphaStart;
            fx.alphaEnd = alphaEnd;
            fx.emissionStart = emissionStart;
            fx.emissionEnd = emissionEnd;
            fx.dissolveStart = 0f;
            fx.dissolveEnd = 0f;
            fx.velocity = Vector3.zero;
            fx.spin = Vector3.zero;
            fx.gravity = 0f;
            fx.baseScale = Vector3.one;
            fx.alignedBeam = false;
            fx.flipbookTexture = null;
            fx.flipbookColumns = fx.flipbookRows = fx.flipbookFrames = 0;
            fx.flipbookTileWidth = fx.flipbookTileHeight = fx.flipbookPadding = 0;
            fx.flipbookFadeStart = 1f;
            fx.faceCamera = false;
            fx.alignBillboardAxis = false;
            fx.billboardAxis = Vector3.zero;

            fx.go.SetActive(true);
            fx.mr.enabled = true;
            fx.mf.sharedMesh = mesh;
            fx.mat.SetTexture("_MainTex", tex != null ? tex : texGlow);
            fx.mat.SetColor("_Color", new Color(color.r, color.g, color.b, Mathf.Clamp(alphaStart, 0f, 0.98f)));
            fx.mat.SetColor("_EmissionColor", color);
            fx.mat.SetFloat("_EmissionStrength", emissionStart);
            fx.mat.SetFloat("_ZWrite", 0f);
            fx.mat.SetFloat("_Dissolve", 0f);
            fx.mat.SetFloat("_Cull", 0f);
            fx.mat.SetTextureScale("_MainTex", Vector2.one);
            fx.mat.SetTextureOffset("_MainTex", Vector2.zero);
            fx.mr.sharedMaterial = fx.mat;
            fx.tr.position = pos;
            fx.tr.rotation = Quaternion.identity;
            fx.tr.localScale = Vector3.one * Mathf.Max(0.001f, startScale);
            return fx;
        }

        static PooledFx LaunchFlipbook(VfxSystem sys, FlipbookAtlas atlas, Vector3 pos, float width,
                                       float life, Vector3 axis, bool alignAxis, float fadeStart)
        {
            if (atlas == null || atlas.texture == null) return null;
            float height = width * (9f / 16f);
            var fx = sys.Launch(FxStyle.Flash, sys.quadMesh, atlas.texture, pos, Color.white,
                                life, 1f, 1f, 0.98f, 0.98f, 0f, 0f);
            fx.flipbookTexture = atlas.texture;
            fx.flipbookColumns = atlas.columns;
            fx.flipbookRows = atlas.rows;
            fx.flipbookFrames = atlas.frames;
            fx.flipbookTileWidth = atlas.tileWidth;
            fx.flipbookTileHeight = atlas.tileHeight;
            fx.flipbookPadding = atlas.padding;
            fx.flipbookFadeStart = Mathf.Clamp01(fadeStart);
            fx.faceCamera = true;
            fx.alignBillboardAxis = alignAxis;
            fx.billboardAxis = axis;
            fx.baseScale = new Vector3(width, height, 1f);
            fx.tr.localScale = fx.baseScale;
            sys.ApplyFlipbookFrame(fx, 0);
            sys.FaceCamera(fx);
            return fx;
        }

        void ApplyFlipbookFrame(PooledFx fx, int frame)
        {
            if (fx.flipbookTexture == null || fx.flipbookColumns <= 0 || fx.flipbookRows <= 0) return;
            int column = frame % fx.flipbookColumns;
            int rowFromTop = frame / fx.flipbookColumns;
            int rowFromBottom = fx.flipbookRows - 1 - rowFromTop;
            int cellWidth = fx.flipbookTileWidth + fx.flipbookPadding * 2;
            int cellHeight = fx.flipbookTileHeight + fx.flipbookPadding * 2;
            fx.mat.SetTextureScale("_MainTex", new Vector2(
                fx.flipbookTileWidth / (float)fx.flipbookTexture.width,
                fx.flipbookTileHeight / (float)fx.flipbookTexture.height));
            fx.mat.SetTextureOffset("_MainTex", new Vector2(
                (column * cellWidth + fx.flipbookPadding) / (float)fx.flipbookTexture.width,
                (rowFromBottom * cellHeight + fx.flipbookPadding) / (float)fx.flipbookTexture.height));
        }

        void FaceCamera(PooledFx fx)
        {
            if (vfxCamera == null)
            {
                Camera mainCamera = Camera.main;
                if (mainCamera != null) vfxCamera = mainCamera.transform;
            }
            if (vfxCamera == null) return;

            Vector3 normal = vfxCamera.position - fx.tr.position;
            if (normal.sqrMagnitude < 0.001f) return;
            normal.Normalize();
            if (!fx.alignBillboardAxis)
            {
                fx.tr.rotation = Quaternion.LookRotation(normal, vfxCamera.up);
                return;
            }

            Vector3 right = Vector3.ProjectOnPlane(fx.billboardAxis, normal);
            if (right.sqrMagnitude < 0.001f) right = Vector3.ProjectOnPlane(vfxCamera.right, normal);
            if (right.sqrMagnitude < 0.001f) return;
            right.Normalize();
            Vector3 up = Vector3.Cross(normal, right).normalized;
            fx.tr.rotation = Quaternion.LookRotation(normal, up);
        }

        public static void Explosion(Vector3 pos, float radius, Color color)
        {
            var sys = Instance;
            float r = Mathf.Max(1.5f, radius);

            // Núcleo luminoso.
            var core = sys.Launch(FxStyle.Flash, sys.sphereMesh, sys.texGlow, pos, Color.Lerp(color, Color.white, 0.5f),
                                  0.32f, r * 0.25f, r * 1.25f, 0.95f, 0f, 4.5f, 0.5f);
            core.spin = new Vector3(0f, 90f, 0f);

            // Onda de choque horizontal.
            var ring = sys.Launch(FxStyle.Ring, sys.quadMesh, sys.texRing, pos + Vector3.up * 0.05f, color,
                                  0.55f, r * 0.4f, r * 2.2f, 0.85f, 0f, 3.0f, 0.2f);
            ring.tr.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.baseScale = new Vector3(1f, 1f, 1f);

            // Esfera de humo en expansión.
            var smoke = sys.Launch(FxStyle.Smoke, sys.sphereMesh, sys.texSmoke, pos + Vector3.up * 0.4f,
                                   new Color(0.28f, 0.27f, 0.27f), 0.9f, r * 0.35f, r * 1.15f, 0.75f, 0f, 0.3f, 0f);
            smoke.velocity = Vector3.up * 1.4f;
            smoke.spin = new Vector3(12f, 30f, 8f);
            smoke.dissolveEnd = 0.9f;

            // Llamarada vertical.
            var flame = sys.Launch(FxStyle.Flame, sys.quadMesh, sys.texFlame, pos + Vector3.up * 0.6f, color,
                                   0.38f, r * 0.3f, r * 1.05f, 0.95f, 0f, 3.5f, 0.4f);
            flame.spin = new Vector3(0f, 40f, 0f);

            // Chispas radiales.
            int sparks = Mathf.Clamp(Mathf.RoundToInt(r * 1.8f), 4, 12);
            for (int i = 0; i < sparks; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.15f;
                dir.Normalize();
                float speed = Random.Range(3.5f, 9f) * Mathf.Clamp(r * 0.35f, 0.6f, 2f);
                var sp = sys.Launch(FxStyle.Spark, sys.sphereMesh, sys.texGlow,
                                    pos + dir * (0.4f + Random.value * 0.4f),
                                    Color.Lerp(color, Color.white, 0.4f), Random.Range(0.3f, 0.55f),
                                    0.16f + Random.value * 0.14f, 0.03f, 0.95f, 0f, 3.2f, 0f);
                sp.velocity = dir * speed;
                sp.gravity = 9f;
            }
        }

        public static void Muzzle(Vector3 pos, Vector3 forward, Color color, float scale)
        {
            var sys = Instance;
            float s = Mathf.Max(0.2f, scale);
            var flash = sys.Launch(FxStyle.Flash, sys.sphereMesh, sys.texGlow, pos + forward * 0.12f,
                                   Color.Lerp(color, Color.white, 0.6f), 0.09f, s * 0.35f, s * 0.9f,
                                   0.95f, 0f, 4f, 1f);
            flash.velocity = forward * 2f;
            var cone = sys.Launch(FxStyle.Flash, sys.sphereMesh, sys.texGlow, pos + forward * 0.35f * s,
                                  color, 0.08f, s * 0.28f, s * 0.72f, 0.8f, 0f, 3f, 0.5f);
            cone.velocity = forward * 5f;
        }

        public static void EarthBendingAttack(Vector3 pos, float width)
        {
            LaunchFlipbook(Instance, Instance.earthAttackAtlas, pos,
                Mathf.Clamp(width, 2f, 7f), 2.5f, Vector3.zero, false, 0.82f);
        }

        public static void LightningFlashPass(Vector3 from, Vector3 to)
        {
            Vector3 axis = to - from;
            if (axis.sqrMagnitude < 0.01f) return;
            float width = Mathf.Clamp(axis.magnitude, 3.5f, 8f);
            LaunchFlipbook(Instance, Instance.lightningFlashAtlas, (from + to) * 0.5f,
                width, 0.27f, axis, true, 0.72f);
        }

        public static void Impact(Vector3 pos, Vector3 normal, Color color, float scale)
        {
            var sys = Instance;
            float s = Mathf.Max(0.25f, scale);
            sys.Launch(FxStyle.Flash, sys.sphereMesh, sys.texGlow, pos + normal * 0.03f,
                       Color.Lerp(color, Color.white, 0.5f), 0.16f, s * 0.2f, s * 0.8f, 0.9f, 0f, 3.5f, 0.5f);
            var ring = sys.Launch(FxStyle.Ring, sys.quadMesh, sys.texRing, pos + normal * 0.04f, color,
                                  0.28f, s * 0.12f, s * 0.9f, 0.85f, 0f, 2.2f, 0f);
            if (normal.sqrMagnitude > 0.001f)
                ring.tr.rotation = Quaternion.LookRotation(normal);
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = (normal + Random.insideUnitSphere * 0.8f).normalized;
                var sp = sys.Launch(FxStyle.Spark, sys.sphereMesh, sys.texGlow, pos + normal * 0.03f,
                                    Color.Lerp(color, Color.white, 0.3f), 0.25f, s * 0.1f, s * 0.02f,
                                    0.9f, 0f, 2.8f, 0f);
                sp.velocity = d * Random.Range(2f, 4.5f) * s;
                sp.gravity = 7f;
            }
        }

        public static void Trail(Vector3 pos, Color color, float size, bool smoke)
        {
            var sys = Instance;
            if (smoke)
            {
                var fx = sys.Launch(FxStyle.Smoke, sys.sphereMesh, sys.texSmoke, pos,
                                    new Color(0.45f, 0.43f, 0.42f), 0.55f, size * 0.8f, size * 2.4f,
                                    0.5f, 0f, 0.15f, 0f);
                fx.velocity = Vector3.up * 0.45f + Random.insideUnitSphere * 0.2f;
                fx.spin = Random.insideUnitSphere * 40f;
                fx.dissolveEnd = 0.8f;
            }
            else
            {
                var fx = sys.Launch(FxStyle.Trail, sys.sphereMesh, sys.texGlow, pos, color,
                                    0.22f, size, size * 0.1f, 0.7f, 0f, 2.6f, 0.2f);
                fx.velocity = Vector3.up * 0.15f;
            }
        }

        public static void Beam(Vector3 from, Vector3 to, Color color, float width, float life = 0.16f)
        {
            var sys = Instance;
            Vector3 delta = to - from;
            float len = delta.magnitude;
            if (len < 0.05f) return;
            var fx = sys.Launch(FxStyle.Beam, sys.cubeMesh, sys.texStreak, (from + to) * 0.5f, color,
                                life, 1f, 1f, 1f, 0f, 4.5f, 0.5f);
            fx.alignedBeam = true;
            fx.baseScale = new Vector3(width, width, len);
            fx.tr.rotation = Quaternion.LookRotation(delta / len);
            fx.tr.localScale = fx.baseScale;
            fx.spin = Vector3.zero;
            fx.lookTarget = delta;

            var halo = sys.Launch(FxStyle.Beam, sys.cubeMesh, sys.texGlow, (from + to) * 0.5f,
                                  Color.Lerp(color, Color.white, 0.4f), life * 1.2f, 1f, 1f, 0.7f, 0f, 3f, 0f);
            halo.alignedBeam = true;
            halo.baseScale = new Vector3(width * 2.6f, width * 2.6f, len);
            halo.tr.rotation = fx.tr.rotation;
            halo.tr.localScale = halo.baseScale;
        }

        public static void Rune(Vector3 pos, Color color, float radius, float life = 1.2f)
        {
            var sys = Instance;
            var fx = sys.Launch(FxStyle.Rune, sys.quadMesh, sys.texRune, pos + Vector3.up * 0.06f, color,
                                life, radius * 2f, radius * 2f, 0.9f, 0f, 3f, 0.4f);
            fx.tr.rotation = Quaternion.Euler(90f, 0f, 0f);
            fx.spin = Vector3.zero;
        }

        public static void Shockwave(Vector3 pos, Color color, float radius, float life = 0.4f)
        {
            var sys = Instance;
            var fx = sys.Launch(FxStyle.Shockwave, sys.quadMesh, sys.texRing, pos + Vector3.up * 0.05f, color,
                                life, radius * 0.3f, radius * 2f, 0.9f, 0f, 3.5f, 0.4f);
            fx.tr.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public static void HealPulse(Vector3 pos, Color color)
        {
            var sys = Instance;
            for (int i = 0; i < 2; i++)
            {
                var fx = sys.Launch(FxStyle.Ring, sys.quadMesh, sys.texRing, pos + Vector3.up * (0.1f + i * 0.8f),
                                    color, 0.8f + i * 0.25f, 0.5f, 5f + i * 2f, 0.85f, 0f, 2.6f, 0.3f);
                fx.tr.rotation = Quaternion.Euler(90f, 0f, 0f);
                fx.velocity = Vector3.up * (1.2f + i * 0.4f);
            }
        }

        public static void SmokePuff(Vector3 pos, Color color, float size)
        {
            var sys = Instance;
            var fx = sys.Launch(FxStyle.Smoke, sys.sphereMesh, sys.texSmoke, pos, color,
                                0.9f, size, size * 2.6f, 0.6f, 0f, 0.2f, 0f);
            fx.velocity = Vector3.up * 0.8f;
            fx.spin = Random.insideUnitSphere * 30f;
            fx.dissolveEnd = 0.85f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < pool.Count; i++)
            {
                var fx = pool[i];
                if (!fx.active) continue;
                fx.age += dt;
                float t = Mathf.Clamp01(fx.age / fx.life);
                if (t >= 1f)
                {
                    fx.active = false;
                    fx.go.SetActive(false);
                    continue;
                }
                float ease = fx.style == FxStyle.Smoke ? ProcTween.OutQuad(t) : ProcTween.OutCubic(t);
                float scale = Mathf.Lerp(fx.startScale, fx.endScale, ease);
                if (fx.alignedBeam)
                {
                    float w = Mathf.Lerp(1f, 0.15f, ProcTween.InCubic(t));
                    fx.tr.localScale = new Vector3(fx.baseScale.x * w, fx.baseScale.y * w, fx.baseScale.z);
                }
                else
                {
                    fx.tr.localScale = fx.baseScale * scale;
                }

                if (fx.velocity.sqrMagnitude > 0.0001f || fx.gravity > 0f)
                {
                    fx.velocity += Vector3.down * fx.gravity * dt;
                    fx.tr.position += fx.velocity * dt;
                }
                if (fx.spin.sqrMagnitude > 0.001f)
                    fx.tr.Rotate(fx.spin * dt, Space.Self);

                float alpha = Mathf.Lerp(fx.alphaStart, fx.alphaEnd, t);
                if (fx.style == FxStyle.Smoke || fx.style == FxStyle.Trail)
                    alpha *= Mathf.Clamp01(1f - t * 0.8f);
                if (fx.flipbookTexture != null)
                {
                    float fadeT = Mathf.Clamp01((t - fx.flipbookFadeStart) /
                                                Mathf.Max(0.001f, 1f - fx.flipbookFadeStart));
                    alpha *= 1f - ProcTween.InCubic(fadeT);
                    int frame = Mathf.Min(fx.flipbookFrames - 1,
                        Mathf.FloorToInt(t * fx.flipbookFrames));
                    ApplyFlipbookFrame(fx, frame);
                    if (fx.faceCamera) FaceCamera(fx);
                }
                fx.mat.SetColor("_Color", new Color(fx.color.r, fx.color.g, fx.color.b, Mathf.Clamp(alpha, 0f, 0.98f)));
                fx.mat.SetFloat("_EmissionStrength", Mathf.Lerp(fx.emissionStart, fx.emissionEnd, ease));
                if (fx.dissolveEnd > 0.001f)
                    fx.mat.SetFloat("_Dissolve", Mathf.Lerp(fx.dissolveStart, fx.dissolveEnd, ProcTween.InCubic(t)));
            }
        }

        /// <summary>Desactiva todos los efectos activos (al volver al menú o cambiar de escena).</summary>
        public static void ClearAll()
        {
            if (s_instance == null) return;
            for (int i = 0; i < s_instance.pool.Count; i++)
            {
                var fx = s_instance.pool[i];
                fx.active = false;
                if (fx.go != null) fx.go.SetActive(false);
            }
        }
    }
}
