#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARStrike.Editor
{
    /// <summary>
    /// Lightweight, Android-conscious art pass for the generated operator, weapons
    /// and industrial arena. Decorative meshes never alter hitboxes or gameplay cover.
    /// </summary>
    public static class ARStrikeVisualUpgradeBuilder
    {
        private const string MaterialFolder = "Assets/ARStrike/Materials";
        private const string PrefabPath = "Assets/ARStrike/Prefabs/ARStrike_NetworkPlayer.prefab";
        private const string ScenePath = "Assets/ARStrike/Scenes/ARStrike_Multiplayer.unity";
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static void EnrichSoldier(Transform playerRoot)
        {
            if (playerRoot == null) return;
            Transform visual = playerRoot.Find("Character_Visuals");
            if (visual == null || visual.Find("Operator_Equipment_Details") != null) return;
            EnsureMaterials();
            Transform d = Group("Operator_Equipment_Details", visual);

            // Load-bearing harness and chest rig.
            Part(PrimitiveType.Cube, "Harness_Left", d, new Vector3(-0.19f, 1.12f, 0.205f),
                new Vector3(0.075f, 0.40f, 0.045f), "M_OperatorFabric", new Color(0.10f, 0.13f, 0.15f), Quaternion.Euler(0, 0, -13));
            Part(PrimitiveType.Cube, "Harness_Right", d, new Vector3(0.19f, 1.12f, 0.205f),
                new Vector3(0.075f, 0.40f, 0.045f), "M_OperatorFabric", new Color(0.10f, 0.13f, 0.15f), Quaternion.Euler(0, 0, 13));
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.125f;
                Part(PrimitiveType.Cube, "Chest_Pouch_" + i, d, new Vector3(x, 0.88f, 0.252f),
                    new Vector3(0.105f, 0.17f, 0.075f), "M_OperatorFabric", new Color(0.12f, 0.15f, 0.17f));
                Part(PrimitiveType.Cube, "Pouch_Flap_" + i, d, new Vector3(x, 0.96f, 0.292f),
                    new Vector3(0.09f, 0.035f, 0.018f), "M_OperatorHard", new Color(0.20f, 0.23f, 0.24f));
            }

            // Guards, soles and hand protection; visual only, no additional colliders.
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Cube, "Knee_Pad_" + side, d, new Vector3(side * 0.16f, 0.34f, 0.105f),
                    new Vector3(0.22f, 0.19f, 0.075f), "M_OperatorHard", new Color(0.16f, 0.19f, 0.21f));
                Part(PrimitiveType.Cube, "Elbow_Guard_" + side, d, new Vector3(side * 0.39f, 0.91f, 0.11f),
                    new Vector3(0.17f, 0.15f, 0.08f), "M_OperatorHard", new Color(0.16f, 0.19f, 0.21f));
                Part(PrimitiveType.Cube, "Boot_Sole_" + side, d, new Vector3(side * 0.16f, 0.035f, 0.075f),
                    new Vector3(0.235f, 0.045f, 0.34f), "M_OperatorRubber", new Color(0.025f, 0.03f, 0.035f));
                Part(PrimitiveType.Sphere, "Glove_Knuckle_" + side, d, new Vector3(side * 0.37f, 0.72f, 0.22f),
                    new Vector3(0.105f, 0.055f, 0.045f), "M_OperatorHard", new Color(0.22f, 0.25f, 0.27f));
                Part(PrimitiveType.Sphere, "Headset_Earcup_" + side, d, new Vector3(side * 0.32f, 1.68f, 0.015f),
                    new Vector3(0.09f, 0.13f, 0.12f), "M_OperatorHard", new Color(0.06f, 0.08f, 0.10f));
            }

            // Compact field radio, antenna, face cover and helmet mounting hardware.
            Part(PrimitiveType.Cube, "Shoulder_Radio", d, new Vector3(-0.43f, 1.20f, -0.10f),
                new Vector3(0.16f, 0.22f, 0.15f), "M_OperatorHard", new Color(0.07f, 0.09f, 0.11f));
            Part(PrimitiveType.Cylinder, "Radio_Antenna", d, new Vector3(-0.47f, 1.40f, -0.13f),
                new Vector3(0.014f, 0.18f, 0.014f), "M_OperatorMetal", new Color(0.25f, 0.29f, 0.31f));
            Part(PrimitiveType.Cube, "Lower_Face_Protection", d, new Vector3(0f, 1.54f, 0.19f),
                new Vector3(0.23f, 0.12f, 0.075f), "M_OperatorFabric", new Color(0.07f, 0.09f, 0.11f));
            Part(PrimitiveType.Cube, "Helmet_NVG_Mount", d, new Vector3(0f, 1.88f, 0.19f),
                new Vector3(0.14f, 0.07f, 0.12f), "M_OperatorMetal", new Color(0.24f, 0.28f, 0.31f));
            Part(PrimitiveType.Cube, "Helmet_Goggle_Brow", d, new Vector3(0f, 1.72f, 0.275f),
                new Vector3(0.28f, 0.035f, 0.025f), "M_OperatorGlass", new Color(0.02f, 0.10f, 0.13f));

            Transform team = visual.Find("Team_Identity");
            if (team != null)
            {
                Part(PrimitiveType.Cube, "Team_Arm_Band_Left", team, new Vector3(-0.40f, 1.12f, 0.12f),
                    new Vector3(0.13f, 0.09f, 0.045f), "M_Team", Color.white);
                Part(PrimitiveType.Cube, "Team_Arm_Band_Right", team, new Vector3(0.40f, 1.12f, 0.12f),
                    new Vector3(0.13f, 0.09f, 0.045f), "M_Team", Color.white);
            }
        }

        public static void EnrichThirdPersonWeapons(Transform playerRoot)
        {
            if (playerRoot == null) return;
            Transform weapons = playerRoot.Find("ThirdPerson_Weapons");
            if (weapons == null) return;
            EnsureMaterials();

            for (int i = 0; i < weapons.childCount; i++)
            {
                Transform variant = weapons.GetChild(i);
                if (variant.Find("Weapon_Detail_Set") != null) continue;
                Transform d = Group("Weapon_Detail_Set", variant);
                bool pistol = i == 1;
                bool marksman = i == 3;
                bool compact = i == 4;

                Part(PrimitiveType.Cube, "Receiver_Side_Plate", d, new Vector3(0.086f, 0.005f, 0.025f),
                    new Vector3(0.018f, 0.075f, 0.20f), "M_OperatorMetal", new Color(0.24f, 0.28f, 0.31f));
                Part(PrimitiveType.Cube, "Charging_Handle", d, new Vector3(-0.09f, 0.055f, -0.035f),
                    new Vector3(0.07f, 0.035f, 0.055f), "M_OperatorMetal", new Color(0.24f, 0.28f, 0.31f));
                Part(PrimitiveType.Cube, "Rear_Sight", d, new Vector3(0f, 0.13f, -0.12f),
                    new Vector3(0.06f, 0.075f, 0.045f), "M_WeaponBody", new Color(0.045f, 0.055f, 0.07f));
                Part(PrimitiveType.Cube, "Front_Sight", d, new Vector3(0f, 0.12f, compact ? 0.24f : 0.31f),
                    new Vector3(0.045f, 0.07f, 0.04f), "M_WeaponBody", new Color(0.045f, 0.055f, 0.07f));

                if (!pistol)
                {
                    Part(PrimitiveType.Cube, "Handguard_Rail_Left", d, new Vector3(-0.09f, 0.01f, 0.18f),
                        new Vector3(0.025f, 0.07f, 0.28f), "M_WeaponMetal", new Color(0.20f, 0.24f, 0.27f));
                    Part(PrimitiveType.Cube, "Handguard_Rail_Right", d, new Vector3(0.09f, 0.01f, 0.18f),
                        new Vector3(0.025f, 0.07f, 0.28f), "M_WeaponMetal", new Color(0.20f, 0.24f, 0.27f));
                    Part(PrimitiveType.Cube, "Vertical_Foregrip", d, new Vector3(0f, -0.15f, 0.23f),
                        new Vector3(0.075f, 0.18f, 0.08f), "M_WeaponBody", new Color(0.045f, 0.055f, 0.07f));
                }

                if (marksman)
                {
                    Part(PrimitiveType.Cylinder, "Precision_Optic_Tube", d, new Vector3(0f, 0.17f, 0.035f),
                        new Vector3(0.052f, 0.16f, 0.052f), "M_Optic", new Color(0.055f, 0.11f, 0.14f), Quaternion.Euler(90, 0, 0));
                    Part(PrimitiveType.Cylinder, "Optic_Front_Lens", d, new Vector3(0f, 0.17f, 0.12f),
                        new Vector3(0.043f, 0.012f, 0.043f), "M_OperatorGlass", new Color(0.02f, 0.10f, 0.13f), Quaternion.Euler(90, 0, 0));
                }
                else if (!pistol)
                {
                    Part(PrimitiveType.Cube, "Compact_Optic", d, new Vector3(0f, 0.16f, 0.025f),
                        new Vector3(0.10f, 0.075f, 0.14f), "M_Optic", new Color(0.055f, 0.11f, 0.14f));
                    Part(PrimitiveType.Cube, "Optic_Lens", d, new Vector3(0f, 0.17f, 0.10f),
                        new Vector3(0.07f, 0.045f, 0.018f), "M_OperatorGlass", new Color(0.02f, 0.10f, 0.13f));
                }

                if (!pistol)
                {
                    Part(PrimitiveType.Cube, "Magazine_Rib", d, new Vector3(0f, -0.20f, 0.14f),
                        new Vector3(0.10f, 0.018f, 0.13f), "M_OperatorHard", new Color(0.10f, 0.12f, 0.14f));
                    if (compact)
                        Part(PrimitiveType.Cube, "Compact_Stock_Pad", d, new Vector3(0f, 0f, -0.31f),
                            new Vector3(0.14f, 0.12f, 0.045f), "M_OperatorRubber", new Color(0.025f, 0.03f, 0.035f));
                }
            }
        }

        public static void EnrichArena(Transform arenaRoot)
        {
            if (arenaRoot == null || arenaRoot.Find("Industrial_Art_Detail_Set") != null) return;
            EnsureMaterials();
            Transform d = Group("Industrial_Art_Detail_Set", arenaRoot);

            AddContainerDoors(arenaRoot, "Center_Container_A", d);
            AddContainerDoors(arenaRoot, "Center_Container_B", d);

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                    AddLampStand(d, new Vector3(sx * 31.5f, 0f, sz * 28f), sx, sz);

                Part(PrimitiveType.Cube, "Perimeter_Cable_Tray_" + sx, d,
                    new Vector3(sx * 33.2f, 3.7f, 0f), new Vector3(0.20f, 0.12f, 58f),
                    "M_OperatorMetal", new Color(0.19f, 0.23f, 0.26f));
            }

            SiteBoard(d, "Site_A_Industrial_Board", new Vector3(-23f, 3.25f, 24.5f), "M_SiteA", "A");
            SiteBoard(d, "Site_B_Industrial_Board", new Vector3(23f, 3.25f, 24.5f), "M_SiteB", "B");

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 29f;
                Part(PrimitiveType.Cube, "Drain_Grate_Frame_" + side, d, new Vector3(x, 0.018f, -12f),
                    new Vector3(2.2f, 0.035f, 3.2f), "M_OperatorMetal", new Color(0.18f, 0.21f, 0.23f));
                for (int i = 0; i < 7; i++)
                    Part(PrimitiveType.Cube, "Drain_Grate_Slat_" + side + "_" + i, d,
                        new Vector3(x - 0.9f + i * 0.30f, 0.04f, -12f), new Vector3(0.045f, 0.025f, 3.0f),
                        "M_OperatorHard", new Color(0.055f, 0.07f, 0.08f));
                for (int i = 0; i < 4; i++)
                    Part(PrimitiveType.Cube, "Safety_Hatch_Mark_" + side + "_" + i, d,
                        new Vector3(side * (26.5f + i * 0.48f), 0.012f, -23f), new Vector3(0.12f, 0.018f, 2.4f),
                        "M_Safety", new Color(0.95f, 0.58f, 0.12f), Quaternion.Euler(0, 0, side * 25f));
            }

            for (int i = 0; i < 5; i++)
            {
                float z = -18f + i * 9f;
                Part(PrimitiveType.Cylinder, "West_Service_Bollard_" + i, d,
                    new Vector3(-33.2f, 0.42f, z), new Vector3(0.18f, 0.42f, 0.18f),
                    "M_OperatorHard", new Color(0.11f, 0.14f, 0.16f));
                Part(PrimitiveType.Cylinder, "East_Service_Bollard_" + i, d,
                    new Vector3(33.2f, 0.42f, z), new Vector3(0.18f, 0.42f, 0.18f),
                    "M_OperatorHard", new Color(0.11f, 0.14f, 0.16f));
            }
        }

        private static void AddContainerDoors(Transform root, string name, Transform d)
        {
            Transform container = root.Find(name);
            if (container == null) return;
            Vector3 center = container.localPosition;
            for (int end = -1; end <= 1; end += 2)
            {
                float z = center.z + end * 6.56f;
                Part(PrimitiveType.Cube, name + "_Door_Panel_" + end, d,
                    new Vector3(center.x, center.y, z), new Vector3(2.9f, 2.45f, 0.035f),
                    "M_ContainerDoor", new Color(0.075f, 0.11f, 0.14f));
                for (int bar = -1; bar <= 1; bar++)
                    Part(PrimitiveType.Cube, name + "_Door_LockBar_" + end + "_" + bar, d,
                        new Vector3(center.x + bar * 0.78f, center.y, z + end * 0.035f),
                        new Vector3(0.045f, 2.1f, 0.045f), "M_OperatorMetal", new Color(0.24f, 0.28f, 0.31f));
                Part(PrimitiveType.Cube, name + "_Door_Crossbar_" + end, d,
                    new Vector3(center.x, center.y, z + end * 0.065f), new Vector3(2.7f, 0.07f, 0.055f),
                    "M_OperatorMetal", new Color(0.24f, 0.28f, 0.31f));
            }
        }

        private static void AddLampStand(Transform d, Vector3 p, int sx, int sz)
        {
            string suffix = sx + "_" + sz;
            Part(PrimitiveType.Cylinder, "Perimeter_Lamp_Pole_" + suffix, d,
                p + new Vector3(0f, 2.8f, 0f), new Vector3(0.09f, 2.8f, 0.09f),
                "M_OperatorMetal", new Color(0.16f, 0.20f, 0.23f));
            Part(PrimitiveType.Cube, "Perimeter_Lamp_Arm_" + suffix, d,
                p + new Vector3(-sx * 0.45f, 5.45f, 0f), new Vector3(0.95f, 0.08f, 0.08f),
                "M_OperatorMetal", new Color(0.16f, 0.20f, 0.23f));
            Part(PrimitiveType.Cube, "Perimeter_Lamp_Housing_" + suffix, d,
                p + new Vector3(-sx * 0.82f, 5.35f, 0f), new Vector3(0.42f, 0.16f, 0.30f),
                "M_OperatorSignal", new Color(0.78f, 0.69f, 0.42f));
        }

        private static void SiteBoard(Transform d, string name, Vector3 p, string mat, string siteLetter)
        {
            Color c = mat == "M_SiteA" ? new Color(0.06f, 0.40f, 0.72f) : new Color(0.78f, 0.20f, 0.12f);
            Part(PrimitiveType.Cube, name + "_Panel", d, p, new Vector3(2.4f, 1.15f, 0.16f), mat, c);
            Part(PrimitiveType.Cube, name + "_Beacon", d, p + new Vector3(0f, 0.72f, 0f),
                new Vector3(0.18f, 0.14f, 0.20f), "M_OperatorSignal", new Color(0.78f, 0.69f, 0.42f));

            GameObject labelObject = new GameObject(name + "_Letter");
            labelObject.transform.SetParent(d, false);
            labelObject.transform.localPosition = p + new Vector3(0f, 0f, -0.095f);
            labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            TextMesh label = labelObject.AddComponent<TextMesh>();
            label.text = siteLetter;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 100;
            label.characterSize = 0.009f;
            label.fontStyle = FontStyle.Bold;
            label.color = Color.white;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                label.font = font;
        }

        private static Transform Group(string name, Transform parent)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos,
            Vector3 scale, string materialName, Color fallback, Quaternion? rotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = GetMaterial(materialName, fallback);
            if (parent.root.gameObject.isStatic) go.isStatic = true;
            return go;
        }

        private static Material GetMaterial(string name, Color color)
        {
            Material material;
            if (Cache.TryGetValue(name, out material) && material != null) return material;
            string path = MaterialFolder + "/" + name + ".mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) return null;
                material = new Material(shader);
                material.name = name;
                material.color = color;
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", name.Contains("Metal") ? 0.68f : 0.18f);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", name.Contains("Glass") ? 0.82f : 0.42f);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.color = color;
                EditorUtility.SetDirty(material);
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            Cache[name] = material;
            return material;
        }

        private static void EnsureMaterials()
        {
            if (AssetDatabase.IsValidFolder("Assets/ARStrike") && !AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/ARStrike", "Materials");
        }

        [MenuItem("AR STRIKE/Upgrade Existing Arena and Player Visuals")]
        public static void UpgradeExistingAssets()
        {
            if (!File.Exists(PrefabPath) || !File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("AR STRIKE assets not generated",
                    "Generate the Multiplayer Arena Scene first. This operation does not replace missing gameplay assets.", "OK");
                return;
            }

            Cache.Clear();
            GameObject prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            EnrichSoldier(prefab.transform);
            EnrichThirdPersonWeapons(prefab.transform);
            PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
            PrefabUtility.UnloadPrefabContents(prefab);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name != "ARSTRIKE_CoreBreach_Arena") continue;
                EnrichArena(roots[i].transform);
                EditorSceneManager.MarkSceneDirty(scene);
                break;
            }
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("AR STRIKE: Tactical visual detail pass applied; gameplay anchors and colliders preserved.");
            EditorUtility.DisplayDialog("AR STRIKE visuals upgraded",
                "Operator equipment, weapon details and industrial arena dressing have been added. Re-open the multiplayer scene to inspect.", "OK");
        }
    }
}
#endif
