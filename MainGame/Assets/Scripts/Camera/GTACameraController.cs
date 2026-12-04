using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Cinemachine;

namespace GTA.Mobile
{
    /// <summary>
    /// Console-grade GTA V third-person camera rig built on two clean Cinemachine3rdPersonFollow
    /// virtual cameras (Explore + Over-the-Shoulder Aim) with sprint FOV boost, smooth
    /// pivot collision avoidance, and weapon/landing CinemachineImpulse shake.
    /// Executes strictly before CinemachineBrain (-50 vs 0) to guarantee zero 1-frame jitter.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GTACameraController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private GTAInputManager inputManager;
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform aimFollowPivot;
        [SerializeField] private CinemachineFreeLook freeLookCam;
        [SerializeField] private CinemachineVirtualCamera exploreVCam;
        [SerializeField] private CinemachineVirtualCamera aimVCam;
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Header("Orbit & Aim Tuning")]
        [SerializeField] private float yawSensitivity = 1.15f;
        [SerializeField] private float pitchSensitivity = 0.85f;
        [SerializeField] private float pivotHeight = 1.56f;
        [SerializeField] private float minPitch = -18f;
        [SerializeField] private float maxPitch = 48f;
        [SerializeField] private float initialPitch = 12f;

        [Header("Explore Camera Framing")]
        [SerializeField] private Vector3 exploreShoulderOffset = new Vector3(0.42f, 0.14f, 0f);
        [SerializeField] private float exploreDistance = 3.55f;
        [SerializeField] private float sprintDistance = 4.10f;
        [SerializeField] private float normalFov = 58f;
        [SerializeField] private float sprintFov = 66f;

        [Header("Over-the-Shoulder Aim Framing")]
        [SerializeField] private Vector3 aimShoulderOffset = new Vector3(0.58f, 0.10f, 0f);
        [SerializeField] private float aimDistance = 1.65f;
        [SerializeField] private float aimFov = 40f;
        [SerializeField] private float fovLerpSpeed = 9f;

        private Cinemachine3rdPersonFollow _exploreFollow;
        private Cinemachine3rdPersonFollow _aimFollow;
        private Camera _mainCamera;
        private CinemachineBrain _brain;
        private float _yaw;
        private float _pitch;
        private float _currentExploreFov;
        private float _currentExploreDistance;
        private float _recoilPitchOffset;

        public float CurrentYaw => _yaw;
        public float CurrentPitch => _pitch;

        private void Awake()
        {
            _pitch = initialPitch;
            _currentExploreFov = normalFov;
            _currentExploreDistance = exploreDistance;

            if (impulseSource == null)
                impulseSource = GetComponentInChildren<CinemachineImpulseSource>();

            ConfigureMainCameraAndBrain();
            ResolvePlayerTarget();
            EnsureAimPivot();
            DisableLegacyFreeLook();
            EnsureVirtualCameras();
        }

        private void Start()
        {
            if (inputManager == null)
                inputManager = GTAInputManager.Instance;

            ResolvePlayerTarget();
            EnsureAimPivot();

            if (playerTarget != null)
                _yaw = playerTarget.eulerAngles.y;

            SyncPivotTransform(effectivePitch: _pitch);
            ConfigureVirtualCameraDefaults();
        }

        private void LateUpdate()
        {
            if (inputManager == null) inputManager = GTAInputManager.Instance;
            if (playerTarget == null) ResolvePlayerTarget();
            if (playerTarget == null) return;

            if (aimFollowPivot == null) EnsureAimPivot();

            Vector2 look = inputManager != null ? inputManager.LookDelta : Vector2.zero;
            bool aiming = inputManager != null && (inputManager.IsAiming || inputManager.IsFiring);
            bool sprinting = inputManager != null && inputManager.IsSprinting && !aiming;
            float sensScale = aiming ? 0.62f : 1.0f;

            // Clamp per-frame spike in case of touch-focus resume jumps
            look.x = Mathf.Clamp(look.x, -120f, 120f);
            look.y = Mathf.Clamp(look.y, -120f, 120f);

            _yaw = Mathf.Repeat(_yaw + look.x * yawSensitivity * sensScale, 360f);
            _pitch = Mathf.Clamp(_pitch - look.y * pitchSensitivity * sensScale, minPitch, maxPitch);

            _recoilPitchOffset = Mathf.Lerp(_recoilPitchOffset, 0f, 14f * Time.deltaTime);
            float effectivePitch = Mathf.Clamp(_pitch - _recoilPitchOffset, minPitch, maxPitch);

            SyncPivotTransform(effectivePitch);

            if (exploreVCam != null)
            {
                float targetFov = sprinting ? sprintFov : normalFov;
                _currentExploreFov = Mathf.Lerp(_currentExploreFov, targetFov, fovLerpSpeed * Time.deltaTime);
                exploreVCam.m_Lens.FieldOfView = _currentExploreFov;
                exploreVCam.Priority = aiming ? 5 : 15;

                if (_exploreFollow != null)
                {
                    float targetDist = sprinting ? sprintDistance : exploreDistance;
                    _currentExploreDistance = Mathf.Lerp(_currentExploreDistance, targetDist, 6f * Time.deltaTime);
                    _exploreFollow.CameraDistance = _currentExploreDistance;
                }
            }

            if (aimVCam != null)
            {
                aimVCam.Priority = aiming ? 25 : 5;
                aimVCam.m_Lens.FieldOfView = Mathf.Lerp(aimVCam.m_Lens.FieldOfView, aimFov, fovLerpSpeed * Time.deltaTime);
            }
        }

        private void ConfigureMainCameraAndBrain()
        {
            _mainCamera = GetComponentInChildren<Camera>(true);
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera != null)
            {
                _mainCamera.tag = "MainCamera";
                _mainCamera.nearClipPlane = 0.20f;
                _mainCamera.farClipPlane = 450f;

                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                _mainCamera.allowHDR = urp != null && urp.supportsHDR;
                _mainCamera.allowMSAA = urp != null && urp.msaaSampleCount > 1;

                _brain = _mainCamera.GetComponent<CinemachineBrain>();
                if (_brain != null)
                {
                    _brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;
                    _brain.m_BlendUpdateMethod = CinemachineBrain.BrainUpdateMethod.LateUpdate;
                    _brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, 0.20f);
                }
            }
        }

        private void ResolvePlayerTarget()
        {
            if (playerTarget != null) return;

            var controller = FindFirstObjectByType<GTACharacterController>();
            if (controller != null)
            {
                playerTarget = controller.transform;
                return;
            }

            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
                playerTarget = tagged.transform;
        }

        private void EnsureAimPivot()
        {
            if (aimFollowPivot == null)
            {
                var pivotGo = new GameObject("AimFollowPivot");
                pivotGo.transform.SetParent(transform, false);
                aimFollowPivot = pivotGo.transform;
            }
        }

        private void DisableLegacyFreeLook()
        {
            if (freeLookCam != null)
            {
                freeLookCam.Priority = 0;
                freeLookCam.enabled = false;
                freeLookCam.gameObject.SetActive(false);
            }
        }

        private void EnsureVirtualCameras()
        {
            int collisionMask = LayerMask.GetMask("Environment");
            if (collisionMask == 0)
                collisionMask = ~LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");

            if (exploreVCam == null)
            {
                var exploreGo = new GameObject("CM_Explore");
                exploreGo.transform.SetParent(transform, false);
                exploreVCam = exploreGo.AddComponent<CinemachineVirtualCamera>();
                _exploreFollow = exploreVCam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
            }
            else
            {
                _exploreFollow = exploreVCam.GetCinemachineComponent<Cinemachine3rdPersonFollow>();
                if (_exploreFollow == null)
                    _exploreFollow = exploreVCam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
            }

            ConfigureFollowRig(
                exploreVCam,
                _exploreFollow,
                exploreShoulderOffset,
                verticalArmLength: 0.12f,
                distance: exploreDistance,
                cameraRadius: 0.24f,
                damping: new Vector3(0.05f, 0.08f, 0.05f),
                collisionMask: collisionMask);

            if (aimVCam == null)
            {
                var aimGo = new GameObject("CM_AimOverShoulder");
                aimGo.transform.SetParent(transform, false);
                aimVCam = aimGo.AddComponent<CinemachineVirtualCamera>();
                _aimFollow = aimVCam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
            }
            else
            {
                _aimFollow = aimVCam.GetCinemachineComponent<Cinemachine3rdPersonFollow>();
                if (_aimFollow == null)
                    _aimFollow = aimVCam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
            }

            ConfigureFollowRig(
                aimVCam,
                _aimFollow,
                aimShoulderOffset,
                verticalArmLength: 0.08f,
                distance: aimDistance,
                cameraRadius: 0.20f,
                damping: new Vector3(0.03f, 0.05f, 0.03f),
                collisionMask: collisionMask);
        }

        private void ConfigureFollowRig(
            CinemachineVirtualCamera vcam,
            Cinemachine3rdPersonFollow follow,
            Vector3 shoulderOffset,
            float verticalArmLength,
            float distance,
            float cameraRadius,
            Vector3 damping,
            int collisionMask)
        {
            vcam.Follow = aimFollowPivot;
            vcam.LookAt = null;
            vcam.m_StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
            vcam.m_Lens.NearClipPlane = 0.20f;
            vcam.m_Lens.FarClipPlane = 450f;

            follow.Damping = damping;
            follow.ShoulderOffset = shoulderOffset;
            follow.VerticalArmLength = verticalArmLength;
            follow.CameraSide = 1f;
            follow.CameraDistance = distance;
            follow.CameraRadius = cameraRadius;
            follow.IgnoreTag = "Player";
            follow.CameraCollisionFilter = collisionMask;

            var impulseListener = vcam.GetComponent<CinemachineImpulseListener>();
            if (impulseListener == null)
                impulseListener = vcam.gameObject.AddComponent<CinemachineImpulseListener>();
            impulseListener.m_ApplyAfter = CinemachineCore.Stage.Aim;
            impulseListener.m_Gain = 0.85f;
        }

        private void ConfigureVirtualCameraDefaults()
        {
            if (exploreVCam != null)
            {
                exploreVCam.Follow = aimFollowPivot;
                exploreVCam.m_Lens.FieldOfView = normalFov;
                exploreVCam.Priority = 15;
            }
            if (aimVCam != null)
            {
                aimVCam.Follow = aimFollowPivot;
                aimVCam.m_Lens.FieldOfView = aimFov;
                aimVCam.Priority = 5;
            }
        }

        private void SyncPivotTransform(float effectivePitch)
        {
            if (aimFollowPivot == null || playerTarget == null) return;
            aimFollowPivot.position = playerTarget.position + Vector3.up * pivotHeight;
            aimFollowPivot.rotation = Quaternion.Euler(effectivePitch, _yaw, 0f);
        }

        public void AddRecoilKick(float pitchDegrees, float yawDegrees)
        {
            _recoilPitchOffset = Mathf.Clamp(_recoilPitchOffset + pitchDegrees, 0f, 8f);
            _yaw = Mathf.Repeat(_yaw + yawDegrees, 360f);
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
