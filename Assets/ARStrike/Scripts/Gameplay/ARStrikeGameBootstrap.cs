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

            CreateWeaponView(cameraObject.transform);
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

        private static void CreateWeaponView(Transform cameraTransform)
        {
            GameObject weaponRoot = new GameObject("FirstPerson_Weapon_View");
            weaponRoot.transform.SetParent(cameraTransform, false);
            weaponRoot.transform.localPosition = new Vector3(0.28f, -0.24f, 0.48f);
            weaponRoot.transform.localRotation = Quaternion.Euler(1f, -2f, 0f);

            CreateWeaponPart(weaponRoot.transform, "Receiver",
                new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.13f, 0.42f));
            CreateWeaponPart(weaponRoot.transform, "Barrel",
                new Vector3(0f, 0.025f, 0.31f), new Vector3(0.055f, 0.055f, 0.35f));
            CreateWeaponPart(weaponRoot.transform, "Grip",
                new Vector3(0f, -0.12f, -0.08f), new Vector3(0.09f, 0.2f, 0.11f));
        }

        private static void CreateWeaponPart(Transform parent, string partName, Vector3 localPosition, Vector3 localScale)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");

                if (shader != null)
                {
                    Material material = new Material(shader);
                    material.color = new Color(0.12f, 0.16f, 0.19f, 1f);
                    renderer.material = material;
                }
            }
        }
    }
}
