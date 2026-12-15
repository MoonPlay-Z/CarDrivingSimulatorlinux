using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace ECDS
{
    /// <summary>
    /// Punto de entrada del vertical slice.
    /// Carga los AssetBundles originales del juego desde StreamingAssets/Bundles,
    /// carga la escena de la ciudad de forma aditiva y coloca el coche jugable.
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        public const string BundleFolder = "Bundles";
        const string MaxGraphicsPreference = "ecds.graphics.max";
        public string sceneToLoad = "LA_02_SceneCITY";
        public string carBundle = "car_043";
        public string carPrefab = "P_car-043_DNW_N3_01";

        public static Bootstrap Instance { get; private set; }

        readonly List<AssetBundle> loaded = new List<AssetBundle>();
        AssetBundle carBundleHandle;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static bool MaxGraphicsMode
        {
            get { return PlayerPrefs.GetInt(MaxGraphicsPreference, 1) != 0; }
        }

        public static void SetMaxGraphicsMode(bool enabled)
        {
            int qualityCount = QualitySettings.names.Length;
            if (qualityCount > 0)
                QualitySettings.SetQualityLevel(enabled ? qualityCount - 1 : Mathf.Min(3, qualityCount - 1), true);

            QualitySettings.vSyncCount = enabled ? 1 : 0;
            QualitySettings.shadows = enabled ? ShadowQuality.All : ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = enabled ? ShadowResolution.VeryHigh : ShadowResolution.High;
            QualitySettings.shadowCascades = enabled ? 4 : 2;
            QualitySettings.shadowDistance = enabled ? 150f : 45f;
            QualitySettings.antiAliasing = enabled ? 8 : 0;
            QualitySettings.lodBias = enabled ? 2f : 1.2f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.realtimeReflectionProbes = enabled;
            QualitySettings.softParticles = enabled;
            QualitySettings.skinWeights = enabled ? SkinWeights.Unlimited : SkinWeights.FourBones;
            QualitySettings.streamingMipmapsActive = false;
            Application.targetFrameRate = 60;

            PlayerPrefs.SetInt(MaxGraphicsPreference, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        IEnumerator Start()
        {
            SetMaxGraphicsMode(MaxGraphicsMode);
            Time.fixedDeltaTime = 0.02f;
            Physics.defaultSolverIterations = 8;

            yield return StartCoroutine(LoadBundles());

            if (HasArg("-cityortho"))
            {
                var city = Resources.Load<GameObject>("CityOrtogonal/CityOrtogonal");
                if (city == null)
                {
                    Debug.LogError("[ECDS] No se encontró Resources/CityOrtogonal/CityOrtogonal.fbx. " +
                                   "Exporta primero ciudadortogonal.26.blend.");
                    yield break;
                }
                Instantiate(city, Vector3.zero, Quaternion.identity);
                sceneLoaded = true;
                Debug.Log("[ECDS] Ciudad ortogonal cargada desde el archivo Blender.");
            }
            else
            {
                var op = SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Additive);
                if (op == null)
                {
                    Debug.LogError("[ECDS] No se pudo cargar la escena " + sceneToLoad +
                                   ". ¿Está el bundle correcto en StreamingAssets?");
                    yield break;
                }
                while (!op.isDone) yield return null;
                sceneLoaded = true;
                Debug.Log("[ECDS] Escena cargada: " + sceneToLoad);
            }

            yield return null;

            // Cielo/ambiente: los shaders de skybox del bundle no compilan en Linux.
            SetupLighting();
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.58f, 0.66f, 0.78f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = 900f;

            DisableMobileAdObjects();
            TextureLibrary.Init();
            MaterialFixer.Fix();
            VisualUpgrade.Init();
            PostProcessingSetup.Init();
            WorldColliders.Ensure();
            StartCoroutine(DiagnoseMaterials());
            SetupMenuCamera();
            gameObject.AddComponent<WeatherController>();

            gameObject.AddComponent<MainMenuUI>();
            Debug.Log("[ECDS] Menú principal listo (pulsa Jugar)");

            ParseCarArg();
            if (HasArg("-autoplay")) Play();
            if (!string.IsNullOrEmpty(capturePath)) StartCoroutine(CaptureRoutine());
        }

        void DisableMobileAdObjects()
        {
            var objects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            int disabled = 0;
            foreach (var go in objects)
            {
                if (go == null || !go.activeInHierarchy) continue;
                string name = go.name.ToLowerInvariant();
                if (!name.Contains("anzuad") && !name.Contains("gadsme") &&
                    !name.Contains("unregisteredoverlay") && !name.Contains("video 16:9"))
                    continue;

                go.SetActive(false);
                disabled++;
            }

            Debug.Log("[ECDS] Objetos publicitarios móviles desactivados: " + disabled);
        }

        string capturePath;
        float captureDelay = 8f;

        void ParseCarArg()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-car")
                {
                    selectedCarId = args[i + 1];
                    selectedCarPrefab = ResolvePrefabName(selectedCarId);
                    Debug.Log("[ECDS] Coche forzado por línea de comandos: " + selectedCarId +
                              " -> " + selectedCarPrefab);
                }
                else if (args[i] == "-capture")
                {
                    capturePath = args[i + 1];
                }
                else if (args[i] == "-capturedelay")
                {
                    float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out captureDelay);
                }
            }
        }

        IEnumerator CaptureRoutine()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, captureDelay));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(capturePath);
            Debug.Log("[ECDS] Captura solicitada: " + capturePath);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        IEnumerator DiagnoseMaterials()
        {
            yield return new WaitForSeconds(3f);
            var rs = Object.FindObjectsOfType<Renderer>(true);
            int total = 0, active = 0, inactive = 0, batched = 0, bad = 0;
            var sample = new List<string>();
            foreach (var r in rs)
            {
                if (r == null) continue;
                total++;
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff)
                {
                    inactive++;
                    continue;
                }
                active++;
                if (r.isPartOfStaticBatch) batched++;
                foreach (var m in r.sharedMaterials)
                {
                    string sn = m == null || m.shader == null ? "<null>" : m.shader.name;
                    if (!sn.StartsWith("Legacy Shaders") && !sn.StartsWith("Standard") &&
                        !sn.StartsWith("ECDS") && !sn.StartsWith("Particles/") &&
                        !sn.StartsWith("Unlit/") && !sn.StartsWith("Sprites/") &&
                        !sn.StartsWith("UI/"))
                    {
                        bad++;
                        if (sample.Count < 8)
                            sample.Add(r.gameObject.name + " -> " + sn + " (batch=" + r.isPartOfStaticBatch + ")");
                        break;
                    }
                }
            }
            Debug.Log("[ECDS] Diagnóstico: " + total + " renderers, " + active +
                      " activos (" + inactive + " inactivos), " + batched +
                      " activos en static batch, " + bad + " activos con shader no Built-in | " +
                      string.Join(" ; ", sample));

        }

        /// <summary>
        /// Sol + cielo del remake. Los bundles traen luces del juego original que
        /// dependen de scripts IL2CPP no recuperables, y sus domos de cielo usan
        /// shaders GLES3 que no compilan en Linux.
        /// </summary>
        void SetupLighting()
        {
            Light sun = null;
            foreach (var l in Object.FindObjectsOfType<Light>(false))
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.name != "ECDS_Sun")
                {
                    // Las luces del bundle no tienen shaders válidos: se reaprovecha
                    // la orientación, pero con parámetros del remake.
                    sun = l;
                    break;
                }
            }
            if (sun == null)
            {
                var go = new GameObject("ECDS_Sun");
                DontDestroyOnLoad(go);
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
                go.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            }
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.95f;

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.40f, 0.46f);

            var skyShader = Resources.Load<Shader>("ECDSSky");
            if (skyShader == null) skyShader = Shader.Find("ECDS/Sky");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "ECDS Sky" };
                sky.SetColor("_Horizon", new Color(0.70f, 0.79f, 0.88f));
                sky.SetColor("_Zenith", new Color(0.26f, 0.47f, 0.78f));
                sky.SetColor("_SunColor", new Color(1f, 0.96f, 0.84f));
                sky.SetVector("_SunDir", (sun.transform.rotation * Vector3.forward).normalized);
                sky.SetFloat("_Cloudiness", 0.3f);
                RenderSettings.skybox = sky;
            }
            else
            {
                Debug.LogWarning("[ECDS] No se encontró ECDS/Sky");
            }
        }

        static bool HasArg(string arg)
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a == arg) return true;
            return false;
        }

        Transform FindStart()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go.name == "StartPoint") return go.transform;
            return null;
        }

        bool fallbackStartLogged;
        bool cityRoadMarkingsCreated;

        void ResolveSpawnPose(Transform start, out Vector3 position, out Quaternion rotation, out float groundY)
        {
            if (start != null)
            {
                groundY = start.position.y;
                position = start.position + Vector3.up * 1.2f;
                rotation = start.rotation;
                return;
            }

            var road = GameObject.Find("M_Road-City_New");
            var roadRenderer = road != null ? road.GetComponent<Renderer>() : null;
            if (roadRenderer != null)
            {
                Bounds bounds = roadRenderer.bounds;
                Vector3 forward = bounds.size.z >= bounds.size.x ? Vector3.forward : Vector3.right;
                rotation = Quaternion.LookRotation(forward, Vector3.up);

                Vector3 center = bounds.center;
                groundY = bounds.max.y;
                bool foundRoadSurface = false;
                for (int radius = 0; radius <= 30 && !foundRoadSurface; radius += 2)
                {
                    for (int x = -radius; x <= radius && !foundRoadSurface; x += 2)
                    {
                        for (int z = -radius; z <= radius; z += 2)
                        {
                            if (radius > 0 && Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;

                            Vector3 origin = new Vector3(center.x + x, bounds.max.y + 50f, center.z + z);
                            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 100f,
                                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                                hit.collider.gameObject != road)
                                continue;

                            center = hit.point;
                            groundY = hit.point.y;
                            foundRoadSurface = true;
                            break;
                        }
                    }
                }

                position = new Vector3(center.x, groundY + 1.2f, center.z);
                if (!fallbackStartLogged)
                {
                    Debug.LogWarning("[ECDS] La escena no tiene StartPoint; se usa la calzada " +
                                     "M_Road-City_New en " + position + ".");
                    fallbackStartLogged = true;
                }
                return;
            }

            groundY = 1.8f;
            position = new Vector3(480f, 3f, 38f);
            rotation = Quaternion.identity;
            if (!fallbackStartLogged)
            {
                Debug.LogWarning("[ECDS] No se encontró StartPoint ni M_Road-City_New; " +
                                 "se usa la posición de respaldo " + position + ".");
                fallbackStartLogged = true;
            }
        }

        void SetupMenuCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("SliceCamera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.55f, 0.68f, 0.82f);
            cam.useOcclusionCulling = false;
            // Una etiqueta vacía hace que Unity reemplace todos los shaders;
            // null no garantiza renderizar materiales sin una etiqueta RenderType.
            var repl = Resources.Load<Shader>("ECDSWorldReplacement");
            if (repl == null) repl = Shader.Find("ECDS/WorldReplacement");
            if (repl == null)
                Debug.LogWarning("[ECDS] No se encontró ECDS/WorldReplacement");
            else
                cam.SetReplacementShader(repl, string.Empty);
            Transform start = FindStart();
            ResolveSpawnPose(start, out Vector3 target, out Quaternion rotation, out float groundY);
            if (start == null)
                CreateCityRoadMarkings(target, rotation, groundY);
            cam.transform.position = target + rotation * new Vector3(0f, 4.5f, -9f);
            cam.transform.LookAt(target + Vector3.up * 0.5f);
        }

        void CreateCityRoadMarkings(Vector3 spawn, Quaternion rotation, float groundY)
        {
            if (cityRoadMarkingsCreated) return;
            var road = GameObject.Find("M_Road-City_New");
            var roadRenderer = road != null ? road.GetComponent<Renderer>() : null;
            if (roadRenderer == null) return;

            cityRoadMarkingsCreated = true;
            float roadWidth = Mathf.Abs((rotation * Vector3.forward).x) > 0.5f
                ? roadRenderer.bounds.size.z
                : roadRenderer.bounds.size.x;
            float halfWidth = Mathf.Clamp(roadWidth * 0.42f, 2f, 10f);
            float laneOffset = halfWidth * 0.52f;

            var root = new GameObject("ECDS_CityRoadMarkings");
            root.transform.SetPositionAndRotation(
                new Vector3(spawn.x, groundY + 0.035f, spawn.z), rotation);

            Shader shader = Resources.Load<Shader>("ECDSWorldReplacement");
            if (shader == null) shader = Shader.Find("ECDS/WorldReplacement");
            if (shader == null)
            {
                Debug.LogError("[ECDS] No se pueden crear marcas: falta ECDS/WorldReplacement.");
                Destroy(root);
                return;
            }

            Texture2D atlas = TextureLibrary.GetTexture("ECDS_CityLaneAtlas");
            Texture2D busTexture = atlas != null ? CropAtlasBand(atlas, 0.53f, 0.98f, "ECDS_BusLane") : null;
            Texture2D bikeTexture = atlas != null ? CropAtlasBand(atlas, 0.02f, 0.24f, "ECDS_CycleLane") : null;
            Material busMaterial = CreateRoadMarkingMaterial(
                shader, busTexture, atlas == null ? new Color(0.43f, 0.18f, 0.15f) : Color.white,
                "ECDS Bus Lane");
            Material bikeMaterial = CreateRoadMarkingMaterial(
                shader, bikeTexture, atlas == null ? new Color(0.16f, 0.34f, 0.22f) : Color.white,
                "ECDS Cycle Lane");
            Material crossingMaterial = CreateRoadMarkingMaterial(
                shader, Texture2D.whiteTexture, new Color(0.88f, 0.87f, 0.81f),
                "ECDS Crosswalk");

            AddRoadOverlay(root.transform, "BusLane", busMaterial,
                new[] { new Vector4(-laneOffset, 15f, halfWidth * 0.16f, 28f) },
                atlas != null ? new Rect(0f, 0f, 2f, 1f) : new Rect(0f, 0f, 1f, 1f), 0f);
            AddRoadOverlay(root.transform, "CycleLane", bikeMaterial,
                new[] { new Vector4(laneOffset, 15f, halfWidth * 0.12f, 28f) },
                atlas != null ? new Rect(0f, 0f, 2f, 1f) : new Rect(0f, 0f, 1f, 1f), 0f);

            const int stripeCount = 12;
            const float stripeSpacing = 0.85f;
            var stripes = new Vector4[stripeCount];
            for (int i = 0; i < stripeCount; i++)
            {
                float z = 12f + (i - (stripeCount - 1) * 0.5f) * stripeSpacing;
                stripes[i] = new Vector4(0f, z, halfWidth * 0.94f, 0.24f);
            }
            AddRoadOverlay(root.transform, "Crosswalk", crossingMaterial, stripes,
                new Rect(0f, 0f, 1f, 1f), 0.02f);

            Debug.Log("[ECDS] Marcas locales de avenida colocadas sobre M_Road-City_New; " +
                      "ancho de calzada estimado " + roadWidth.ToString("F1") + " m.");
        }

        static Material CreateRoadMarkingMaterial(Shader shader, Texture texture, Color color, string name)
        {
            var material = new Material(shader) { name = name };
            material.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
            material.SetColor("_Color", color);
            material.SetFloat("_UseCutout", 0f);
            material.SetFloat("_Cull", 2f);
            material.SetFloat("_ZWrite", 1f);
            return material;
        }

        static void AddRoadOverlay(Transform parent, string name, Material material,
                                   Vector4[] quads, Rect uvRect, float height)
        {
            var vertices = new List<Vector3>(quads.Length * 4);
            var uv = new List<Vector2>(quads.Length * 4);
            var triangles = new List<int>(quads.Length * 6);
            foreach (Vector4 quad in quads)
            {
                float centerX = quad.x;
                float centerZ = quad.y;
                float halfWidth = quad.z;
                float halfLength = quad.w;
                int first = vertices.Count;
                vertices.Add(new Vector3(centerX - halfWidth, height, centerZ - halfLength));
                vertices.Add(new Vector3(centerX + halfWidth, height, centerZ - halfLength));
                vertices.Add(new Vector3(centerX + halfWidth, height, centerZ + halfLength));
                vertices.Add(new Vector3(centerX - halfWidth, height, centerZ + halfLength));

                uv.Add(new Vector2(uvRect.xMin, uvRect.yMin));
                uv.Add(new Vector2(uvRect.xMin, uvRect.yMax));
                uv.Add(new Vector2(uvRect.xMax, uvRect.yMax));
                uv.Add(new Vector2(uvRect.xMax, uvRect.yMin));

                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
                triangles.Add(first);
                triangles.Add(first + 3);
                triangles.Add(first + 2);
            }

            var mesh = new Mesh { name = "ECDS_" + name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var overlay = new GameObject(name);
            overlay.transform.SetParent(parent, false);
            overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = overlay.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Texture2D CropAtlasBand(Texture2D atlas, float minV, float maxV, string name)
        {
            int y = Mathf.Clamp(Mathf.FloorToInt(minV * atlas.height), 0, atlas.height - 1);
            int top = Mathf.Clamp(Mathf.CeilToInt(maxV * atlas.height), y + 1, atlas.height);
            int height = top - y;
            var texture = new Texture2D(atlas.width, height, TextureFormat.RGBA32, true, false)
            {
                name = name,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            texture.SetPixels(atlas.GetPixels(0, y, atlas.width, height));
            texture.Apply(true, false);
            return texture;
        }

        public bool IsPlaying { get; private set; }
        bool sceneLoaded;
        Vector3 lastSpawnPos;
        Quaternion lastSpawnRot = Quaternion.identity;

        /// <summary>Red de seguridad: si el coche cae del mundo, vuelve al inicio.</summary>
        void Update()
        {
            if (!IsPlaying || currentCar == null) return;
            if (currentCar.transform.position.y < lastSpawnPos.y - 25f)
            {
                Debug.LogWarning("[ECDS] El coche cayó del mundo; reaparece en el StartPoint.");
                currentCar.transform.position = lastSpawnPos + Vector3.up * 1.5f;
                currentCar.transform.rotation = lastSpawnRot;
                var rb = currentCar.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        /// <summary>Arranca la partida desde el menú.</summary>
        public void Play()
        {
            if (IsPlaying || !sceneLoaded) return;
            StartCoroutine(PlayRoutine());
        }

        IEnumerator PlayRoutine()
        {
            SpawnPlayer();
            IsPlaying = true;
            yield return null;
        }

        /// <summary>Vuelve al menú principal (destruye el coche y la cámara de juego).</summary>
        public void BackToMenu()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (currentCar != null) { Destroy(currentCar); currentCar = null; }
            var traffic = transform.Find("ECDS_Traffic");
            if (traffic != null) Destroy(traffic.gameObject);
            if (hud != null) { Destroy(hud); hud = null; }
            StartCoroutine(CleanupCombatNextFrame());
            SetupMenuCamera();
        }

        IEnumerator CleanupCombatNextFrame()
        {
            yield return null;
            ProjectileManager.ClearAll();
            VfxSystem.ClearAll();
            ExplosionSystem.ClearPending();
            CombatStats.Reset();
        }

        IEnumerator LoadBundles()
        {
            string dir = Path.Combine(Application.streamingAssetsPath, BundleFolder);
            if (!Directory.Exists(dir))
            {
                Debug.LogError("[ECDS] No existe " + dir);
                yield break;
            }

            // Orden de dependencias: primero los bundles compartidos, al final escenas y coches.
            string[] order = { "common_assets", "common_assets_extreme", "car_sd_assets", "sd_assets", "sd_assets_xtreme", "ms_common" };
            var files = new List<string>(Directory.GetFiles(dir, "*.bundle"));
            files = SortByDependency(files, order);

            foreach (string path in files)
            {
                var bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    Debug.LogWarning("[ECDS] Bundle nulo: " + path);
                    continue;
                }
                loaded.Add(bundle);
                if (Path.GetFileNameWithoutExtension(path) == carBundle) carBundleHandle = bundle;
                yield return null;
            }
            Debug.Log("[ECDS] Bundles cargados: " + loaded.Count);
        }

        static List<string> SortByDependency(List<string> files, string[] first)
        {
            var result = new List<string>();
            foreach (string wanted in first)
            {
                for (int i = 0; i < files.Count; i++)
                {
                    if (Path.GetFileNameWithoutExtension(files[i]) == wanted)
                    {
                        result.Add(files[i]);
                        files.RemoveAt(i);
                        break;
                    }
                }
            }
            result.AddRange(files);
            return result;
        }

        // Resuelve el nombre de un prefab de coche a partir del id (ej. "car_043" -> "car-043").
        public string ResolvePrefabName(string carId)
        {
            if (string.IsNullOrEmpty(carId)) return null;
            string token = carId.Replace("_", "-");
            string best = null;
            int bestScore = int.MinValue;
            foreach (string n in AllAssetNames())
            {
                if (string.IsNullOrEmpty(n) || !n.Contains(token)) continue;
                string file = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
                if (!file.EndsWith(".prefab")) continue;

                int score = 0;
                if (file.StartsWith("p_car")) score += 40;
                if (file.Contains("dummy")) score -= 60;
                if (file.Contains("extramesh") || file.Contains("megaskin") || file.Contains("extra")) score -= 40;
                if (file.Contains("_body") || file.Contains("_detail") || file.Contains("_flares")) score -= 30;
                if (score > bestScore) { bestScore = score; best = n; }
            }
            return best;
        }

        // Nombres de todos los assets de los bundles cargados (para el menú).
        public List<string> AllAssetNames()
        {
            var set = new List<string>();
            var seen = new HashSet<string>();
            foreach (var b in loaded)
            {
                string[] names;
                try { names = b.GetAllAssetNames(); } catch { continue; }
                foreach (string n in names)
                {
                    if (n != null && seen.Add(n)) set.Add(n);
                }
            }
            return set;
        }

        // Carga el prefab de rueda por defecto del juego original (preset wheels).
        public GameObject LoadWheelPrefab()
        {
            string fallback = null;
            foreach (string n in AllAssetNames())
            {
                if (string.IsNullOrEmpty(n)) continue;
                string f = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
                if (!f.StartsWith("p_carwheel_") || !f.EndsWith(".prefab")) continue;
                if (f.Contains("gar") || f.Contains("brake") || f.Contains("disc") || f.Contains("caliper"))
                    continue;
                if (f.StartsWith("p_carwheel_d01")) return LoadPrefabByName(n);
                if (fallback == null) fallback = n;
            }
            return fallback != null ? LoadPrefabByName(fallback) : null;
        }

        GameObject currentCar;

        // Carga un prefab por nombre, buscando en todos los bundles cargados.
        // Se toleran mayúsculas/minúsculas y bundles de escena (LoadAsset no válido).
        GameObject LoadPrefabByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string wanted = name.Replace('\\', '/').ToLowerInvariant();
            string file = wanted.Substring(wanted.LastIndexOf('/') + 1);

            // Primero el bundle del coche (rápido), luego el resto.
            var ordered = new List<AssetBundle>();
            if (carBundleHandle != null) ordered.Add(carBundleHandle);
            foreach (var b in loaded) if (b != null && b != carBundleHandle) ordered.Add(b);

            foreach (var b in ordered)
            {
                try
                {
                    var p = b.LoadAsset<GameObject>(name);
                    if (p != null) return p;
                }
                catch { }

                string[] names;
                try { names = b.GetAllAssetNames(); } catch { continue; }
                foreach (string n in names)
                {
                    if (string.IsNullOrEmpty(n)) continue;
                    string nl = n.ToLowerInvariant();
                    if (nl != wanted && !nl.EndsWith("/" + file)) continue;
                    try
                    {
                        var p = b.LoadAsset<GameObject>(n);
                        if (p != null) return p;
                    }
                    catch { }
                }
            }
            return null;
        }

        GameObject[] LoadTrafficPrefabs()
        {
            var prefabs = new List<GameObject>();
            var assetNames = AllAssetNames();
            for (int i = 1; i <= 8; i++)
            {
                string prefabName = "pl_car_traffic_" + i.ToString("00") + ".prefab";
                foreach (string assetName in assetNames)
                {
                    if (string.IsNullOrEmpty(assetName))
                        continue;
                    string normalizedName = assetName.Replace('\\', '/').ToLowerInvariant();
                    if (!normalizedName.EndsWith("/" + prefabName) && normalizedName != prefabName)
                        continue;

                    var prefab = LoadPrefabByName(assetName);
                    if (prefab != null)
                    {
                        prefabs.Add(prefab);
                        break;
                    }
                }
            }

            if (prefabs.Count == 0)
                Debug.LogWarning("[ECDS] No se encontraron prefabs PL_Car_Traffic_01..08.");
            else
                Debug.Log("[ECDS] Prefabs de tráfico cargados: " + prefabs.Count);
            return prefabs.ToArray();
        }

        GameObject[] LoadBattleVehiclePrefabs()
        {
            var prefabs = new List<GameObject>();
            var seen = new HashSet<string>();
            List<CarInfo> cars = CarGarage.Load(AllAssetNames());
            foreach (var car in cars)
            {
                if (car == null || string.IsNullOrEmpty(car.prefabName) ||
                    !seen.Add(car.prefabName))
                    continue;

                var prefab = LoadPrefabByName(car.prefabName);
                if (prefab != null)
                    prefabs.Add(prefab);
            }

            if (prefabs.Count == 0)
                prefabs.AddRange(LoadTrafficPrefabs());

            Debug.Log("[ECDS] Modelos de coches para la batalla: " + prefabs.Count);
            return prefabs.ToArray();
        }

        // Instancia el coche en el StartPoint y lo prepara (controlador, cámara, HUD).
        GameObject SpawnCarAtStart(string prefabName)
        {
            Transform start = FindStart();
            ResolveSpawnPose(start, out Vector3 pos, out Quaternion rot, out float groundY);
            lastSpawnPos = pos;
            lastSpawnRot = rot;

            GameObject car = null;
            if (prefabName != null) car = LoadPrefabByName(prefabName);
            if (car == null)
            {
                // Último recurso: el coche por defecto, nunca un prefab cualquiera.
                car = LoadPrefabByName(carPrefab);
            }
            if (car == null)
            {
                Debug.LogWarning("[ECDS] No se encontró el prefab " + prefabName + "; se crea una caja provisional.");
                car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.transform.position = pos;
                car.transform.rotation = rot;
                car.transform.localScale = new Vector3(1.9f, 1.3f, 4.4f);
            }
            else
            {
                car = Instantiate(car, pos, rot);
            }

            // Física fiable: los prefabs no siempre traen collider utilizable.
            CarSetup.EnsurePhysics(car);
            if (!CarSetup.EnsureClearSpawn(car, groundY))
            {
                Destroy(car);
                return null;
            }
            lastSpawnPos = car.transform.position;
            lastSpawnRot = car.transform.rotation;

            if (car.GetComponent<ArcadeCarController>() == null)
                car.AddComponent<ArcadeCarController>();

            var controller = car.GetComponent<ArcadeCarController>();
            controller.SetRespawn(lastSpawnPos, lastSpawnRot);
            controller.autopilot = HasArg("-drive");
            controller.lockInput = HasArg("-noinput");
            int wheelVisuals = controller.AttachWheelVisuals(LoadWheelPrefab());
            if (wheelVisuals < 4)
                Debug.LogWarning("[ECDS] Solo se montaron " + wheelVisuals + " ruedas visuales.");
            else
                Debug.Log("[ECDS] Ruedas visuales montadas: " + wheelVisuals);

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("SliceCamera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }
            cam.useOcclusionCulling = false;
            if (cam.GetComponent<FollowCamera>() == null) cam.gameObject.AddComponent<FollowCamera>();

            var follow = cam.GetComponent<FollowCamera>();
            follow.target = car.transform;
            follow.SnapBehind();

            int matsFixed = MaterialFixer.Fix(car);
            CarPaint.AttachBranding(car);

            currentCar = car;
            BlobShadow.Setup(currentCar.transform);
            // Reflection probe en tiempo real (baja resolución) para la pintura
            // y los cristales del coche.
            var probe = car.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.resolution = 128;
            probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
            probe.transform.position = car.transform.position;
            Debug.Log("[ECDS] Coche en " + pos + " rot " + rot.eulerAngles +
                      " | prefab: " + (currentCar.name));
            return car;
        }

        public string selectedCarId = "car_043";
        public string selectedCarPrefab;
        SliceHud hud;

        void SpawnPlayer()
        {
            // El menú fija selectedCarPrefab; si no hay, se usa el coche por defecto.
            string prefab = selectedCarPrefab;
            if (string.IsNullOrEmpty(prefab)) prefab = ResolvePrefabName(selectedCarId);
            if (string.IsNullOrEmpty(prefab)) prefab = carPrefab;
            SpawnCarAtStart(prefab);

            // Sistema de combate: armas, magia, escudos, muros y arena de enemigos.
            if (currentCar != null)
            {
                var controller = currentCar.GetComponent<ArcadeCarController>();
                if (controller != null)
                    CombatRig.Attach(currentCar, controller, selectedCarId);
            }

            if (currentCar != null)
            {
                var trafficRoot = new GameObject("ECDS_Traffic");
                trafficRoot.transform.SetParent(transform, false);
                trafficRoot.AddComponent<TrafficManager>().Configure(
                    currentCar.transform, LoadBattleVehiclePrefabs(), LoadWheelPrefab());
            }

            if (hud == null) hud = gameObject.AddComponent<SliceHud>();
            StartCoroutine(FinishCarSetup());
        }

        /// <summary>
        /// El coche termina de montarse (carrocería, ruedas, luces) en los primeros
        /// frames, así que materiales y pintura se aplican cuando ya está completo.
        /// </summary>
        IEnumerator FinishCarSetup()
        {
            yield return null;
            yield return null;
            if (currentCar == null) yield break;

            int fixedMats = MaterialFixer.Fix(currentCar);
            Color paint = new Color(PlayerPrefs.GetFloat("ecds.paintR", 1f),
                                    PlayerPrefs.GetFloat("ecds.paintG", 1f),
                                    PlayerPrefs.GetFloat("ecds.paintB", 1f));
            int painted = CarPaint.Apply(currentCar, paint);
            Debug.Log("[ECDS] Coche completo: " + fixedMats + " materiales reparados, " +
                      painted + " pintados");
        }

        /// <summary>
        /// Selecciona el coche indicado en el menú (garaje) y lo reinstancia en el StartPoint.
        /// </summary>
        public void SelectCar(string carId)
        {
            if (string.IsNullOrEmpty(carId)) return;
            var info = CarGarage.Find(carId);
            if (info == null)
            {
                Debug.LogWarning("[ECDS] Car no encontrada en el garaje: " + carId);
                return;
            }
            if (string.IsNullOrEmpty(info.prefabName))
            {
                info.prefabName = ResolvePrefabName(carId);
            }
            if (string.IsNullOrEmpty(info.prefabName))
            {
                Debug.LogWarning("[ECDS] No se encontró el prefab para " + carId);
                return;
            }
            if (currentCar != null)
            {
                Destroy(currentCar);
                currentCar = null;
            }
            var traffic = transform.Find("ECDS_Traffic");
            if (traffic != null) Destroy(traffic.gameObject);
            SpawnCarAtStart(info.prefabName);
        }
    }
}
