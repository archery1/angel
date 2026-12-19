using System;
using System.Collections;
using ARStrike.Combat;
using ARStrike.Core;
using ARStrike.Match;
using ARStrike.Weapons;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace ARStrike.Networking
{
    /// <summary>
    /// Player object for competitive matches.
    /// Input is submitted by the owning client, but movement, weapon cadence, ammo,
    /// raycasts, damage and armor consumption are simulated by the server.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NetworkTransform))]
    [RequireComponent(typeof(CharacterController))]
    public sealed class ARStrikeNetworkPlayer : NetworkBehaviour
    {
        private readonly NetworkVariable<byte> team =
            new NetworkVariable<byte>((byte)TeamSide.Blue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> health =
            new NetworkVariable<int>(GameRules.DefaultPlayerHealth, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> isAlive =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> weaponId =
            new NetworkVariable<int>((int)WeaponId.FreeRifleA, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> magazineRounds =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> reserveRounds =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> vestEntitled =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> vestActive =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> coreCarrier =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> damageSequence =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Only the owning client receives hit confirmation; other players cannot read it.
        private readonly NetworkVariable<int> hitConfirmSequence =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> aimPitch =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<Vector2> roundSpawnState =
            new NetworkVariable<Vector2>(Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> crouchedState =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> aimingState =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> reloadingState =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> fireSequence =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [Header("Server movement validation")]
        [SerializeField, Min(1f)] private float maxTurnRateDegreesPerSecond = 720f;
        [SerializeField, Min(1f)] private float maxInputRate = 30f;
        private const float ServerInputTimeoutSeconds = 0.75f;

        private CharacterController characterController;
        private Transform cameraPivot;
        private Camera playerCamera;
        private ARStrikeNetworkMobileHud mobileHud;
        private Transform characterVisualRoot;
        private ARStrikeProceduralSoldierAnimator soldierAnimator;
        private Transform bodyVisual;
        private Transform headVisual;
        private Collider headCollider;
        private Renderer[] teamRenderers;
        private Renderer[] allVisualRenderers;
        private Transform thirdPersonWeaponRoot;
        private Transform viewModelRoot;
        private Transform viewModelMagazine;
        private Vector3 viewModelMagazineBasePosition;
        private Quaternion viewModelMagazineBaseRotation = Quaternion.identity;
        private float viewModelReloadStartTime = -1f;
        private float viewModelReloadDuration;
        private Transform vestVisual;
        private Transform coreCarrierVisual;
        private ARStrikeNetworkPlayer spectateTarget;
        private readonly MaterialPropertyBlock teamMaterialBlock = new MaterialPropertyBlock();

        private readonly WeaponAmmoState[] ammoByWeapon = new WeaponAmmoState[5];
        private WeaponAmmoState ammo;
        private readonly PlayerLoadout loadout = new PlayerLoadout();

        private Vector2 localMoveInput;
        private Vector2 serverMoveInput;
        private float localYaw;
        private float localPitch;
        private float serverYaw;
        private float serverPitch;
        private float verticalVelocity;
        private float lastServerInputTime = -100f;
        private float nextInputSendTime;
        private float nextShotTime;
        private float movementSpreadMultiplier = 1f;
        private float localLookSensitivityMultiplier = 1f;
        private bool localAiming;
        private bool serverAiming;
        private bool localSprintHeld;
        private bool serverSprintHeld;
        private Vector3 viewModelBasePosition;
        private Quaternion viewModelBaseRotation = Quaternion.identity;
        private float viewModelRecoil;
        private float nextLocalShotFeedbackTime;
        private bool localCrouched;
        private bool serverCrouched;
        private bool localJumpRequested;
        private bool serverJumpRequested;
        private bool localFireHeld;
        private bool serverFireHeld;
        private bool pendingSemiAutomaticShot;
        private bool reloading;
        private float lastDamageTime;
        private Coroutine reloadCoroutine;

        public TeamSide Team { get { return (TeamSide)team.Value; } }
        public int CurrentHealth { get { return health.Value; } }
        public bool IsAlive { get { return isAlive.Value; } }
        public WeaponId CurrentWeapon { get { return (WeaponId)weaponId.Value; } }
        public string CurrentWeaponName
        {
            get
            {
                WeaponDefinition definition;
                return WeaponCatalog.TryGet(CurrentWeapon, out definition)
                    ? definition.DisplayName
                    : "Unknown Weapon";
            }
        }
        public int MagazineRounds { get { return magazineRounds.Value; } }
        public int ReserveRounds { get { return reserveRounds.Value; } }
        public bool HasArmorVest { get { return vestActive.Value; } }
        public bool IsCoreCarrier { get { return coreCarrier.Value; } }
        public int DamageSequence { get { return damageSequence.Value; } }
        public int HitConfirmSequence { get { return hitConfirmSequence.Value; } }
        public float AimPitch { get { return aimPitch.Value; } }
        public bool IsReloading { get { return reloading; } }
        public float LookSensitivityMultiplier { get { return localLookSensitivityMultiplier; } }

        internal Vector2 ServerMoveInput { get { return serverMoveInput; } }
        internal bool ServerFireHeld { get { return serverFireHeld; } }
        internal bool ServerIsCrouched { get { return serverCrouched; } }
        internal bool ServerIsReloading { get { return reloading; } }
        internal float ServerLastDamageTime { get { return lastDamageTime; } }

        public event Action<int, int> AmmoChanged;
        public event Action<int> HealthChanged;

        public override void OnNetworkSpawn()
        {
            characterController = GetComponent<CharacterController>();
            characterController.enabled = IsServer;

            characterVisualRoot = transform.Find("Character_Visuals");
            Transform visualSearchRoot = characterVisualRoot != null ? characterVisualRoot : transform;
            soldierAnimator = GetComponent<ARStrikeProceduralSoldierAnimator>();
            bodyVisual = FindDescendant(visualSearchRoot, "Player_Body_Visual");
            headVisual = FindDescendant(visualSearchRoot, "Head_Hitbox");
            headCollider = headVisual != null ? headVisual.GetComponent<Collider>() : null;
            allVisualRenderers = GetComponentsInChildren<Renderer>(true);

            Transform teamIdentity = visualSearchRoot.Find("Team_Identity");
            vestVisual = FindDescendant(visualSearchRoot, "Armor_Vest_Visual");
            coreCarrierVisual = FindDescendant(visualSearchRoot, "Core_Carrier_Beacon");
            Renderer[] identityRenderers = teamIdentity != null
                ? teamIdentity.GetComponentsInChildren<Renderer>(true)
                : Array.Empty<Renderer>();
            teamRenderers = new Renderer[identityRenderers.Length + 2];
            teamRenderers[0] = bodyVisual != null ? bodyVisual.GetComponent<Renderer>() : null;
            teamRenderers[1] = headVisual != null ? headVisual.GetComponent<Renderer>() : null;
            Array.Copy(identityRenderers, 0, teamRenderers, 2, identityRenderers.Length);

            thirdPersonWeaponRoot = FindDescendant(transform, "ThirdPerson_Weapons");
            weaponId.OnValueChanged += HandleWeaponChanged;
            ApplyWeaponVisual(weaponId.Value);

            if (IsServer)
            {
                team.Value = (byte)TeamSide.Blue;
                health.Value = GameRules.DefaultPlayerHealth;
                isAlive.Value = true;
                weaponId.Value = (int)WeaponId.FreeRifleA;
                serverYaw = transform.eulerAngles.y;
                roundSpawnState.Value = new Vector2(0f, serverYaw);
                lastServerInputTime = Time.unscaledTime;
                InitializeServerWeapon(WeaponId.FreeRifleA);
            }

            health.OnValueChanged += HandleHealthChanged;
            magazineRounds.OnValueChanged += HandleAmmoChanged;
            reserveRounds.OnValueChanged += HandleAmmoChanged;
            team.OnValueChanged += HandleTeamChanged;
            isAlive.OnValueChanged += HandleAliveChanged;
            vestActive.OnValueChanged += HandleVestChanged;
            coreCarrier.OnValueChanged += HandleCoreCarrierChanged;
            crouchedState.OnValueChanged += HandleCrouchedChanged;
            roundSpawnState.OnValueChanged += HandleRoundSpawnStateChanged;
            hitConfirmSequence.OnValueChanged += HandleHitConfirmChanged;
            damageSequence.OnValueChanged += HandleDamageChanged;
            aimingState.OnValueChanged += HandleAimingChanged;
            reloadingState.OnValueChanged += HandleReloadingChanged;
            fireSequence.OnValueChanged += HandleFireSequenceChanged;

            if (soldierAnimator != null)
            {
                soldierAnimator.SetAimPose(aimingState.Value);
                soldierAnimator.SetReloading(reloadingState.Value);
            }

            ApplyTeamVisual(team.Value);
            ApplyAliveVisual(isAlive.Value);
            ApplyVestVisual(vestActive.Value);
            ApplyCoreCarrierVisual(coreCarrier.Value);
            ApplyCrouchVisual(crouchedState.Value);

            if (IsOwner)
                InitializeLocalOwner();

            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (IsServer && match != null)
                match.RegisterPlayer(this);
        }

        public override void OnNetworkDespawn()
        {
            health.OnValueChanged -= HandleHealthChanged;
            magazineRounds.OnValueChanged -= HandleAmmoChanged;
            reserveRounds.OnValueChanged -= HandleAmmoChanged;
            team.OnValueChanged -= HandleTeamChanged;
            isAlive.OnValueChanged -= HandleAliveChanged;
            vestActive.OnValueChanged -= HandleVestChanged;
            coreCarrier.OnValueChanged -= HandleCoreCarrierChanged;
            crouchedState.OnValueChanged -= HandleCrouchedChanged;
            roundSpawnState.OnValueChanged -= HandleRoundSpawnStateChanged;
            hitConfirmSequence.OnValueChanged -= HandleHitConfirmChanged;
            damageSequence.OnValueChanged -= HandleDamageChanged;
            aimingState.OnValueChanged -= HandleAimingChanged;
            reloadingState.OnValueChanged -= HandleReloadingChanged;
            fireSequence.OnValueChanged -= HandleFireSequenceChanged;
            weaponId.OnValueChanged -= HandleWeaponChanged;

            if (reloadCoroutine != null)
                StopCoroutine(reloadCoroutine);

            if (ARStrikeNetworkMatchController.Instance != null && IsServer)
                ARStrikeNetworkMatchController.Instance.UnregisterPlayer(this);

            if (mobileHud != null)
                Destroy(mobileHud.gameObject);

            if (cameraPivot != null)
                Destroy(cameraPivot.gameObject);
            else if (playerCamera != null)
                Destroy(playerCamera.gameObject);
        }

        private void Update()
        {
            if (IsOwner && IsSpawned)
            {
                if (IsAlive)
                    UpdateOwnerInput();
                else
                    UpdateSpectatorCamera();
            }

            if (IsServer && IsSpawned)
            {
                SimulateServerMovement();
                SimulateServerWeapon();
            }
        }

        private void InitializeLocalOwner()
        {
            localYaw = transform.eulerAngles.y;
            localPitch = 0f;

            GameObject pivotObject = new GameObject("Local_Aim_Pivot");
            cameraPivot = pivotObject.transform;
            cameraPivot.SetParent(transform, false);
            cameraPivot.localPosition = new Vector3(0f, localCrouched ? 0.98f : 1.58f, 0f);

            GameObject cameraObject = new GameObject("Local_Player_Camera");
            cameraObject.transform.SetParent(cameraPivot, false);
            cameraObject.transform.localPosition = Vector3.zero;
            cameraObject.transform.localRotation = Quaternion.identity;

            playerCamera = cameraObject.AddComponent<Camera>();
            playerCamera.tag = "MainCamera";
            playerCamera.fieldOfView = 76f;
            playerCamera.nearClipPlane = 0.05f;
            playerCamera.farClipPlane = 180f;
            cameraObject.AddComponent<AudioListener>();

            CreateLocalViewModel((WeaponId)weaponId.Value);
            mobileHud = ARStrikeNetworkMobileHud.Create(this);
            ApplyLocalAimRotation();
        }

        private void UpdateOwnerInput()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            localMoveInput = new Vector2(
                Input.GetAxisRaw("Horizontal"),
                Input.GetAxisRaw("Vertical"));
            localMoveInput = Vector2.ClampMagnitude(localMoveInput, 1f);

            if (Input.GetMouseButton(1))
                AddLookInput(new Vector2(Input.GetAxisRaw("Mouse X") * 2f, Input.GetAxisRaw("Mouse Y") * 2f));

            SetSprintInput(Input.GetKey(KeyCode.LeftShift));
            if (Input.GetMouseButtonDown(0))
                SetFireInput(true);
            else if (Input.GetMouseButtonUp(0))
                SetFireInput(false);

            if (Input.GetKeyDown(KeyCode.R))
                RequestReload();
            if (Input.GetKeyDown(KeyCode.Space))
                RequestJump();
            SetCrouch(Input.GetKey(KeyCode.LeftControl));
            if (Input.GetKeyDown(KeyCode.E))
                RequestInteract();
#endif
            ApplyLocalAimRotation();
            UpdateViewModelMotion();
            if (Time.unscaledTime < nextInputSendTime)
                return;

            nextInputSendTime = Time.unscaledTime + 1f / maxInputRate;
            if (IsServer)
                ApplyServerInput(localMoveInput, localYaw, localPitch, localCrouched, localSprintHeld, localJumpRequested);
            else
                SubmitInputServerRpc(localMoveInput, localYaw, localPitch, localCrouched, localSprintHeld, localJumpRequested);

            localJumpRequested = false;
        }

        public void SetMoveInput(Vector2 value)
        {
            if (!IsOwner)
                return;

            localMoveInput = Vector2.ClampMagnitude(value, 1f);
        }

        public void AddLookInput(Vector2 delta)
        {
            if (!IsOwner)
                return;

            float sensitivity = 0.12f * localLookSensitivityMultiplier * (localAiming ? 0.72f : 1f);
            localYaw += delta.x * sensitivity;
            localPitch = Mathf.Clamp(localPitch - delta.y * sensitivity, -82f, 82f);
            ApplyLocalAimRotation();
        }

        public void SetLookSensitivityMultiplier(float value)
        {
            if (!IsOwner)
                return;
            localLookSensitivityMultiplier = Mathf.Clamp(value, 0.5f, 2f);
        }

        public void SetAimInput(bool pressed)
        {
            if (!IsOwner)
                return;
            if (pressed && localSprintHeld)
                pressed = false;
            if (localAiming == pressed)
                return;

            localAiming = pressed;
            if (IsServer)
                ApplyServerAimInput(pressed);
            else
                SetAimServerRpc(pressed);
        }

        public void SetSprintInput(bool pressed)
        {
            if (!IsOwner)
                return;
            localSprintHeld = pressed;
            if (pressed && localAiming)
                SetAimInput(false);
        }

        public void SetFireInput(bool pressed)
        {
            if (!IsOwner || localFireHeld == pressed)
                return;

            localFireHeld = pressed;
            if (pressed && IsAlive && MagazineRounds > 0)
                TriggerLocalShotFeedback();

            if (IsServer)
                ApplyServerFireInput(pressed);
            else
                SetFireServerRpc(pressed);
        }

        public void SetCrouch(bool value)
        {
            if (!IsOwner)
                return;

            localCrouched = value;
            if (cameraPivot != null)
            {
                Vector3 position = cameraPivot.localPosition;
                position.y = localCrouched ? 0.98f : 1.58f;
                cameraPivot.localPosition = position;
            }
        }

        public void RequestJump()
        {
            if (IsOwner && !localCrouched)
                localJumpRequested = true;
        }

        public void RequestReload()
        {
            if (!IsOwner)
                return;

            if (localAiming)
                SetAimInput(false);

            WeaponDefinition selected;
            if (IsAlive && WeaponCatalog.TryGet(CurrentWeapon, out selected)
                && MagazineRounds < selected.MagazineCapacity && ReserveRounds > 0)
            {
                viewModelReloadStartTime = Time.unscaledTime;
                viewModelReloadDuration = Mathf.Max(0.1f, selected.ReloadSeconds);
            }

            if (IsServer)
                TryStartServerReload();
            else
                ReloadServerRpc();
        }

        public void RequestInteract()
        {
            if (!IsOwner)
                return;

            if (IsServer)
                ARStrikeNetworkMatchController.Instance?.TryInteractServer(this);
            else
                InteractServerRpc();
        }

        public void RequestEquipWeapon(WeaponId requestedWeapon)
        {
            if (!IsOwner)
                return;

            int value = (int)requestedWeapon;
            if (IsServer)
                TryEquipServer(value);
            else
                EquipWeaponServerRpc(value);
        }


        private void HandleAimingChanged(bool previous, bool current)
        {
            if (soldierAnimator != null)
                soldierAnimator.SetAimPose(current);
        }

        private void HandleReloadingChanged(bool previous, bool current)
        {
            if (soldierAnimator != null)
                soldierAnimator.SetReloading(current);
        }

        private void HandleFireSequenceChanged(int previous, int current)
        {
            if (soldierAnimator != null)
                soldierAnimator.TriggerFire();
        }

        private void HandleWeaponChanged(int previous, int current)
        {
            ApplyWeaponVisual(current);
            if (IsOwner && viewModelRoot != null)
                CreateLocalViewModel((WeaponId)current);
        }

        private void ApplyWeaponVisual(int weaponIndex)
        {
            if (thirdPersonWeaponRoot == null)
                return;

            for (int i = 0; i < thirdPersonWeaponRoot.childCount; i++)
            {
                Transform variant = thirdPersonWeaponRoot.GetChild(i);
                if (variant != null)
                    variant.gameObject.SetActive(i == weaponIndex);
            }
        }

        private void CreateLocalViewModel(WeaponId selectedWeapon)
        {
            if (playerCamera == null)
                return;

            if (viewModelRoot == null)
            {
                GameObject rig = new GameObject("Local_Weapon_Viewmodel");
                viewModelRoot = rig.transform;
                viewModelRoot.SetParent(playerCamera.transform, false);
                viewModelRoot.localPosition = new Vector3(0.25f, -0.24f, 0.54f);
                viewModelRoot.localRotation = Quaternion.identity;
            }
            else
            {
                viewModelRoot.localPosition = viewModelBasePosition;
                viewModelRoot.localRotation = viewModelBaseRotation;
                for (int i = viewModelRoot.childCount - 1; i >= 0; i--)
                    Destroy(viewModelRoot.GetChild(i).gameObject);
            }

            Color sleeve = new Color(0.10f, 0.13f, 0.17f);
            Color glove = new Color(0.22f, 0.25f, 0.27f);
            Color body = new Color(0.055f, 0.07f, 0.085f);
            Color metal = new Color(0.24f, 0.28f, 0.31f);
            Color accent = new Color(0.12f, 0.54f, 0.58f);

            CreateViewPart(PrimitiveType.Cube, "View_Right_Sleeve", viewModelRoot,
                new Vector3(0.20f, -0.24f, 0.02f), new Vector3(0.16f, 0.18f, 0.38f), sleeve);
            CreateViewPart(PrimitiveType.Cube, "View_Left_Sleeve", viewModelRoot,
                new Vector3(-0.15f, -0.27f, 0.17f), new Vector3(0.15f, 0.17f, 0.35f), sleeve);
            CreateViewPart(PrimitiveType.Cube, "View_Right_Glove", viewModelRoot,
                new Vector3(0.15f, -0.13f, 0.29f), new Vector3(0.13f, 0.12f, 0.16f), glove);
            CreateViewPart(PrimitiveType.Cube, "View_Left_Glove", viewModelRoot,
                new Vector3(-0.08f, -0.13f, 0.37f), new Vector3(0.13f, 0.11f, 0.15f), glove);

            bool pistol = selectedWeapon == WeaponId.FreeRifleB;
            bool marksman = selectedWeapon == WeaponId.PremiumRifleB;
            bool compact = selectedWeapon == WeaponId.PremiumRifleC;
            float receiverLength = pistol ? 0.25f : marksman ? 0.42f : compact ? 0.31f : 0.36f;
            float barrelLength = pistol ? 0.23f : marksman ? 0.58f : compact ? 0.24f : 0.43f;
            float gunY = -0.045f;
            float gunZ = 0.39f;

            CreateViewPart(PrimitiveType.Cube, "View_Receiver", viewModelRoot,
                new Vector3(0.075f, gunY, gunZ), new Vector3(pistol ? 0.12f : 0.16f, pistol ? 0.085f : 0.13f, receiverLength), body);
            CreateViewPart(PrimitiveType.Cube, "View_Barrel", viewModelRoot,
                new Vector3(0.075f, gunY + 0.012f, gunZ + receiverLength * 0.5f + barrelLength * 0.5f),
                new Vector3(0.065f, 0.065f, barrelLength), metal);
            CreateViewPart(PrimitiveType.Cube, "View_Muzzle", viewModelRoot,
                new Vector3(0.075f, gunY + 0.012f, gunZ + receiverLength * 0.5f + barrelLength),
                new Vector3(0.09f, 0.085f, 0.07f), accent);
            CreateViewPart(PrimitiveType.Cube, "View_Grip", viewModelRoot,
                new Vector3(0.075f, gunY - 0.13f, gunZ - 0.015f),
                new Vector3(0.075f, 0.19f, 0.09f), metal);
            if (!pistol)
            {
                GameObject magazineObject = CreateViewPart(PrimitiveType.Cube, "View_Magazine", viewModelRoot,
                    new Vector3(0.075f, gunY - 0.16f, gunZ + 0.07f),
                    new Vector3(0.095f, compact ? 0.19f : 0.25f, 0.12f), body);
                viewModelMagazine = magazineObject.transform;
                viewModelMagazineBasePosition = viewModelMagazine.localPosition;
                viewModelMagazineBaseRotation = viewModelMagazine.localRotation;
                CreateViewPart(PrimitiveType.Cube, "View_Stock", viewModelRoot,
                    new Vector3(0.075f, gunY, gunZ - receiverLength * 0.5f - 0.08f),
                    new Vector3(0.13f, 0.11f, 0.19f), body);
                CreateViewPart(PrimitiveType.Cube, "View_Top_Rail", viewModelRoot,
                    new Vector3(0.075f, gunY + 0.085f, gunZ + 0.035f),
                    new Vector3(0.07f, 0.035f, receiverLength + barrelLength * 0.30f), metal);
                if (marksman)
                    CreateViewPart(PrimitiveType.Cube, "View_Optic_Mount", viewModelRoot,
                        new Vector3(0.075f, gunY + 0.105f, gunZ + 0.02f),
                        new Vector3(0.11f, 0.045f, 0.21f), metal);
            }


            if (pistol)
            {
                GameObject magazineObject = CreateViewPart(PrimitiveType.Cube, "View_Magazine", viewModelRoot,
                    new Vector3(0.075f, gunY - 0.14f, gunZ + 0.025f),
                    new Vector3(0.075f, 0.16f, 0.085f), body);
                viewModelMagazine = magazineObject.transform;
                viewModelMagazineBasePosition = viewModelMagazine.localPosition;
                viewModelMagazineBaseRotation = viewModelMagazine.localRotation;
            }

            // Low-cost first-person detail pass: tactile rails, controls, sights and glove trim.
            CreateViewPart(PrimitiveType.Cube, "View_Right_Cuff", viewModelRoot,
                new Vector3(0.20f, -0.24f, -0.13f), new Vector3(0.17f, 0.13f, 0.07f), metal);
            CreateViewPart(PrimitiveType.Cube, "View_Left_Cuff", viewModelRoot,
                new Vector3(-0.15f, -0.27f, 0.02f), new Vector3(0.16f, 0.12f, 0.07f), metal);
            CreateViewPart(PrimitiveType.Cube, "View_Glove_Knuckle_Right", viewModelRoot,
                new Vector3(0.15f, -0.105f, 0.34f), new Vector3(0.095f, 0.035f, 0.06f), metal);
            CreateViewPart(PrimitiveType.Cube, "View_Glove_Knuckle_Left", viewModelRoot,
                new Vector3(-0.08f, -0.095f, 0.42f), new Vector3(0.095f, 0.035f, 0.06f), metal);

            if (!pistol)
            {
                CreateViewPart(PrimitiveType.Cube, "View_Left_Handguard_Rail", viewModelRoot,
                    new Vector3(-0.018f, gunY + 0.005f, gunZ + 0.22f),
                    new Vector3(0.025f, 0.07f, 0.25f), metal);
                CreateViewPart(PrimitiveType.Cube, "View_Right_Handguard_Rail", viewModelRoot,
                    new Vector3(0.168f, gunY + 0.005f, gunZ + 0.22f),
                    new Vector3(0.025f, 0.07f, 0.25f), metal);
                CreateViewPart(PrimitiveType.Cube, "View_Foregrip", viewModelRoot,
                    new Vector3(0.075f, gunY - 0.15f, gunZ + 0.22f),
                    new Vector3(0.075f, 0.17f, 0.08f), body);
                CreateViewPart(PrimitiveType.Cube, "View_Front_Sight", viewModelRoot,
                    new Vector3(0.075f, gunY + 0.13f, gunZ + receiverLength * 0.5f + barrelLength * 0.22f),
                    new Vector3(0.045f, 0.07f, 0.035f), metal);
            }

            CreateViewPart(PrimitiveType.Cube, "View_Rear_Sight", viewModelRoot,
                new Vector3(0.075f, gunY + 0.13f, gunZ - receiverLength * 0.34f),
                new Vector3(0.055f, 0.07f, 0.04f), metal);
            CreateViewPart(PrimitiveType.Cube, "View_Charging_Handle", viewModelRoot,
                new Vector3(-0.012f, gunY + 0.055f, gunZ - 0.055f),
                new Vector3(0.055f, 0.035f, 0.07f), metal);
            if (marksman)
            {
                GameObject optic = CreateViewPart(PrimitiveType.Cylinder, "View_Precision_Optic",
                    viewModelRoot, new Vector3(0.075f, gunY + 0.17f, gunZ + 0.02f),
                    new Vector3(0.052f, 0.16f, 0.052f), accent);
                optic.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (!pistol)
            {
                CreateViewPart(PrimitiveType.Cube, "View_Reflex_Optic",
                    viewModelRoot, new Vector3(0.075f, gunY + 0.16f, gunZ + 0.02f),
                    new Vector3(0.09f, 0.065f, 0.12f), accent);
            }

            viewModelRoot.gameObject.SetActive(IsAlive);
            viewModelBasePosition = viewModelRoot.localPosition;
            viewModelBaseRotation = viewModelRoot.localRotation;
            viewModelRecoil = 0f;
            nextLocalShotFeedbackTime = Time.unscaledTime;
        }

        private void TriggerLocalShotFeedback()
        {
            WeaponDefinition selected;
            float roundsPerSecond = WeaponCatalog.TryGet(CurrentWeapon, out selected)
                ? Mathf.Max(0.1f, selected.RoundsPerSecond)
                : 8f;
            float kick = CurrentWeapon == WeaponId.FreeRifleB ? 0.075f
                : CurrentWeapon == WeaponId.PremiumRifleB ? 0.10f
                : 0.055f;
            if (localAiming)
                kick *= 0.58f;

            viewModelRecoil = Mathf.Min(0.18f, viewModelRecoil + kick);
            nextLocalShotFeedbackTime = Time.unscaledTime + 1f / roundsPerSecond;
        }

        private void UpdateViewModelMotion()
        {
            if (viewModelRoot == null)
                return;

            WeaponDefinition selected;
            if (localFireHeld && IsAlive && MagazineRounds > 0 && !IsReloading
                && WeaponCatalog.TryGet(CurrentWeapon, out selected)
                && selected.FireMode == WeaponFireMode.Automatic
                && Time.unscaledTime >= nextLocalShotFeedbackTime)
            {
                TriggerLocalShotFeedback();
            }

            float movement = Mathf.Clamp01(localMoveInput.magnitude);
            float time = Time.unscaledTime;
            bool sprinting = localSprintHeld && movement > 0.02f;
            float gaitMultiplier = sprinting ? 1.45f : 1f;
            float bob = Mathf.Sin(time * (sprinting ? 14f : 10.5f)) * 0.006f * movement * gaitMultiplier;
            float sway = Mathf.Sin(time * 5.2f) * 0.004f * movement * gaitMultiplier;
            Vector3 aimOffset = localAiming ? new Vector3(-0.22f, 0.12f, -0.10f) : Vector3.zero;

            float reloadEnvelope = 0f;
            float magazineDrop = 0f;
            if (viewModelReloadStartTime >= 0f)
            {
                float progress = (time - viewModelReloadStartTime) / Mathf.Max(0.1f, viewModelReloadDuration);
                if (progress >= 1f)
                {
                    viewModelReloadStartTime = -1f;
                    if (viewModelMagazine != null)
                    {
                        viewModelMagazine.localPosition = viewModelMagazineBasePosition;
                        viewModelMagazine.localRotation = viewModelMagazineBaseRotation;
                    }
                }
                else
                {
                    progress = Mathf.Clamp01(progress);
                    reloadEnvelope = Mathf.Sin(progress * Mathf.PI);
                    float dropIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.30f, progress));
                    float dropOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.78f, progress));
                    magazineDrop = dropIn * dropOut;
                }
            }

            if (viewModelMagazine != null && viewModelReloadStartTime >= 0f)
            {
                viewModelMagazine.localPosition = viewModelMagazineBasePosition
                    + Vector3.down * (0.15f * magazineDrop);
                viewModelMagazine.localRotation = viewModelMagazineBaseRotation
                    * Quaternion.Euler(magazineDrop * 13f, 0f, 0f);
            }

            Vector3 reloadOffset = new Vector3(0f, -reloadEnvelope * 0.085f, -reloadEnvelope * 0.025f);
            Vector3 targetPosition = viewModelBasePosition + aimOffset + reloadOffset
                + new Vector3(sway, -Mathf.Abs(bob), -viewModelRecoil * 0.55f);
            Quaternion targetRotation = viewModelBaseRotation
                * Quaternion.Euler(
                    viewModelRecoil * 85f + Mathf.Abs(bob) * 95f + reloadEnvelope * 17f,
                    -sway * 100f,
                    -sway * 160f - reloadEnvelope * 14f);

            float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            if (playerCamera != null)
            {
                float targetFov = localAiming ? 52f : localSprintHeld && movement > 0.02f ? 82f : 76f;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, blend);
            }
            viewModelRoot.localPosition = Vector3.Lerp(viewModelRoot.localPosition, targetPosition, blend);
            viewModelRoot.localRotation = Quaternion.Slerp(viewModelRoot.localRotation, targetRotation, blend);
            viewModelRecoil = Mathf.MoveTowards(viewModelRecoil, 0f, Time.unscaledDeltaTime * 0.95f);
        }

        private static GameObject CreateViewPart(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }

            return part;
        }

        private void ApplyLocalAimRotation()
        {
            if (cameraPivot == null)
                return;

            float relativeYaw = Mathf.DeltaAngle(transform.eulerAngles.y, localYaw);
            cameraPivot.localRotation = Quaternion.Euler(localPitch, relativeYaw, 0f);
        }

        [Rpc(SendTo.Server)]
        private void SubmitInputServerRpc(
            Vector2 requestedMove,
            float requestedYaw,
            float requestedPitch,
            bool requestedCrouch,
            bool requestedSprint,
            bool jumpRequested,
            RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
                return;

            ApplyServerInput(requestedMove, requestedYaw, requestedPitch, requestedCrouch, requestedSprint, jumpRequested);
        }

        private void ApplyServerInput(
            Vector2 requestedMove,
            float requestedYaw,
            float requestedPitch,
            bool requestedCrouch,
            bool requestedSprint,
            bool jumpRequested)
        {
            if (!IsServer || !IsAlive || !IsSpawned)
                return;

            float now = Time.unscaledTime;
            float elapsed = Mathf.Max(0.001f, now - lastServerInputTime);
            if (lastServerInputTime > 0f && elapsed < 0.5f / maxInputRate)
                return;

            if (!IsFinite(requestedMove.x) || !IsFinite(requestedMove.y)
                || !IsFinite(requestedYaw) || !IsFinite(requestedPitch))
                return;

            lastServerInputTime = now;
            serverMoveInput = Vector2.ClampMagnitude(requestedMove, 1f);

            float allowedTurn = maxTurnRateDegreesPerSecond * Mathf.Clamp(elapsed, 0f, 0.25f);
            float yawDelta = Mathf.DeltaAngle(serverYaw, requestedYaw);
            serverYaw += Mathf.Clamp(yawDelta, -allowedTurn, allowedTurn);
            float pitchDelta = Mathf.DeltaAngle(serverPitch, requestedPitch);
            serverPitch += Mathf.Clamp(pitchDelta, -allowedTurn, allowedTurn);
            serverPitch = Mathf.Clamp(serverPitch, -82f, 82f);
            serverCrouched = requestedCrouch;
            serverSprintHeld = requestedSprint && !serverCrouched && serverMoveInput.sqrMagnitude > 0.02f;
            if (serverSprintHeld)
                serverAiming = false;
            aimingState.Value = serverAiming;
            crouchedState.Value = serverCrouched;
            serverJumpRequested |= jumpRequested;
            aimPitch.Value = serverPitch;
            transform.rotation = Quaternion.Euler(0f, serverYaw, 0f);
        }

        [Rpc(SendTo.Server)]
        private void SetAimServerRpc(bool pressed, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
                ApplyServerAimInput(pressed);
        }

        private void ApplyServerAimInput(bool pressed)
        {
            if (!IsServer)
                return;
            serverAiming = pressed && !serverSprintHeld && IsAlive;
            aimingState.Value = serverAiming;
        }

        [Rpc(SendTo.Server)]
        private void SetFireServerRpc(bool pressed, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
                return;

            ApplyServerFireInput(pressed);
        }

        private void ApplyServerFireInput(bool pressed)
        {
            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (!IsServer || !IsAlive || match == null || !match.ServerAllowsCombat)
            {
                serverFireHeld = false;
                pendingSemiAutomaticShot = false;
                return;
            }

            if (pressed && !serverFireHeld)
            {
                WeaponDefinition selected;
                if (WeaponCatalog.TryGet((WeaponId)weaponId.Value, out selected)
                    && selected.FireMode == WeaponFireMode.SemiAutomatic)
                    pendingSemiAutomaticShot = true;
            }

            serverFireHeld = pressed;
        }

        [Rpc(SendTo.Server)]
        private void ReloadServerRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
                TryStartServerReload();
        }

        [Rpc(SendTo.Server)]
        private void InteractServerRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
                ARStrikeNetworkMatchController.Instance?.TryInteractServer(this);
        }

        [Rpc(SendTo.Server)]
        private void EquipWeaponServerRpc(int requestedWeapon, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
                TryEquipServer(requestedWeapon);
        }

        private void SimulateServerMovement()
        {
            if (!IsAlive || characterController == null || !characterController.enabled)
                return;

            if (lastServerInputTime > 0f
                && Time.unscaledTime - lastServerInputTime > ServerInputTimeoutSeconds)
            {
                serverMoveInput = Vector2.zero;
                serverJumpRequested = false;
                serverCrouched = false;
                serverSprintHeld = false;
                serverAiming = false;
                serverFireHeld = false;
                pendingSemiAutomaticShot = false;
                aimingState.Value = false;
                crouchedState.Value = false;
                lastServerInputTime = Time.unscaledTime;
            }

            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (match == null || !match.ServerAllowsMovement)
            {
                serverMoveInput = Vector2.zero;
                serverJumpRequested = false;
                serverCrouched = false;
                serverSprintHeld = false;
                serverAiming = false;
                aimingState.Value = false;
                crouchedState.Value = false;
            }

            if (serverCrouched != (characterController.height < 1.3f))
            {
                characterController.height = serverCrouched ? 1.05f : 1.82f;
                characterController.center = new Vector3(0f, characterController.height * 0.5f, 0f);
            }

            Vector3 planar = transform.right * serverMoveInput.x + transform.forward * serverMoveInput.y;
            if (planar.sqrMagnitude > 1f)
                planar.Normalize();

            float speed = serverCrouched ? GameRules.CrouchSpeed
                : serverSprintHeld ? GameRules.SprintSpeed : GameRules.WalkSpeed;
            movementSpreadMultiplier = serverCrouched
                ? (serverMoveInput.sqrMagnitude > 0.02f ? 1.2f : 0.78f)
                : (serverMoveInput.sqrMagnitude > 0.02f ? 1.55f : 1f);
            if (serverSprintHeld)
                movementSpreadMultiplier *= 1.45f;

            if (!characterController.isGrounded)
                movementSpreadMultiplier *= 1.5f;

            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;

            if (serverJumpRequested && characterController.isGrounded && !serverCrouched)
                verticalVelocity = Mathf.Sqrt(GameRules.JumpHeight * -2f * GameRules.Gravity);

            serverJumpRequested = false;
            verticalVelocity += GameRules.Gravity * Time.deltaTime;

            Vector3 motion = planar * speed;
            motion.y = verticalVelocity;
            characterController.Move(motion * Time.deltaTime);
        }

        private void SimulateServerWeapon()
        {
            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (!IsAlive || reloading || match == null || !match.ServerAllowsCombat)
            {
                serverFireHeld = false;
                pendingSemiAutomaticShot = false;
                return;
            }

            WeaponDefinition selected;
            if (!WeaponCatalog.TryGet((WeaponId)weaponId.Value, out selected))
                return;

            bool shouldFire = selected.FireMode == WeaponFireMode.Automatic
                ? serverFireHeld
                : pendingSemiAutomaticShot;

            if (!shouldFire || Time.time < nextShotTime)
                return;

            if (!ammo.TryConsumeRound())
            {
                serverFireHeld = false;
                pendingSemiAutomaticShot = false;
                return;
            }

            pendingSemiAutomaticShot = false;
            nextShotTime = Time.time + 1f / Mathf.Max(0.1f, selected.RoundsPerSecond);
            fireSequence.Value++;
            ServerPerformHitscan(selected);
        }

        private void ServerPerformHitscan(WeaponDefinition selected)
        {
            Vector3 origin = transform.position + Vector3.up * (serverCrouched ? 0.98f : 1.58f);
            float spread = selected.SpreadDegrees * movementSpreadMultiplier * (serverAiming ? 0.62f : 1f);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
            Quaternion aim = Quaternion.Euler(serverPitch, serverYaw, 0f);
            Vector3 direction = aim * (Vector3.forward
                + Vector3.right * offset.x
                + Vector3.up * offset.y);

            RaycastHit hit;
            if (!Physics.Raycast(
                    origin,
                    direction.normalized,
                    out hit,
                    selected.EffectiveRange,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return;

            ARStrikeNetworkPlayer target = hit.collider.GetComponentInParent<ARStrikeNetworkPlayer>();
            if (target == null || target == this || target.Team == Team)
                return;

            int finalDamage = selected.Damage;
            ARStrikeNetworkHitbox hitbox = hit.collider.GetComponent<ARStrikeNetworkHitbox>();
            if (hitbox != null)
                finalDamage = Mathf.RoundToInt(finalDamage * hitbox.DamageMultiplier);

            target.ServerApplyHit(finalDamage);
            // The server confirms only an enemy-player impact, not a local prediction.
            hitConfirmSequence.Value++;
        }

        internal void ServerApplyHit(int damage)
        {
            if (!IsServer || !IsAlive || damage <= 0)
                return;

            damageSequence.Value++;
            lastDamageTime = Time.time;

            if (vestActive.Value)
            {
                vestActive.Value = false;
                return;
            }

            health.Value = Mathf.Max(0, health.Value - damage);
            if (health.Value <= 0)
            {
                isAlive.Value = false;
                serverFireHeld = false;
                pendingSemiAutomaticShot = false;
                serverMoveInput = Vector2.zero;
                serverSprintHeld = false;
                serverAiming = false;
                aimingState.Value = false;
                reloading = false;
                reloadingState.Value = false;
                if (reloadCoroutine != null)
                {
                    StopCoroutine(reloadCoroutine);
                    reloadCoroutine = null;
                }

                ARStrikeNetworkMatchController.Instance?.HandlePlayerEliminated(this);
            }
        }

        private void TryStartServerReload()
        {
            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (!IsServer || !IsAlive || reloading || !ammo.IsConfigured
                || match == null || !match.ServerAllowsCombat)
                return;

            if (!ammo.HasReserveAmmo || ammo.CurrentMagazineRounds >= ammo.MagazineCapacity)
                return;

            reloadCoroutine = StartCoroutine(ServerReloadRoutine());
        }

        private IEnumerator ServerReloadRoutine()
        {
            WeaponDefinition selected;
            if (!WeaponCatalog.TryGet((WeaponId)weaponId.Value, out selected))
                yield break;

            reloading = true;
            reloadingState.Value = true;
            serverAiming = false;
            aimingState.Value = false;
            serverFireHeld = false;
            pendingSemiAutomaticShot = false;
            yield return new WaitForSeconds(selected.ReloadSeconds);

            if (IsServer && IsSpawned && IsAlive)
                ammo.TryReload();

            reloading = false;
            reloadingState.Value = false;
            reloadCoroutine = null;
        }

        private void TryEquipServer(int requestedWeapon)
        {
            if (!IsServer || reloading || !Enum.IsDefined(typeof(WeaponId), requestedWeapon))
                return;

            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (match == null)
                return;

            WeaponId requested = (WeaponId)requestedWeapon;
            WeaponDefinition selected;
            if (!WeaponCatalog.TryGet(requested, out selected))
                return;

            WeaponDefinition current;
            bool liveFreeWeaponSwap = match.ServerAllowsCombat
                && selected.Availability == WeaponAvailability.Free
                && WeaponCatalog.TryGet(CurrentWeapon, out current)
                && current.Availability == WeaponAvailability.Free;
            if (!match.ServerAllowsLoadoutChanges && !liveFreeWeaponSwap)
                return;

            bool premiumUnlocked = false; // Must be set by trusted purchase validation, never by client input.
            if (!loadout.TryEquipWeapon(requested, premiumUnlocked))
                return;

            serverFireHeld = false;
            pendingSemiAutomaticShot = false;
            InitializeServerWeapon(requested, false);
            weaponId.Value = requestedWeapon;
            UpdateNetworkAmmo();
        }

        private void InitializeServerWeapon(WeaponId selectedWeapon, bool refillForRound = true)
        {
            WeaponDefinition selected;
            int index = (int)selectedWeapon;
            if (!WeaponCatalog.TryGet(selectedWeapon, out selected)
                || index < 0 || index >= ammoByWeapon.Length)
                return;

            if (ammo != null)
                ammo.AmmoChanged -= HandleServerAmmoChanged;

            WeaponAmmoState selectedAmmo = ammoByWeapon[index];
            if (selectedAmmo == null)
            {
                selectedAmmo = new WeaponAmmoState();
                ammoByWeapon[index] = selectedAmmo;
            }

            if (!selectedAmmo.IsConfigured || refillForRound)
            {
                if (!selectedAmmo.Initialize(selected))
                    return;
            }

            ammo = selectedAmmo;
            ammo.AmmoChanged += HandleServerAmmoChanged;
            UpdateNetworkAmmo();
        }

        private void ResetFreeWeaponAmmoForRound()
        {
            var definitions = WeaponCatalog.All;
            for (int i = 0; i < definitions.Count; i++)
            {
                WeaponDefinition definition = definitions[i];
                if (definition.Availability != WeaponAvailability.Free)
                    continue;

                int index = (int)definition.Id;
                if (index < 0 || index >= ammoByWeapon.Length)
                    continue;

                if (ammoByWeapon[index] == null)
                    ammoByWeapon[index] = new WeaponAmmoState();

                ammoByWeapon[index].Initialize(definition);
            }
        }

        private void HandleServerAmmoChanged(int magazine, int reserve)
        {
            if (!IsServer)
                return;

            magazineRounds.Value = magazine;
            reserveRounds.Value = reserve;
        }

        private void UpdateNetworkAmmo()
        {
            if (!IsServer || ammo == null || !ammo.IsConfigured)
                return;

            magazineRounds.Value = ammo.CurrentMagazineRounds;
            reserveRounds.Value = ammo.ReserveRounds;
        }

        internal void ServerAssignTeam(TeamSide value)
        {
            if (!IsServer)
                return;

            team.Value = (byte)value;
            ApplyTeamVisual(team.Value);
        }

        internal void ServerAssignCoreCarrier(bool value)
        {
            if (IsServer)
                coreCarrier.Value = value;
        }

        internal void ServerSetArmorEntitlement(bool entitled)
        {
            if (!IsServer)
                return;

            vestEntitled.Value = entitled;
            vestActive.Value = entitled;
        }

        internal void ServerResetForRound(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (!IsServer)
                return;

            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            characterController.enabled = true;
            if (headCollider != null)
                headCollider.enabled = true;
            serverYaw = spawnRotation.eulerAngles.y;
            roundSpawnState.Value = new Vector2(roundSpawnState.Value.x + 1f, serverYaw);
            serverPitch = 0f;
            aimPitch.Value = 0f;
            lastServerInputTime = Time.unscaledTime;
            nextInputSendTime = 0f;
            verticalVelocity = 0f;
            serverMoveInput = Vector2.zero;
            serverFireHeld = false;
            pendingSemiAutomaticShot = false;
            serverSprintHeld = false;
            serverAiming = false;
            serverCrouched = false;
            reloading = false;
            aimingState.Value = false;
            reloadingState.Value = false;

            if (reloadCoroutine != null)
                StopCoroutine(reloadCoroutine);

            characterController.height = 1.82f;
            characterController.center = new Vector3(0f, 0.91f, 0f);
            crouchedState.Value = false;
            serverCrouched = false;
            health.Value = GameRules.DefaultPlayerHealth;
            isAlive.Value = true;
            vestActive.Value = vestEntitled.Value;
            damageSequence.Value = 0;

            ResetFreeWeaponAmmoForRound();
            InitializeServerWeapon((WeaponId)weaponId.Value, false);
        }

        private void HandleHealthChanged(int previous, int current)
        {
            HealthChanged?.Invoke(current);
        }

        private void HandleTeamChanged(byte previous, byte current)
        {
            ApplyTeamVisual(current);
        }

        private void HandleAliveChanged(bool previous, bool current)
        {
            ApplyAliveVisual(current);
            if (IsOwner && !current)
            {
                SetAimInput(false);
                SetSprintInput(false);
            }
            if (IsOwner && current)
            {
                spectateTarget = null;
                if (cameraPivot != null)
                {
                    cameraPivot.SetParent(transform, false);
                    cameraPivot.localPosition = new Vector3(0f, localCrouched ? 0.98f : 1.58f, 0f);
                    ApplyLocalAimRotation();
                }
            }
        }

        private void HandleVestChanged(bool previous, bool current)
        {
            ApplyVestVisual(current);
        }

        private void ApplyVestVisual(bool active)
        {
            if (vestVisual != null)
                vestVisual.gameObject.SetActive(active);
        }

        private void HandleCoreCarrierChanged(bool previous, bool current)
        {
            ApplyCoreCarrierVisual(current);
        }

        private void ApplyCoreCarrierVisual(bool carrying)
        {
            if (coreCarrierVisual != null)
                coreCarrierVisual.gameObject.SetActive(carrying);
        }

        private void HandleCrouchedChanged(bool previous, bool current)
        {
            ApplyCrouchVisual(current);
        }

        private void HandleRoundSpawnStateChanged(Vector2 previous, Vector2 current)
        {
            if (!IsOwner)
                return;

            localYaw = current.y;
            localPitch = 0f;
            localMoveInput = Vector2.zero;
            localCrouched = false;
            SetAimInput(false);
            SetSprintInput(false);
            localFireHeld = false;
            spectateTarget = null;

            if (cameraPivot != null)
            {
                cameraPivot.SetParent(transform, false);
                cameraPivot.localPosition = new Vector3(0f, 1.58f, 0f);
                ApplyLocalAimRotation();
            }
        }

        private void ApplyTeamVisual(byte teamValue)
        {
            if (teamRenderers == null)
                return;

            Color teamColor = (TeamSide)teamValue == TeamSide.Red
                ? new Color(0.82f, 0.20f, 0.16f, 1f)
                : new Color(0.16f, 0.48f, 0.82f, 1f);

            for (int i = 0; i < teamRenderers.Length; i++)
            {
                Renderer renderer = teamRenderers[i];
                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(teamMaterialBlock);
                teamMaterialBlock.SetColor("_BaseColor", teamColor);
                teamMaterialBlock.SetColor("_Color", teamColor);
                renderer.SetPropertyBlock(teamMaterialBlock);
            }
        }

        private void ApplyAliveVisual(bool alive)
        {
            if (allVisualRenderers != null)
            {
                for (int i = 0; i < allVisualRenderers.Length; i++)
                {
                    if (allVisualRenderers[i] != null)
                        allVisualRenderers[i].enabled = alive && !IsOwner;
                }
            }

            if (viewModelRoot != null)
                viewModelRoot.gameObject.SetActive(alive);

            // Dead bodies must not block server hitscan or retain a standing capsule.
            if (headCollider != null)
                headCollider.enabled = alive;

            if (characterController != null)
                characterController.enabled = IsServer && alive;
        }

        private static Transform FindDescendant(Transform parent, string targetName)
        {
            if (parent == null)
                return null;
            if (parent.name == targetName)
                return parent;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDescendant(parent.GetChild(i), targetName);
                if (found != null)
                    return found;
            }

            return null;
        }

        private void ApplyCrouchVisual(bool crouched)
        {
            if (thirdPersonWeaponRoot != null)
            {
                // The weapon is parented to the animated upper-body pivot.
                thirdPersonWeaponRoot.localPosition = new Vector3(0.42f, 0.10f, 0.24f);
                thirdPersonWeaponRoot.localRotation = Quaternion.Euler(7f, -7f, 0f);
            }

            if (characterVisualRoot != null)
            {
                // Scale the complete soldier rig together so helmet, armor, arms and weapon
                // stay aligned during crouch; the CharacterController remains authoritative.
                characterVisualRoot.localScale = crouched
                    ? new Vector3(1f, 0.58f, 1f)
                    : Vector3.one;
                return;
            }

            // Legacy prototype prefab support.
            if (bodyVisual != null)
            {
                bodyVisual.localPosition = new Vector3(0f, crouched ? 0.55f : 0.78f, 0f);
                bodyVisual.localScale = crouched
                    ? new Vector3(0.68f, 0.52f, 0.68f)
                    : new Vector3(0.68f, 0.78f, 0.68f);
            }

            if (headVisual != null)
                headVisual.localPosition = new Vector3(0f, crouched ? 1.1f : 1.62f, 0f);
        }

        private void UpdateSpectatorCamera()
        {
            if (cameraPivot == null)
                return;

            if (spectateTarget == null || !spectateTarget.IsSpawned || !spectateTarget.IsAlive)
            {
                ARStrikeNetworkPlayer[] allPlayers = FindObjectsByType<ARStrikeNetworkPlayer>(FindObjectsSortMode.None);
                spectateTarget = null;

                for (int i = 0; i < allPlayers.Length; i++)
                {
                    ARStrikeNetworkPlayer candidate = allPlayers[i];
                    if (candidate == null || candidate == this || !candidate.IsSpawned
                        || !candidate.IsAlive || candidate.Team != Team)
                        continue;

                    if (spectateTarget == null || candidate.OwnerClientId < spectateTarget.OwnerClientId)
                        spectateTarget = candidate;
                }
            }

            if (spectateTarget == null)
                return;

            if (cameraPivot.parent != null)
                cameraPivot.SetParent(null, true);

            cameraPivot.position = spectateTarget.transform.position + Vector3.up * 1.58f;
            cameraPivot.rotation = spectateTarget.transform.rotation
                * Quaternion.Euler(spectateTarget.AimPitch, 0f, 0f);
        }

        private void HandleAmmoChanged(int previous, int current)
        {
            AmmoChanged?.Invoke(magazineRounds.Value, reserveRounds.Value);
        }

        private void HandleHitConfirmChanged(int previous, int current)
        {
            if (IsOwner && current != previous && mobileHud != null)
                mobileHud.ShowHitConfirm();
        }

        private void HandleDamageChanged(int previous, int current)
        {
            if (IsOwner && current != previous && mobileHud != null)
                mobileHud.ShowDamageFeedback();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void OnDestroy()
        {
            if (ammo != null)
                ammo.AmmoChanged -= HandleServerAmmoChanged;
        }
    }

    public enum ARStrikeHitZone : byte
    {
        Body = 0,
        Head = 1
    }

    public sealed class ARStrikeNetworkHitbox : MonoBehaviour
    {
        [SerializeField] private ARStrikeHitZone hitZone = ARStrikeHitZone.Body;

        public float DamageMultiplier
        {
            get { return hitZone == ARStrikeHitZone.Head ? 1.5f : 1f; }
        }
    }
}
