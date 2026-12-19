using ARStrike.Combat;
using ARStrike.Core;
using ARStrike.Player;
using ARStrike.UI;
using ARStrike.Weapons;
using UnityEngine;

namespace ARStrike.Gameplay
{
    /// <summary>
    /// Builds a self-contained offline practice session when the greybox scene starts.
    /// This is a training prototype, not an online match server.
    /// </summary>
    public sealed class ARStrikeGameBootstrap : MonoBehaviour
    {
        [SerializeField] private bool createPracticeTargets = true;
        [SerializeField] private WeaponId practiceWeapon = WeaponId.FreeRifleA;

        private void Start()
        {
            if (FindFirstObjectByType<FirstPersonPlayerController>() != null)
                return;

            SpawnPracticePlayer();

            if (createPracticeTargets)
                SpawnPracticeTargets();
        }

        private void SpawnPracticePlayer()
        {
            GameObject playerObject = new GameObject("Local_Practice_Player");
            playerObject.transform.position = new Vector3(-3.15f, 0f, -29f);
            playerObject.transform.rotation = Quaternion.identity;

            CharacterController character = playerObject.AddComponent<CharacterController>();
            character.height = 1.85f;
            character.radius = 0.34f;
            character.center = new Vector3(0f, 0.925f, 0f);
            character.stepOffset = 0.28f;
            character.slopeLimit = 48f;
            character.skinWidth = 0.035f;
            character.minMoveDistance = 0f;

            PlayerHealth health = playerObject.AddComponent<PlayerHealth>();

            GameObject cameraObject = new GameObject("Player_Camera");
            cameraObject.transform.SetParent(playerObject.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.58f, 0f);
            cameraObject.transform.localRotation = Quaternion.identity;

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 76f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 180f;
            cameraObject.AddComponent<AudioListener>();

            WeaponController weapon = playerObject.AddComponent<WeaponController>();
            weapon.Initialize(camera, practiceWeapon, false);

            FirstPersonPlayerController controller = playerObject.AddComponent<FirstPersonPlayerController>();
            controller.Configure(camera, weapon);

            ARStrikePracticeViewModel viewModel =
                cameraObject.AddComponent<ARStrikePracticeViewModel>();
            viewModel.Configure(camera, controller, weapon);
            ARStrikeMobileHud.Create(controller, weapon, health);
        }

        private void SpawnPracticeTargets()
        {
            CreateDummy("Practice_Target_Mid", new Vector3(0f, 0.92f, 10f));
            CreateDummy("Practice_Target_Site_A", new Vector3(-23f, 0.92f, 10f));
            CreateDummy("Practice_Target_Site_B", new Vector3(23f, 0.92f, 10f));
            CreateDummy("Practice_Target_Center_Approach", new Vector3(0f, 0.92f, -7f));
        }

        private static void CreateDummy(string objectName, Vector3 position)
        {
            GameObject dummy = new GameObject(objectName);
            dummy.transform.position = position;

            CapsuleCollider hitVolume = dummy.AddComponent<CapsuleCollider>();
            hitVolume.height = 1.86f;
            hitVolume.radius = 0.34f;
            hitVolume.center = new Vector3(0f, 0.93f, 0f);

            CreatePracticeTargetModel(dummy.transform);
            dummy.AddComponent<PlayerHealth>();
            dummy.AddComponent<TrainingDummy>();
        }

