using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GTA.Mobile;
using KINEMATION.FPSAnimationPack.Scripts.Camera;
using KINEMATION.FPSAnimationPack.Scripts.Player;
using KINEMATION.FPSAnimationPack.Scripts.Weapon;
using KINEMATION.ProceduralRecoilAnimationSystem.Runtime;
using Kinemation.MotionWarping.Runtime.Core;

namespace TacticalFPS
{
    /// <summary>
    /// Connects KINEMATION FPSPlayer (all 20 weapons, procedural IK, recoil, gait & camera shakes)
    /// to BREACHLINE's mobile touch/KBM/gamepad FPSInputHub, FPSTouchHUD, ballistic penetration,
    /// HitZone damage, tracers, impact sparks, AI noise, and gravity/jumping.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public class BreachlineKinemationPlayerBridge : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private FPSPlayer fpsPlayer;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Camera fpsCamera;
        [SerializeField] private BodycamRigEffect bodycamEffect;
        [SerializeField] private TacticalAudioManager audioManager;

        [Header("Ballistic VFX")]
        [SerializeField] private Material tracerMaterial;
        [SerializeField] private Material bulletDecalMaterial;
        [SerializeField] private LayerMask hitMask = ~0;

        public Camera FPSCamera => fpsCamera;
        public float AdsBlend => fpsPlayer != null ? fpsPlayer.AdsWeight : 0f;
        public float TacSprintBlend => fpsPlayer != null ? Mathf.Clamp01(fpsPlayer.SmoothGait - 2f) : 0f;
        public float NormalizedMoveSpeed => fpsPlayer != null ? Mathf.Clamp01(fpsPlayer.SmoothGait / 2f) : 0f;

        private float _verticalVel;
        private float _baseFov = 70f;
        private float _adsSensMultiplier = 0.55f;
        private float _sprintTimer;
        private bool _wasAiming;
        private bool _wasFiring;

        private readonly RaycastHit[] _rayBuffer = new RaycastHit[16];
        private const int MaxTracers = 16;
        private const int MaxDecals = 36;
        private const int MaxSparks = 4;

        private readonly LineRenderer[] _tracerPool = new LineRenderer[MaxTracers];
        private readonly float[] _tracerEndTimes = new float[MaxTracers];
        private readonly Color[] _tracerStartCols = new Color[MaxTracers];
        private readonly Color[] _tracerEndCols = new Color[MaxTracers];
        private int _tracerCursor;

        private readonly Queue<GameObject> _decalPool = new Queue<GameObject>();
        private readonly GameObject[] _sparkRing = new GameObject[MaxSparks];
        private readonly ParticleSystem[][] _sparkPsCache = new ParticleSystem[MaxSparks][];
        private int _sparkCursor;
        private GameObject _sparksPrefab;

        private string _lastHudWeapon = string.Empty;
        private int _lastHudAmmo = -1;
        private bool _lastHudReloading;
        private FireMode _lastHudFireMode;

        private Camera _scopeCam;
        private RenderTexture _scopeRt;
        private Material _scopeLensMat;
        private FPSWeapon _lastScopeWeapon;
        private bool _hasActiveScope;

        private MotionWarping _motionWarping;
        private bool _isVaulting;
        private float _vaultTimer;
        private float _vaultDuration = 0.38f;
        private Vector3 _vaultStartPos;
        private Vector3 _vaultEndPos;
        private float _crouchBlend;
        private float _leanBlend;
        private float _nextGrenadeTime;
        private readonly Collider[] _blastColliders = new Collider[24];

