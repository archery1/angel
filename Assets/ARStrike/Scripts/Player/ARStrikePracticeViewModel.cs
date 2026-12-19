using ARStrike.Player;
using ARStrike.Weapons;
using UnityEngine;

namespace ARStrike.Gameplay
{
    /// <summary>
    /// Lightweight first-person arms and rifle for offline practice.
    /// Uses built-in meshes and transform animation so no external model assets are required.
    /// </summary>
    public sealed class ARStrikePracticeViewModel : MonoBehaviour
    {
        private FirstPersonPlayerController player;
        private WeaponController weapon;
        private Transform rig;
        private Transform rifle;
        private Transform magazine;
        private Vector3 rigBasePosition;
        private Quaternion rigBaseRotation;
        private Vector3 magazineBasePosition;
        private Quaternion magazineBaseRotation;
        private float recoil;
        private float nextShotAt;
        private float reloadStartedAt = -1f;
        private float reloadDuration = 2.8f;

        public void Configure(
            Camera camera,
            FirstPersonPlayerController playerController,
            WeaponController weaponController)
        {
            player = playerController;
            weapon = weaponController;
            Build(camera);

            if (weapon != null)
            {
                weapon.ShotFired += HandleShotFired;
                weapon.ReloadStarted += HandleReloadStarted;
                weapon.ReloadCompleted += HandleReloadCompleted;
            }
        }

