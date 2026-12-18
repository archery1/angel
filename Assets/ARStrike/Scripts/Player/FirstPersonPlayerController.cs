using ARStrike.Core;
using ARStrike.Weapons;
using UnityEngine;

namespace ARStrike.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayerController : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private WeaponController weapon;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private bool allowEditorKeyboardInput = true;

        private CharacterController characterController;
        private Vector2 moveInput;
        private float pitch;
        private float verticalVelocity;
        private bool crouched;
        private bool jumpRequested;
        private float standingHeight;
        private Vector3 standingCenter;
        private float standingCameraHeight = 1.58f;

        public Vector2 MoveInput { get { return moveInput; } }
        public bool IsCrouched { get { return crouched; } }

        public void Configure(Camera camera, WeaponController weaponController)
        {
            playerCamera = camera;
            weapon = weaponController;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            standingHeight = characterController.height;
            standingCenter = characterController.center;

            if (playerCamera != null)
                standingCameraHeight = playerCamera.transform.localPosition.y;
        }

        public void SetMoveInput(Vector2 value)
        {
            moveInput = Vector2.ClampMagnitude(value, 1f);
        }

        /// <summary>Touch look uses pixel deltas; pitch is clamped to avoid camera inversion.</summary>
        public void AddTouchLookInput(Vector2 pixelDelta)
        {
            ApplyLook(pixelDelta.x * lookSensitivity, pixelDelta.y * lookSensitivity);
        }

        public void RequestJump()
        {
            jumpRequested = true;
        }

        public void SetCrouch(bool value)
        {
            if (crouched == value)
                return;

            crouched = value;
            characterController.height = crouched ? 1.25f : standingHeight;
            characterController.center = crouched
                ? new Vector3(standingCenter.x, 0.625f, standingCenter.z)
                : standingCenter;

            if (playerCamera != null)
            {
                Vector3 cameraPosition = playerCamera.transform.localPosition;
                cameraPosition.y = crouched ? 0.96f : standingCameraHeight;
                playerCamera.transform.localPosition = cameraPosition;
            }
        }

        private void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if (allowEditorKeyboardInput)
                ReadEditorInput();
#endif
            if (playerCamera == null || characterController == null)
                return;

            Vector3 planarInput = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (planarInput.sqrMagnitude > 1f)
                planarInput.Normalize();

            float speed = crouched ? GameRules.CrouchSpeed : GameRules.WalkSpeed;
            bool moving = moveInput.sqrMagnitude > 0.04f;
            float spreadMultiplier = crouched ? (moving ? 1.2f : 0.78f) : (moving ? 1.55f : 1f);
            if (!characterController.isGrounded)
                spreadMultiplier *= 1.5f;

            if (weapon != null)
                weapon.SetMovementSpread(spreadMultiplier);

            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;

            if (jumpRequested && characterController.isGrounded && !crouched)
                verticalVelocity = Mathf.Sqrt(GameRules.JumpHeight * -2f * GameRules.Gravity);

            jumpRequested = false;
            verticalVelocity += GameRules.Gravity * Time.deltaTime;

            Vector3 motion = planarInput * speed;
            motion.y = verticalVelocity;
            characterController.Move(motion * Time.deltaTime);
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        private void ReadEditorInput()
        {
            Vector2 keyboardMove = new Vector2(
                Input.GetAxisRaw("Horizontal"),
                Input.GetAxisRaw("Vertical"));
            moveInput = Vector2.ClampMagnitude(keyboardMove, 1f);

            if (Input.GetMouseButton(1))
                ApplyLook(Input.GetAxisRaw("Mouse X") * 2f, Input.GetAxisRaw("Mouse Y") * 2f);

            if (Input.GetKeyDown(KeyCode.Space))
                RequestJump();

            SetCrouch(Input.GetKey(KeyCode.LeftControl));
        }
#endif

        private void ApplyLook(float yawDelta, float pitchDelta)
        {
            transform.Rotate(0f, yawDelta, 0f, Space.Self);
            pitch = Mathf.Clamp(pitch - pitchDelta, -82f, 82f);

            if (playerCamera != null)
                playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