        private void Awake()
        {
            if (fpsPlayer == null) fpsPlayer = GetComponentInChildren<FPSPlayer>(true);
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (fpsCamera == null) fpsCamera = GetComponentInChildren<Camera>(true);
            if (bodycamEffect == null) bodycamEffect = GetComponentInChildren<BodycamRigEffect>(true);
            if (audioManager == null) audioManager = FindFirstObjectByType<TacticalAudioManager>();
            _motionWarping = GetComponent<MotionWarping>() ?? gameObject.AddComponent<MotionWarping>();

            int exclude = LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            hitMask &= ~exclude;

            // Disable Kinemation demo PlayerInput so FPSInputHub has exclusive touch/KBM/gamepad control
            foreach (var pi in GetComponentsInChildren<PlayerInput>(true))
                pi.enabled = false;

            if (fpsCamera != null)
            {
                fpsCamera.tag = "MainCamera";
                fpsCamera.nearClipPlane = 0.03f;
                fpsCamera.farClipPlane = 350f;
                var urpCam = fpsCamera.GetComponent<UniversalAdditionalCameraData>()
                          ?? fpsCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urpCam.renderPostProcessing = true;
            }

            // Ensure single active AudioListener
            var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (listeners.Length > 1 && fpsCamera != null)
            {
                var myListener = fpsCamera.GetComponent<AudioListener>();
                foreach (var l in listeners)
                {
                    if (l != myListener) l.enabled = false;
                }
            }

            _sparksPrefab = Resources.Load<GameObject>("VFX/SparksEffect");
            if (tracerMaterial == null)
                tracerMaterial = Resources.Load<Material>("Materials/Tac_WeaponReticle");
        }

        private void OnEnable()
        {
            FPSWeapon.OnGlobalShotFired += HandleWeaponShotFired;
            SubscribeInput(true);
        }

        private void Start()
        {
            SubscribeInput(true);
            SyncCameraTierFlags();
        }

        private void OnDisable()
        {
            FPSWeapon.OnGlobalShotFired -= HandleWeaponShotFired;
            SubscribeInput(false);
        }

        private void OnDestroy()
        {
            if (_scopeRt != null)
            {
                _scopeRt.Release();
                Destroy(_scopeRt);
            }
            if (_scopeLensMat != null) Destroy(_scopeLensMat);
        }

        private void SubscribeInput(bool subscribe)
        {
            var hub = FPSInputHub.Instance;
            if (hub == null) return;

            hub.OnFirePressed -= HandleFirePressed;
            hub.OnReloadPressed -= HandleReloadPressed;
            hub.OnSwapWeaponPressed -= HandleSwapPressed;
            hub.OnJumpPressed -= HandleJumpPressed;
            hub.OnInspectPressed -= HandleInspectPressed;
            hub.OnGrenadePressed -= HandleGrenadePressed;
            hub.OnToggleSuppressorPressed -= HandleFireModePressed;

            if (!subscribe) return;

            hub.OnFirePressed += HandleFirePressed;
            hub.OnReloadPressed += HandleReloadPressed;
            hub.OnSwapWeaponPressed += HandleSwapPressed;
            hub.OnJumpPressed += HandleJumpPressed;
            hub.OnInspectPressed += HandleInspectPressed;
            hub.OnGrenadePressed += HandleGrenadePressed;
            hub.OnToggleSuppressorPressed += HandleFireModePressed;
        }

        public void ApplyVisualSettings(float fov, float adsSensMult)
        {
            _baseFov = Mathf.Clamp(fov, 56f, 92f);
            _adsSensMultiplier = Mathf.Clamp(adsSensMult, 0.25f, 1.0f);
            if (fpsCamera != null && AdsBlend < 0.05f)
                fpsCamera.fieldOfView = _baseFov;
        }

