using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Dugout.Editor
{
    /// <summary>Explicit, repeatable editor entry points; importing these scripts does not modify scenes.</summary>
    public static class DugoutSetup
    {
        public const string ScenePath = "Assets/Dugout/Scenes/DugoutHeroes.unity";
        public const string PanelPath = "Assets/Dugout/Resources/DugoutPanelSettings.asset";
        public const string ThemePath = "Assets/Dugout/Resources/DugoutRuntimeTheme.tss";

        [MenuItem("Dugout/Create Playable Scene")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before creating the Dugout scene.");

            EnsureFolder("Assets/Dugout/Scenes");
            EnsureFolder("Assets/Dugout/Resources");
            SaveDirtyScenes();

            // Re-running setup opens the generated scene instead of replacing user scene content.
            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Once migrated, never re-enable or regenerate the legacy runtime UI.
            foreach (var root in scene.GetRootGameObjects())
            {
                var canvasApp = root.GetComponentInChildren<CanvasApp>(true);
                if (canvasApp == null) continue;
                ConfigurePlayer();
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
                Selection.activeGameObject = canvasApp.gameObject;
                return;
            }

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null)
                throw new InvalidOperationException("DugoutRuntimeTheme.tss must finish importing before scene setup.");

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                panel.name = "Dugout Panel Settings";
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 1000);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            panel.themeStyleSheet = theme;
            panel.sortingOrder = 0;
            EditorUtility.SetDirty(panel);

            var cameraObject = FindRoot(scene, "Main Camera") ?? new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0, 0, -10);
            cameraObject.transform.rotation = Quaternion.identity;
            var camera = GetOrAdd<Camera>(cameraObject);
            camera.orthographic = true;
            camera.orthographicSize = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(10 / 255f, 19 / 255f, 27 / 255f, 1);
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 100;
            GetOrAdd<AudioListener>(cameraObject);

            var lightObject = FindRoot(scene, "Directional Light") ?? new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(50, -30, 0);
            var light = GetOrAdd<Light>(lightObject);
            light.type = LightType.Directional;
            light.intensity = .8f;
            light.color = new Color(1f, .95f, .85f);

            var appObject = FindRoot(scene, "Dugout Heroes") ?? new GameObject("Dugout Heroes");
            var document = GetOrAdd<UIDocument>(appObject);
            document.panelSettings = panel;
            document.sortingOrder = 0;
            GetOrAdd<DugoutApp>(appObject);

            ConfigurePlayer();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save the playable scene at " + ScenePath);

            var buildScenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var entry in EditorBuildSettings.scenes)
                if (!string.Equals(entry.path, ScenePath, StringComparison.OrdinalIgnoreCase))
                    buildScenes.Add(entry);
            EditorBuildSettings.scenes = buildScenes.ToArray();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = appObject;
            Debug.Log("Dugout Heroes is ready: " + ScenePath + ". Press Play to start.");
        }

        [MenuItem("Dugout/Build Windows")]
        public static void BuildWindows()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before building Dugout Heroes.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                CreateScene();
            SaveDirtyScenes();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();

            // Only this game's scene is shipped; other enabled project scenes are preserved in build settings.
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/DugoutHeroes.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Builds", "Windows"));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Dugout Heroes build " + report.summary.result + ": " + report.summary.totalErrors + " errors. See the Console for details.");
            Debug.Log("Dugout Heroes Windows build: " + report.summary.outputPath + " (" + report.summary.totalSize + " bytes)");
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Dugout Heroes";
            PlayerSettings.companyName = "Hanul Studio";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 1000;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
        }

        static void SaveDirtyScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.isDirty) continue;
                string path = scene.path;
                if (string.IsNullOrEmpty(path))
                {
                    EnsureFolder("Assets/Dugout/Scenes");
                    path = AssetDatabase.GenerateUniqueAssetPath("Assets/Dugout/Scenes/PreservedUntitledScene.unity");
                }
                if (!EditorSceneManager.SaveScene(scene, path))
                    throw new IOException("Could not preserve the modified scene: " + scene.name);
            }
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return null;
        }

        static T GetOrAdd<T>(GameObject gameObject) where T : Component
        {
            T component = gameObject.GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int separator = path.LastIndexOf('/');
            string parent = path.Substring(0, separator);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
        }
    }
}
