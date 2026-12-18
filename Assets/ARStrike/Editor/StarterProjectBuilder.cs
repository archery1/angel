#if UNITY_EDITOR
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
            EnsureFolder("Assets/ARStrike");
            EnsureFolder(SceneFolder);

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);

            GameObject root = new GameObject("ARSTRIKE_Prototype_Arena");

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Arena_Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);

            CreateBlock(root.transform, "North_Cover", new Vector3(0f, 1f, 18f), new Vector3(12f, 2f, 1f));
            CreateBlock(root.transform, "South_Cover", new Vector3(0f, 1f, -18f), new Vector3(12f, 2f, 1f));
            CreateBlock(root.transform, "West_Cover", new Vector3(-18f, 1f, 0f), new Vector3(1f, 2f, 12f));
            CreateBlock(root.transform, "East_Cover", new Vector3(18f, 1f, 0f), new Vector3(1f, 2f, 12f));
            CreateBlock(root.transform, "Center_Cover_A", new Vector3(-5f, 0.8f, 0f), new Vector3(2f, 1.6f, 5f));
            CreateBlock(root.transform, "Center_Cover_B", new Vector3(5f, 0.8f, 0f), new Vector3(2f, 1.6f, 5f));

            CreateSpawnMarker(root.transform, "Spawn_A", new Vector3(-12f, 0.1f, -12f));
            CreateSpawnMarker(root.transform, "Spawn_B", new Vector3(12f, 0.1f, 12f));

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 27f, -32f);
            cameraObject.transform.LookAt(Vector3.zero);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 250f;

            GameObject lightObject = new GameObject("Directional Light");
            Light directionalLight = lightObject.AddComponent<Light>();
            directionalLight.type = LightType.Directional;
            directionalLight.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("AR STRIKE prototype arena created. This is a greybox scene, not a finished level.");
        }

        private static void CreateBlock(Transform parent, string objectName, Vector3 position, Vector3 scale)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = objectName;
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = scale;
        }

        private static void CreateSpawnMarker(Transform parent, string objectName, Vector3 position)
        {
            GameObject marker = new GameObject(objectName);
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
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