        public void SyncCameraTierFlags()
        {
            if (fpsCamera == null) return;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            fpsCamera.allowHDR = urp != null && urp.supportsHDR;
            fpsCamera.allowMSAA = urp != null && urp.msaaSampleCount > 1;
            var camData = fpsCamera.GetUniversalAdditionalCameraData();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        private void Update()
        {
            UpdateTracerPool();

            var hub = FPSInputHub.Instance;
            if (fpsPlayer != null && hub != null && Time.timeScale > 0.001f)
            {
                Vector2 move = hub.MoveInput;
                float sensScale = Mathf.Lerp(1f, _adsSensMultiplier, AdsBlend);
                Vector2 look = hub.LookDelta * (sensScale * 1.15f);

                bool aiming = hub.IsAiming;
                if (aiming && !_wasAiming)
                    TacticalHapticsManager.Instance?.TriggerADSEnter(false);
                _wasAiming = aiming;

                bool sprinting = hub.IsSprinting && !aiming && move.y > 0.35f;
                if (sprinting) _sprintTimer += Time.deltaTime;
                else _sprintTimer = 0f;
                bool tacSprinting = sprinting && _sprintTimer > 0.45f;

                if (_wasFiring && !hub.IsFiring)
                    HandleFireReleased();
                _wasFiring = hub.IsFiring;

                _crouchBlend = Mathf.MoveTowards(_crouchBlend, hub.IsCrouching ? 1f : 0f, Time.deltaTime * 6.5f);
                _leanBlend = Mathf.MoveTowards(_leanBlend, hub.LeanInput, Time.deltaTime * 8.0f);

                if (hub.IsCrouching)
                {
                    sprinting = false;
                    tacSprinting = false;
                    move *= 0.65f;
                }

                fpsPlayer.SetExternalInput(move, look, aiming, sprinting, tacSprinting);
            }

            if (_isVaulting && characterController != null)
            {
                _vaultTimer += Time.deltaTime / Mathf.Max(0.15f, _vaultDuration);
                float t = Mathf.Clamp01(_vaultTimer);
                float smooth = t * t * (3f - 2f * t);
                Vector3 nextPos = Vector3.Lerp(_vaultStartPos, _vaultEndPos, smooth);
                nextPos.y += Mathf.Sin(t * Mathf.PI) * 0.28f;
                characterController.Move(nextPos - transform.position);
                if (t >= 1f) _isVaulting = false;
            }
            else if (characterController != null && Time.timeScale > 0.001f)
            {
                float targetH = Mathf.Lerp(1.78f, 1.12f, _crouchBlend);
                characterController.height = targetH;
                characterController.center = new Vector3(0f, targetH * 0.5f, 0f);

                if (characterController.isGrounded && _verticalVel < 0f)
                    _verticalVel = -2.2f;
                _verticalVel += -22f * Time.deltaTime;
                characterController.Move(new Vector3(0f, _verticalVel * Time.deltaTime, 0f));
            }

            PushHudIfChanged();
            UpdatePipScope();
        }

        private void EnsurePipScopeRig()
        {
            if (_scopeCam != null || fpsCamera == null) return;
            _scopeRt = new RenderTexture(512, 512, 16, RenderTextureFormat.Default);
            _scopeRt.name = "BREACHLINE_ScopeRT";
            _scopeRt.Create();

            var camGo = new GameObject("PIP_ScopeCamera");
            camGo.transform.SetParent(fpsCamera.transform, false);
            _scopeCam = camGo.AddComponent<Camera>();
            _scopeCam.fieldOfView = 18f;
            _scopeCam.nearClipPlane = 0.05f;
            _scopeCam.farClipPlane = 300f;
            _scopeCam.cullingMask = fpsCamera.cullingMask & ~LayerMask.GetMask("Weapon");
            _scopeCam.allowHDR = fpsCamera.allowHDR;
            _scopeCam.allowMSAA = false;
            _scopeCam.targetTexture = _scopeRt;
            _scopeCam.enabled = false;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null && tracerMaterial != null) unlit = tracerMaterial.shader;
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("UI/Default");
            if (unlit == null) return;

            _scopeLensMat = new Material(unlit);
            if (_scopeLensMat.HasProperty("_BaseMap")) _scopeLensMat.SetTexture("_BaseMap", _scopeRt);
            if (_scopeLensMat.HasProperty("_MainTex")) _scopeLensMat.SetTexture("_MainTex", _scopeRt);
            if (_scopeLensMat.HasProperty("_BaseColor")) _scopeLensMat.SetColor("_BaseColor", Color.white);
            if (_scopeLensMat.HasProperty("_Color")) _scopeLensMat.SetColor("_Color", Color.white);
        }

