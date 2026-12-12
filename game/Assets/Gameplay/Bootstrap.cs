using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = ShadowQuality.HardOnly;
            QualitySettings.shadowDistance = 45f;
            QualitySettings.antiAliasing = 0;
            QualitySettings.lodBias = 1.2f;
            Time.fixedDeltaTime = 0.02f;
            Physics.defaultSolverIterations = 8;

            yield return StartCoroutine(LoadBundles());

            var op = SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Additive);
            if (op == null)
            {
                Debug.LogError("[ECDS] No se pudo cargar la escena " + sceneToLoad +
                               ". ¿Está el bundle correcto en StreamingAssets?");
                yield break;
            }
            while (!op.isDone) yield return null;
            Debug.Log("[ECDS] Escena cargada: " + sceneToLoad);

            yield return null;
            SpawnPlayer();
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

        void SpawnPlayer()
        {
            Transform start = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name == "StartPoint")
                {
                    start = go.transform;
                    break;
                }
            }

            Vector3 pos = start != null ? start.position + Vector3.up * 1.2f : new Vector3(480f, 3f, 38f);
            Quaternion rot = start != null ? start.rotation : Quaternion.identity;

            GameObject car = null;
            if (carBundleHandle != null)
            {
                var prefab = carBundleHandle.LoadAsset<GameObject>(carPrefab);
                if (prefab == null)
                {
                    foreach (string name in carBundleHandle.GetAllAssetNames())
                    {
                        if (!name.EndsWith(".prefab")) continue;
                        prefab = carBundleHandle.LoadAsset<GameObject>(name);
                        if (prefab != null && prefab.GetComponent<Rigidbody>() != null) break;
                    }
                }
                if (prefab != null) car = Instantiate(prefab, pos, rot);
            }

            if (car == null)
            {
                Debug.LogWarning("[ECDS] No se encontró el coche; se crea una caja provisional.");
                car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.transform.position = pos;
                car.transform.rotation = rot;
                car.transform.localScale = new Vector3(1.9f, 1.3f, 4.4f);
            }

            if (car.GetComponent<ArcadeCarController>() == null)
                car.AddComponent<ArcadeCarController>();

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("SliceCamera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }
            if (cam.GetComponent<FollowCamera>() == null) cam.gameObject.AddComponent<FollowCamera>();

            var follow = cam.GetComponent<FollowCamera>();
            follow.target = car.transform;
            follow.SnapBehind();

            if (Object.FindFirstObjectByType<SliceHud>() == null)
                gameObject.AddComponent<SliceHud>();

            Debug.Log("[ECDS] Coche en " + pos + " rot " + rot.eulerAngles);
        }
    }
}
