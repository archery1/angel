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
            GameObject dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dummy.name = objectName;
            dummy.transform.position = position;
            dummy.transform.localScale = new Vector3(0.72f, 0.92f, 0.72f);

            Renderer renderer = dummy.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");

                if (shader != null)
                {
                    Material material = new Material(shader);
                    material.color = new Color(0.82f, 0.34f, 0.22f, 1f);
                    renderer.material = material;
                }
            }

            dummy.AddComponent<PlayerHealth>();
            dummy.AddComponent<TrainingDummy>();
        }

    }
}
