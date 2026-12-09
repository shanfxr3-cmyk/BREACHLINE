using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GTA.Mobile;

namespace TacticalFPS
{
    /// <summary>
    /// Full-body first-person controller using Chal_Rig humanoid animations:
    /// - Camera mounted to head bone with small forward offset, near clip ~0.05, head/hair shadow-only
    /// - Looking down shows torso & legs
    /// - Body yaw follows camera and foot-plants past ~70 degrees
    /// - Camera-relative AimRoot (never moves weapon to hand) + two-bone IK onto GripPoint & SupportPoint
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Camera fpsCamera;
        [SerializeField] private Transform cameraMount;
        [SerializeField] private Transform aimRoot;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private BodycamRigEffect bodycamEffect;
        [SerializeField] private TacticalAudioManager audioManager;

        [Header("Head Camera & Body Yaw")]
        [SerializeField] private float eyeForwardOffset = 0.13f;
        [SerializeField] private float eyeUpOffset = 0.08f;
        [SerializeField] private float minPitch = -68f;
        [SerializeField] private float maxPitch = 82f;
        [SerializeField] private float bodyFollowThresholdDeg = 70f;
        [SerializeField] private float bodyTurnSpeed = 8f;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.0f;
        [SerializeField] private float sprintSpeed = 5.6f;
        [SerializeField] private float crouchSpeed = 1.9f;
        [SerializeField] private float adsSpeed = 2.0f;
        [SerializeField] private float standHeight = 1.78f;
        [SerializeField] private float crouchHeight = 1.24f;
        [SerializeField] private float leanOffset = 0.28f;
        [SerializeField] private float leanRollDeg = 10f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float jumpHeight = 1.1f;

        [Header("Weapon AimRoot & Wall Lowering")]
        [SerializeField] private Vector3 hipRootOffset = new Vector3(0.155f, -0.120f, 0.30f);
        [SerializeField] private float adsEyeDistance = 0.23f;
        [SerializeField] private float wallCheckDistance = 0.62f;
        [SerializeField] private LayerMask wallMask = ~0;

        private CharacterController _cc;
        private Transform _headBone;
        private Transform _chestBone;
        private Transform _rUpperArm, _rLowerArm, _rHand;
        private Transform _lUpperArm, _lLowerArm, _lHand;
        private Quaternion _rUpperIdleLocalRot, _rLowerIdleLocalRot;
        private Quaternion _lUpperIdleLocalRot, _lLowerIdleLocalRot;
        private TwoBoneIKSolver.HandBasis _rHandBasis;
        private TwoBoneIKSolver.HandBasis _lHandBasis;
        private bool _postPoseSanitized;
        private readonly HashSet<Transform> _allowedHandBones = new HashSet<Transform>();
        private readonly List<Renderer> _fpsVisibleBodyRenderers = new List<Renderer>();
        private bool _builtFpsArms;
        private Arm3ViewmodelController _activeArm3Viewmodel;

        private float _camYaw;
        private float _camPitch;
        private float _bodyYaw;
        private float _verticalVel;
        private bool _wasGrounded = true;
        private float _currentHeight;
        private float _currentLean;
        private float _adsBlend;
        private float _tacSprintBlend;
        private float _inspectTimer;
        private float _reloadAnimEndTime;
        private float _reloadAnimDuration = 1.4f;
        private float _drawAnimEndTime;
        private bool _wasAds;
        private float _wallLowerBlend;
        private float _stepTimer;

        private float _smoothedForward;
        private float _smoothedTurn;
        private float _bobPhase;
        private Vector2 _lookSway;
        private Vector3 _recoilPosOffset;
        private Vector3 _recoilRotOffset;
        private float _strafeRoll;
        private float _baseFov = 68f;
        private float _motionScale = 1f;
        private float _adsSensMultiplier = 0.55f;

        private static readonly int HashForward = Animator.StringToHash("Forward");
        private static readonly int HashTurn = Animator.StringToHash("Turn");
        private static readonly int HashCrouch = Animator.StringToHash("Crouch");
        private static readonly int HashOnGround = Animator.StringToHash("OnGround");
        private static readonly int HashJump = Animator.StringToHash("Jump");
        private static readonly int HashCarrying = Animator.StringToHash("Carrying");

        public Camera FPSCamera => fpsCamera;
        public float NormalizedMoveSpeed { get; private set; }
        public float AdsBlend => _adsBlend;
        public float TacSprintBlend => _tacSprintBlend;
        public bool IsWallLowered => _wallLowerBlend > 0.35f;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _currentHeight = standHeight;
            _camYaw = transform.eulerAngles.y;
            _bodyYaw = _camYaw;

            int playerLayer = LayerMask.NameToLayer("Player");
            if (gameObject.layer == 0 && playerLayer >= 0)
                gameObject.layer = playerLayer;

            int exclude = LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            wallMask &= ~exclude;