        private void UpdatePipScope()
        {
            if (fpsPlayer == null || fpsCamera == null) return;
            FPSWeapon wep = fpsPlayer.GetActiveWeapon();
            if (wep != _lastScopeWeapon)
            {
                _lastScopeWeapon = wep;
                _hasActiveScope = false;
                if (wep != null)
                {
                    EnsurePipScopeRig();
                    string wepUpper = wep.name.ToUpperInvariant();
                    bool isMgx5 = wepUpper.Contains("MGX5");
                    foreach (var r in wep.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        bool changed = false;
                        string rName = r.name.ToLowerInvariant();
                        for (int i = 0; i < mats.Length; i++)
                        {
                            Material m = mats[i];
                            string mName = m != null ? m.name.ToLowerInvariant() : string.Empty;
                            bool nameMatch = mName.Contains("lens") || mName.Contains("glass") || mName.Contains("scope") || mName.Contains("optic") || mName.Contains("sight") || mName.Contains("reticle")
                                             || rName.Contains("lens") || rName.Contains("glass") || rName.Contains("scope") || rName.Contains("optic");
                            if (_scopeLensMat != null && (nameMatch || (isMgx5 && mats.Length >= 2 && i == 1)))
                            {
                                mats[i] = _scopeLensMat;
                                changed = true;
                                _hasActiveScope = true;
                            }
                        }
                        if (changed) r.sharedMaterials = mats;
                    }
                }
            }

            if (_scopeCam != null)
            {
                bool active = _hasActiveScope && AdsBlend > 0.15f;
                _scopeCam.enabled = active;
                if (active && wep != null)
                {
                    Vector3 origin = wep.aimPoint != null ? wep.aimPoint.position : fpsCamera.transform.position;
                    _scopeCam.transform.position = origin + fpsCamera.transform.forward * 0.28f;
                    _scopeCam.transform.rotation = fpsCamera.transform.rotation;
                }
            }
        }

        private void HandleFirePressed() => fpsPlayer?.TriggerFirePressed();
        private void HandleFireReleased() => fpsPlayer?.TriggerFireReleased();
        private void HandleReloadPressed()
        {
            fpsPlayer?.TriggerReload();
            TacticalHapticsManager.Instance?.TriggerReloadBeat();
        }
        private void HandleSwapPressed() => fpsPlayer?.TriggerChangeWeapon();
        private void HandleInspectPressed() => fpsPlayer?.TriggerInspect();
        private void HandleGrenadePressed()
        {
            if (fpsPlayer == null || fpsCamera == null || Time.time < _nextGrenadeTime) return;
            _nextGrenadeTime = Time.time + 1.6f;
            fpsPlayer.TriggerThrowGrenade();
            StartCoroutine(SpawnGrenadeDelayed(0.28f));
        }

        private System.Collections.IEnumerator SpawnGrenadeDelayed(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (fpsCamera == null) yield break;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FragGrenade";
            go.transform.position = fpsCamera.transform.position + fpsCamera.transform.forward * 0.55f;
            go.transform.localScale = Vector3.one * 0.09f;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.45f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearVelocity = fpsCamera.transform.forward * 16.5f + Vector3.up * 3.8f;
            var proj = go.AddComponent<BreachlineExplosiveProjectile>();
            proj.Init(this, isRocket: false, fuseSeconds: 2.1f, radius: 5.5f, maxDamage: 165f);
        }
        private void HandleFireModePressed()
        {
            fpsPlayer?.TriggerChangeFireMode();
            TacticalHapticsManager.Instance?.TriggerSuppressorClick();
        }

        private void LateUpdate()
        {
            if (fpsPlayer == null || Time.timeScale <= 0.001f) return;
            float crouchY = -0.52f * _crouchBlend;
            float leanX = 0.22f * _leanBlend;
            float leanRoll = -10f * _leanBlend;
            float vaultDip = _isVaulting ? Mathf.Sin(Mathf.Clamp01(_vaultTimer) * Mathf.PI) * -0.08f : 0f;

            if (Mathf.Abs(crouchY) > 0.001f || Mathf.Abs(leanX) > 0.001f || Mathf.Abs(vaultDip) > 0.001f)
                fpsPlayer.transform.localPosition += new Vector3(leanX, crouchY + vaultDip, 0f);

            if (Mathf.Abs(leanRoll) > 0.05f)
                fpsPlayer.transform.localRotation *= Quaternion.Euler(0f, 0f, leanRoll);
        }

