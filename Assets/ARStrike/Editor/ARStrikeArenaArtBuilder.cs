#if UNITY_EDITOR
using System.Collections.Generic;
using ARStrike.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARStrike.Editor
{
    /// <summary>
    /// Builds the playable Core Breach blockout and a readable low-poly soldier.
    /// All geometry is generated from built-in primitives so the project has no
    /// external model dependency and remains light enough for Android iteration.
    /// </summary>
    internal static class ARStrikeArenaArtBuilder
    {
        private const string MaterialFolder = "Assets/ARStrike/Materials";
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        public static GameObject CreateNetworkPlayerPrefab(string prefabPath)
        {
            EnsureFolder(MaterialFolder);
            MaterialCache.Clear();

            GameObject player = new GameObject("ARSTRIKE_NetworkPlayer");

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.82f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.91f, 0f);
            controller.stepOffset = 0.28f;
            controller.slopeLimit = 48f;
            controller.skinWidth = 0.035f;
            controller.minMoveDistance = 0f;

            player.AddComponent<NetworkObject>();
            player.AddComponent<NetworkTransform>();
            player.AddComponent<ARStrikeNetworkPlayer>();

            CreateSoldierModel(player.transform);
            CreateThirdPersonWeapons(player.transform);
            ARStrikeVisualUpgradeBuilder.EnrichSoldier(player.transform);
            ARStrikeVisualUpgradeBuilder.EnrichThirdPersonWeapons(player.transform);
            BuildSoldierAnimationRig(player.transform);
            player.AddComponent<ARStrikeProceduralSoldierAnimator>();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(player, prefabPath);
            Object.DestroyImmediate(player);
            return savedPrefab;
        }

        public static void CreateArena(Scene scene)
        {
            MaterialCache.Clear();
            EnsureFolder(MaterialFolder);

            GameObject root = new GameObject("ARSTRIKE_CoreBreach_Arena");
            root.isStatic = true;

            CreatePart(PrimitiveType.Plane, "Arena_Ground", root.transform,
                new Vector3(0f, -0.04f, 0f), new Vector3(7f, 1f, 7f), "M_Asphalt", new Color(0.13f, 0.16f, 0.18f), true);

            CreateBlock(root.transform, "North_Boundary", new Vector3(0f, 2.2f, 35.5f), new Vector3(72f, 4.4f, 1.8f), "M_Concrete");
            CreateBlock(root.transform, "South_Boundary", new Vector3(0f, 2.2f, -35.5f), new Vector3(72f, 4.4f, 1.8f), "M_Concrete");
            CreateBlock(root.transform, "West_Boundary", new Vector3(-35.5f, 2.2f, 0f), new Vector3(1.8f, 4.4f, 72f), "M_Concrete");
            CreateBlock(root.transform, "East_Boundary", new Vector3(35.5f, 2.2f, 0f), new Vector3(1.8f, 4.4f, 72f), "M_Concrete");

            CreateContainer(root.transform, "Center_Container_A", new Vector3(-8.5f, 1.35f, 0f), new Vector3(3.2f, 2.7f, 13f), "M_ContainerBlue");
            CreateContainer(root.transform, "Center_Container_B", new Vector3(8.5f, 1.35f, 0f), new Vector3(3.2f, 2.7f, 13f), "M_ContainerRed");
            CreateBlock(root.transform, "Mid_Low_Cover_A", new Vector3(-16.5f, 0.75f, 2f), new Vector3(5.2f, 1.5f, 2.2f), "M_Concrete");
            CreateBlock(root.transform, "Mid_Low_Cover_B", new Vector3(16.5f, 0.75f, 2f), new Vector3(5.2f, 1.5f, 2.2f), "M_Concrete");

            CreateBlock(root.transform, "North_Cover_A", new Vector3(-22f, 1.1f, 22f), new Vector3(8f, 2.2f, 2f), "M_Concrete");
            CreateBlock(root.transform, "North_Cover_B", new Vector3(21f, 1.1f, 20f), new Vector3(8f, 2.2f, 2f), "M_Concrete");
            CreateBlock(root.transform, "South_Cover_A", new Vector3(-20f, 1.1f, -21f), new Vector3(8f, 2.2f, 2f), "M_Concrete");
            CreateBlock(root.transform, "South_Cover_B", new Vector3(20f, 1.1f, -20f), new Vector3(8f, 2.2f, 2f), "M_Concrete");

            CreateBlock(root.transform, "West_Lane_Pillar_01", new Vector3(-27f, 1.8f, 4f), new Vector3(2.2f, 3.6f, 2.2f), "M_DarkMetal");
            CreateBlock(root.transform, "West_Lane_Pillar_02", new Vector3(-27f, 1.8f, -9f), new Vector3(2.2f, 3.6f, 2.2f), "M_DarkMetal");
            CreateBlock(root.transform, "East_Lane_Pillar_01", new Vector3(27f, 1.8f, 4f), new Vector3(2.2f, 3.6f, 2.2f), "M_DarkMetal");
            CreateBlock(root.transform, "East_Lane_Pillar_02", new Vector3(27f, 1.8f, -9f), new Vector3(2.2f, 3.6f, 2.2f), "M_DarkMetal");

            CreateCrateStack(root.transform, new Vector3(-22f, 0f, 4f), false);
            CreateCrateStack(root.transform, new Vector3(22f, 0f, 4f), true);
            CreateCrateStack(root.transform, new Vector3(-13f, 0f, -14f), true);
            CreateCrateStack(root.transform, new Vector3(13f, 0f, -14f), false);

            CreateLaneMarkings(root.transform);
            CreateCoreSite(root.transform, "Core_Site_A", "A", 0, new Vector3(-23f, 0.08f, 17f), "M_SiteA");
            CreateCoreSite(root.transform, "Core_Site_B", "B", 1, new Vector3(23f, 0.08f, 17f), "M_SiteB");
            CreateSpawnPoints(root.transform, TeamSide.Red);
            CreateSpawnPoints(root.transform, TeamSide.Blue);
            ARStrikeVisualUpgradeBuilder.EnrichArena(root.transform);

            CreateArenaLight(scene, root.transform);
            ConfigureEnvironment();

            SceneManager.MoveGameObjectToScene(root, scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void CreateSoldierModel(Transform root)
        {
            Transform visuals = new GameObject("Character_Visuals").transform;
            visuals.SetParent(root, false);

            Transform teamIdentity = new GameObject("Team_Identity").transform;
            teamIdentity.SetParent(visuals, false);

            GameObject torso = CreatePart(PrimitiveType.Capsule, "Player_Body_Visual", visuals,
                new Vector3(0f, 0.88f, 0f), new Vector3(0.63f, 0.70f, 0.40f), "M_ArmorDark", Color.black, false);

            CreatePart(PrimitiveType.Cube, "Torso_Armor", visuals,
                new Vector3(0f, 0.98f, 0.01f), new Vector3(0.48f, 0.48f, 0.31f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Cube, "Chest_Rig", visuals,
                new Vector3(0f, 0.99f, 0.18f), new Vector3(0.37f, 0.30f, 0.08f), "M_ArmorMid", Color.black);
            CreatePart(PrimitiveType.Cube, "Armor_Vest_Visual", visuals,
                new Vector3(0f, 0.98f, 0.235f), new Vector3(0.42f, 0.34f, 0.075f), "M_Vest", new Color(0.18f, 0.32f, 0.29f));
            CreatePart(PrimitiveType.Cube, "Vest_Upper_Buckle", visuals,
                new Vector3(0f, 1.18f, 0.28f), new Vector3(0.11f, 0.06f, 0.025f), "M_Safety", Color.white);
            CreatePart(PrimitiveType.Cube, "Belt", visuals,
                new Vector3(0f, 0.60f, 0.02f), new Vector3(0.48f, 0.12f, 0.31f), "M_ArmorMid", Color.black);
            CreatePart(PrimitiveType.Cube, "Backpack", visuals,
                new Vector3(0f, 0.97f, -0.25f), new Vector3(0.40f, 0.46f, 0.18f), "M_ArmorMid", Color.black);

            CreatePart(PrimitiveType.Capsule, "Leg_Left", visuals,
                new Vector3(-0.16f, 0.32f, 0f), new Vector3(0.19f, 0.39f, 0.20f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Capsule, "Leg_Right", visuals,
                new Vector3(0.16f, 0.32f, 0f), new Vector3(0.19f, 0.39f, 0.20f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Cube, "Boot_Left", visuals,
                new Vector3(-0.16f, 0.105f, 0.07f), new Vector3(0.22f, 0.19f, 0.34f), "M_Rubber", Color.black);
            CreatePart(PrimitiveType.Cube, "Boot_Right", visuals,
                new Vector3(0.16f, 0.105f, 0.07f), new Vector3(0.22f, 0.19f, 0.34f), "M_Rubber", Color.black);

            CreatePart(PrimitiveType.Capsule, "Arm_Left", visuals,
                new Vector3(-0.38f, 0.96f, 0.03f), new Vector3(0.14f, 0.42f, 0.15f), "M_ArmorDark", Color.black,
                false, Quaternion.Euler(0f, 0f, -9f));
            CreatePart(PrimitiveType.Capsule, "Arm_Right", visuals,
                new Vector3(0.38f, 0.96f, 0.06f), new Vector3(0.14f, 0.42f, 0.15f), "M_ArmorDark", Color.black,
                false, Quaternion.Euler(0f, 0f, 9f));
            CreatePart(PrimitiveType.Cube, "Glove_Left", visuals,
                new Vector3(-0.37f, 0.69f, 0.15f), new Vector3(0.16f, 0.13f, 0.18f), "M_Glove", Color.black);
            CreatePart(PrimitiveType.Cube, "Glove_Right", visuals,
                new Vector3(0.37f, 0.69f, 0.18f), new Vector3(0.16f, 0.13f, 0.18f), "M_Glove", Color.black);
            CreatePart(PrimitiveType.Sphere, "Shoulder_Left", visuals,
                new Vector3(-0.36f, 1.22f, 0f), new Vector3(0.24f, 0.23f, 0.26f), "M_ArmorMid", Color.black);
            CreatePart(PrimitiveType.Sphere, "Shoulder_Right", visuals,
                new Vector3(0.36f, 1.22f, 0f), new Vector3(0.24f, 0.23f, 0.26f), "M_ArmorMid", Color.black);

            GameObject head = CreatePart(PrimitiveType.Sphere, "Head_Hitbox", visuals,
                new Vector3(0f, 1.66f, 0.01f), new Vector3(0.29f, 0.31f, 0.27f), "M_Head", new Color(0.48f, 0.34f, 0.26f));
            // CreatePart strips decorative colliders by default; restore a live hit volume
            // only on the head so server hitscan can apply the headshot multiplier.
            head.AddComponent<SphereCollider>();
            ARStrikeNetworkHitbox hitbox = head.AddComponent<ARStrikeNetworkHitbox>();
            SerializedObject hitboxData = new SerializedObject(hitbox);
            hitboxData.FindProperty("hitZone").enumValueIndex = 1;
            hitboxData.ApplyModifiedPropertiesWithoutUndo();

            CreatePart(PrimitiveType.Sphere, "Helmet_Shell", visuals,
                new Vector3(0f, 1.76f, -0.01f), new Vector3(0.34f, 0.27f, 0.32f), "M_ArmorMid", Color.black);
            CreatePart(PrimitiveType.Cube, "Helmet_Visor", visuals,
                new Vector3(0f, 1.68f, 0.245f), new Vector3(0.36f, 0.075f, 0.055f), "M_Visor", Color.black);
            CreatePart(PrimitiveType.Cube, "Helmet_Side_Left", visuals,
                new Vector3(-0.31f, 1.69f, 0.02f), new Vector3(0.065f, 0.15f, 0.17f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Cube, "Helmet_Side_Right", visuals,
                new Vector3(0.31f, 1.69f, 0.02f), new Vector3(0.065f, 0.15f, 0.17f), "M_ArmorDark", Color.black);

            CreatePart(PrimitiveType.Cube, "Team_Chest_Insignia", teamIdentity,
                new Vector3(0f, 0.99f, 0.226f), new Vector3(0.25f, 0.17f, 0.028f), "M_Team", Color.white);
            CreatePart(PrimitiveType.Cube, "Team_Shoulder_Left", teamIdentity,
                new Vector3(-0.36f, 1.26f, 0.16f), new Vector3(0.15f, 0.12f, 0.05f), "M_Team", Color.white);
            CreatePart(PrimitiveType.Cube, "Team_Shoulder_Right", teamIdentity,
                new Vector3(0.36f, 1.26f, 0.16f), new Vector3(0.15f, 0.12f, 0.05f), "M_Team", Color.white);
            CreatePart(PrimitiveType.Cube, "Team_Helmet_Stripe", teamIdentity,
                new Vector3(0f, 1.94f, 0.015f), new Vector3(0.13f, 0.025f, 0.39f), "M_Team", Color.white);

            CreatePart(PrimitiveType.Cube, "Core_Carrier_Beacon", visuals,
                new Vector3(0f, 1.43f, -0.19f), new Vector3(0.11f, 0.16f, 0.10f), "M_SiteA", Color.white);
            teamIdentity.gameObject.SetActive(true);
            torso.name = "Player_Body_Visual";
        }

        private static void BuildSoldierAnimationRig(Transform playerRoot)
        {
            Transform visuals = playerRoot.Find("Character_Visuals");
            if (visuals == null)
                return;

            Transform upperBody = CreateRigPivot(visuals, "UpperBody_Pivot", new Vector3(0f, 0.88f, 0f));
            ReparentNamed(visuals, upperBody,
                "Player_Body_Visual", "Torso_Armor", "Chest_Rig", "Armor_Vest_Visual",
                "Vest_Upper_Buckle", "Belt", "Backpack", "Core_Carrier_Beacon");

            Transform head = CreateRigPivot(upperBody, "Head_Pivot", new Vector3(0f, 0.78f, 0.01f));
            ReparentNamed(visuals, head,
                "Head_Hitbox", "Helmet_Shell", "Helmet_Visor", "Helmet_Side_Left", "Helmet_Side_Right");

            Transform leftShoulder = CreateRigPivot(upperBody, "Shoulder_Left_Pivot", new Vector3(-0.36f, 0.34f, 0f));
            Transform rightShoulder = CreateRigPivot(upperBody, "Shoulder_Right_Pivot", new Vector3(0.36f, 0.34f, 0f));
            ReparentNamed(visuals, leftShoulder, "Arm_Left", "Shoulder_Left");
            ReparentNamed(visuals, rightShoulder, "Arm_Right", "Shoulder_Right");

            Transform leftElbow = CreateRigPivot(leftShoulder, "Elbow_Left_Pivot", new Vector3(0f, -0.34f, 0.04f));
            Transform rightElbow = CreateRigPivot(rightShoulder, "Elbow_Right_Pivot", new Vector3(0f, -0.34f, 0.04f));
            CreatePart(PrimitiveType.Capsule, "Forearm_Left", leftElbow,
                new Vector3(0f, -0.11f, 0.035f), new Vector3(0.12f, 0.19f, 0.13f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Capsule, "Forearm_Right", rightElbow,
                new Vector3(0f, -0.11f, 0.055f), new Vector3(0.12f, 0.19f, 0.13f), "M_ArmorDark", Color.black);

            Transform leftHand = CreateRigPivot(leftElbow, "Hand_Left_Pivot", new Vector3(0f, -0.17f, 0.10f));
            Transform rightHand = CreateRigPivot(rightElbow, "Hand_Right_Pivot", new Vector3(0f, -0.17f, 0.12f));
            ReparentNamed(visuals, leftHand, "Glove_Left");
            ReparentNamed(visuals, rightHand, "Glove_Right");

            Transform leftHip = CreateRigPivot(visuals, "Hip_Left_Pivot", new Vector3(-0.16f, 0.60f, 0f));
            Transform rightHip = CreateRigPivot(visuals, "Hip_Right_Pivot", new Vector3(0.16f, 0.60f, 0f));
            ReparentNamed(visuals, leftHip, "Leg_Left");
            ReparentNamed(visuals, rightHip, "Leg_Right");

            Transform leftLeg = visuals.Find("Hip_Left_Pivot/Leg_Left");
            Transform rightLeg = visuals.Find("Hip_Right_Pivot/Leg_Right");
            if (leftLeg != null)
            {
                leftLeg.localPosition = new Vector3(0f, -0.16f, 0f);
                leftLeg.localScale = new Vector3(0.19f, 0.22f, 0.20f);
            }
            if (rightLeg != null)
            {
                rightLeg.localPosition = new Vector3(0f, -0.16f, 0f);
                rightLeg.localScale = new Vector3(0.19f, 0.22f, 0.20f);
            }

            Transform leftKnee = CreateRigPivot(leftHip, "Knee_Left_Pivot", new Vector3(0f, -0.34f, 0f));
            Transform rightKnee = CreateRigPivot(rightHip, "Knee_Right_Pivot", new Vector3(0f, -0.34f, 0f));
            CreatePart(PrimitiveType.Capsule, "Calf_Left", leftKnee,
                new Vector3(0f, -0.12f, 0f), new Vector3(0.17f, 0.20f, 0.18f), "M_ArmorDark", Color.black);
            CreatePart(PrimitiveType.Capsule, "Calf_Right", rightKnee,
                new Vector3(0f, -0.12f, 0f), new Vector3(0.17f, 0.20f, 0.18f), "M_ArmorDark", Color.black);

            Transform leftFoot = CreateRigPivot(leftKnee, "Foot_Left_Pivot", new Vector3(0f, -0.155f, 0.07f));
            Transform rightFoot = CreateRigPivot(rightKnee, "Foot_Right_Pivot", new Vector3(0f, -0.155f, 0.07f));
            ReparentNamed(visuals, leftFoot, "Boot_Left");
            ReparentNamed(visuals, rightFoot, "Boot_Right");
            if (leftFoot.Find("Boot_Left") != null) leftFoot.Find("Boot_Left").localPosition = Vector3.zero;
            if (rightFoot.Find("Boot_Right") != null) rightFoot.Find("Boot_Right").localPosition = Vector3.zero;

            Transform kneePadLeft = FindRigPart(visuals, "Knee_Pad_-1");
            Transform kneePadRight = FindRigPart(visuals, "Knee_Pad_1");
            if (kneePadLeft != null) kneePadLeft.SetParent(leftKnee, true);
            if (kneePadRight != null) kneePadRight.SetParent(rightKnee, true);

            Transform soleLeft = FindRigPart(visuals, "Boot_Sole_-1");
            Transform soleRight = FindRigPart(visuals, "Boot_Sole_1");
            if (soleLeft != null) soleLeft.SetParent(leftFoot, true);
            if (soleRight != null) soleRight.SetParent(rightFoot, true);

            Transform elbowLeft = FindRigPart(visuals, "Elbow_Guard_-1");
            Transform elbowRight = FindRigPart(visuals, "Elbow_Guard_1");
            if (elbowLeft != null) elbowLeft.SetParent(leftElbow, true);
            if (elbowRight != null) elbowRight.SetParent(rightElbow, true);

            Transform gloveLeft = FindRigPart(visuals, "Glove_Knuckle_-1");
            Transform gloveRight = FindRigPart(visuals, "Glove_Knuckle_1");
            if (gloveLeft != null) gloveLeft.SetParent(leftHand, true);
            if (gloveRight != null) gloveRight.SetParent(rightHand, true);

            Transform headsetsLeft = FindRigPart(visuals, "Headset_Earcup_-1");
            Transform headsetsRight = FindRigPart(visuals, "Headset_Earcup_1");
            if (headsetsLeft != null) headsetsLeft.SetParent(head, true);
            if (headsetsRight != null) headsetsRight.SetParent(head, true);

            Transform detailSet = visuals.Find("Operator_Equipment_Details");
            if (detailSet != null)
            {
                for (int i = detailSet.childCount - 1; i >= 0; i--)
                {
                    Transform detail = detailSet.GetChild(i);
                    if (detail == kneePadLeft || detail == kneePadRight
                        || detail == soleLeft || detail == soleRight
                        || detail == elbowLeft || detail == elbowRight
                        || detail == gloveLeft || detail == gloveRight
                        || detail == headsetsLeft || detail == headsetsRight)
                        continue;

                    Transform target = detail;
                    if (detail.name.StartsWith("Helmet_") || detail.name.StartsWith("Lower_Face"))
                        target = head;
                    else
                        target = upperBody;

                    detail.SetParent(target, true);
                }
            }

            Transform weapons = visuals.Find("ThirdPerson_Weapons");
            if (weapons == null)
                weapons = playerRoot.Find("ThirdPerson_Weapons");
            if (weapons != null)
            {
                weapons.SetParent(upperBody, true);
                weapons.localRotation = Quaternion.Euler(7f, -7f, 0f);
            }
        }

        private static Transform CreateRigPivot(Transform parent, string name, Vector3 localPosition)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            pivot.localRotation = Quaternion.identity;
            return pivot;
        }

        private static void ReparentNamed(Transform searchRoot, Transform parent, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Transform part = FindRigPart(searchRoot, names[i]);
                if (part != null)
                    part.SetParent(parent, true);
            }
        }

        private static Transform FindRigPart(Transform root, string name)
        {
            if (root == null)
                return null;
            if (root.name == name)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindRigPart(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static void CreateThirdPersonWeapons(Transform root)
        {
            Transform weapons = new GameObject("ThirdPerson_Weapons").transform;
            weapons.SetParent(root, false);
            weapons.localPosition = new Vector3(0.42f, 0.98f, 0.24f);
            weapons.localRotation = Quaternion.Euler(7f, -7f, 0f);

            string[] names =
            {
                "Weapon_0_FreeRifleA",
                "Weapon_1_FreeRifleB",
                "Weapon_2_PrecisionCarbine",
                "Weapon_3_LongshotDMR",
                "Weapon_4_BreachSMG"
            };

            for (int i = 0; i < names.Length; i++)
            {
                Transform variant = new GameObject(names[i]).transform;
                variant.SetParent(weapons, false);
                CreateWeaponGeometry(variant, i, false);
                variant.gameObject.SetActive(i == 0);
            }
        }

        private static void CreateWeaponGeometry(Transform parent, int weaponIndex, bool firstPerson)
        {
            bool pistol = weaponIndex == 1;
            bool dmr = weaponIndex == 3;
            bool smg = weaponIndex == 4;
            string bodyMaterial = "M_WeaponBody";
            string metalMaterial = "M_WeaponMetal";
            float receiverLength = pistol ? 0.25f : dmr ? 0.38f : smg ? 0.30f : 0.34f;
            float barrelLength = pistol ? 0.23f : dmr ? 0.48f : smg ? 0.25f : 0.42f;

            CreatePart(PrimitiveType.Cube, "Weapon_Receiver", parent,
                new Vector3(0f, 0f, 0.03f), new Vector3(pistol ? 0.12f : 0.16f, pistol ? 0.09f : 0.13f, receiverLength),
                bodyMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Barrel", parent,
                new Vector3(0f, 0.015f, 0.03f + receiverLength * 0.5f + barrelLength * 0.5f),
                new Vector3(pistol ? 0.055f : 0.075f, 0.065f, barrelLength), metalMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Muzzle", parent,
                new Vector3(0f, 0.015f, 0.03f + receiverLength * 0.5f + barrelLength),
                new Vector3(0.09f, 0.09f, 0.07f), "M_WeaponAccent", Color.white);
            CreatePart(PrimitiveType.Cube, "Weapon_Stock", parent,
                new Vector3(0f, -0.005f, -0.20f),
                new Vector3(pistol ? 0.07f : 0.13f, 0.10f, pistol ? 0.08f : 0.22f),
                bodyMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Grip", parent,
                new Vector3(0f, -0.13f, -0.01f),
                new Vector3(0.075f, 0.19f, 0.09f), "M_WeaponMetal", Color.black,
                false, Quaternion.Euler(-12f, 0f, 0f));
            if (!pistol)
            {
                CreatePart(PrimitiveType.Cube, "Weapon_Magazine", parent,
                    new Vector3(0f, -0.15f, 0.07f),
                    new Vector3(smg ? 0.10f : 0.095f, smg ? 0.22f : 0.26f, 0.12f),
                    "M_WeaponMagazine", Color.black);
                CreatePart(PrimitiveType.Cube, "Weapon_TopRail", parent,
                    new Vector3(0f, 0.085f, 0.05f),
                    new Vector3(0.07f, 0.035f, receiverLength + barrelLength * 0.35f), metalMaterial, Color.black);
                if (dmr)
                    CreatePart(PrimitiveType.Cylinder, "Weapon_Optic", parent,
                        new Vector3(0f, 0.18f, 0.02f), new Vector3(0.075f, 0.12f, 0.075f),
                        "M_Optic", Color.white, false, Quaternion.Euler(90f, 0f, 0f));
            }
            else
            {
                CreatePart(PrimitiveType.Cube, "Weapon_Pistol_Magazine", parent,
                    new Vector3(0f, -0.16f, 0.07f), new Vector3(0.075f, 0.17f, 0.09f),
                    "M_WeaponMagazine", Color.black);
                CreatePart(PrimitiveType.Cube, "Weapon_Pistol_Slide", parent,
                    new Vector3(0f, 0.075f, 0.045f), new Vector3(0.13f, 0.055f, 0.26f),
                    bodyMaterial, Color.black);
                for (int i = 0; i < 4; i++)
                    CreatePart(PrimitiveType.Cube, "Weapon_Slide_Serration_" + i, parent,
                        new Vector3(0.066f, 0.075f, -0.055f + i * 0.045f),
                        new Vector3(0.009f, 0.042f, 0.018f), metalMaterial, Color.black);
                CreatePart(PrimitiveType.Cube, "Weapon_Pistol_Rear_Sight", parent,
                    new Vector3(0f, 0.13f, -0.105f), new Vector3(0.065f, 0.045f, 0.035f),
                    metalMaterial, Color.black);
            }

            float sightZ = 0.03f + receiverLength * 0.5f + barrelLength * 0.72f;
            CreatePart(PrimitiveType.Cube, "Weapon_Front_Sight", parent,
                new Vector3(0f, 0.105f, sightZ), new Vector3(0.045f, 0.055f, 0.035f),
                metalMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Ejection_Port", parent,
                new Vector3(0.083f, 0.035f, 0.045f), new Vector3(0.012f, 0.045f, 0.11f),
                metalMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Charging_Handle", parent,
                new Vector3(-0.09f, 0.055f, -0.035f), new Vector3(0.07f, 0.035f, 0.055f),
                metalMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Trigger_Guard", parent,
                new Vector3(0f, -0.10f, 0.02f), new Vector3(0.105f, 0.035f, 0.105f),
                metalMaterial, Color.black);
            CreatePart(PrimitiveType.Cube, "Weapon_Grip_Texture", parent,
                new Vector3(0f, -0.145f, -0.025f), new Vector3(0.083f, 0.12f, 0.018f),
                bodyMaterial, Color.black);

            if (!pistol)
            {
                for (int i = 0; i < 5; i++)
                {
                    float slotZ = 0.02f + i * (barrelLength / 6f);
                    CreatePart(PrimitiveType.Cube, "Weapon_Handguard_Slot_" + i, parent,
                        new Vector3(-0.091f, 0.01f, slotZ), new Vector3(0.018f, 0.035f, 0.055f),
                        metalMaterial, Color.black);
                }

                CreatePart(PrimitiveType.Cube, "Weapon_Magazine_Floorplate", parent,
                    new Vector3(0f, -0.285f, 0.07f), new Vector3(smg ? 0.105f : 0.10f, 0.025f, 0.13f),
                    bodyMaterial, Color.black);
                CreatePart(PrimitiveType.Cube, "Weapon_Stock_Cheek_Rest", parent,
                    new Vector3(0f, 0.055f, -0.24f), new Vector3(0.12f, 0.035f, 0.16f),
                    metalMaterial, Color.black);
            }

            if (dmr)
            {
                CreatePart(PrimitiveType.Cube, "Weapon_Optic_Riser", parent,
                    new Vector3(0f, 0.135f, 0.02f), new Vector3(0.12f, 0.035f, 0.22f),
                    metalMaterial, Color.black);
                CreatePart(PrimitiveType.Cylinder, "Weapon_Optic_Rear_Lens", parent,
                    new Vector3(0f, 0.18f, -0.055f), new Vector3(0.055f, 0.014f, 0.055f),
                    "M_Optic", Color.white, false, Quaternion.Euler(90f, 0f, 0f));
            }

            if (smg)
            {
                CreatePart(PrimitiveType.Cube, "Weapon_SMG_Foregrip", parent,
                    new Vector3(0f, -0.18f, 0.24f), new Vector3(0.085f, 0.17f, 0.075f),
                    bodyMaterial, Color.black);
                CreatePart(PrimitiveType.Cube, "Weapon_SMG_Compact_Stock", parent,
                    new Vector3(0f, 0.015f, -0.29f), new Vector3(0.14f, 0.085f, 0.12f),
                    "M_WeaponMagazine", Color.black);
            }
        }

        private static void CreateCoreSite(
            Transform parent,
            string objectName,
            string siteId,
            byte siteIndex,
            Vector3 position,
            string materialName)
        {
            GameObject zone = new GameObject(objectName);
            zone.transform.SetParent(parent, false);
            zone.transform.localPosition = position;

            BoxCollider trigger = zone.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(11f, 3.2f, 11f);

            CoreSiteVolume site = zone.AddComponent<CoreSiteVolume>();
            SerializedObject serialized = new SerializedObject(site);
            serialized.FindProperty("siteId").stringValue = siteId;
            serialized.FindProperty("siteIndex").intValue = siteIndex;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            CreatePart(PrimitiveType.Cylinder, "Site_Outer_Ring", zone.transform,
                new Vector3(0f, -0.015f, 0f), new Vector3(5.4f, 0.045f, 5.4f), materialName, Color.white);
            CreatePart(PrimitiveType.Cylinder, "Site_Inner_Ring", zone.transform,
                new Vector3(0f, 0.012f, 0f), new Vector3(3.9f, 0.05f, 3.9f), "M_SiteInner", Color.white);
            CreatePart(PrimitiveType.Cylinder, "Site_Core_Pad", zone.transform,
                new Vector3(0f, 0.04f, 0f), new Vector3(1.15f, 0.07f, 1.15f), "M_DarkMetal", Color.black);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.12f, 4.75f);
                CreatePart(PrimitiveType.Cube, "Site_Light_" + i, zone.transform,
                    p, new Vector3(0.28f, 0.12f, 0.55f), materialName, Color.white,
                    false, Quaternion.Euler(0f, angle, 0f));
            }
        }

        private static void CreateSpawnPoints(Transform parent, TeamSide team)
        {
            bool red = team == TeamSide.Red;
            string prefix = red ? "Spawn_Red_Attackers_" : "Spawn_Blue_Defenders_";
            float z = red ? -29f : 29f;
            float yaw = red ? 0f : 180f;

            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 2.1f;
                GameObject marker = new GameObject(prefix + (i + 1).ToString("00"));
                marker.transform.SetParent(parent, false);
                marker.transform.SetPositionAndRotation(new Vector3(x, 0.1f, z), Quaternion.Euler(0f, yaw, 0f));

                CreatePart(PrimitiveType.Cylinder, "Spawn_Pad", marker.transform,
                    new Vector3(0f, -0.075f, 0f), new Vector3(1.55f, 0.04f, 1.55f),
                    red ? "M_TeamRed" : "M_TeamBlue", Color.white);
                CreatePart(PrimitiveType.Cube, "Spawn_Directional_Mark", marker.transform,
                    new Vector3(0f, -0.015f, 0.46f), new Vector3(0.12f, 0.025f, 0.42f),
                    "M_Safety", Color.white);
            }
        }

        private static void CreateContainer(Transform parent, string name, Vector3 position, Vector3 size, string materialName)
        {
            Transform container = new GameObject(name).transform;
            container.SetParent(parent, false);
            container.localPosition = position;
            CreatePart(PrimitiveType.Cube, "Container_Body", container,
                Vector3.zero, size, materialName, Color.white, true);

            int ribs = Mathf.Max(3, Mathf.RoundToInt(size.z / 1.6f));
            for (int i = 0; i < ribs; i++)
            {
                float z = -size.z * 0.5f + (i + 0.5f) * size.z / ribs;
                CreatePart(PrimitiveType.Cube, "Container_Rib_" + i, container,
                    new Vector3(-size.x * 0.51f, 0f, z),
                    new Vector3(0.06f, size.y * 0.88f, 0.12f), "M_ContainerRib", Color.black);
            }

            CreatePart(PrimitiveType.Cube, "Container_Top_Stripe", container,
                new Vector3(0f, size.y * 0.36f, size.z * 0.502f),
                new Vector3(size.x * 0.88f, 0.12f, 0.06f), "M_Safety", Color.white);
        }

        private static void CreateCrateStack(Transform parent, Vector3 basePosition, bool rotated)
        {
            Transform root = new GameObject("Tactical_Crate_Stack").transform;
            root.SetParent(parent, false);
            root.localPosition = basePosition;
            root.localRotation = Quaternion.Euler(0f, rotated ? 14f : -14f, 0f);

            CreateCrate(root, "Crate_Lower", new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 1.1f, 1.3f));
            CreateCrate(root, "Crate_Upper", new Vector3(0.65f, 1.65f, -0.12f), new Vector3(1.25f, 1.1f, 1.2f));
        }

        private static void CreateCrate(Transform parent, string name, Vector3 position, Vector3 size)
        {
            Transform crate = new GameObject(name).transform;
            crate.SetParent(parent, false);
            crate.localPosition = position;
            CreatePart(PrimitiveType.Cube, "Crate_Collision", crate, Vector3.zero, size, "M_Crate", Color.white, true);
            CreatePart(PrimitiveType.Cube, "Crate_Front_Stripe", crate,
                new Vector3(0f, 0f, size.z * 0.51f), new Vector3(size.x * 0.72f, 0.12f, 0.035f), "M_Safety", Color.white);
        }

        private static void CreateLaneMarkings(Transform root)
        {
            for (int i = -3; i <= 3; i++)
            {
                CreatePart(PrimitiveType.Cube, "Center_Lane_Marker_" + i, root,
                    new Vector3(i * 3.2f, 0.005f, -5f), new Vector3(0.11f, 0.015f, 3.6f), "M_SafetyMuted", Color.white);
            }

            CreatePart(PrimitiveType.Cube, "West_Lane_Line", root,
                new Vector3(-29f, 0.006f, 0f), new Vector3(0.12f, 0.018f, 37f), "M_SafetyMuted", Color.white);
            CreatePart(PrimitiveType.Cube, "East_Lane_Line", root,
                new Vector3(29f, 0.006f, 0f), new Vector3(0.12f, 0.018f, 37f), "M_SafetyMuted", Color.white);
        }

        private static void CreateArenaLight(Scene scene, Transform parent)
        {
            GameObject lightObject = new GameObject("ARSTRIKE_Main_Directional_Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.color = new Color(0.78f, 0.86f, 1f);
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            SceneManager.MoveGameObjectToScene(lightObject, scene);

            CreatePointLight(parent, "Site_A_Fill_Light", new Vector3(-23f, 3.8f, 17f), new Color(0.1f, 0.56f, 0.95f));
            CreatePointLight(parent, "Site_B_Fill_Light", new Vector3(23f, 3.8f, 17f), new Color(0.95f, 0.28f, 0.14f));
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 position, Color color)
        {
            GameObject lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = 1.1f;
            light.range = 14f;
            light.shadows = LightShadows.None;
        }

        private static void ConfigureEnvironment()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.34f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.13f, 0.16f, 0.19f);
            RenderSettings.ambientGroundColor = new Color(0.055f, 0.065f, 0.075f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.15f, 0.19f, 0.23f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 115f;
        }

        private static void CreateBlock(Transform parent, string name, Vector3 position, Vector3 size, string materialName)
        {
            CreatePart(PrimitiveType.Cube, name, parent, position, size, materialName, Color.white, true);
        }

        private static GameObject CreatePart(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            string materialName,
            Color fallbackColor,
            bool keepCollider = false,
            Quaternion? localRotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localRotation = localRotation ?? Quaternion.identity;

            if (!keepCollider)
            {
                Collider collider = part.GetComponent<Collider>();
                if (collider != null)
                    Object.DestroyImmediate(collider);
            }

            // Mark every arena child static for Android batching, but keep runtime
            // soldier and weapon meshes dynamic under the non-static player root.
            if (parent != null && parent.root.gameObject.isStatic)
                part.isStatic = true;

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = GetMaterial(materialName, fallbackColor);

            return part;
        }

        private static Color ResolveMaterialColor(string materialName, Color fallbackColor)
        {
            switch (materialName)
            {
                case "M_Asphalt": return new Color(0.075f, 0.095f, 0.12f);
                case "M_Concrete": return new Color(0.27f, 0.32f, 0.36f);
                case "M_DarkMetal": return new Color(0.075f, 0.105f, 0.13f);
                case "M_ContainerBlue": return new Color(0.055f, 0.17f, 0.26f);
                case "M_ContainerRed": return new Color(0.34f, 0.095f, 0.075f);
                case "M_ContainerRib": return new Color(0.11f, 0.15f, 0.18f);
                case "M_Crate": return new Color(0.19f, 0.23f, 0.27f);
                case "M_ArmorDark": return new Color(0.045f, 0.06f, 0.078f);
                case "M_ArmorMid": return new Color(0.13f, 0.16f, 0.19f);
                case "M_Rubber": return new Color(0.025f, 0.03f, 0.035f);
                case "M_Glove": return new Color(0.17f, 0.20f, 0.23f);
                case "M_Visor": return new Color(0.018f, 0.065f, 0.09f);
                case "M_Vest": return new Color(0.13f, 0.25f, 0.22f);
                case "M_WeaponBody": return new Color(0.045f, 0.055f, 0.07f);
                case "M_WeaponMetal": return new Color(0.26f, 0.30f, 0.34f);
                case "M_WeaponMagazine": return new Color(0.08f, 0.10f, 0.12f);
                case "M_WeaponAccent": return new Color(0.10f, 0.52f, 0.60f);
                case "M_Optic": return new Color(0.055f, 0.11f, 0.14f);
                case "M_SiteA": return new Color(0.06f, 0.40f, 0.72f);
                case "M_SiteB": return new Color(0.78f, 0.20f, 0.12f);
                case "M_SiteInner": return new Color(0.18f, 0.35f, 0.40f);
                case "M_Safety": return new Color(0.95f, 0.58f, 0.12f);
                case "M_SafetyMuted": return new Color(0.37f, 0.34f, 0.26f);
                case "M_Team": return Color.white;
                default: return fallbackColor;
            }
        }

        private static Material GetMaterial(string materialName, Color fallbackColor)
        {
            Material material;
            if (MaterialCache.TryGetValue(materialName, out material) && material != null)
                return material;

            string assetPath = MaterialFolder + "/" + materialName + ".mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");
                if (shader == null)
                    shader = Shader.Find("Unlit/Color");

                material = new Material(shader);
                material.name = materialName;
                material.color = ResolveMaterialColor(materialName, fallbackColor);
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", materialName.Contains("Metal") ? 0.65f : 0.12f);
                if (material.HasProperty("_Smoothness"))
                    material.SetFloat("_Smoothness", 0.48f);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.color = ResolveMaterialColor(materialName, fallbackColor);
                EditorUtility.SetDirty(material);
            }

            MaterialCache[materialName] = material;
            return material;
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