        private void Build(Camera camera)
        {
            if (camera == null)
                return;

            rig = new GameObject("ARSTRIKE_Practice_FirstPerson_Rig").transform;
            rig.SetParent(camera.transform, false);
            rig.localPosition = new Vector3(0.25f, -0.25f, 0.53f);
            rig.localRotation = Quaternion.Euler(0.5f, -1.5f, 0f);

            Color sleeve = new Color(0.095f, 0.12f, 0.15f);
            Color fabric = new Color(0.15f, 0.18f, 0.20f);
            Color glove = new Color(0.20f, 0.23f, 0.25f);
            Color dark = new Color(0.045f, 0.055f, 0.068f);
            Color metal = new Color(0.24f, 0.29f, 0.32f);
            Color accent = new Color(0.10f, 0.48f, 0.54f);

            // Sleeves and gloves remain separate so they can react to movement and reload.
            CreatePart("Right_Sleeve", rig, new Vector3(0.20f, -0.23f, 0.055f),
                new Vector3(0.17f, 0.19f, 0.36f), sleeve, Quaternion.Euler(8f, -5f, -8f));
            CreatePart("Left_Sleeve", rig, new Vector3(-0.15f, -0.26f, 0.16f),
                new Vector3(0.16f, 0.18f, 0.34f), sleeve, Quaternion.Euler(8f, 4f, 8f));
            CreatePart("Right_Cuff", rig, new Vector3(0.20f, -0.21f, 0.22f),
                new Vector3(0.18f, 0.11f, 0.07f), metal);
            CreatePart("Left_Cuff", rig, new Vector3(-0.15f, -0.24f, 0.31f),
                new Vector3(0.17f, 0.11f, 0.07f), metal);
            CreatePart("Right_Glove", rig, new Vector3(0.14f, -0.13f, 0.32f),
                new Vector3(0.14f, 0.12f, 0.17f), glove);
            CreatePart("Left_Glove", rig, new Vector3(-0.07f, -0.13f, 0.39f),
                new Vector3(0.14f, 0.11f, 0.16f), glove);
            for (int i = 0; i < 3; i++)
            {
                float x = 0.095f + i * 0.035f;
                CreatePart("Right_Glove_Knuckle_" + i, rig,
                    new Vector3(x, -0.075f, 0.385f), new Vector3(0.025f, 0.025f, 0.035f), metal);
            }

            rifle = new GameObject("Practice_Rifle_Free_Rifle_A").transform;
            rifle.SetParent(rig, false);
            rifle.localPosition = new Vector3(0.07f, -0.045f, 0.39f);
            rifle.localRotation = Quaternion.identity;

            CreatePart("Rifle_Receiver", rifle, Vector3.zero,
                new Vector3(0.16f, 0.13f, 0.36f), dark);
            CreatePart("Rifle_Upper_Receiver", rifle, new Vector3(0f, 0.055f, 0.055f),
                new Vector3(0.145f, 0.035f, 0.28f), metal);
            CreatePart("Rifle_Barrel", rifle, new Vector3(0f, 0.018f, 0.39f),
                new Vector3(0.065f, 0.065f, 0.43f), metal);
            CreatePart("Rifle_Muzzle", rifle, new Vector3(0f, 0.018f, 0.63f),
                new Vector3(0.095f, 0.085f, 0.075f), accent);
            CreatePart("Rifle_Stock", rifle, new Vector3(0f, -0.005f, -0.28f),
                new Vector3(0.14f, 0.12f, 0.23f), dark);
            CreatePart("Rifle_Stock_Pad", rifle, new Vector3(0f, -0.005f, -0.405f),
                new Vector3(0.15f, 0.13f, 0.035f), glove);
            CreatePart("Rifle_Grip", rifle, new Vector3(0f, -0.14f, -0.035f),
                new Vector3(0.085f, 0.20f, 0.10f), dark, Quaternion.Euler(-12f, 0f, 0f));
            CreatePart("Rifle_Trigger_Guard", rifle, new Vector3(0f, -0.095f, 0.055f),
                new Vector3(0.10f, 0.028f, 0.12f), metal);
            CreatePart("Rifle_Charging_Handle", rifle, new Vector3(-0.095f, 0.055f, -0.035f),
                new Vector3(0.055f, 0.035f, 0.065f), metal);
            CreatePart("Rifle_Ejection_Port", rifle, new Vector3(0.085f, 0.035f, 0.075f),
                new Vector3(0.012f, 0.045f, 0.12f), metal);
            CreatePart("Rifle_Top_Rail", rifle, new Vector3(0f, 0.105f, 0.06f),
                new Vector3(0.07f, 0.028f, 0.46f), metal);
            CreatePart("Rifle_Optic_Base", rifle, new Vector3(0f, 0.16f, 0.025f),
                new Vector3(0.11f, 0.035f, 0.18f), dark);
            CreatePart("Rifle_Reflex_Optic", rifle, new Vector3(0f, 0.215f, 0.035f),
                new Vector3(0.105f, 0.075f, 0.12f), dark);
            CreatePart("Rifle_Optic_Glass", rifle, new Vector3(0f, 0.22f, 0.102f),
                new Vector3(0.075f, 0.045f, 0.012f), accent);
            CreatePart("Rifle_Front_Sight", rifle, new Vector3(0f, 0.125f, 0.49f),
                new Vector3(0.045f, 0.055f, 0.035f), metal);

            for (int i = 0; i < 5; i++)
            {
                CreatePart("Handguard_Slot_" + i, rifle,
                    new Vector3(-0.085f, 0.005f, 0.16f + i * 0.052f),
                    new Vector3(0.018f, 0.035f, 0.027f), metal);
            }

            magazine = CreatePart("Rifle_Magazine", rifle, new Vector3(0f, -0.18f, 0.075f),
                new Vector3(0.10f, 0.26f, 0.13f), dark).transform;
            magazineBasePosition = magazine.localPosition;
            magazineBaseRotation = magazine.localRotation;
            CreatePart("Rifle_Magazine_Floorplate", magazine, new Vector3(0f, -0.51f, 0f),
                new Vector3(0.11f, 0.035f, 0.14f), metal);
            CreatePart("Rifle_Magazine_Rib_01", magazine, new Vector3(0f, -0.08f, 0.068f),
                new Vector3(0.085f, 0.018f, 0.012f), metal);
            CreatePart("Rifle_Magazine_Rib_02", magazine, new Vector3(0f, -0.19f, 0.068f),
                new Vector3(0.085f, 0.018f, 0.012f), metal);

            rifleBasePosition = rifle.localPosition;
            rifleBaseRotation = rifle.localRotation;
            rigBasePosition = rig.localPosition;
            rigBaseRotation = rig.localRotation;
        }

