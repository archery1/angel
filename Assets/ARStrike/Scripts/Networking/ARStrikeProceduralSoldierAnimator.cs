using UnityEngine;
using ARStrike.Core;

namespace ARStrike.Networking
{
    /// <summary>
    /// Lightweight procedural animation for the generated low-poly operator.
    /// It uses transform pivots rather than an imported humanoid rig, keeping the
    /// Android build asset-free while still reacting to replicated root movement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ARStrikeProceduralSoldierAnimator : MonoBehaviour
    {
        private Transform visualRoot;
        private Transform upperBody;
        private Transform head;
        private Transform leftHip;
        private Transform rightHip;
        private Transform leftKnee;
        private Transform rightKnee;
        private Transform leftFoot;
        private Transform rightFoot;
        private Transform leftShoulder;
        private Transform rightShoulder;
        private Transform weaponRoot;

        private Vector3 upperBodyBasePosition;
        private Vector3 weaponBasePosition;
        private Quaternion upperBodyBaseRotation;
        private Quaternion headBaseRotation;
        private Quaternion leftHipBaseRotation;
        private Quaternion rightHipBaseRotation;
        private Quaternion leftKneeBaseRotation;
        private Quaternion rightKneeBaseRotation;
        private Quaternion leftFootBaseRotation;
        private Quaternion rightFootBaseRotation;
        private Quaternion leftShoulderBaseRotation;
        private Quaternion rightShoulderBaseRotation;
        private Quaternion weaponBaseRotation;

        private Vector3 previousPosition;
        private float smoothedSpeed;
        private float gaitPhase;
        private float weaponKick;
        private float reloadBlend;
        private bool aiming;
        private bool reloading;

        public void SetAimPose(bool value)
        {
            aiming = value;
        }

        public void SetReloading(bool value)
        {
            reloading = value;
        }

        public void TriggerFire()
        {
            weaponKick = Mathf.Min(1f, weaponKick + 0.72f);
        }

        private void Awake()
        {
            visualRoot = transform.Find("Character_Visuals");
            if (visualRoot == null)
                return;

            upperBody = visualRoot.Find("UpperBody_Pivot");
            head = upperBody != null ? upperBody.Find("Head_Pivot") : null;
            leftHip = visualRoot.Find("Hip_Left_Pivot");
            rightHip = visualRoot.Find("Hip_Right_Pivot");
            leftKnee = leftHip != null ? leftHip.Find("Knee_Left_Pivot") : null;
            rightKnee = rightHip != null ? rightHip.Find("Knee_Right_Pivot") : null;
            leftFoot = leftKnee != null ? leftKnee.Find("Foot_Left_Pivot") : null;
            rightFoot = rightKnee != null ? rightKnee.Find("Foot_Right_Pivot") : null;
            leftShoulder = upperBody != null ? upperBody.Find("Shoulder_Left_Pivot") : null;
            rightShoulder = upperBody != null ? upperBody.Find("Shoulder_Right_Pivot") : null;
            weaponRoot = upperBody != null ? upperBody.Find("ThirdPerson_Weapons") : null;

            if (upperBody != null)
            {
                upperBodyBasePosition = upperBody.localPosition;
                upperBodyBaseRotation = upperBody.localRotation;
            }
            if (head != null) headBaseRotation = head.localRotation;
            if (leftHip != null) leftHipBaseRotation = leftHip.localRotation;
            if (rightHip != null) rightHipBaseRotation = rightHip.localRotation;
            if (leftKnee != null) leftKneeBaseRotation = leftKnee.localRotation;
            if (rightKnee != null) rightKneeBaseRotation = rightKnee.localRotation;
            if (leftFoot != null) leftFootBaseRotation = leftFoot.localRotation;
            if (rightFoot != null) rightFootBaseRotation = rightFoot.localRotation;
            if (leftShoulder != null) leftShoulderBaseRotation = leftShoulder.localRotation;
            if (rightShoulder != null) rightShoulderBaseRotation = rightShoulder.localRotation;
            if (weaponRoot != null)
            {
                weaponBasePosition = weaponRoot.localPosition;
                weaponBaseRotation = weaponRoot.localRotation;
            }

            previousPosition = transform.position;
        }

        private void LateUpdate()
        {
            if (visualRoot == null)
                return;

            float deltaTime = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 displacement = transform.position - previousPosition;
            previousPosition = transform.position;
            displacement.y = 0f;

            float measuredSpeed = displacement.magnitude / deltaTime;
            float smoothing = 1f - Mathf.Exp(-10f * deltaTime);
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, measuredSpeed, smoothing);

            bool moving = smoothedSpeed > 0.16f;
            bool sprinting = smoothedSpeed > (GameRules.WalkSpeed + GameRules.SprintSpeed) * 0.5f;
            bool crouched = visualRoot.localScale.y < 0.80f;
            float movementWeight = Mathf.Clamp01(smoothedSpeed / GameRules.WalkSpeed);

            if (moving)
                gaitPhase += deltaTime * (sprinting ? 11.5f : 8.2f) * Mathf.Lerp(0.35f, 1f, movementWeight);

            float stride = moving ? Mathf.Sin(gaitPhase) : 0f;
            float oppositeStride = -stride;
            float legSwing = sprinting ? 37f : 25f;
            float kneeBend = sprinting ? 48f : 30f;

            if (leftHip != null)
                leftHip.localRotation = leftHipBaseRotation * Quaternion.Euler(stride * legSwing, 0f, 0f);
            if (rightHip != null)
                rightHip.localRotation = rightHipBaseRotation * Quaternion.Euler(oppositeStride * legSwing, 0f, 0f);

            if (leftKnee != null)
                leftKnee.localRotation = leftKneeBaseRotation
                    * Quaternion.Euler(Mathf.Max(0f, -stride) * kneeBend, 0f, 0f);
            if (rightKnee != null)
                rightKnee.localRotation = rightKneeBaseRotation
                    * Quaternion.Euler(Mathf.Max(0f, stride) * kneeBend, 0f, 0f);

            float footLift = moving ? Mathf.Max(0f, Mathf.Cos(gaitPhase)) * (sprinting ? 13f : 8f) : 0f;
            if (leftFoot != null)
                leftFoot.localRotation = leftFootBaseRotation * Quaternion.Euler(footLift, 0f, 0f);
            if (rightFoot != null)
                rightFoot.localRotation = rightFootBaseRotation * Quaternion.Euler(
                    Mathf.Max(0f, -Mathf.Cos(gaitPhase)) * (sprinting ? 13f : 8f), 0f, 0f);

            float bob = moving ? Mathf.Abs(Mathf.Cos(gaitPhase * 2f)) * 0.022f * movementWeight : 0f;
            float lean = crouched ? 7f : sprinting ? -7f : -2f;
            if (upperBody != null)
            {
                upperBody.localPosition = upperBodyBasePosition + Vector3.up * bob;
                upperBody.localRotation = upperBodyBaseRotation
                    * Quaternion.Euler(lean * movementWeight, 0f, -stride * (sprinting ? 4f : 1.8f));
            }

            if (head != null)
                head.localRotation = headBaseRotation * Quaternion.Euler(-lean * 0.32f, 0f, stride * 1.2f);

            float armSwing = aiming ? 2f : sprinting ? 18f : 6f;
            if (leftShoulder != null)
                leftShoulder.localRotation = leftShoulderBaseRotation
                    * Quaternion.Euler(aiming ? -22f : stride * armSwing, 0f, aiming ? -8f : 0f);
            if (rightShoulder != null)
                rightShoulder.localRotation = rightShoulderBaseRotation
                    * Quaternion.Euler(aiming ? -18f : -stride * (armSwing * 0.72f), 0f, aiming ? 8f : 0f);

            reloadBlend = Mathf.MoveTowards(reloadBlend, reloading ? 1f : 0f, deltaTime * 3.8f);
            weaponKick = Mathf.MoveTowards(weaponKick, 0f, deltaTime * 5.5f);
            if (weaponRoot != null)
            {
                Vector3 sway = moving
                    ? new Vector3(0f, -bob * 0.30f, -Mathf.Abs(stride) * 0.008f)
                    : Vector3.zero;
                weaponRoot.localPosition = weaponBasePosition + sway
                    + new Vector3(0f, -reloadBlend * 0.045f, -weaponKick * 0.045f);
                weaponRoot.localRotation = weaponBaseRotation
                    * Quaternion.Euler(reloadBlend * 17f + weaponKick * 7f, 0f,
                        reloadBlend * -12f - stride * (moving ? 1.5f : 0f));
            }
        }
    }
}