            ResolveBonesAndMeshes();
            EnsureCameraAndAimRoot();
        }

        private void OnEnable()
        {
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnJumpPressed += HandleJump;
                FPSInputHub.Instance.OnInspectPressed += TriggerInspect;
            }
        }

        private void Start()
        {
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnJumpPressed -= HandleJump;
                FPSInputHub.Instance.OnJumpPressed += HandleJump;
                FPSInputHub.Instance.OnInspectPressed -= TriggerInspect;
                FPSInputHub.Instance.OnInspectPressed += TriggerInspect;
            }
            if (weaponController == null) weaponController = GetComponentInChildren<WeaponController>();
            if (bodycamEffect == null) bodycamEffect = GetComponentInChildren<BodycamRigEffect>();
            if (audioManager == null) audioManager = FindFirstObjectByType<TacticalAudioManager>();
            SyncCameraTierFlags();
        }

        private void OnDisable()
        {
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnJumpPressed -= HandleJump;
                FPSInputHub.Instance.OnInspectPressed -= TriggerInspect;
            }
        }

        public void SetExternalViewmodelActive(bool active, Arm3ViewmodelController arm3)
        {
            _activeArm3Viewmodel = active ? arm3 : null;
            for (int i = 0; i < _fpsVisibleBodyRenderers.Count; i++)
            {
                Renderer r = _fpsVisibleBodyRenderers[i];
                if (r == null) continue;
                if (active)
                {
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else
                {
                    bool offShadow = r.name.EndsWith("_FPSVisible") || r.name.StartsWith("FPS_");
                    r.shadowCastingMode = offShadow ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
            }
        }

        public void TriggerInspect()
        {
            if (_activeArm3Viewmodel != null)
            {
                if (_adsBlend < 0.25f && _reloadAnimEndTime < Time.time)
                    _activeArm3Viewmodel.NotifyInspect();
                return;
            }
            if (_adsBlend < 0.25f && _reloadAnimEndTime < Time.time)
                _inspectTimer = 2.6f;
        }

        public void NotifyReloadTilt(float duration)
        {
            _inspectTimer = 0f;
            _reloadAnimDuration = Mathf.Clamp(duration, 0.5f, 2.5f);
            _reloadAnimEndTime = Time.time + _reloadAnimDuration;
            if (_activeArm3Viewmodel != null)
                _activeArm3Viewmodel.NotifyReload(_reloadAnimDuration);
        }

        public void NotifyDrawTilt()
        {
            _inspectTimer = 0f;
            _drawAnimEndTime = Time.time + 0.28f;
            if (_activeArm3Viewmodel != null)
                _activeArm3Viewmodel.NotifyDraw();
        }

        private void ResolveBonesAndMeshes()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null) return;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            _chestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_chestBone == null) _chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
            _rUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            _lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _lLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            if (_rUpperArm != null) _rUpperIdleLocalRot = _rUpperArm.localRotation;
            if (_rLowerArm != null) _rLowerIdleLocalRot = _rLowerArm.localRotation;
            if (_lUpperArm != null) _lUpperIdleLocalRot = _lUpperArm.localRotation;
            if (_lLowerArm != null) _lLowerIdleLocalRot = _lLowerArm.localRotation;
            _rHandBasis = TwoBoneIKSolver.ComputeHandBasis(animator, isRight: true);
            _lHandBasis = TwoBoneIKSolver.ComputeHandBasis(animator, isRight: false);

            // Clean FPS camera view: ONLY forearm/hand-weighted meshes stay visible; all head/NVG/vest/torso/upper meshes become ShadowsOnly
            _allowedHandBones.Clear();
            CollectHierarchyTransforms(_rLowerArm, _allowedHandBones);
            CollectHierarchyTransforms(_lLowerArm, _allowedHandBones);
            CollectHierarchyTransforms(_rHand, _allowedHandBones);
            CollectHierarchyTransforms(_lHand, _allowedHandBones);

            var renderers = animator.GetComponentsInChildren<Renderer>(true);
            bool hasPrebakedFpsMeshes = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].name.EndsWith("_FPSVisible"))
                {
                    hasPrebakedFpsMeshes = true;
                    break;
                }
            }

            int visibleArmMeshes = 0;
            bool hasForearmMesh = false;
            foreach (Renderer r in renderers)
            {
                if (IsJunkCharacterRenderer(r))
                {
                    r.enabled = false;
                    continue;
                }

                if (hasPrebakedFpsMeshes)
                {
                    if (r.name.EndsWith("_FPSVisible"))
                    {
                        r.shadowCastingMode = _activeArm3Viewmodel != null ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
                        if (!_fpsVisibleBodyRenderers.Contains(r)) _fpsVisibleBodyRenderers.Add(r);
                        visibleArmMeshes++;
                        hasForearmMesh = true;
                    }
                    else
                    {
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                    continue;
                }

                string n = r.name.ToLowerInvariant();
                bool isExplicitHandOrForearmName =
                    (n.Contains("glove") || n.Contains("hand") || n.Contains("finger") ||
                     n.Contains("forearm") || n.Contains("wrist")) && r.bounds.size.y < 0.95f;
                bool isLowerBodyName = n.Contains("leg") || n.Contains("pant") || n.Contains("trouser") ||
                    n.Contains("boot") || n.Contains("shoe") || n.Contains("foot") || n.Contains("feet") ||
                    n.Contains("knee") || n.Contains("belt");

                bool keepVisible = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    bool armOnly = IsHandOnlySkinnedMesh(smr, _allowedHandBones, out bool includesForearm);
                    if (armOnly)
                    {
                        keepVisible = true;
                        visibleArmMeshes++;
                        if (includesForearm || n.Contains("forearm") || n.Contains("sleeve"))
                            hasForearmMesh = true;
                    }
                    else if (isLowerBodyName)
                    {
                        keepVisible = true;
                    }
                }
                else
                {
                    keepVisible = _allowedHandBones.Contains(r.transform) || isExplicitHandOrForearmName || isLowerBodyName;
                    if (keepVisible && (_allowedHandBones.Contains(r.transform) || isExplicitHandOrForearmName))
                        visibleArmMeshes++;
                }

                // If single combined SkinnedMeshRenderer without pre-baked FPS split, force ShadowsOnly so head/NVG/torso never clip camera
                bool finalShadowsOnly = renderers.Length <= 2 || !keepVisible;
                if (!finalShadowsOnly && !_fpsVisibleBodyRenderers.Contains(r))
                    _fpsVisibleBodyRenderers.Add(r);
                r.shadowCastingMode = (finalShadowsOnly || _activeArm3Viewmodel != null) ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }

            if (visibleArmMeshes == 0)
                BuildTacticalFPSArms(forearmsOnly: false);
            else if (!hasForearmMesh)
                BuildTacticalFPSArms(forearmsOnly: true);
        }

        private static void CollectHierarchyTransforms(Transform root, HashSet<Transform> set)
        {
            if (root == null) return;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                set.Add(t);
        }

        public static bool IsJunkCharacterRenderer(Renderer r)
        {
            if (r == null) return true;
            if (r.name.StartsWith("FPS_")) return false;
            string n = r.name.ToLowerInvariant();
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            else if (r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
            string mn = mesh != null ? mesh.name.ToLowerInvariant() : string.Empty;
            string combo = n + " " + mn;

            if (combo.Contains("sword") || combo.Contains("cube") || combo.Contains("box") ||
                combo.Contains("plane") || combo.Contains("backdrop") || combo.Contains("background") ||
                combo.Contains("stage") || combo.Contains("studio") || combo.Contains("ground") ||
                combo.Contains("floor") || combo.Contains("camera") || combo.Contains("lamp") ||
                combo.Contains("light") || combo.Contains("cage") || combo.Contains("helper") ||
                combo.Contains("dummy") || combo.Contains("widget") || combo.Contains("wgt") ||
                combo.Contains("ctrl") || combo.Contains("gizmo") || combo.Contains("icosphere"))
            {
                return true;
            }

            Vector3 sz = r.bounds.size;
            if (mesh != null && mesh.vertexCount <= 96 && Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)) > 0.28f)
                return true;

            return sz.x > 2.15f || sz.y > 2.40f || sz.z > 1.95f;
        }

        private bool IsHandOnlySkinnedMesh(SkinnedMeshRenderer smr, HashSet<Transform> handBones, out bool includesForearm)
        {
            includesForearm = false;
            Mesh mesh = smr.sharedMesh;
            Transform[] bones = smr.bones;
            if (mesh == null || bones == null || bones.Length == 0) return false;

            var allowedFlags = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                allowedFlags[i] = bones[i] != null && handBones.Contains(bones[i]);

            var boneWeights = mesh.boneWeights;
            if (boneWeights == null || boneWeights.Length == 0)
                return smr.rootBone != null && handBones.Contains(smr.rootBone);

            int nonHandVerts = 0;
            int totalChecked = 0;
            int step = Mathf.Max(1, boneWeights.Length / 400);
            for (int i = 0; i < boneWeights.Length; i += step)
            {
                totalChecked++;
                BoneWeight bw = boneWeights[i];
                bool anyDisallowed =
                    (bw.weight0 > 0.10f && (bw.boneIndex0 >= bones.Length || !allowedFlags[bw.boneIndex0])) ||
                    (bw.weight1 > 0.10f && (bw.boneIndex1 >= bones.Length || !allowedFlags[bw.boneIndex1])) ||
                    (bw.weight2 > 0.10f && (bw.boneIndex2 >= bones.Length || !allowedFlags[bw.boneIndex2])) ||
                    (bw.weight3 > 0.10f && (bw.boneIndex3 >= bones.Length || !allowedFlags[bw.boneIndex3]));
                if (anyDisallowed) nonHandVerts++;
            }

            if (nonHandVerts > Mathf.Max(2, totalChecked / 50))
                return false;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == _rLowerArm || bones[i] == _lLowerArm)
                    includesForearm = true;
            }
            return true;
        }

        private void BuildTacticalFPSArms(bool forearmsOnly)
        {
            if (_builtFpsArms) return;
            _builtFpsArms = true;

            Material baseMat = Resources.Load<Material>("Materials/Tac_WeaponBase");
            Material sleeveMat = baseMat != null ? new Material(baseMat) : null;
            if (sleeveMat != null)
            {
                sleeveMat.SetColor("_BaseColor", new Color(0.11f, 0.13f, 0.11f, 1f));
                if (sleeveMat.HasProperty("_BaseMap")) sleeveMat.SetTexture("_BaseMap", null);
                if (sleeveMat.HasProperty("_BumpScale")) sleeveMat.SetFloat("_BumpScale", 0.22f);
                if (sleeveMat.HasProperty("_Metallic")) sleeveMat.SetFloat("_Metallic", 0.02f);
                if (sleeveMat.HasProperty("_Smoothness")) sleeveMat.SetFloat("_Smoothness", 0.18f);
            }

            Material gloveMat = baseMat != null ? new Material(baseMat) : null;
            if (gloveMat != null)
            {
                gloveMat.SetColor("_BaseColor", new Color(0.07f, 0.08f, 0.08f, 1f));
                if (gloveMat.HasProperty("_BaseMap")) gloveMat.SetTexture("_BaseMap", null);
                if (gloveMat.HasProperty("_BumpScale")) gloveMat.SetFloat("_BumpScale", 0.28f);
                if (gloveMat.HasProperty("_Metallic")) gloveMat.SetFloat("_Metallic", 0.14f);
                if (gloveMat.HasProperty("_Smoothness")) gloveMat.SetFloat("_Smoothness", 0.34f);
            }

            int playerLayer = LayerMask.NameToLayer("Player");
            AttachSleeveSegment(transform, _rLowerArm, _rHand, "FPS_Sleeve_R_Forearm", 0.036f, sleeveMat, playerLayer);
            AttachSleeveSegment(transform, _lLowerArm, _lHand, "FPS_Sleeve_L_Forearm", 0.036f, sleeveMat, playerLayer);
            if (!forearmsOnly)
            {
                AttachHandGlove(transform, _rHand, "FPS_Glove_R", gloveMat, playerLayer);
                AttachHandGlove(transform, _lHand, "FPS_Glove_L", gloveMat, playerLayer);
            }
        }

        private static void AttachSleeveSegment(Transform safeRoot, Transform fromBone, Transform toBone, string name, float radius, Material mat, int layer)
        {
            if (safeRoot == null || fromBone == null || toBone == null) return;

            var seg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            seg.name = name;
            Destroy(seg.GetComponent<Collider>());
            seg.transform.SetParent(safeRoot, false);
            if (layer >= 0) seg.layer = layer;
            var r = seg.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            seg.AddComponent<WorldBoneFollower>().ConfigureSegment(fromBone, toBone, radius);
        }

        private static void AttachHandGlove(Transform safeRoot, Transform handBone, string name, Material gloveMat, int layer)
        {
            if (safeRoot == null || handBone == null) return;
            var glove = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glove.name = name;
            Destroy(glove.GetComponent<Collider>());
            glove.transform.SetParent(safeRoot, false);
            glove.transform.localScale = new Vector3(0.072f, 0.040f, 0.092f);
            if (layer >= 0) glove.layer = layer;
            var r = glove.GetComponent<Renderer>();
            if (r != null)
            {
                if (gloveMat != null) r.sharedMaterial = gloveMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            glove.AddComponent<WorldBoneFollower>().ConfigureAttachment(handBone, new Vector3(0f, 0f, 0.03f), Quaternion.identity);
        }

        private void EnsureCameraAndAimRoot()
        {
            if (cameraMount == null)
            {
                var mountGo = new GameObject("FPS_CameraMount");
                mountGo.transform.SetParent(transform, false);
                cameraMount = mountGo.transform;
            }

            if (fpsCamera == null) fpsCamera = GetComponentInChildren<Camera>(true);
            if (fpsCamera == null) fpsCamera = Camera.main;

            if (fpsCamera != null)
            {
                fpsCamera.transform.SetParent(cameraMount, false);
                fpsCamera.transform.localPosition = Vector3.zero;
                fpsCamera.transform.localRotation = Quaternion.identity;
                fpsCamera.tag = "MainCamera";
                fpsCamera.nearClipPlane = 0.065f;
                fpsCamera.farClipPlane = 350f;
                fpsCamera.fieldOfView = _baseFov;
            }

            if (aimRoot == null)
            {
                var rootGo = new GameObject("CameraAimRoot");
                rootGo.transform.SetParent(cameraMount, false);
                aimRoot = rootGo.transform;
            }
            else if (aimRoot.parent != cameraMount)
            {
                aimRoot.SetParent(cameraMount, false);
            }

            SyncCameraTierFlags();
        }

        public void ApplyVisualSettings(float fov, float motionScale, float adsSensMult)
        {
            _baseFov = Mathf.Clamp(fov, 56f, 92f);
            _motionScale = Mathf.Clamp01(motionScale);
            _adsSensMultiplier = Mathf.Clamp(adsSensMult, 0.25f, 1.0f);
            if (fpsCamera != null && _adsBlend < 0.05f)
                fpsCamera.fieldOfView = _baseFov;
        }

        public void SyncCameraTierFlags()
        {
            if (fpsCamera == null) return;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            fpsCamera.allowHDR = urp != null && urp.supportsHDR;
            fpsCamera.allowMSAA = urp != null && urp.msaaSampleCount > 1;
            if (QualityTierController.Instance != null)
            {
                var tierCtrl = QualityTierController.Instance;
                var camData = fpsCamera.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    int aaIdx = GameSettingsManager.Instance != null
                        ? GameSettingsManager.Instance.AntiAliasing
                        : (tierCtrl.CurrentTier == GTA.Mobile.GraphicsTier.High ? 2 : (tierCtrl.CurrentTier == GTA.Mobile.GraphicsTier.Medium ? 1 : 0));
                    camData.antialiasing = aaIdx == 2
                        ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                        : (aaIdx == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None);
                    camData.antialiasingQuality = aaIdx == 2 ? AntialiasingQuality.Medium : AntialiasingQuality.Low;
                }
            }
        }

        private void Update()
        {
            var input = FPSInputHub.Instance;
            if (input == null || Time.timeScale <= 0.001f) return;

            // Look rotation
            Vector2 look = input.LookDelta;
            float sensScale = Mathf.Lerp(1f, _adsSensMultiplier, _adsBlend);
            _camYaw = Mathf.Repeat(_camYaw + look.x * sensScale, 360f);
            _camPitch = Mathf.Clamp(_camPitch - look.y * sensScale, minPitch, maxPitch);

            _lookSway = Vector2.Lerp(_lookSway, Vector2.ClampMagnitude(look * 0.008f, 0.025f), 12f * Time.deltaTime);

            UpdateLocomotion(input);
            UpdateBodyYawAndAnimator(input);
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0.001f) return;
            UpdateCameraMountTransform();
            UpdateAimRootTransform();
            ApplyArmTwoBoneIK();

            if (!_postPoseSanitized && animator != null && cameraMount != null)
            {
                _postPoseSanitized = true;
                if (_activeArm3Viewmodel != null) return;
                Vector3 camPos = cameraMount.position;
                int keptVisible = 0;
                foreach (Renderer r in animator.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    if (IsJunkCharacterRenderer(r))
                    {
                        r.enabled = false;
                        continue;
                    }
                    // Skip pre-baked FPS meshes, gloves, hands, sleeves, or lower-body meshes already clear of head
                    if (r.name.EndsWith("_FPSVisible") || r.name.StartsWith("FPS_Sleeve") || r.name.StartsWith("FPS_Glove"))
                    {
                        keptVisible++;
                        continue;
                    }
                    // Anything non-hand still within 0.36m of camera lens goes ShadowsOnly after pose evaluation
                    if (r.bounds.SqrDistance(camPos) < 0.13f && !r.name.ToLowerInvariant().Contains("glove") && !r.name.ToLowerInvariant().Contains("hand"))
                    {
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        continue;
                    }
                    keptVisible++;
                }
                if (keptVisible == 0)
                    BuildTacticalFPSArms(forearmsOnly: false);
            }
        }

        private void HandleJump()
        {
            if (_cc != null && _cc.isGrounded)
            {
                _verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
                audioManager?.PlayFootstep(transform.position, isSprint: true);
            }
        }

        private void UpdateLocomotion(FPSInputHub input)
        {
            bool grounded = _cc.isGrounded;
            if (grounded && !_wasGrounded)
            {
                audioManager?.PlayFootstep(transform.position, isSprint: true);
                AddRecoilImpulse(new Vector3(0f, -0.02f, 0f), new Vector3(1.5f, 0f, 0f));
                TacticalHapticsManager.Instance?.TriggerLandingOrExplosion(Mathf.Clamp01(Mathf.Abs(_verticalVel) / 14f));
            }
            _wasGrounded = grounded;

            if (grounded && _verticalVel < 0f)
                _verticalVel = -2.5f;
            else
                _verticalVel += gravity * Time.deltaTime;

            float targetHeight = input.IsCrouching ? crouchHeight : standHeight;
            _currentHeight = Mathf.Lerp(_currentHeight, targetHeight, 10f * Time.deltaTime);
            _cc.height = _currentHeight;
            _cc.center = new Vector3(0f, _currentHeight * 0.5f, 0f);

            Vector2 move = input.MoveInput;
            float mag = Mathf.Clamp01(move.magnitude);

            Quaternion yawRot = Quaternion.Euler(0f, _camYaw, 0f);
            Vector3 moveDir = yawRot * new Vector3(move.x, 0f, move.y);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            float speed = 0f;
            if (mag > 0.05f)
            {
                if (input.IsAiming) speed = adsSpeed * mag;
                else if (input.IsCrouching) speed = crouchSpeed * mag;
                else if (input.IsSprinting) speed = sprintSpeed;
                else speed = walkSpeed * mag;
            }

            Vector3 velocity = moveDir * speed;
            velocity.y = _verticalVel;
            _cc.Move(velocity * Time.deltaTime);

            NormalizedMoveSpeed = speed / sprintSpeed;

            // Footsteps + Hearing noise
            if (grounded && speed > 0.35f)
            {
                float interval = input.IsSprinting ? 0.33f : (input.IsCrouching ? 0.62f : 0.46f);
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _stepTimer = interval;
                    audioManager?.PlayFootstep(transform.position, input.IsSprinting);
                    if (!input.IsCrouching)
                        AINoiseSystem.EmitNoise(transform.position, input.IsSprinting ? 9f : 4.5f, gameObject);
                }
            }
            else
            {
                _stepTimer = 0.08f;
            }
        }

        private void UpdateBodyYawAndAnimator(FPSInputHub input)
        {
            float yawDelta = Mathf.DeltaAngle(_bodyYaw, _camYaw);
            bool moving = input.MoveInput.sqrMagnitude > 0.03f;

            float targetTurnParam = 0f;
            if (moving || Mathf.Abs(yawDelta) > bodyFollowThresholdDeg)
            {
                float stepRate = moving ? bodyTurnSpeed * 1.4f : bodyTurnSpeed;
                float prevYaw = _bodyYaw;
                _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, _camYaw, Mathf.Abs(yawDelta) * stepRate * Time.deltaTime + 45f * Time.deltaTime);
                float turned = Mathf.DeltaAngle(prevYaw, _bodyYaw);
                targetTurnParam = Mathf.Clamp(turned / (160f * Time.deltaTime + 0.001f), -1f, 1f);
            }

            transform.rotation = Quaternion.Euler(0f, _bodyYaw, 0f);

            if (animator != null)
            {
                Vector2 move = input.MoveInput;
                float targetForward = 0f;
                if (move.sqrMagnitude > 0.02f)
                {
                    float baseNorm = input.IsSprinting ? 1f : (input.IsCrouching ? 0.45f : 0.72f);
                    targetForward = baseNorm * Mathf.Clamp01(move.magnitude);
                }

                _smoothedForward = Mathf.Lerp(_smoothedForward, targetForward, 10f * Time.deltaTime);
                _smoothedTurn = Mathf.Lerp(_smoothedTurn, targetTurnParam, 10f * Time.deltaTime);

                animator.SetFloat(HashForward, Mathf.Clamp(_smoothedForward, 0f, 1f));
                animator.SetFloat(HashTurn, _smoothedTurn);
                animator.SetBool(HashCrouch, input.IsCrouching);
                animator.SetBool(HashOnGround, _cc.isGrounded);
                animator.SetFloat(HashJump, _cc.isGrounded ? 0f : Mathf.Clamp(_verticalVel * 0.1f, -9f, 5f));
                animator.SetBool(HashCarrying, true);
            }
        }

        private void UpdateCameraMountTransform()
        {
            if (cameraMount == null) return;

            var input = FPSInputHub.Instance;
            float targetLean = input != null ? input.LeanInput : 0f;

            // Prevent leaning directly into a wall
            if (Mathf.Abs(targetLean) > 0.05f)
            {
                Vector3 sideDir = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right * Mathf.Sign(targetLean);
                Vector3 origin = transform.position + Vector3.up * (_currentHeight - 0.18f);
                if (Physics.SphereCast(origin, 0.14f, sideDir, out RaycastHit hit, leanOffset + 0.15f, wallMask, QueryTriggerInteraction.Ignore))
                    targetLean *= Mathf.Clamp01((hit.distance - 0.1f) / leanOffset);
            }

            _currentLean = Mathf.Lerp(_currentLean, targetLean, 12f * Time.deltaTime);

            Quaternion camRot = Quaternion.Euler(_camPitch, _camYaw, -_currentLean * leanRollDeg);
            // Stable capsule eye anchor so walk/sprint head animation never jitters AimRoot or right-hand IK
            Vector3 headWorldPos = transform.position + Vector3.up * (_currentHeight - 0.14f);

            Vector3 flatForward = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.forward;
            Vector3 flatRight = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right;

            // Extra forward clearance when crouching or pitching down steeply so chest/thighs never intersect camera
            float crouchT = Mathf.InverseLerp(standHeight, crouchHeight, _currentHeight);
            float downLookT = Mathf.Clamp01(_camPitch / 85f);
            float dynamicFwd = eyeForwardOffset + crouchT * 0.07f + downLookT * 0.05f;

            Vector3 eyePos = headWorldPos
                + Vector3.up * eyeUpOffset
                + flatForward * dynamicFwd
                + flatRight * (_currentLean * leanOffset);

            if (bodycamEffect != null && _motionScale > 0.001f)
            {
                eyePos += camRot * (bodycamEffect.CurrentPositionOffset * _motionScale);
                camRot *= Quaternion.Euler(bodycamEffect.CurrentRotationOffset * _motionScale);
            }

            cameraMount.position = eyePos;
            cameraMount.rotation = camRot;

            if (fpsCamera != null && weaponController != null)
            {
                float targetFov = Mathf.Lerp(_baseFov, weaponController.CurrentAdsFov, _adsBlend);
                targetFov += _tacSprintBlend * 5.5f;
                fpsCamera.fieldOfView = Mathf.Lerp(fpsCamera.fieldOfView, targetFov, 14f * Time.deltaTime);
            }
        }

        private void UpdateAimRootTransform()
        {
            if (aimRoot == null || cameraMount == null) return;

            var input = FPSInputHub.Instance;
            bool wantsAds = input != null && input.IsAiming && !input.IsSprinting && !IsWallLowered;
            if (wantsAds && !_wasAds)
            {
                bool heavy = weaponController != null && weaponController.CurrentConfig != null &&
                             (weaponController.CurrentConfig.category == WeaponCategory.Marksman || weaponController.CurrentConfig.category == WeaponCategory.Shotgun);
                TacticalHapticsManager.Instance?.TriggerADSEnter(heavy);
            }
            _wasAds = wantsAds;
            _adsBlend = Mathf.MoveTowards(_adsBlend, wantsAds ? 1f : 0f, 14f * Time.deltaTime);

            bool wantsTacSprint = input != null && input.IsSprinting && !input.IsAiming && !input.IsFiring && !IsWallLowered && input.MoveInput.sqrMagnitude > 0.06f && _reloadAnimEndTime < Time.time;
            if (wantsAds || (input != null && input.IsFiring) || wantsTacSprint)
                _inspectTimer = 0f;
            _tacSprintBlend = Mathf.MoveTowards(_tacSprintBlend, wantsTacSprint ? 1f : 0f, (wantsTacSprint ? 8.5f : 15f) * Time.deltaTime);

            if (_inspectTimer > 0f)
                _inspectTimer = Mathf.Max(0f, _inspectTimer - Time.deltaTime);

            // Check wall proximity so weapon lowers instead of clipping into walls
            bool nearWall = Physics.SphereCast(cameraMount.position, 0.08f, cameraMount.forward, out RaycastHit hit, wallCheckDistance, wallMask, QueryTriggerInteraction.Ignore);
            float targetWallBlend = nearWall ? Mathf.Clamp01(1f - (hit.distance / wallCheckDistance)) : 0f;
            _wallLowerBlend = Mathf.Lerp(_wallLowerBlend, targetWallBlend, 14f * Time.deltaTime);

            // Organic idle breathing + walk/sprint bob
            float breathGain = Mathf.Lerp(1f, 0.12f, _adsBlend) * (1f - NormalizedMoveSpeed * 0.6f) * _motionScale;
            float breathPhase = Time.time * 1.45f;
            Vector3 breathOffset = new Vector3(Mathf.Cos(breathPhase * 0.5f) * 0.0022f, Mathf.Sin(breathPhase) * 0.0032f, 0f) * breathGain;

            float bobAmp = Mathf.Lerp(0.012f, 0.0016f, _adsBlend) * NormalizedMoveSpeed * (1f + _tacSprintBlend * 0.75f) * _motionScale;
            _bobPhase += Time.deltaTime * (NormalizedMoveSpeed > 0.1f ? Mathf.Lerp(6.8f, 12.8f, NormalizedMoveSpeed) : 1.5f);
            float stepWave = Mathf.Sin(_bobPhase);
            float strideL = Mathf.Sin(_bobPhase * 0.5f);
            float strideHarm = Mathf.Sin(_bobPhase * 0.5f + 0.65f) * 0.32f + Mathf.Sin(_bobPhase * 0.25f) * 0.20f;
            float heelStrike = -Mathf.Pow(Mathf.Abs(Mathf.Cos(_bobPhase * 0.5f)), 2.4f);
            Vector3 bobOffset = breathOffset + new Vector3(
                (Mathf.Cos(_bobPhase * 0.5f) * 0.85f + strideHarm) * bobAmp,
                (stepWave * 0.68f + heelStrike * 0.55f) * bobAmp * 1.15f,
                Mathf.Sin(_bobPhase + 0.4f) * bobAmp * 0.28f);

            // Decay spring recoil
            float recoilDecay = Mathf.Lerp(16f, 21f, _adsBlend) * Time.deltaTime;
            _recoilPosOffset = Vector3.Lerp(_recoilPosOffset, Vector3.zero, recoilDecay);
            _recoilRotOffset = Vector3.Lerp(_recoilRotOffset, Vector3.zero, recoilDecay);

            if (_activeArm3Viewmodel != null)
            {
                aimRoot.localPosition = Vector3.zero;
                aimRoot.localRotation = Quaternion.identity;
                _activeArm3Viewmodel.SetLocomotionAndADS(
                    NormalizedMoveSpeed,
                    input != null && input.IsSprinting,
                    input != null && input.IsAiming,
                    _adsBlend,
                    _wallLowerBlend,
                    _lookSway,
                    _recoilPosOffset,
                    _recoilRotOffset);
                return;
            }

            float targetStrafeRoll = input != null ? -input.MoveInput.x * Mathf.Lerp(3.2f, 0.9f, _adsBlend) : 0f;
            _strafeRoll = Mathf.Lerp(_strafeRoll, targetStrafeRoll, 10f * Time.deltaTime);

            // Compute ADS target position so weapon's SightPoint aligns to camera center
            Vector3 adsPos = new Vector3(0f, -0.02f, adsEyeDistance);
            if (weaponController != null && weaponController.ActiveSightPoint != null && weaponController.ActiveWeaponRoot != null)
            {
                Transform wepRoot = weaponController.ActiveWeaponRoot;
                Vector3 sightLocal = wepRoot.localPosition + wepRoot.localRotation * Vector3.Scale(wepRoot.localScale, weaponController.ActiveSightPoint.localPosition);
                adsPos = new Vector3(0f, 0f, adsEyeDistance) - sightLocal;
            }

            Vector3 baseLocalPos = Vector3.Lerp(hipRootOffset, adsPos, _adsBlend);
            baseLocalPos += bobOffset + new Vector3(-_lookSway.x, -_lookSway.y, 0f) + _recoilPosOffset;

            // CoD diagonal up-left across-chest Tactical Sprint cant with organic stride cadence
            Vector3 tacSprintPos = new Vector3(
                -0.082f + strideL * 0.011f,
                0.022f + heelStrike * 0.014f,
                -0.048f + Mathf.Sin(_bobPhase + 0.5f) * 0.014f) * _tacSprintBlend;
            Quaternion tacSprintRot = Quaternion.Euler(
                (-20f + stepWave * 2.8f + Mathf.Sin(_bobPhase * 1.5f) * 1.1f) * _tacSprintBlend,
                (-36f + strideL * 4.2f) * _tacSprintBlend,
                (23f + Mathf.Cos(_bobPhase * 0.5f + 0.3f) * 4.6f) * _tacSprintBlend);

            // Smooth weapon inspect tilt, multi-stage tactical reload & crisp swap draw rise
            float inspectWeight = _inspectTimer > 0f ? Mathf.Sin(Mathf.Clamp01(_inspectTimer / 2.6f) * Mathf.PI) : 0f;
            Vector3 reloadPos = Vector3.zero;
            Vector3 reloadRot = Vector3.zero;
            if (_reloadAnimEndTime > Time.time)
            {
                float u = Mathf.Clamp01(1f - (_reloadAnimEndTime - Time.time) / Mathf.Max(0.4f, _reloadAnimDuration));
                EvaluateReloadPose(u, out reloadPos, out reloadRot);
            }
            float drawDrop = _drawAnimEndTime > Time.time ? Mathf.Clamp01((_drawAnimEndTime - Time.time) / 0.28f) : 0f;
            drawDrop *= drawDrop;
            Vector3 inspectPos = new Vector3(-0.02f, 0.025f, -0.045f) * inspectWeight
                               + reloadPos
                               + new Vector3(-0.025f, -0.085f, -0.03f) * drawDrop;
            Quaternion inspectRot = Quaternion.Euler(
                new Vector3(-14f, -48f, -26f) * inspectWeight
                + reloadRot
                + new Vector3(24f, 0f, 0f) * drawDrop);

            // Lower/compress when close to wall without shoving receiver into camera near clip plane
            Vector3 wallPosOffset = new Vector3(-0.04f, -0.12f, -0.10f) * _wallLowerBlend;
            Quaternion wallRotOffset = Quaternion.Euler(34f * _wallLowerBlend, -26f * _wallLowerBlend, 12f * _wallLowerBlend);

            Quaternion swayRot = Quaternion.Euler(-_lookSway.y * 140f, _lookSway.x * 160f, -_lookSway.x * 120f + _strafeRoll);
            Quaternion recoilRot = Quaternion.Euler(_recoilRotOffset);

            aimRoot.localPosition = baseLocalPos + tacSprintPos + inspectPos + wallPosOffset;
            aimRoot.localRotation = swayRot * recoilRot * tacSprintRot * inspectRot * wallRotOffset;
        }

        private static void EvaluateReloadPose(float u, out Vector3 pos, out Vector3 rot)
        {
            float cantIn = u < 0.16f ? Mathf.SmoothStep(0f, 1f, u / 0.16f)
                         : (u > 0.86f ? Mathf.SmoothStep(1f, 0f, (u - 0.86f) / 0.14f) : 1f);
            float eject = u >= 0.16f && u <= 0.42f ? Mathf.Sin(((u - 0.16f) / 0.26f) * Mathf.PI) : 0f;
            float magSeat = u >= 0.42f && u <= 0.68f ? Mathf.Pow(Mathf.Sin(((u - 0.42f) / 0.26f) * Mathf.PI), 0.7f) : 0f;
            float boltRack = u >= 0.68f && u <= 0.88f ? Mathf.Sin(((u - 0.68f) / 0.20f) * Mathf.PI) : 0f;

            pos = new Vector3(-0.022f, -0.044f, -0.020f) * cantIn
                + new Vector3(0.004f, -0.048f, -0.014f) * eject
                + new Vector3(-0.006f, 0.026f, 0.016f) * magSeat
                + new Vector3(0.010f, 0.008f, -0.028f) * boltRack;

            rot = new Vector3(10f, -18f, 32f) * cantIn
                + new Vector3(10f, 5f, -7f) * eject
                + new Vector3(-12f, 4f, 9f) * magSeat
                + new Vector3(-7f, -10f, -14f) * boltRack;
        }

        private void ApplyArmTwoBoneIK()
        {
            if (_activeArm3Viewmodel != null || weaponController == null) return;

            Transform grip = weaponController.ActiveGripPoint;
            Transform support = weaponController.ActiveSupportPoint;
            Transform weaponRoot = weaponController.ActiveWeaponRoot != null ? weaponController.ActiveWeaponRoot : aimRoot;
            if (grip == null || _rUpperArm == null || _lUpperArm == null) return;

            // Reset upper/lower arm twist to standing bind pose so walk/sprint animation roll never shakes hands
            _rUpperArm.localRotation = _rUpperIdleLocalRot;
            if (_rLowerArm != null) _rLowerArm.localRotation = _rLowerIdleLocalRot;
            _lUpperArm.localRotation = _lUpperIdleLocalRot;
            if (_lLowerArm != null) _lLowerArm.localRotation = _lLowerIdleLocalRot;

            Vector3 chestCenter = transform.position + Vector3.up * (_currentHeight - 0.38f);
            Vector3 rightPole = chestCenter + transform.right * 0.45f - transform.up * 0.36f - transform.forward * 0.15f;
            Vector3 leftPole = chestCenter - transform.right * 0.45f - transform.up * 0.36f - transform.forward * 0.15f;
            bool isSidearm = weaponController.CurrentConfig != null && weaponController.CurrentConfig.category == WeaponCategory.Sidearm;

            TwoBoneIKSolver.SolveWeaponTwoHandIK(
                _rUpperArm, _rLowerArm, _rHand, _rHandBasis,
                _lUpperArm, _lLowerArm, _lHand, _lHandBasis,
                weaponRoot, grip, support, rightPole, leftPole, isSidearm);
        }

        public void AddRecoilImpulse(Vector3 posImpulse, Vector3 rotImpulse)
        {
            float scale = Mathf.Lerp(0.35f, 1f, _motionScale);
            _recoilPosOffset += posImpulse * scale;
            _recoilRotOffset += rotImpulse * scale;
        }

        public void AddLookKick(float pitchDeg, float yawDeg)
        {
            _camPitch = Mathf.Clamp(_camPitch - pitchDeg, minPitch, maxPitch);
            _camYaw = Mathf.Repeat(_camYaw + yawDeg, 360f);
        }

        public Transform AimRoot => aimRoot;
    }
}
