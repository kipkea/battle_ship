#if UNITY_EDITOR
using System.IO;
using Battleship.Admin;
using Battleship.Game;
using Battleship.UI;
using Battleship.Visuals;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Battleship.Editor
{
    public static class BattleshipSceneSetup
    {
        private const string GameScenePath = "Assets/Scenes/BattleshipMain.unity";
        private const string AdminScenePath = "Assets/Scenes/BattleshipAdmin.unity";

        [MenuItem("Battleship/Rebuild All Scenes (Game + Admin)")]
        public static void BuildAllScenes()
        {
            BuildGameScene();
            BuildAdminScene();

            // Register Game Scene as default Scene 0
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(GameScenePath, true),
                new EditorBuildSettingsScene(AdminScenePath, false)
            };

            // Re-open Game Scene so Editor starts on the playable game
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BattleshipSceneSetup] Successfully built BattleshipMain.unity and BattleshipAdmin.unity");
        }

        [MenuItem("Battleship/Rebuild Main Scene")]
        public static void BuildGameScene()
        {
            EnsureDir(GameScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCameraAndLight();

            var bootstrap = new GameObject("BattleshipGameController");
            bootstrap.AddComponent<BattleshipGameManager>();
            bootstrap.AddComponent<BattleshipUI>();

            EditorSceneManager.SaveScene(scene, GameScenePath);
            Debug.Log($"[BattleshipSceneSetup] Saved {GameScenePath}");
        }

        [MenuItem("Battleship/Rebuild Admin Scene")]
        public static void BuildAdminScene()
        {
            EnsureDir(AdminScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCameraAndLight();

            var adminHost = new GameObject("BattleshipAdminController");
            adminHost.AddComponent<BattleshipAdminApp>();
            adminHost.AddComponent<BattleshipAdminUI>();

            EditorSceneManager.SaveScene(scene, AdminScenePath);
            Debug.Log($"[BattleshipSceneSetup] Saved {AdminScenePath}");
        }

        [MenuItem("Battleship/Build Standalone Windows Programs (Game + Admin)")]
        public static void BuildBothWindowsPrograms()
        {
            BuildAllScenes();
            BuildWindowsApp("BattleshipGame", GameScenePath, "Builds/BattleshipGame/BattleshipGame.exe");
            BuildWindowsApp("BattleshipAdmin", AdminScenePath, "Builds/BattleshipAdmin/BattleshipAdmin.exe");
        }

        private static void BuildWindowsApp(string productName, string scenePath, string outputExePath)
        {
            string prevName = PlayerSettings.productName;
            PlayerSettings.productName = productName;

            string dir = Path.GetDirectoryName(outputExePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = outputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            PlayerSettings.productName = prevName;

            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BattleshipSceneSetup] Built {productName} -> {outputExePath} ({report.summary.totalSize / (1024 * 1024)} MB)");
            }
            else
            {
                Debug.LogError($"[BattleshipSceneSetup] Build FAILED for {productName}: {report.summary.result}");
            }
        }

        private static void CreateCameraAndLight()
        {
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.23f, 0.34f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 200f;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<CameraViewController>();
            camObj.transform.position = new Vector3(0f, 16.5f, -16f);
            camObj.transform.LookAt(Vector3.zero);

            var lightObj = new GameObject("Directional Light");
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static void EnsureDir(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
        }
    }
}
#endif