        private Vector3 rifleBasePosition;
        private Quaternion rifleBaseRotation;

        private void Update()
        {
            if (rig == null || player == null)
                return;

            float delta = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            float movement = Mathf.Clamp01(player.MoveInput.magnitude);
            bool sprinting = player.IsSprinting && movement > 0.02f;
            float time = Time.unscaledTime;
            float gait = sprinting ? 14f : 10f;
            float bob = Mathf.Sin(time * gait) * 0.009f * movement * (sprinting ? 1.5f : 1f);
            float sway = Mathf.Sin(time * 5.5f) * 0.006f * movement;
            float aim = player.IsAiming ? 1f : 0f;

            float reloadEnvelope = 0f;
            float magazineDrop = 0f;
            if (reloadStartedAt >= 0f)
            {
                float progress = (time - reloadStartedAt) / Mathf.Max(0.1f, reloadDuration);
                if (progress >= 1f)
                {
                    reloadStartedAt = -1f;
                    magazine.localPosition = magazineBasePosition;
                    magazine.localRotation = magazineBaseRotation;
                }
                else
                {
                    progress = Mathf.Clamp01(progress);
                    reloadEnvelope = Mathf.Sin(progress * Mathf.PI);
                    float remove = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.32f, progress));
                    float insert = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.78f, progress));
                    magazineDrop = remove * insert;
                }
            }

            if (reloadStartedAt >= 0f)
            {
                magazine.localPosition = magazineBasePosition + Vector3.down * (0.18f * magazineDrop);
                magazine.localRotation = magazineBaseRotation * Quaternion.Euler(14f * magazineDrop, 0f, 0f);
            }

            Vector3 aimPosition = Vector3.Lerp(Vector3.zero, new Vector3(-0.19f, 0.105f, -0.075f), aim);
            Vector3 targetRigPosition = rigBasePosition + aimPosition
                + new Vector3(sway, -Mathf.Abs(bob) - reloadEnvelope * 0.07f, -recoil * 0.035f);
            Quaternion targetRigRotation = rigBaseRotation
                * Quaternion.Euler(recoil * 65f + Mathf.Abs(bob) * 110f + reloadEnvelope * 15f,
                    -sway * 95f, -sway * 140f - reloadEnvelope * 12f);

            float blend = 1f - Mathf.Exp(-17f * delta);
            rig.localPosition = Vector3.Lerp(rig.localPosition, targetRigPosition, blend);
            rig.localRotation = Quaternion.Slerp(rig.localRotation, targetRigRotation, blend);

            rifle.localPosition = rifleBasePosition
                + new Vector3(0f, -Mathf.Abs(bob) * 0.35f, -recoil * 0.025f);
            rifle.localRotation = Quaternion.Slerp(
                rifle.localRotation,
                rifleBaseRotation * Quaternion.Euler(recoil * 45f, -sway * 35f, -sway * 45f),
                blend);

            recoil = Mathf.MoveTowards(recoil, 0f, delta * 1.1f);
        }

        private void HandleShotFired()
        {
            recoil = Mathf.Min(1f, recoil + 0.78f);
            nextShotAt = Time.unscaledTime;
        }

        private void HandleReloadStarted()
        {
            if (weapon == null || reloadStartedAt >= 0f)
                return;

            reloadDuration = Mathf.Max(0.1f, weapon.ReloadDuration);
            reloadStartedAt = Time.unscaledTime;
        }

        private void HandleReloadCompleted()
        {
            reloadStartedAt = -1f;
            if (magazine != null)
            {
                magazine.localPosition = magazineBasePosition;
                magazine.localRotation = magazineBaseRotation;
            }
        }

        private static GameObject CreatePart(
            string partName,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Color color,
            Quaternion? localRotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localRotation = localRotation ?? Quaternion.identity;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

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

        private void OnDestroy()
        {
            if (weapon == null)
                return;
            weapon.ShotFired -= HandleShotFired;
            weapon.ReloadStarted -= HandleReloadStarted;
            weapon.ReloadCompleted -= HandleReloadCompleted;
        }
    }
}