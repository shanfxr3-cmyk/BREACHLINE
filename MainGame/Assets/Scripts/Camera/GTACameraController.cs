using UnityEngine;
using Cinemachine;

namespace GTA.Mobile
{
    /// <summary>
    /// Manages CinemachineFreeLook exploration camera, Over-the-Shoulder Aim virtual camera,
    /// sprint FOV boost, and dynamic CinemachineImpulse camera shake.
    /// </summary>
    public class GTACameraController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private GTAInputManager inputManager;
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform aimFollowPivot;
        [SerializeField] private CinemachineFreeLook freeLookCam;
        [SerializeField] private CinemachineVirtualCamera aimVCam;
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Header("Orbit & Aim Tuning")]
        [SerializeField] private float yawSensitivity = 1.6f;
        [SerializeField] private float pitchSensitivity = 1.15f;
        [SerializeField] private float minPitch = -32f;
        [SerializeField] private float maxPitch = 58f;

        [Header("FOV & Dynamic Shake")]
        [SerializeField] private float normalFov = 55f;
        [SerializeField] private float sprintFov = 66f;
        [SerializeField] private float aimFov = 38f;
        [SerializeField] private float fovLerpSpeed = 8f;
        [SerializeField] private float sprintShakeAmplitude = 0.25f;

        private float _yaw;
        private float _pitch = 12f;
        private float _currentFreeLookFov;
        private float _recoilPitchOffset;

        public float CurrentYaw => _yaw;
        public float CurrentPitch => _pitch;

        private void Awake()
        {
            _currentFreeLookFov = normalFov;
            if (impulseSource == null)
                impulseSource = GetComponent<CinemachineImpulseSource>();
        }

        private void Start()
        {
            if (inputManager == null)
                inputManager = GTAInputManager.Instance;

            if (playerTarget != null)
                _yaw = playerTarget.eulerAngles.y;

            if (freeLookCam != null)
            {
                if (freeLookCam.Follow == null && playerTarget != null) freeLookCam.Follow = playerTarget;
                if (freeLookCam.LookAt == null && aimFollowPivot != null) freeLookCam.LookAt = aimFollowPivot;
                freeLookCam.m_XAxis.m_InputAxisName = string.Empty;
                freeLookCam.m_YAxis.m_InputAxisName = string.Empty;
                freeLookCam.m_XAxis.Value = _yaw;
                freeLookCam.m_YAxis.Value = 0.5f;
                freeLookCam.m_Lens.FieldOfView = normalFov;
                freeLookCam.Priority = 10;
            }

            if (aimVCam == null && aimFollowPivot != null)
            {
                var aimGo = new GameObject("CM_AimOverShoulder");
                aimGo.transform.SetParent(transform, false);
                aimVCam = aimGo.AddComponent<CinemachineVirtualCamera>();
                aimVCam.Follow = aimFollowPivot;
                aimVCam.LookAt = null;
                var follow = aimVCam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
                follow.Damping = new Vector3(0.08f, 0.12f, 0.08f);
                follow.ShoulderOffset = new Vector3(0.56f, 0.12f, 0f);
                follow.VerticalArmLength = 0.18f;
                follow.CameraSide = 1f;
                follow.CameraDistance = 1.65f;
                follow.CameraCollisionFilter = LayerMask.GetMask("Default", "Environment");
            }

            if (aimVCam != null)
            {
                aimVCam.m_Lens.FieldOfView = aimFov;
                aimVCam.Priority = 5;
            }
        }

        private void LateUpdate()
        {
            if (inputManager == null || playerTarget == null) return;

            Vector2 look = inputManager.LookDelta;
            bool aiming = inputManager.IsAiming || inputManager.IsFiring;
            float sensScale = aiming ? 0.68f : 1.0f;

            _yaw += look.x * yawSensitivity * sensScale;
            _pitch = Mathf.Clamp(_pitch - look.y * pitchSensitivity * sensScale, minPitch, maxPitch);

            _recoilPitchOffset = Mathf.Lerp(_recoilPitchOffset, 0f, 12f * Time.deltaTime);
            float effectivePitch = Mathf.Clamp(_pitch - _recoilPitchOffset, minPitch, maxPitch);

            if (aimFollowPivot != null)
            {
                aimFollowPivot.position = playerTarget.position + Vector3.up * 1.48f;
                aimFollowPivot.rotation = Quaternion.Euler(effectivePitch, _yaw, 0f);
            }

            if (freeLookCam != null)
            {
                freeLookCam.m_XAxis.Value = _yaw;
                freeLookCam.m_YAxis.Value = Mathf.InverseLerp(maxPitch, minPitch, effectivePitch);

                float targetFov = inputManager.IsSprinting ? sprintFov : normalFov;
                _currentFreeLookFov = Mathf.Lerp(_currentFreeLookFov, targetFov, fovLerpSpeed * Time.deltaTime);
                freeLookCam.m_Lens.FieldOfView = _currentFreeLookFov;

                var rigNoise = freeLookCam.GetRig(1)?.GetCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
                if (rigNoise != null)
                {
                    float targetAmp = inputManager.IsSprinting ? sprintShakeAmplitude : 0.03f;
                    rigNoise.m_AmplitudeGain = Mathf.Lerp(rigNoise.m_AmplitudeGain, targetAmp, 8f * Time.deltaTime);
                }
            }

            if (aimVCam != null)
            {
                aimVCam.Priority = aiming ? 25 : 5;
                aimVCam.m_Lens.FieldOfView = Mathf.Lerp(aimVCam.m_Lens.FieldOfView, aimFov, fovLerpSpeed * Time.deltaTime);
            }
        }

        public void AddRecoilKick(float pitchDegrees, float yawDegrees)
        {
            _recoilPitchOffset = Mathf.Clamp(_recoilPitchOffset + pitchDegrees, 0f, 10f);
            _yaw += yawDegrees;
        }

        public void TriggerShake(float intensity, Vector3 direction)
        {
            if (impulseSource != null)
            {
                Vector3 vel = direction.sqrMagnitude > 0.001f ? direction.normalized * intensity : Vector3.back * intensity;
                impulseSource.GenerateImpulse(vel);
            }
        }
    }
}
