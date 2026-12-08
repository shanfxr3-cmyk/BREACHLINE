using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GTA.Mobile;

namespace TacticalFPS
{
    /// <summary>
    /// Manages the tactical weapon arsenal (ScriptableObjects), deterministic recoil patterns,
    /// simple multi-hit penetration, HitZone damage, toggleable suppressors, and ADS optics.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class WeaponController : MonoBehaviour
    {
        [Header("Loadout")]
        [SerializeField] private WeaponConfig[] arsenal;
        [SerializeField] private GameObject[] bundledWeaponPrefabs;
        [SerializeField] private FPSController fpsController;
        [SerializeField] private TacticalAudioManager audioManager;

        [Header("VFX Materials")]
        [SerializeField] private Material defaultWeaponMaterial;
        [SerializeField] private Material muzzleFlashMaterial;
        [SerializeField] private Material tracerMaterial;
        [SerializeField] private Material bulletDecalMaterial;

        [SerializeField] private LayerMask hitMask = ~0;

        private struct WeaponRuntimeState
        {
            public int Mag;
            public int Reserve;
            public bool Suppressed;
            public WeaponViewInstance View;
        }

        private WeaponRuntimeState[] _states;
        private int _equippedIndex;
        private float _nextFireTime;
        private bool _isReloading;
        private int _recoilStep;
        private float _lastShotTime;
        private float _flashTimer;
        private bool _triggerReleasedSinceShot = true;

        private readonly RaycastHit[] _rayBuffer = new RaycastHit[16];
        private readonly Queue<GameObject> _decalPool = new Queue<GameObject>();
        private readonly Queue<GameObject> _sparkPool = new Queue<GameObject>();
        private GameObject _sparksPrefab;
        private const int MaxDecals = 36;
        private const int MaxSparks = 4;

        public WeaponConfig CurrentConfig => (arsenal != null && arsenal.Length > 0 && _equippedIndex >= 0 && _equippedIndex < arsenal.Length) ? arsenal[_equippedIndex] : null;
        private WeaponViewInstance ActiveView => (_states != null && _equippedIndex >= 0 && _equippedIndex < _states.Length) ? _states[_equippedIndex].View : null;
        public Transform ActiveWeaponRoot => ActiveView?.Root != null ? ActiveView.Root.transform : null;
        public Transform ActiveGripPoint => ActiveView?.GripPoint;
        public Transform ActiveSupportPoint => ActiveView?.SupportPoint;
        public Transform ActiveSightPoint => ActiveView?.SightPoint;
        public float CurrentAdsFov => CurrentConfig != null ? CurrentConfig.adsFov : 52f;

        private static WeaponController _activeInstance;

        private void Awake()
        {
            _activeInstance = this;
            int exclude = LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            hitMask &= ~exclude;
        }

        private void OnDestroy()
        {
            if (_activeInstance == this) _activeInstance = null;
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnFirePressed -= HandleFirePressed;
                FPSInputHub.Instance.OnReloadPressed -= HandleReloadPressed;
                FPSInputHub.Instance.OnSwapWeaponPressed -= CycleWeapon;
                FPSInputHub.Instance.OnSelectWeaponIndex -= EquipIndex;
                FPSInputHub.Instance.OnToggleSuppressorPressed -= ToggleSuppressor;
            }
        }

        public static void SpawnWorldTracer(Vector3 start, Vector3 end, Color startColor, Color endColor)
        {
            _activeInstance?.SpawnTracer(start, end, startColor, endColor);
        }

