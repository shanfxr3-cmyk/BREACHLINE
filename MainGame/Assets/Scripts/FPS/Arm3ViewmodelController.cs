using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Drives the dedicated Arm3 FPS hands + modular ACR Rifle viewmodel:
    /// - Blends native Arm3 FBX animations (Idle, Walk, Run, Draw, Shoot, OneShot, Reload_Fast, rifle_inspect)
    /// - Dynamically aligns the Scope optic lens (SightPoint) to camera center during ADS
    /// - Toggles ACR_Suppressor and visible Pmag brass bullets synced with WeaponController
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class Arm3ViewmodelController : MonoBehaviour
    {
        [Header("Core Rig References")]
        public Animator animator;
        public Transform visualRoot;
        public Transform sightPoint;
        public Transform muzzlePoint;
        public Transform laserPoint;
        public Transform ejectPoint;

        [Header("Modular Attachments & VFX")]
        public GameObject suppressorObject;
        public GameObject[] magBullets;
        public Renderer muzzleFlashRenderer;
        public Light muzzleLight;

        [Header("Framing & Animation Tuning")]
        public Vector3 hipLocalPos = new Vector3(0.02f, -0.02f, 0.04f);
        public Quaternion hipLocalRot = Quaternion.identity;
        public Vector3 bakedSightOffsetFromVisual = Vector3.zero;
        public float adsEyeDistance = 0.30f;
        public float reloadClipDuration = 1.8f;

        private float _smoothedSpeed;
        private Vector3 _smoothedVisualPos;
        private bool _initialized;

        private static readonly int HashMoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int HashIsADS = Animator.StringToHash("IsADS");
        private static readonly int HashIsFiringAuto = Animator.StringToHash("IsFiringAuto");
        private static readonly int HashReloadSpeed = Animator.StringToHash("ReloadSpeed");
        private static readonly int HashTriggerDraw = Animator.StringToHash("TriggerDraw");
        private static readonly int HashTriggerFire = Animator.StringToHash("TriggerFire");
        private static readonly int HashTriggerReload = Animator.StringToHash("TriggerReload");
        private static readonly int HashTriggerInspect = Animator.StringToHash("TriggerInspect");

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (visualRoot != null)
            {
                _smoothedVisualPos = hipLocalPos;
                visualRoot.localPosition = hipLocalPos;
                visualRoot.localRotation = hipLocalRot;
            }
            _initialized = true;
        }

        private void OnEnable()
        {
            if (!_initialized) Awake();
            if (visualRoot != null)
            {
                _smoothedVisualPos = hipLocalPos;
                visualRoot.localPosition = hipLocalPos;
                visualRoot.localRotation = hipLocalRot;
            }
            _smoothedSpeed = 0f;
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }
        }

        public void SetLocomotionAndADS(
            float normalizedMoveSpeed,
            bool isSprinting,
            bool isAiming,
            float adsBlend,
            float wallLowerBlend,
            Vector2 lookSway,
            Vector3 recoilPos,
            Vector3 recoilRot)
        {
            if (animator != null)
            {
                float targetSpeed = 0f;
                if (normalizedMoveSpeed > 0.06f)
                    targetSpeed = (isSprinting && !isAiming) ? 1.0f : 0.5f;

                // Calm walk animation cadence while ADS so Scope optic reticle stays sharp
                targetSpeed *= Mathf.Lerp(1f, 0.22f, adsBlend);
                _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, targetSpeed, 10f * Time.deltaTime);

                animator.SetFloat(HashMoveSpeed, _smoothedSpeed);
                animator.SetBool(HashIsADS, adsBlend > 0.25f);
            }

            if (visualRoot == null) return;

            // Use Idle-calibrated SightPoint offset relative to VisualRoot so Draw/Shoot never yank ADS off-axis
            Vector3 sightOffset = bakedSightOffsetFromVisual.sqrMagnitude > 1e-6f
                ? bakedSightOffsetFromVisual
                : (sightPoint != null ? transform.InverseTransformPoint(sightPoint.position) - visualRoot.localPosition : Vector3.zero);
            Vector3 adsPos = new Vector3(0f, 0f, adsEyeDistance) - sightOffset;

            Vector3 targetPos = Vector3.Lerp(hipLocalPos, adsPos, adsBlend);
            targetPos += new Vector3(-lookSway.x * 0.45f, -lookSway.y * 0.45f, 0f) * Mathf.Lerp(1f, 0.25f, adsBlend);
            targetPos += recoilPos * 0.65f;
            targetPos += new Vector3(-0.03f, -0.10f, -0.08f) * wallLowerBlend;

            _smoothedVisualPos = Vector3.Lerp(_smoothedVisualPos, targetPos, 18f * Time.deltaTime);
            visualRoot.localPosition = _smoothedVisualPos;

            Quaternion swayRot = Quaternion.Euler(
                -lookSway.y * 75f * Mathf.Lerp(1f, 0.25f, adsBlend),
                lookSway.x * 85f * Mathf.Lerp(1f, 0.25f, adsBlend),
                -lookSway.x * 65f * Mathf.Lerp(1f, 0.2f, adsBlend));
            Quaternion wallRot = Quaternion.Euler(28f * wallLowerBlend, -22f * wallLowerBlend, 10f * wallLowerBlend);
            Quaternion recRot = Quaternion.Euler(recoilRot * 0.55f);

            visualRoot.localRotation = hipLocalRot * swayRot * recRot * wallRot;
        }

        public void NotifyDraw()
        {
            if (animator == null) return;
            animator.SetBool(HashIsFiringAuto, false);
            animator.ResetTrigger(HashTriggerReload);
            animator.ResetTrigger(HashTriggerInspect);
            animator.SetTrigger(HashTriggerDraw);
        }

        public void NotifyShot(bool isAuto)
        {
            if (animator == null) return;
            animator.ResetTrigger(HashTriggerInspect);
            if (isAuto)
                animator.SetBool(HashIsFiringAuto, true);
            else
                animator.SetTrigger(HashTriggerFire);
        }

        public void SetAutoFiring(bool firing)
        {
            if (animator == null) return;
            animator.SetBool(HashIsFiringAuto, firing);
        }

        public void NotifyReload(float duration)
        {
            if (animator == null) return;
            animator.SetBool(HashIsFiringAuto, false);
            animator.ResetTrigger(HashTriggerInspect);
            animator.ResetTrigger(HashTriggerFire);
            float mult = Mathf.Clamp(reloadClipDuration / Mathf.Max(0.45f, duration), 0.55f, 2.5f);
            animator.SetFloat(HashReloadSpeed, mult);
            animator.SetTrigger(HashTriggerReload);
        }

        public void NotifyInspect()
        {
            if (animator == null) return;
            animator.SetBool(HashIsFiringAuto, false);
            animator.SetTrigger(HashTriggerInspect);
        }

        public void UpdateBulletsAndSuppressor(int magAmmo, int reserveAmmo, bool isReloading, bool suppressed)
        {
            if (suppressorObject != null && suppressorObject.activeSelf != suppressed)
                suppressorObject.SetActive(suppressed);

            if (magBullets == null || magBullets.Length == 0) return;
            int showCount = isReloading ? (reserveAmmo > 0 ? magBullets.Length : 0) : Mathf.Clamp(magAmmo, 0, magBullets.Length);
            for (int i = 0; i < magBullets.Length; i++)
            {
                if (magBullets[i] != null && magBullets[i].activeSelf != (i < showCount))
                    magBullets[i].SetActive(i < showCount);
            }
        }
    }
}