        private static void CreatePracticeTargetModel(Transform root)
        {
            Color armor = new Color(0.12f, 0.15f, 0.18f);
            Color armorLight = new Color(0.22f, 0.26f, 0.28f);
            Color targetRed = new Color(0.78f, 0.20f, 0.13f);
            Color targetGlow = new Color(0.98f, 0.42f, 0.18f);
            Color glove = new Color(0.16f, 0.18f, 0.19f);

            CreateTargetPart("Target_Torso", PrimitiveType.Capsule, root,
                new Vector3(0f, 1.02f, 0f), new Vector3(0.62f, 0.56f, 0.40f), armor);
            CreateTargetPart("Target_Chest_Rig", PrimitiveType.Cube, root,
                new Vector3(0f, 1.03f, 0.19f), new Vector3(0.42f, 0.32f, 0.08f), armorLight);
            CreateTargetPart("Target_Armor_Plate", PrimitiveType.Cube, root,
                new Vector3(0f, 1.08f, 0.245f), new Vector3(0.31f, 0.23f, 0.04f), targetRed);
            CreateTargetPart("Target_Belt", PrimitiveType.Cube, root,
                new Vector3(0f, 0.67f, 0.02f), new Vector3(0.48f, 0.10f, 0.30f), armorLight);
            CreateTargetPart("Target_Backpack", PrimitiveType.Cube, root,
                new Vector3(0f, 1.04f, -0.22f), new Vector3(0.39f, 0.43f, 0.17f), armor);

            CreateTargetPart("Target_Head", PrimitiveType.Sphere, root,
                new Vector3(0f, 1.65f, 0.02f), new Vector3(0.28f, 0.30f, 0.27f), targetRed);
            CreateTargetPart("Target_Helmet", PrimitiveType.Sphere, root,
                new Vector3(0f, 1.76f, 0f), new Vector3(0.34f, 0.25f, 0.32f), armorLight);
            CreateTargetPart("Target_Visor", PrimitiveType.Cube, root,
                new Vector3(0f, 1.67f, 0.245f), new Vector3(0.31f, 0.065f, 0.045f), targetGlow);
            CreateTargetPart("Target_Helmet_Stripe", PrimitiveType.Cube, root,
                new Vector3(0f, 1.96f, 0.015f), new Vector3(0.08f, 0.025f, 0.25f), targetRed);

            CreateTargetPart("Target_Arm_Left", PrimitiveType.Capsule, root,
                new Vector3(-0.38f, 1.00f, 0.02f), new Vector3(0.14f, 0.39f, 0.14f), armor);
            CreateTargetPart("Target_Arm_Right", PrimitiveType.Capsule, root,
                new Vector3(0.38f, 1.00f, 0.02f), new Vector3(0.14f, 0.39f, 0.14f), armor);
            CreateTargetPart("Target_Glove_Left", PrimitiveType.Sphere, root,
                new Vector3(-0.39f, 0.68f, 0.10f), new Vector3(0.14f, 0.12f, 0.14f), glove);
            CreateTargetPart("Target_Glove_Right", PrimitiveType.Sphere, root,
                new Vector3(0.39f, 0.68f, 0.10f), new Vector3(0.14f, 0.12f, 0.14f), glove);

            CreateTargetPart("Target_Leg_Left", PrimitiveType.Capsule, root,
                new Vector3(-0.16f, 0.36f, 0f), new Vector3(0.18f, 0.38f, 0.18f), armor);
            CreateTargetPart("Target_Leg_Right", PrimitiveType.Capsule, root,
                new Vector3(0.16f, 0.36f, 0f), new Vector3(0.18f, 0.38f, 0.18f), armor);
            CreateTargetPart("Target_Boot_Left", PrimitiveType.Cube, root,
                new Vector3(-0.16f, 0.105f, 0.06f), new Vector3(0.22f, 0.18f, 0.30f), glove);
            CreateTargetPart("Target_Boot_Right", PrimitiveType.Cube, root,
                new Vector3(0.16f, 0.105f, 0.06f), new Vector3(0.22f, 0.18f, 0.30f), glove);

            CreateTargetPart("Target_Shoulder_Left", PrimitiveType.Sphere, root,
                new Vector3(-0.36f, 1.22f, 0.02f), new Vector3(0.22f, 0.20f, 0.23f), targetRed);
            CreateTargetPart("Target_Shoulder_Right", PrimitiveType.Sphere, root,
                new Vector3(0.36f, 1.22f, 0.02f), new Vector3(0.22f, 0.20f, 0.23f), targetRed);
        }

        private static GameObject CreateTargetPart(
            string partName,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }

            return part;
        }

    }
}
