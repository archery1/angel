using System;
using System.Collections;
using ARStrike.Combat;
using ARStrike.Core;
using ARStrike.Player;
using UnityEngine;

namespace ARStrike.Weapons
{
    [RequireComponent(typeof(PlayerHealth))]
    public sealed class WeaponController : MonoBehaviour
    {
        [SerializeField] private Camera aimCamera;
        [SerializeField] private WeaponId startingWeapon = WeaponId.FreeRifleA;

        private readonly WeaponAmmoState ammo = new WeaponAmmoState();
        private readonly PlayerLoadout loadout = new PlayerLoadout();
        private WeaponDefinition definition;
        private PlayerHealth ownerHealth;
        private bool initialized;
        private bool fireHeld;
        private bool semiAutomaticShotSpent;
        private bool reloading;
        private float nextShotTime;
        private float movementSpreadMultiplier = 1f;
        private Coroutine reloadCoroutine;

        public event Action<int, int> AmmoChanged;
        public event Action ShotFired;
        public event Action ReloadStarted;
        public event Action ReloadCompleted;

        public string WeaponName { get { return initialized ? definition.DisplayName : "No weapon"; } }
        public int MagazineRounds { get { return ammo.CurrentMagazineRounds; } }
        public int ReserveRounds { get { return ammo.ReserveRounds; } }
        public bool IsReloading { get { return reloading; } }
        public bool IsReady { get { return initialized; } }
        public float ReloadDuration { get { return initialized ? definition.ReloadSeconds : 0f; } }

        public void Initialize(Camera camera, WeaponId weaponId, bool hasPremiumUnlock = false)
        {
            aimCamera = camera;
            ownerHealth = GetComponent<PlayerHealth>();

            ammo.AmmoChanged += HandleAmmoChanged;
            initialized = EquipWeapon(weaponId, hasPremiumUnlock);
            if (!initialized)
                Debug.LogError("AR STRIKE: weapon initialization failed. Check the weapon catalog and unlock state.", this);
        }

        public bool EquipWeapon(WeaponId weaponId, bool hasPremiumUnlock)
        {
            if (reloading || !loadout.TryEquipWeapon(weaponId, hasPremiumUnlock))
                return false;

            WeaponDefinition selected;
            if (!WeaponCatalog.TryGet(weaponId, out selected))
                return false;

            if (!ammo.Initialize(selected))
                return false;

            definition = selected;
            initialized = true;
            fireHeld = false;
            semiAutomaticShotSpent = false;
            nextShotTime = 0f;
            return true;
        }

        /// <summary>Call true while the fire control is held and false when released.</summary>
        public void SetFireInput(bool pressed)
        {
            if (pressed && !fireHeld)
                semiAutomaticShotSpent = false;
            if (!pressed)
                semiAutomaticShotSpent = false;

            fireHeld = pressed;
        }

        public void SetMovementSpread(float multiplier)
        {
            movementSpreadMultiplier = Mathf.Clamp(multiplier, 0.65f, 3f);
        }

        public bool RequestReload()
        {
            if (!initialized || reloading || !ammo.HasReserveAmmo || ammo.CurrentMagazineRounds >= ammo.MagazineCapacity)
                return false;

            reloadCoroutine = StartCoroutine(ReloadRoutine());
            return true;
        }

        private void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetMouseButton(0))
                SetFireInput(true);
            else if (Input.GetMouseButtonUp(0))
                SetFireInput(false);

            if (Input.GetKeyDown(KeyCode.R))
                RequestReload();
#endif
            if (!initialized || !fireHeld || reloading || aimCamera == null || Time.time < nextShotTime)
                return;

            if (definition.FireMode == WeaponFireMode.SemiAutomatic && semiAutomaticShotSpent)
                return;

            if (!ammo.TryConsumeRound())
                return;

            if (definition.FireMode == WeaponFireMode.SemiAutomatic)
                semiAutomaticShotSpent = true;

            nextShotTime = Time.time + 1f / Mathf.Max(0.1f, definition.RoundsPerSecond);
            FireHitscan();
            ShotFired?.Invoke();
        }

        private void FireHitscan()
        {
            float spread = definition.SpreadDegrees * movementSpreadMultiplier;
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
            Vector3 direction = aimCamera.transform.forward
                + aimCamera.transform.right * randomOffset.x
                + aimCamera.transform.up * randomOffset.y;

            RaycastHit hit;
            if (!Physics.Raycast(
                    aimCamera.transform.position,
                    direction.normalized,
                    out hit,
                    definition.EffectiveRange,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return;

            PlayerHealth targetHealth = hit.collider.GetComponentInParent<PlayerHealth>();
            if (targetHealth == null || targetHealth == ownerHealth)
                return;

            ArmorVest targetVest = targetHealth.GetComponent<ArmorVest>();
            targetHealth.ApplyHit(definition.Damage, targetVest);
        }

        private IEnumerator ReloadRoutine()
        {
            reloading = true;
            ReloadStarted?.Invoke();
            yield return new WaitForSeconds(definition.ReloadSeconds);

            if (isActiveAndEnabled)
            {
                ammo.TryReload();
                ReloadCompleted?.Invoke();
            }

            reloading = false;
            reloadCoroutine = null;
        }

        private void HandleAmmoChanged(int magazine, int reserve)
        {
            AmmoChanged?.Invoke(magazine, reserve);
        }

        private void OnDisable()
        {
            if (reloadCoroutine != null)
                StopCoroutine(reloadCoroutine);

            reloadCoroutine = null;
            reloading = false;
            fireHeld = false;
        }

        private void OnDestroy()
        {
            ammo.AmmoChanged -= HandleAmmoChanged;
        }
    }
}