        private void HandleJumpPressed()
        {
            if (_isVaulting || (_motionWarping != null && _motionWarping.IsActive())) return;
            if (TryMotionWarpOrVault()) return;

            if (characterController != null && characterController.isGrounded)
            {
                _verticalVel = 5.6f;
                fpsPlayer?.TriggerJump();
            }
        }

        private bool TryMotionWarpOrVault()
        {
            if (characterController == null || !characterController.isGrounded) return false;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) return false;
            fwd.Normalize();

            Vector3 waistOrigin = transform.position + Vector3.up * 0.65f;
            if (!Physics.Raycast(waistOrigin, fwd, out RaycastHit frontHit, 1.55f, hitMask, QueryTriggerInteraction.Ignore))
                return false;

            if (_motionWarping != null && _motionWarping.Interact(frontHit.collider.gameObject))
                return true;

            Vector3 topProbe = frontHit.point + fwd * 0.45f + Vector3.up * 1.45f;
            if (Physics.Raycast(topProbe, Vector3.down, out RaycastHit topHit, 1.55f, hitMask, QueryTriggerInteraction.Ignore))
            {
                float heightDelta = topHit.point.y - transform.position.y;
                if (heightDelta >= 0.40f && heightDelta <= 1.55f)
                {
                    if (!Physics.CapsuleCast(topHit.point + Vector3.up * 0.35f, topHit.point + Vector3.up * 1.45f,
                        characterController.radius * 0.9f, fwd, 0.25f, hitMask, QueryTriggerInteraction.Ignore))
                    {
                        _isVaulting = true;
                        _vaultTimer = 0f;
                        _vaultStartPos = transform.position;
                        _vaultEndPos = topHit.point + fwd * 0.35f + Vector3.up * 0.04f;
                        _verticalVel = 0f;
                        TacticalHapticsManager.Instance?.TriggerUIMicroClick();
                        return true;
                    }
                }
            }
            return false;
        }

        private void PushHudIfChanged()
        {
            if (fpsPlayer == null || FPSTouchHUD.Instance == null) return;
            FPSWeapon wep = fpsPlayer.GetActiveWeapon();
            if (wep == null) return;

            string rawName = wep.name.Replace("(Clone)", "").Trim().ToUpperInvariant();
            int ammo = wep.GetActiveAmmo();
            int maxAmmo = wep.GetMaxAmmo();
            bool reloading = wep.IsReloading;
            FireMode fm = wep.ActiveFireMode;

            if (rawName != _lastHudWeapon || ammo != _lastHudAmmo || reloading != _lastHudReloading || fm != _lastHudFireMode)
            {
                _lastHudWeapon = rawName;
                _lastHudAmmo = ammo;
                _lastHudReloading = reloading;
                _lastHudFireMode = fm;

                WeaponCategory cat = InferCategory(rawName);
                FPSTouchHUD.Instance.UpdateWeaponReadout(
                    $"{rawName} [{(fm == FireMode.Auto ? "AUTO" : "SEMI")}]",
                    ammo,
                    maxAmmo * 4,
                    suppressed: false,
                    reloading: reloading,
                    category: cat);
            }
        }

        private static WeaponCategory InferCategory(string n)
        {
            if (n.Contains("M1911") || n.Contains("X18") || n.Contains("DGL") || n.Contains("VIPER") || n.Contains("KOLIBRI"))
                return WeaponCategory.Sidearm;
            if (n.Contains("MPS5") || n.Contains("PDW") || n.Contains("STRIKER"))
                return WeaponCategory.SMG;
            if (n.Contains("DRAKE") || n.Contains("KXG"))
                return WeaponCategory.Shotgun;
            if (n.Contains("L96") || n.Contains("KAR98") || n.Contains("SVD") || n.Contains("MK14"))
                return WeaponCategory.Marksman;
            return WeaponCategory.Carbine;
        }

        private void HandleWeaponShotFired(FPSWeapon weapon)
        {
            if (weapon == null || fpsCamera == null) return;

            string wName = weapon.name.ToUpperInvariant();
            WeaponCategory cat = InferCategory(wName);
            int pellets = cat == WeaponCategory.Shotgun ? 8 : 1;
            float dmg = cat == WeaponCategory.Marksman ? 68f : (cat == WeaponCategory.Shotgun ? 18f : (cat == WeaponCategory.Sidearm ? 34f : 32f));
            int penPower = cat == WeaponCategory.Marksman ? 3 : (cat == WeaponCategory.Carbine ? 2 : 1);
            float spread = Mathf.Lerp(cat == WeaponCategory.Shotgun ? 4.8f : 1.6f, cat == WeaponCategory.Shotgun ? 2.6f : 0.12f, AdsBlend);

            Vector3 muzzleStart = weapon.aimPoint != null
                ? weapon.aimPoint.position + fpsCamera.transform.forward * 0.25f
                : fpsCamera.transform.position + fpsCamera.transform.forward * 0.45f;

            if (wName.Contains("RPG"))
            {
                var rocketGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rocketGo.name = "RPG_Rocket";
                Destroy(rocketGo.GetComponent<Collider>());
                rocketGo.transform.position = muzzleStart;
                rocketGo.transform.rotation = fpsCamera.transform.rotation;
                rocketGo.transform.localScale = new Vector3(0.08f, 0.08f, 0.24f);
                var proj = rocketGo.AddComponent<BreachlineExplosiveProjectile>();
                proj.Init(this, isRocket: true, fuseSeconds: 4.5f, radius: 6.5f, maxDamage: 220f, hitMask: hitMask);
            }
            else
            {
                for (int p = 0; p < pellets; p++)
                    FireBallisticRay(muzzleStart, dmg, spread, penPower);
            }

            FPSTouchHUD.Instance?.PulseCrosshairFire();
            TacticalHapticsManager.Instance?.TriggerWeaponFire(cat, false, weapon.weaponSettings != null ? weapon.weaponSettings.fireRate : 600f);
            AINoiseSystem.EmitNoise(transform.position, 28f, gameObject);
            MissionManager.Instance?.RegisterShotFired();
        }

        private void FireBallisticRay(Vector3 muzzleStart, float damage, float spreadDeg, int penPower)
        {
            Vector3 dir = fpsCamera.transform.forward;
            if (spreadDeg > 0.01f)
            {
                Vector2 rand = Random.insideUnitCircle * spreadDeg;
                dir = (fpsCamera.transform.rotation * Quaternion.Euler(rand.y, rand.x, 0f)) * Vector3.forward;
            }

            Ray ray = new Ray(fpsCamera.transform.position, dir);
            int hitCount = Physics.RaycastNonAlloc(ray, _rayBuffer, 260f, hitMask, QueryTriggerInteraction.Ignore);
            if (hitCount <= 0)
            {
                SpawnTracer(muzzleStart, ray.origin + dir * 45f);
                return;
            }

            for (int i = 0; i < hitCount - 1; i++)
            {
                for (int j = i + 1; j < hitCount; j++)
                {
                    if (_rayBuffer[j].distance < _rayBuffer[i].distance)
                    {
                        RaycastHit tmp = _rayBuffer[i];
                        _rayBuffer[i] = _rayBuffer[j];
                        _rayBuffer[j] = tmp;
                    }
                }
            }

            Vector3 tracerEnd = _rayBuffer[0].point;
            float remainingDmg = damage;
            int remainingPen = penPower;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _rayBuffer[i];
                tracerEnd = hit.point;

                var hitZone = hit.collider.GetComponent<HitZone>();
                if (hitZone != null && hitZone.ForwardDamage(remainingDmg, hit.point, hit.normal, dir, gameObject))
                {
                    var aiOwner = hit.collider.GetComponentInParent<TacticalAI>();
                    bool killed = aiOwner != null && !aiOwner.IsAlive;
                    bool crit = hitZone.ZoneType == HitZoneType.Head || killed;
                    FPSTouchHUD.Instance?.ShowHitMarker(crit);
                    TacticalHapticsManager.Instance?.TriggerHitConfirm(crit);
                    MissionManager.Instance?.RegisterHit(hitZone.ZoneType == HitZoneType.Head);
                    audioManager?.PlayBulletImpact(hit.point);
                    break;
                }

                var dmgTarget = hit.collider.GetComponentInParent<IDamageable>();
                if (dmgTarget != null)
                {
                    dmgTarget.ApplyDamage(remainingDmg, hit.point, hit.normal, dir, HitZoneType.Torso, gameObject);
                    var aiOwner = hit.collider.GetComponentInParent<TacticalAI>();
                    bool killed = aiOwner != null && !aiOwner.IsAlive;
                    FPSTouchHUD.Instance?.ShowHitMarker(killed);
                    TacticalHapticsManager.Instance?.TriggerHitConfirm(killed);
                    MissionManager.Instance?.RegisterHit(false);
                    audioManager?.PlayBulletImpact(hit.point);
                    break;
                }

                SpawnDecal(hit.point, hit.normal);
                SpawnImpactSparks(hit.point, hit.normal);
                audioManager?.PlayBulletImpact(hit.point);

                var surf = hit.collider.GetComponent<SurfaceTag>();
                int res = surf != null ? surf.PenetrationCost : 3;
                if (remainingPen >= res && res > 0)
                {
                    remainingPen -= res;
                    remainingDmg *= 0.62f;
                    continue;
                }
                break;
            }

            TacticalAI.BroadcastNearMiss(ray.origin, dir, Vector3.Distance(ray.origin, tracerEnd), gameObject);
            SpawnTracer(muzzleStart, tracerEnd);
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            LineRenderer lr = _tracerPool[_tracerCursor];
            if (lr == null)
            {
                var go = new GameObject($"Tracer_{_tracerCursor}");
                go.transform.SetParent(transform, true);
                lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.012f;
                lr.endWidth = 0.004f;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.useWorldSpace = true;
                if (tracerMaterial != null) lr.sharedMaterial = tracerMaterial;
                _tracerPool[_tracerCursor] = lr;
            }

            _tracerEndTimes[_tracerCursor] = Time.time + 0.06f;
            _tracerStartCols[_tracerCursor] = new Color(1f, 0.85f, 0.55f, 0.9f);
            _tracerEndCols[_tracerCursor] = new Color(1f, 0.85f, 0.55f, 0.3f);
            _tracerCursor = (_tracerCursor + 1) % MaxTracers;

            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            if (!lr.gameObject.activeSelf) lr.gameObject.SetActive(true);
        }

        private void UpdateTracerPool()
        {
            float now = Time.time;
            for (int i = 0; i < MaxTracers; i++)
            {
                LineRenderer lr = _tracerPool[i];
                if (lr == null || !lr.gameObject.activeSelf) continue;
                float rem = _tracerEndTimes[i] - now;
                if (rem <= 0f) { lr.gameObject.SetActive(false); continue; }
                float a = Mathf.Clamp01(rem / 0.06f);
                Color sc = _tracerStartCols[i], ec = _tracerEndCols[i];
                lr.startColor = new Color(sc.r, sc.g, sc.b, sc.a * a);
                lr.endColor = new Color(ec.r, ec.g, ec.b, ec.a * a);
            }
        }

        private void SpawnDecal(Vector3 point, Vector3 normal)
        {
            if (bulletDecalMaterial == null) return;
            GameObject decal = null;
            while (_decalPool.Count >= MaxDecals && decal == null) decal = _decalPool.Dequeue();
            if (decal == null)
            {
                decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
                decal.name = "BulletDecal";
                Destroy(decal.GetComponent<Collider>());
                var rend = decal.GetComponent<Renderer>();
                rend.sharedMaterial = bulletDecalMaterial;
                rend.shadowCastingMode = ShadowCastingMode.Off;
            }
            decal.transform.position = point + normal * 0.008f;
            decal.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            decal.transform.localScale = Vector3.one * Random.Range(0.08f, 0.13f);
            decal.SetActive(true);
            _decalPool.Enqueue(decal);
        }

        private void SpawnImpactSparks(Vector3 point, Vector3 normal)
        {
            if (_sparksPrefab == null) return;
            if (GameSettingsManager.Instance != null && GameSettingsManager.Instance.FxDensity == 0) return;
            int slot = _sparkCursor;
            _sparkCursor = (_sparkCursor + 1) % MaxSparks;

            GameObject fx = _sparkRing[slot];
            if (fx == null)
            {
                fx = Instantiate(_sparksPrefab);
                fx.name = $"BulletSparksFX_{slot}";
                foreach (var rend in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                fx.SetActive(false);
                _sparkRing[slot] = fx;
                _sparkPsCache[slot] = fx.GetComponentsInChildren<ParticleSystem>(true);
            }

            fx.transform.SetPositionAndRotation(point + normal * 0.02f, Quaternion.LookRotation(normal));
            if (!fx.activeSelf) fx.SetActive(true);
            ParticleSystem[] systems = _sparkPsCache[slot];
            if (systems != null)
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    systems[i].Clear(true);
                    systems[i].Play(true);
                }
            }
        }

        public void TriggerExplosion(Vector3 center, float radius, float maxDamage)
        {
            SpawnImpactSparks(center, Vector3.up);
            audioManager?.PlayGunshot(center, WeaponCategory.Shotgun, suppressed: false);
            AINoiseSystem.EmitNoise(center, 45f, gameObject);
            TacticalHapticsManager.Instance?.TriggerWeaponFire(WeaponCategory.Shotgun, false, 120f);

            int count = Physics.OverlapSphereNonAlloc(center, radius, _blastColliders, hitMask, QueryTriggerInteraction.Ignore);
            var hitParents = new HashSet<IDamageable>();
            for (int i = 0; i < count; i++)
            {
                Collider col = _blastColliders[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget == null || !hitParents.Add(dmgTarget)) continue;

                float dist = Vector3.Distance(center, col.ClosestPoint(center));
                float falloff = Mathf.Clamp01(1f - dist / Mathf.Max(0.5f, radius));
                float dmg = Mathf.Lerp(maxDamage * 0.25f, maxDamage, falloff);
                Vector3 dir = (col.bounds.center - center).normalized;
                dmgTarget.ApplyDamage(dmg, col.bounds.center, -dir, dir, HitZoneType.Torso, gameObject);
                FPSTouchHUD.Instance?.ShowHitMarker(true);
                MissionManager.Instance?.RegisterHit(false);
            }
        }
    }

    internal sealed class BreachlineExplosiveProjectile : MonoBehaviour
    {
        private BreachlineKinemationPlayerBridge _owner;
        private bool _isRocket;
        private float _fuseRemaining;
        private float _radius;
        private float _maxDamage;
        private LayerMask _hitMask;
        private bool _detonated;

        public void Init(BreachlineKinemationPlayerBridge owner, bool isRocket, float fuseSeconds, float radius, float maxDamage, LayerMask hitMask = default)
        {
            _owner = owner;
            _isRocket = isRocket;
            _fuseRemaining = fuseSeconds;
            _radius = radius;
            _maxDamage = maxDamage;
            _hitMask = hitMask;
        }

        private void Update()
        {
            if (_detonated) return;
            _fuseRemaining -= Time.deltaTime;
            if (_isRocket)
            {
                float step = 42f * Time.deltaTime;
                if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, step, _hitMask, QueryTriggerInteraction.Ignore))
                {
                    Detonate(hit.point + hit.normal * 0.08f);
                    return;
                }
                transform.position += transform.forward * step;
            }
            if (_fuseRemaining <= 0f)
                Detonate(transform.position);
        }

        private void Detonate(Vector3 pos)
        {
            if (_detonated) return;
            _detonated = true;
            if (_owner != null)
                _owner.TriggerExplosion(pos, _radius, _maxDamage);
            Destroy(gameObject);
        }
    }
}