        private void Start()
        {
            if (fpsController == null) fpsController = GetComponentInParent<FPSController>();
            if (fpsController == null) fpsController = FindFirstObjectByType<FPSController>();
            if (audioManager == null) audioManager = FindFirstObjectByType<TacticalAudioManager>();

            _sparksPrefab = Resources.Load<GameObject>("VFX/SparksEffect");
            EnsureSparkSlot(0);
            EnsureArsenalLoaded();
            BuildArsenalViews();

            int defaultIdx = 0;
            if (arsenal != null)
            {
                for (int i = 0; i < arsenal.Length; i++)
                {
                    if (arsenal[i] != null && arsenal[i].category == WeaponCategory.Carbine)
                    {
                        defaultIdx = i;
                        break;
                    }
                }
            }
            EquipIndex(defaultIdx);

            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnFirePressed += HandleFirePressed;
                FPSInputHub.Instance.OnReloadPressed += HandleReloadPressed;
                FPSInputHub.Instance.OnSwapWeaponPressed += CycleWeapon;
                FPSInputHub.Instance.OnSelectWeaponIndex += EquipIndex;
                FPSInputHub.Instance.OnToggleSuppressorPressed += ToggleSuppressor;
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _isReloading = false;
        }

        private void EnsureArsenalLoaded()
        {
            if (arsenal != null && arsenal.Length > 0) return;

            var loaded = Resources.LoadAll<WeaponConfig>("Weapons");
            if (loaded != null && loaded.Length > 0)
            {
                arsenal = loaded;
                return;
            }

            // Runtime fallback so even an empty scene still has all 5 fictional weapons
            arsenal = new[]
            {
                CreateFallbackConfig("kestrel9", "KESTREL-9", WeaponCategory.Sidearm, WeaponFireMode.Semi, 32f, 380f, 1, 15, 90, 1, OpticType.Iron, 52f),
                CreateFallbackConfig("viper45", "VIPER-45", WeaponCategory.SMG, WeaponFireMode.Auto, 24f, 780f, 1, 30, 150, 1, OpticType.Reflex, 48f),
                CreateFallbackConfig("m47carbine", "M47-CARBINE", WeaponCategory.Carbine, WeaponFireMode.Auto, 34f, 680f, 1, 30, 150, 2, OpticType.Reflex, 46f),
                CreateFallbackConfig("sable12", "SABLE-12", WeaponCategory.Shotgun, WeaponFireMode.Shotgun, 18f, 110f, 8, 8, 48, 1, OpticType.Iron, 52f),
                CreateFallbackConfig("valkyrie762", "VALKYRIE-762", WeaponCategory.Marksman, WeaponFireMode.Semi, 64f, 240f, 1, 20, 80, 3, OpticType.Magnified2x, 30f),
            };
        }

        private static WeaponConfig CreateFallbackConfig(
            string id, string name, WeaponCategory cat, WeaponFireMode mode,
            float dmg, float rpm, int pellets, int mag, int reserve, int pen, OpticType optic, float adsFov)
        {
            var cfg = ScriptableObject.CreateInstance<WeaponConfig>();
            cfg.weaponId = id;
            cfg.displayName = name;
            cfg.category = cat;
            cfg.fireMode = mode;
            cfg.baseDamage = dmg;
            cfg.rpm = rpm;
            cfg.pellets = pellets;
            cfg.magazineSize = mag;
            cfg.reserveAmmoMax = reserve;
            cfg.penetrationPower = pen;
            cfg.opticType = optic;
            cfg.adsFov = adsFov;
            cfg.receiverLength = cat == WeaponCategory.Sidearm ? 0.18f : 0.28f;
            cfg.barrelLength = cat == WeaponCategory.Sidearm ? 0.11f : (cat == WeaponCategory.Marksman ? 0.34f : 0.24f);
            cfg.supportLocalPos = cat == WeaponCategory.Sidearm ? new Vector3(0f, -0.055f, -0.03f) : new Vector3(0f, -0.03f, 0.22f);
            cfg.sightLocalPos = new Vector3(0f, optic == OpticType.Iron ? 0.044f : 0.055f, -0.02f);
            cfg.muzzleLocalPos = new Vector3(0f, 0.02f, cfg.receiverLength * 0.5f + cfg.barrelLength);
            return cfg;
        }

