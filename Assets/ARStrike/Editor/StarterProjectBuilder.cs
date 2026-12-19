#if UNITY_EDITOR
using ARStrike.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARStrike.Editor
{
    public static class StarterProjectBuilder
    {
        private const string SceneFolder = "Assets/ARStrike/Scenes";
        private const string ScenePath = SceneFolder + "/ARStrike_Prototype.unity";

        [MenuItem("AR STRIKE/Generate Prototype Arena Scene")]
        public static void GeneratePrototypeArenaScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWants())
                return;

            EnsureFolder("Assets/ARStrike");
            EnsureFolder(SceneFolder);

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);

            GameObject root = new GameObject("ARSTRIKE_CoreBreach_Arena");
            root.AddComponent<ARStrikeGameBootstrap>();

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Arena_Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localScale = new Vector3(7f, 1f, 7f);

            CreateBlock(root.transform, "North_Boundary", new Vector3(0f, 2f, 35f), new Vector3(72f, 4f, 2f));
            CreateBlock(root.transform, "South_Boundary", new Vector3(0f, 2f, -35f), new Vector3(72f, 4f, 2f));
            CreateBlock(root.transform, "West_Boundary", new Vector3(-35f, 2f, 0f), new Vector3(2f, 4f, 72f));
            CreateBlock(root.transform, "East_Boundary", new Vector3(35f, 2f, 0f), new Vector3(2f, 4f, 72f));

            // Central cover creates alternate approaches instead of one unbroken firing lane.
            CreateBlock(root.transform, "Center_Container_A", new Vector3(-8f, 1.2f, 1f), new Vector3(3.2f, 2.4f, 12f));
            CreateBlock(root.transform, "Center_Container_B", new Vector3(8f, 1.2f, 1f), new Vector3(3.2f, 2.4f, 12f));
            CreateBlock(root.transform, "Mid_Low_Cover_A", new Vector3(-16f, 0.75f, 3f), new Vector3(5f, 1.5f, 2f));
            CreateBlock(root.transform, "Mid_Low_Cover_B", new Vector3(16f, 0.75f, 3f), new Vector3(5f, 1.5f, 2f));
            CreateBlock(root.transform, "North_Cover_A", new Vector3(-21f, 1.1f, 22f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "North_Cover_B", new Vector3(20f, 1.1f, 20f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "South_Cover_A", new Vector3(-19f, 1.1f, -21f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "South_Cover_B", new Vector3(20f, 1.1f, -20f), new Vector3(8f, 2.2f, 2f));

            CreateSiteMarker(root.transform, "Core_Site_A", new Vector3(-23f, 0.08f, 17f));
            CreateSiteMarker(root.transform, "Core_Site_B", new Vector3(23f, 0.08f, 17f));

            CreateSpawnMarker(root.transform, "Spawn_Red_Attackers", new Vector3(0f, 0.1f, -29f));
            CreateSpawnMarker(root.transform, "Spawn_Blue_Defenders", new Vector3(0f, 0.1f, 29f));

            GameObject lightObject = new GameObject("Directional Light");
            Light directionalLight = lightObject.AddComponent<Light>();
            directionalLight.type = LightType.Directional;
            directionalLight.intensity = 1.15f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("AR STRIKE Core Breach greybox arena created. Runtime bootstrap adds the practice player, weapon and touch HUD. This is not a networked production level.");
        }

        private static void CreateBlock(Transform parent, string objectName, Vector3 position, Vector3 scale)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = objectName;
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = scale;
        }

        private static void CreateSiteMarker(Transform parent, string objectName, Vector3 position)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = objectName;
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
            marker.transform.localScale = new Vector3(4.5f, 0.08f, 4.5f);
        }

        private static void CreateSpawnMarker(Transform parent, string objectName, Vector3 position)
        {
            GameObject marker = new GameObject(objectName);
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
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
