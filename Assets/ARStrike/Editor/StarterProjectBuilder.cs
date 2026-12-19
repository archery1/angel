#if UNITY_EDITOR
using ARStrike.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARStrike.Editor
{
    /// <summary>
    /// Generates the offline training scene from the same Core Breach arena builder
    /// used by the online multiplayer scene. The scene keeps its own local player,
    /// touch HUD and respawning targets; it does not start a network session.
    /// </summary>
    public static class StarterProjectBuilder
    {
        private const string SceneFolder = "Assets/ARStrike/Scenes";
        private const string ScenePath = SceneFolder + "/ARStrike_Prototype.unity";

        [MenuItem("AR STRIKE/Generate Prototype Arena Scene")]
        public static void GeneratePrototypeArenaScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWants())
                return;

            GeneratePracticeScene();
            Debug.Log("AR STRIKE: Offline practice scene generated with the shared Core Breach arena, touch controls and respawning targets.");
        }

        /// <summary>
        /// Ensures a buildable practice scene exists without opening editor dialogs.
        /// Existing user-edited practice scenes are preserved.
        /// </summary>
        public static void GeneratePracticeSceneForBatchBuild()
        {
            EnsureFolder("Assets/ARStrike");
            EnsureFolder(SceneFolder);

            if (!System.IO.File.Exists(ScenePath))
                GeneratePracticeScene();
            else
                AddSceneToBuildSettings(ScenePath);
        }

        private static void GeneratePracticeScene()
        {
            EnsureFolder("Assets/ARStrike");
            EnsureFolder(SceneFolder);

            Scene previousScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Additive);

            EditorSceneManager.SetActiveScene(scene);
            ARStrikeArenaArtBuilder.CreateArena(scene);

            GameObject root = new GameObject("ARSTRIKE_Practice_Bootstrap");
            root.AddComponent<ARStrikeGameBootstrap>();
            SceneManager.MoveGameObjectToScene(root, scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (previousScene.IsValid() && previousScene.isLoaded)
                EditorSceneManager.SetActiveScene(previousScene);

            EditorSceneManager.CloseScene(scene, true);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != scenePath && existing.enabled)
                    scenes.Add(existing);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
            string folderName = System.IO.Path.GetFileName(path);

            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
#endif