        private const int MaxTracers = 16;
        private readonly LineRenderer[] _tracerPool = new LineRenderer[MaxTracers];
        private readonly float[] _tracerEndTimes = new float[MaxTracers];
        private readonly Color[] _tracerStartCols = new Color[MaxTracers];
        private readonly Color[] _tracerEndCols = new Color[MaxTracers];
        private int _tracerCursor;
        private readonly GameObject[] _sparkRing = new GameObject[MaxSparks];
        private readonly ParticleSystem[][] _sparkPsCache = new ParticleSystem[MaxSparks][];
        private int _sparkCursor;
        private float _reloadCompleteTime;
        private int _reloadingIndex = -1;
        private LineRenderer _peqLaserLine;
        private GameObject _peqLaserDot;
        private int _laserMask;

        private void BuildArsenalViews()
        {
            Transform aimRoot = fpsController != null ? fpsController.AimRoot : transform;
            _states = new WeaponRuntimeState[arsenal.Length];

            for (int i = 0; i < arsenal.Length; i++)
            {
                WeaponConfig cfg = arsenal[i];
                GameObject bundled = bundledWeaponPrefabs != null && i < bundledWeaponPrefabs.Length ? bundledWeaponPrefabs[i] : null;
                WeaponViewInstance view = WeaponViewFactory.BuildView(cfg, aimRoot, muzzleFlashMaterial, bundled, defaultWeaponMaterial);
                view.Root.SetActive(false);

                _states[i] = new WeaponRuntimeState
                {
                    Mag = cfg.magazineSize,
                    Reserve = cfg.reserveAmmoMax,
                    Suppressed = cfg.supportsSuppressor && cfg.startSuppressed,
                    View = view
                };
            }
        }

