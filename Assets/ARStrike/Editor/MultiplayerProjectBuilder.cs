#if UNITY_EDITOR
using ARStrike.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARStrike.Editor
{
    /// <summary>
    /// Generates the network test arena, a registered server-authoritative player prefab
    /// and the scene NetworkManager. No existing practice scene or content is deleted.
    /// </summary>
    public static class MultiplayerProjectBuilder
    {
        private const string RootFolder = "Assets/ARStrike";
        private const string SceneFolder = RootFolder + "/Scenes";
        private const string PrefabFolder = RootFolder + "/Prefabs";
        private const string MultiplayerScenePath = SceneFolder + "/ARStrike_Multiplayer.unity";
        private const string PlayerPrefabPath = PrefabFolder + "/ARStrike_NetworkPlayer.prefab";
        private const string NetworkPrefabListPath = PrefabFolder + "/ARStrike_NetworkPrefabs.asset";

        [MenuItem("AR STRIKE/Generate Multiplayer Arena Scene")]
        public static void GenerateMultiplayerArenaScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWants())
                return;

            GenerateMultiplayerAssetsAdditively();
        }

        [InitializeOnLoadMethod]
        private static void ScheduleInitialSceneGeneration()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    return;

                // Do not overwrite an existing arena. A missing first-run scene is generated
                // automatically; existing user edits remain untouched.
                if (System.IO.File.Exists(MultiplayerScenePath))
                    return;

                GenerateMultiplayerAssetsAdditively();
                Debug.Log("AR STRIKE: First-run Core Breach arena, soldier prefab and mobile lobby were generated.");
            };
        }

        /// <summary>
        /// Ensures generated multiplayer assets exist in batch-mode CI without showing editor dialogs.
        /// Existing scenes and prefabs are preserved.
        /// </summary>
        public static void GenerateForBatchBuild()
        {
            if (!System.IO.File.Exists(MultiplayerScenePath))
                GenerateMultiplayerAssetsAdditively();
            else
                AddSceneToBuildSettings(MultiplayerScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void GenerateMultiplayerAssetsAdditively()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(SceneFolder);
            EnsureFolder(PrefabFolder);

            GameObject playerPrefab = ARStrikeArenaArtBuilder.CreateNetworkPlayerPrefab(PlayerPrefabPath);
            if (playerPrefab == null)
            {
                Debug.LogError("AR STRIKE: Network player prefab could not be generated.");
                return;
            }

            Scene previousScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);

            ARStrikeArenaArtBuilder.CreateArena(scene);
            CreateNetworkManager(playerPrefab);

            EditorSceneManager.SaveScene(scene, MultiplayerScenePath);
            AddSceneToBuildSettings(MultiplayerScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(scene, true);
        }

        private static GameObject CreateNetworkPlayerPrefab()
        {
            GameObject player = new GameObject("ARSTRIKE_NetworkPlayer");

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.42f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.71f, 0f);
            controller.stepOffset = 0.25f;
            controller.slopeLimit = 48f;
            controller.skinWidth = 0.035f;
            controller.minMoveDistance = 0f;

            player.AddComponent<NetworkObject>();
            player.AddComponent<NetworkTransform>();
            player.AddComponent<ARStrikeNetworkPlayer>();

            CreateBodyVisual(player.transform);
            CreateHeadHitbox(player.transform);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            Object.DestroyImmediate(player);
            return savedPrefab;
        }

        private static void CreateBodyVisual(Transform parent)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Player_Body_Visual";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            body.transform.localScale = new Vector3(0.68f, 0.78f, 0.68f);

            Collider collider = body.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);

            SetColor(body.GetComponent<Renderer>(), new Color(0.23f, 0.49f, 0.62f, 1f));
        }

        private static void CreateHeadHitbox(Transform parent)
        {
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head_Hitbox";
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            head.transform.localScale = new Vector3(0.30f, 0.30f, 0.30f);

            Renderer renderer = head.GetComponent<Renderer>();
            SetColor(renderer, new Color(0.24f, 0.50f, 0.64f, 1f));

            ARStrikeNetworkHitbox hitbox = head.AddComponent<ARStrikeNetworkHitbox>();
            SerializedObject serialized = new SerializedObject(hitbox);
            serialized.FindProperty("hitZone").enumValueIndex = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateArena(Scene scene)
        {
            GameObject root = new GameObject("ARSTRIKE_CoreBreach_Multiplayer_Arena");

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Arena_Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localScale = new Vector3(7f, 1f, 7f);
            SetColor(ground.GetComponent<Renderer>(), new Color(0.19f, 0.22f, 0.23f, 1f));

            CreateBlock(root.transform, "North_Boundary", new Vector3(0f, 2f, 35f), new Vector3(72f, 4f, 2f));
            CreateBlock(root.transform, "South_Boundary", new Vector3(0f, 2f, -35f), new Vector3(72f, 4f, 2f));
            CreateBlock(root.transform, "West_Boundary", new Vector3(-35f, 2f, 0f), new Vector3(2f, 4f, 72f));
            CreateBlock(root.transform, "East_Boundary", new Vector3(35f, 2f, 0f), new Vector3(2f, 4f, 72f));

            CreateBlock(root.transform, "Center_Container_A", new Vector3(-8f, 1.2f, 1f), new Vector3(3.2f, 2.4f, 12f));
            CreateBlock(root.transform, "Center_Container_B", new Vector3(8f, 1.2f, 1f), new Vector3(3.2f, 2.4f, 12f));
            CreateBlock(root.transform, "Mid_Low_Cover_A", new Vector3(-16f, 0.75f, 3f), new Vector3(5f, 1.5f, 2f));
            CreateBlock(root.transform, "Mid_Low_Cover_B", new Vector3(16f, 0.75f, 3f), new Vector3(5f, 1.5f, 2f));
            CreateBlock(root.transform, "North_Cover_A", new Vector3(-21f, 1.1f, 22f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "North_Cover_B", new Vector3(20f, 1.1f, 20f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "South_Cover_A", new Vector3(-19f, 1.1f, -21f), new Vector3(8f, 2.2f, 2f));
            CreateBlock(root.transform, "South_Cover_B", new Vector3(20f, 1.1f, -20f), new Vector3(8f, 2.2f, 2f));

            CreateCoreSite(root.transform, "Core_Site_A", "A", 0, new Vector3(-23f, 0.08f, 17f));
            CreateCoreSite(root.transform, "Core_Site_B", "B", 1, new Vector3(23f, 0.08f, 17f));

            CreateSpawnMarker(root.transform, "Spawn_Red_Attackers", new Vector3(0f, 0.1f, -29f), Quaternion.identity);
            CreateSpawnMarker(root.transform, "Spawn_Blue_Defenders", new Vector3(0f, 0.1f, 29f), Quaternion.Euler(0f, 180f, 0f));

            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            SceneManager.MoveGameObjectToScene(root, scene);
            SceneManager.MoveGameObjectToScene(lightObject, scene);
        }

        private static void CreateNetworkManager(GameObject playerPrefab)
        {
            // NetworkManager is a local service object, not itself a replicated scene object.
            GameObject managerObject = new GameObject("ARSTRIKE_NetworkManager");
            NetworkManager manager = managerObject.AddComponent<NetworkManager>();
            UnityTransport transport = managerObject.AddComponent<UnityTransport>();

            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = playerPrefab;

            NetworkPrefabsList networkPrefabList =
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabListPath);
            if (networkPrefabList == null)
            {
                networkPrefabList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(networkPrefabList, NetworkPrefabListPath);
            }

            if (!networkPrefabList.Contains(playerPrefab))
            {
                networkPrefabList.Add(new NetworkPrefab { Prefab = playerPrefab });
                EditorUtility.SetDirty(networkPrefabList);
            }

            var registeredLists = manager.NetworkConfig.Prefabs.NetworkPrefabsLists;
            if (registeredLists == null)
            {
                registeredLists = new System.Collections.Generic.List<NetworkPrefabsList>();
                manager.NetworkConfig.Prefabs.NetworkPrefabsLists = registeredLists;
            }

            if (!registeredLists.Contains(networkPrefabList))
                registeredLists.Add(networkPrefabList);

            manager.NetworkConfig.MaxConnectedClients = GameRules.MaxPlayersPerMatch;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.EnableSceneManagement = true;

            managerObject.AddComponent<ARStrikeNetworkBootstrap>();
            managerObject.AddComponent<ARStrikeMatchmakingClient>();
            managerObject.AddComponent<ARStrikeNetworkLobbyHud>();

            // The match controller is a separate in-scene NetworkObject, spawned by NGO
            // when the server session starts.
            GameObject matchObject = new GameObject("ARSTRIKE_MatchController");
            matchObject.AddComponent<NetworkObject>();
            matchObject.AddComponent<ARStrikeNetworkMatchController>();

            Scene activeScene = SceneManager.GetActiveScene();
            SceneManager.MoveGameObjectToScene(managerObject, activeScene);
            SceneManager.MoveGameObjectToScene(matchObject, activeScene);
        }

        private static void CreateCoreSite(
            Transform parent,
            string objectName,
            string siteId,
            byte siteIndex,
            Vector3 position)
        {
            GameObject zone = new GameObject(objectName);
            zone.transform.SetParent(parent, false);
            zone.transform.position = position;

            BoxCollider trigger = zone.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(10f, 3f, 10f);

            CoreSiteVolume site = zone.AddComponent<CoreSiteVolume>();
            SerializedObject serialized = new SerializedObject(site);
            serialized.FindProperty("siteId").stringValue = siteId;
            serialized.FindProperty("siteIndex").intValue = siteIndex;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Site_Marker";
            visual.transform.SetParent(zone.transform, false);
            visual.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            visual.transform.localScale = new Vector3(3f, 0.04f, 3f);

            Collider collider = visual.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);

            SetColor(visual.GetComponent<Renderer>(),
                siteId == "A"
                    ? new Color(0.18f, 0.55f, 0.73f, 1f)
                    : new Color(0.72f, 0.36f, 0.20f, 1f));
        }

        private static void CreateSpawnMarker(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            GameObject marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.SetPositionAndRotation(position, rotation);
        }

        private static void CreateBlock(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = scale;
            SetColor(block.GetComponent<Renderer>(), new Color(0.33f, 0.37f, 0.38f, 1f));
        }

        private static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                return;

            Material material = new Material(shader);
            material.color = color;
            renderer.sharedMaterial = material;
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
