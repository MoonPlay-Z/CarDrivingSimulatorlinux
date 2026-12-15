using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ECDS.EditorTools
{
    /// <summary>
    /// Automatiza la creación de la escena de arranque, los ajustes de player y el build Linux.
    /// Se ejecuta en batchmode:
    ///   Unity -batchmode -projectPath work/game/ECDS -executeMethod ECDS.EditorTools.SliceSetup.SetupAndBuild -quit
    /// </summary>
    public static class SliceSetup
    {
        public const string BootScenePath = "Assets/Scenes/Boot.unity";

        [MenuItem("ECDS/Create Boot Scene")]
        public static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Bootstrap");
            go.AddComponent<Bootstrap>();
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, BootScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[ECDS] Boot scene creada en " + BootScenePath);
        }

        public static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Local Remake";
            PlayerSettings.productName = "Extreme Car Driving Simulator - Native Slice";
            PlayerSettings.defaultScreenWidth = 1680;
            PlayerSettings.defaultScreenHeight = 1018;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetPropertyInt("activeInputHandler", 0, BuildTargetGroup.Standalone);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64,
                new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Vulkan });
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Standalone, ManagedStrippingLevel.Disabled);
            Debug.Log("[ECDS] Player configurado (Linux x86_64, Mono).");
        }

        public static void Setup()
        {
            if (!File.Exists(BootScenePath))
                CreateBootScene();
            else
                EnsureBootScene();
            ConfigurePlayer();

            var scenes = new[] { new EditorBuildSettingsScene(BootScenePath, true) };
            EditorBuildSettings.scenes = scenes;
            AssetDatabase.SaveAssets();
            Debug.Log("[ECDS] Build settings: " + string.Join(", ", scenes[0].path));
        }

        static void EnsureBootScene()
        {
            var scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);
            var bootstrapObject = GameObject.Find("Bootstrap");
            if (bootstrapObject == null)
            {
                CreateBootScene();
                return;
            }

            bool changed = false;
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(bootstrapObject) > 0)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(bootstrapObject);
                changed = true;
            }

            if (bootstrapObject.GetComponent<Bootstrap>() == null)
            {
                bootstrapObject.AddComponent<Bootstrap>();
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, BootScenePath);
                Debug.Log("[ECDS] Referencia de Bootstrap reparada en " + BootScenePath);
            }
        }

        public static void SetupAndBuild()
        {
            Setup();
            BuildLinux();
        }

        static void CopyLocalParkGrassPbr()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../"));
            string sourceDir = Path.Combine(repoRoot, "texturas nuevas", "texturas_cesped_PBR_unity");
            if (!Directory.Exists(sourceDir))
            {
                Debug.LogWarning("[ECDS] No se encontró el pack PBR de césped; se conserva la textura de respaldo.");
                return;
            }

            string targetDir = Path.Combine(Application.streamingAssetsPath, "Textures");
            Directory.CreateDirectory(targetDir);
            string[] maps =
            {
                "01_Cesped_Parque_Cortado_2K_Albedo.png",
                "01_Cesped_Parque_Cortado_2K_Normal.png",
                "01_Cesped_Parque_Cortado_2K_Roughness.png"
            };
            int copied = 0;
            foreach (string map in maps)
            {
                string source = Path.Combine(sourceDir, map);
                if (!File.Exists(source))
                {
                    Debug.LogWarning("[ECDS] Falta el mapa PBR de césped: " + source);
                    continue;
                }

                File.Copy(source, Path.Combine(targetDir, map), true);
                copied++;
            }

            if (copied > 0)
            {
                Debug.Log("[ECDS] Mapas PBR locales de césped copiados: " + copied + "/" + maps.Length);
            }
        }

        static void CopyLocalCityLaneAtlas()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../"));
            string source = Path.Combine(repoRoot, "texturas nuevas", "texturas_calles_europa_unity",
                                         "03_carril_bus_ciclovia.png");
            if (!File.Exists(source))
            {
                Debug.LogWarning("[ECDS] No se encontró el atlas local de carril bus/ciclovía; " +
                                 "se usarán colores de respaldo.");
                return;
            }

            string targetDir = Path.Combine(Application.streamingAssetsPath, "Textures");
            Directory.CreateDirectory(targetDir);
            File.Copy(source, Path.Combine(targetDir, "ECDS_CityLaneAtlas.png"), true);
            Debug.Log("[ECDS] Atlas local de carriles copiado.");
        }

        public static void BuildLinux()
        {
            CopyLocalParkGrassPbr();
            CopyLocalCityLaneAtlas();
            string configuredDir = System.Environment.GetEnvironmentVariable("ECDS_BUILD_DIR");
            string outDir = string.IsNullOrEmpty(configuredDir)
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../build"))
                : Path.GetFullPath(configuredDir);
            Directory.CreateDirectory(outDir);
            string exe = Path.Combine(outDir, "ECDS.x86_64");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { BootScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log("[ECDS] Build " + summary.result + " · " + (summary.totalSize / (1024 * 1024)) + " MB · " +
                      summary.totalErrors + " errores · " + exe);
            if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
            EditorApplication.Exit(0);
        }
    }
}