        public void EquipIndex(int idx)
        {
            if (_states == null || _states.Length == 0) return;
            _isReloading = false;
            _reloadingIndex = -1;

            _equippedIndex = ((idx % _states.Length) + _states.Length) % _states.Length;
            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i].View?.Root != null)
                    _states[i].View.Root.SetActive(i == _equippedIndex);
            }
            _recoilStep = 0;
            fpsController?.NotifyDrawTilt();
            PushHUD();
        }

        public void CycleWeapon() => EquipIndex(_equippedIndex + 1);

        public void ToggleSuppressor()
        {
            WeaponConfig cfg = CurrentConfig;
            if (cfg == null || !cfg.supportsSuppressor) return;
            _states[_equippedIndex].Suppressed = !_states[_equippedIndex].Suppressed;
            if (_states[_equippedIndex].View.SuppressorObject != null)
                _states[_equippedIndex].View.SuppressorObject.SetActive(_states[_equippedIndex].Suppressed);
            TacticalHapticsManager.Instance?.TriggerSuppressorClick();
            PushHUD();
        }

        private void Update()
        {
            UpdateMuzzleFlashTimer();
            UpdateTracerPool();

            if (_isReloading && Time.time >= _reloadCompleteTime)
            {
                CompleteReload();
            }

            var input = FPSInputHub.Instance;
            if (input == null) return;

            if (!input.IsFiring)
            {
                _triggerReleasedSinceShot = true;
                return;
            }

            WeaponConfig cfg = CurrentConfig;
            if (cfg == null) return;

            if (cfg.fireMode == WeaponFireMode.Auto && Time.time >= _nextFireTime)
            {
                TryFire();
            }
            else if (cfg.fireMode != WeaponFireMode.Auto && _triggerReleasedSinceShot && Time.time >= _nextFireTime)
            {
                TryFire();
            }
        }

        private void HandleFirePressed()
        {
            TryFire();
        }

        private void BeginReload()
        {
            if (_isReloading || CurrentConfig == null) return;
            _isReloading = true;
            _reloadingIndex = _equippedIndex;
            _reloadCompleteTime = Time.time + CurrentConfig.reloadDuration;
            fpsController?.NotifyReloadTilt(CurrentConfig.reloadDuration);
            audioManager?.PlayReload(transform.position);
            TacticalHapticsManager.Instance?.TriggerReloadBeat();
            PushHUD();
        }

        private void HandleReloadPressed()
        {
            if (_isReloading || CurrentConfig == null) return;
            ref var state = ref _states[_equippedIndex];
            if (state.Mag >= CurrentConfig.magazineSize || state.Reserve <= 0) return;
            BeginReload();
        }

        private void TryFire()
        {
            WeaponConfig cfg = CurrentConfig;
            if (cfg == null || _isReloading || Time.time < _nextFireTime) return;
            if (fpsController != null && fpsController.IsWallLowered) return;

            ref var state = ref _states[_equippedIndex];
            if (state.Mag <= 0)
            {
                if (state.Reserve > 0) BeginReload();
                return;
            }

            _triggerReleasedSinceShot = false;
            _nextFireTime = Time.time + (60f / Mathf.Max(30f, cfg.rpm));
            state.Mag--;

            if (Time.time - _lastShotTime > cfg.recoilPatternResetSeconds)
                _recoilStep = 0;
            _lastShotTime = Time.time;

            float dmg = cfg.baseDamage * (state.Suppressed ? cfg.suppressedDamageMultiplier : 1f);
            float spread = fpsController != null
                ? Mathf.Lerp(cfg.hipSpreadDeg, cfg.adsSpreadDeg, fpsController.AdsBlend)
                : cfg.hipSpreadDeg;

            for (int p = 0; p < Mathf.Max(1, cfg.pellets); p++)
            {
                FireBallisticRay(cfg, dmg, spread);
            }

            // Recoil pattern kick
            Vector2 patternKick = (cfg.recoilPattern != null && cfg.recoilPattern.Length > 0)
                ? cfg.recoilPattern[_recoilStep % cfg.recoilPattern.Length]
                : new Vector2(0f, 1.5f);
            _recoilStep++;

            float adsDamp = fpsController != null ? Mathf.Lerp(1f, 0.72f, fpsController.AdsBlend) : 1f;
            fpsController?.AddLookKick(patternKick.y * adsDamp, patternKick.x * adsDamp);
            FPSTouchHUD.Instance?.PulseCrosshairFire();
            fpsController?.AddRecoilImpulse(
                new Vector3(0f, 0f, cfg.kickbackPosZ),
                new Vector3(-cfg.kickPitchDeg, UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(-1.4f, 1.4f)));

            TriggerMuzzleVFX(state.View, state.Suppressed);

            Vector3 soundPos = state.View.MuzzlePoint != null ? state.View.MuzzlePoint.position : transform.position;
            audioManager?.PlayGunshot(soundPos, cfg.category, state.Suppressed);
            TacticalHapticsManager.Instance?.TriggerWeaponFire(cfg.category, state.Suppressed, cfg.rpm);

            float noiseRadius = state.Suppressed ? cfg.suppressedNoiseRadius : cfg.unsuppressedNoiseRadius;
            AINoiseSystem.EmitNoise(soundPos, noiseRadius, fpsController != null ? fpsController.gameObject : gameObject);

            MissionManager.Instance?.RegisterShotFired();
            PushHUD();

            if (state.Mag <= 0 && state.Reserve > 0)
                BeginReload();
        }

        private void FireBallisticRay(WeaponConfig cfg, float damage, float spreadDeg)
        {
            Camera cam = fpsController != null ? fpsController.FPSCamera : Camera.main;
            if (cam == null) return;

            Vector3 dir = cam.transform.forward;
            if (spreadDeg > 0.01f)
            {
                Vector2 rand = UnityEngine.Random.insideUnitCircle * spreadDeg;
                dir = (cam.transform.rotation * Quaternion.Euler(rand.y, rand.x, 0f)) * Vector3.forward;
            }

            Ray ray = new Ray(cam.transform.position, dir);
            int hitCount = Physics.RaycastNonAlloc(ray, _rayBuffer, cfg.maxRange, hitMask, QueryTriggerInteraction.Ignore);
            if (hitCount <= 0)
            {
                SpawnTracer(GetMuzzlePos(), ray.origin + ray.direction * 45f);
                return;
            }

            // Sort hits by distance without allocating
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
            float remainingDamage = damage;
            int remainingPen = cfg.penetrationPower;
            GameObject attacker = fpsController != null ? fpsController.gameObject : gameObject;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _rayBuffer[i];
                tracerEnd = hit.point;

                var hitZone = hit.collider.GetComponent<HitZone>();
                if (hitZone != null && hitZone.ForwardDamage(remainingDamage, hit.point, hit.normal, dir, attacker))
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

                var directDamageable = hit.collider.GetComponentInParent<IDamageable>();
                if (directDamageable != null)
                {
                    directDamageable.ApplyDamage(remainingDamage, hit.point, hit.normal, dir, HitZoneType.Torso, attacker);
                    var aiOwner = hit.collider.GetComponentInParent<TacticalAI>();
                    bool killed = aiOwner != null && !aiOwner.IsAlive;
                    FPSTouchHUD.Instance?.ShowHitMarker(killed);
                    TacticalHapticsManager.Instance?.TriggerHitConfirm(killed);
                    MissionManager.Instance?.RegisterHit(false);
                    audioManager?.PlayBulletImpact(hit.point);
                    break;
                }

                // Environment surface hit
                SpawnDecal(hit.point, hit.normal);
                SpawnImpactSparks(hit.point, hit.normal);
                audioManager?.PlayBulletImpact(hit.point);

                // Simple penetration check based on SurfaceTag resistance
                var surface = hit.collider.GetComponent<SurfaceTag>();
                int resistance = surface != null ? surface.PenetrationCost : 3;
                if (remainingPen >= resistance && resistance > 0)
                {
                    remainingPen -= resistance;
                    remainingDamage *= cfg.penetrationDamageRetention;
                    continue;
                }

                break;
            }

            float effectiveDist = Vector3.Distance(ray.origin, tracerEnd);
            TacticalAI.BroadcastNearMiss(ray.origin, dir, effectiveDist, attacker);
            SpawnTracer(GetMuzzlePos(), tracerEnd);
        }

        private Vector3 GetMuzzlePos()
        {
            Transform m = _states[_equippedIndex].View?.MuzzlePoint;
            return m != null ? m.position : transform.position;
        }

        private void TriggerMuzzleVFX(WeaponViewInstance view, bool suppressed)
        {
            _flashTimer = 0.045f;
            if (view.MuzzleFlashRenderer != null)
            {
                view.MuzzleFlashRenderer.enabled = !suppressed;
                view.MuzzleFlashRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            }
            if (view.MuzzleLight != null)
            {
                view.MuzzleLight.enabled = !suppressed;
            }
        }

        private void UpdateMuzzleFlashTimer()
        {
            if (_flashTimer <= 0f) return;
            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f && _states != null)
            {
                var view = _states[_equippedIndex].View;
                if (view?.MuzzleFlashRenderer != null) view.MuzzleFlashRenderer.enabled = false;
                if (view?.MuzzleLight != null) view.MuzzleLight.enabled = false;
            }
        }

        private void UpdateTracerPool()
        {
            float now = Time.time;
            for (int i = 0; i < MaxTracers; i++)
            {
                LineRenderer lr = _tracerPool[i];
                if (lr == null || !lr.gameObject.activeSelf) continue;

                float rem = _tracerEndTimes[i] - now;
                if (rem <= 0f)
                {
                    lr.gameObject.SetActive(false);
                }
                else
                {
                    float a = Mathf.Clamp01(rem / 0.065f);
                    Color sc = _tracerStartCols[i];
                    Color ec = _tracerEndCols[i];
                    lr.startColor = new Color(sc.r, sc.g, sc.b, sc.a * a);
                    lr.endColor = new Color(ec.r, ec.g, ec.b, ec.a * a);
                }
            }
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
            => SpawnTracer(start, end, new Color(1f, 0.85f, 0.55f, 1f), new Color(1f, 0.85f, 0.55f, 0.35f));

        private void SpawnTracer(Vector3 start, Vector3 end, Color startCol, Color endCol)
        {
            LineRenderer lr = _tracerPool[_tracerCursor];
            if (lr == null)
            {
                var go = new GameObject($"Tracer_{_tracerCursor}");
                go.transform.SetParent(transform, true);
                lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.014f;
                lr.endWidth = 0.005f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.useWorldSpace = true;
                if (tracerMaterial != null) lr.sharedMaterial = tracerMaterial;
                _tracerPool[_tracerCursor] = lr;
            }

            _tracerEndTimes[_tracerCursor] = Time.time + 0.065f;
            _tracerStartCols[_tracerCursor] = startCol;
            _tracerEndCols[_tracerCursor] = endCol;
            _tracerCursor = (_tracerCursor + 1) % MaxTracers;

            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startColor = startCol;
            lr.endColor = endCol;
            if (!lr.gameObject.activeSelf)
                lr.gameObject.SetActive(true);
        }

        private void SpawnDecal(Vector3 point, Vector3 normal)
        {
            if (bulletDecalMaterial == null) return;
            GameObject decal = null;
            while (_decalPool.Count >= MaxDecals && decal == null)
                decal = _decalPool.Dequeue();

            if (decal == null)
            {
                decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
                decal.name = "BulletDecal";
                Destroy(decal.GetComponent<Collider>());
                var rend = decal.GetComponent<Renderer>();
                rend.sharedMaterial = bulletDecalMaterial;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            decal.transform.position = point + normal * 0.008f;
            decal.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            decal.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.09f, 0.14f);
            decal.SetActive(true);
            _decalPool.Enqueue(decal);
        }

        private GameObject EnsureSparkSlot(int slot)
        {
            if (_sparksPrefab == null) return null;
            GameObject fx = _sparkRing[slot];
            if (fx == null)
            {
                fx = Instantiate(_sparksPrefab);
                fx.name = $"BulletSparksFX_{slot}";
                foreach (var rend in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.SetActive(false);
                _sparkRing[slot] = fx;
                _sparkPsCache[slot] = fx.GetComponentsInChildren<ParticleSystem>(true);
            }
            return fx;
        }

        private void SpawnImpactSparks(Vector3 point, Vector3 normal)
        {
            if (_sparksPrefab == null) return;
            int slot = _sparkCursor;
            _sparkCursor = (_sparkCursor + 1) % MaxSparks;

            GameObject fx = EnsureSparkSlot(slot);
            if (fx == null) return;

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

        private void CompleteReload()
        {
            if (_states != null && _reloadingIndex >= 0 && _reloadingIndex < _states.Length)
            {
                WeaponConfig cfg = arsenal != null && _reloadingIndex < arsenal.Length ? arsenal[_reloadingIndex] : null;
                if (cfg != null)
                {
                    var state = _states[_reloadingIndex];
                    int needed = cfg.magazineSize - state.Mag;
                    int take = Mathf.Min(needed, state.Reserve);
                    state.Mag += take;
                    state.Reserve -= take;
                    _states[_reloadingIndex] = state;
                }
            }

            _isReloading = false;
            _reloadingIndex = -1;
            PushHUD();
        }

        private void LateUpdate()
        {
            UpdateTacticalLaser();
        }

        private void EnsureTacticalLaser()
        {
            if (_peqLaserLine != null) return;

            _laserMask = hitMask;
            Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var beamGo = new GameObject("PEQ_GreenLaser");
            beamGo.transform.SetParent(transform, false);
            _peqLaserLine = beamGo.AddComponent<LineRenderer>();
            _peqLaserLine.positionCount = 2;
            _peqLaserLine.startWidth = 0.0045f;
            _peqLaserLine.endWidth = 0.0018f;
            _peqLaserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _peqLaserLine.receiveShadows = false;
            _peqLaserLine.useWorldSpace = true;
            if (unlit != null)
            {
                var mat = new Material(unlit);
                mat.color = Color.white;
                _peqLaserLine.sharedMaterial = mat;
            }
            _peqLaserLine.startColor = new Color(0.24f, 1.0f, 0.36f, 0.42f);
            _peqLaserLine.endColor = new Color(0.24f, 1.0f, 0.36f, 0.08f);

            _peqLaserDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _peqLaserDot.name = "PEQ_LaserDot";
            Destroy(_peqLaserDot.GetComponent<Collider>());
            _peqLaserDot.transform.SetParent(transform, false);
            _peqLaserDot.transform.localScale = Vector3.one * 0.026f;
            var dotRend = _peqLaserDot.GetComponent<Renderer>();
            if (dotRend != null)
            {
                dotRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (unlit != null)
                {
                    var dMat = new Material(unlit);
                    dMat.color = new Color(0.32f, 1.0f, 0.42f, 0.94f);
                    dotRend.sharedMaterial = dMat;
                }
            }
            beamGo.SetActive(false);
            _peqLaserDot.SetActive(false);
        }

        private void UpdateTacticalLaser()
        {
            WeaponConfig cfg = CurrentConfig;
            WeaponViewInstance view = ActiveView;
            bool showLaser = cfg != null && view != null && view.LaserPoint != null &&
                             cfg.category != WeaponCategory.Sidearm &&
                             !_isReloading &&
                             (fpsController == null || (fpsController.AdsBlend < 0.45f && fpsController.TacSprintBlend < 0.35f && !fpsController.IsWallLowered));

            if (!showLaser)
            {
                if (_peqLaserLine != null && _peqLaserLine.gameObject.activeSelf) _peqLaserLine.gameObject.SetActive(false);
                if (_peqLaserDot != null && _peqLaserDot.activeSelf) _peqLaserDot.SetActive(false);
                return;
            }

            EnsureTacticalLaser();
            Vector3 origin = view.LaserPoint.position;
            Vector3 dir = view.LaserPoint.forward;
            Camera cam = fpsController != null ? fpsController.FPSCamera : Camera.main;
            if (cam != null)
            {
                // Align laser beam slightly toward center sightline within 32m like zeroed IR/visible PEQ
                Vector3 aimTarget = Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit aimHit, 42f, _laserMask, QueryTriggerInteraction.Ignore)
                    ? aimHit.point
                    : (cam.transform.position + cam.transform.forward * 36f);
                dir = (aimTarget - origin).normalized;
            }

            bool hitSurface = Physics.Raycast(origin, dir, out RaycastHit beamHit, 44f, _laserMask, QueryTriggerInteraction.Ignore);
            Vector3 endPt = hitSurface ? beamHit.point : (origin + dir * 28f);

            if (!_peqLaserLine.gameObject.activeSelf) _peqLaserLine.gameObject.SetActive(true);
            _peqLaserLine.SetPosition(0, origin);
            _peqLaserLine.SetPosition(1, endPt);

            if (hitSurface)
            {
                if (!_peqLaserDot.activeSelf) _peqLaserDot.SetActive(true);
                _peqLaserDot.transform.position = beamHit.point + beamHit.normal * 0.015f;
                float pulse = Mathf.Clamp(0.020f + beamHit.distance * 0.0012f, 0.020f, 0.055f);
                _peqLaserDot.transform.localScale = Vector3.one * pulse;
            }
            else if (_peqLaserDot.activeSelf)
            {
                _peqLaserDot.SetActive(false);
            }
        }

        private void PushHUD()
        {
            WeaponConfig cfg = CurrentConfig;
            if (cfg == null || _states == null) return;
            var s = _states[_equippedIndex];
            FPSTouchHUD.Instance?.UpdateWeaponReadout(cfg.displayName, s.Mag, s.Reserve, s.Suppressed, _isReloading, cfg.category);
        }
    }
}
