using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GTA.Mobile
{
    /// <summary>
    /// Modern third-person raycast pistol controller with over-the-shoulder crosshair aiming,
    /// point-light muzzle flash, slide kickback, brass shell ejection, tracers, and pooled impact sparks/decals.
    /// </summary>
    public class GTAPistolController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GTAInputManager inputManager;
        [SerializeField] private GTACameraController cameraController;
        [SerializeField] private GTAMobileHUD mobileHUD;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform ejectionPort;
        [SerializeField] private Transform slideTransform;

        [Header("VFX & Lighting")]
        [SerializeField] private Light muzzlePointLight;
        [SerializeField] private Renderer muzzleFlashMesh;
        [SerializeField] private Material tracerMaterial;
        [SerializeField] private Material bulletDecalMaterial;
        [SerializeField] private Material brassCasingMaterial;
        [SerializeField] private Material sparkMaterial;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip fireClip;
        [SerializeField] private AudioClip impactClip;
        [SerializeField] private AudioClip reloadClip;

        [Header("Ballistics & Feel")]
        [SerializeField] private float fireCooldown = 0.18f;
        [SerializeField] private float maxRange = 120f;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField] private int magazineCapacity = 15;
        [SerializeField] private int reserveAmmo = 120;
        [SerializeField] private float reloadDuration = 1.25f;
        [SerializeField] private float recoilPitch = 1.8f;
        [SerializeField] private float recoilYawSpread = 0.55f;
        [SerializeField] private float cameraShakeIntensity = 0.45f;
        [SerializeField] private float impactForce = 18f;

        private int _currentMag;
        private float _nextFireTime;
        private bool _isReloading;
        private float _muzzleFlashTimer;
        private Vector3 _slideRestLocalPos;
        private float _slideKick;
        private bool _wasFiringHeld;

        private readonly Queue<GameObject> _decalPool = new Queue<GameObject>();
        private const int MaxActiveDecals = 32;

        private CharacterController _playerController;

        private void Awake()
        {
            _currentMag = magazineCapacity;
            if (slideTransform != null)
                _slideRestLocalPos = slideTransform.localPosition;
            if (muzzlePointLight != null)
                muzzlePointLight.enabled = false;
            if (muzzleFlashMesh != null)
                muzzleFlashMesh.enabled = false;

            int exclude = LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            hitMask &= ~exclude;
            _playerController = GetComponentInParent<CharacterController>();
        }

        private void Start()
        {
            if (inputManager == null) inputManager = GTAInputManager.Instance;
            if (aimCamera == null) aimCamera = Camera.main;
            if (cameraController == null) cameraController = FindFirstObjectByType<GTACameraController>();
            if (mobileHUD == null) mobileHUD = FindFirstObjectByType<GTAMobileHUD>();
            if (_playerController == null) _playerController = GetComponentInParent<CharacterController>();

            if (inputManager != null)
            {
                inputManager.OnFirePressed -= TryFireSingle;
                inputManager.OnFirePressed += TryFireSingle;
            }
            mobileHUD?.UpdateAmmo(_currentMag, reserveAmmo, false);
        }

        private void OnDestroy()
        {
            if (inputManager != null)
                inputManager.OnFirePressed -= TryFireSingle;
        }

        private void Update()
        {
            UpdateMuzzleFlash();
            UpdateSlideKick();

            if (inputManager != null)
            {
                bool firingHeld = inputManager.IsFiring;
                if (firingHeld && (!_wasFiringHeld || Time.time >= _nextFireTime + 0.08f))
                    TryFireSingle();
                _wasFiringHeld = firingHeld;
            }
        }

        private void TryFireSingle()
        {
            if (_isReloading || Time.time < _nextFireTime) return;

            if (_currentMag <= 0)
            {
                StartCoroutine(ReloadRoutine());
                return;
            }

            _nextFireTime = Time.time + fireCooldown;
            _currentMag--;
            mobileHUD?.UpdateAmmo(_currentMag, reserveAmmo, false);

            FireRaycast();
            TriggerMuzzleVFX();
            EjectShellCasing();

            if (fireClip != null && audioSource != null)
            {
                audioSource.pitch = Random.Range(0.95f, 1.05f);
                audioSource.PlayOneShot(fireClip, 0.85f);
            }

            if (cameraController != null)
            {
                cameraController.AddRecoilKick(recoilPitch, Random.Range(-recoilYawSpread, recoilYawSpread));
                cameraController.TriggerShake(cameraShakeIntensity, -transform.forward);
            }

            mobileHUD?.AddRecoilBloom(16f);

            if (_currentMag <= 0 && reserveAmmo > 0)
                StartCoroutine(ReloadRoutine());
        }

        private void FireRaycast()
        {
            if (aimCamera == null) aimCamera = Camera.main;
            if (aimCamera == null || muzzlePoint == null) return;

            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 startPos = muzzlePoint.position;
            Vector3 endPos = ray.origin + ray.direction * maxRange;

            if (Physics.Raycast(ray, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                endPos = hit.point;
                mobileHUD?.ShowHitMarker();

                if (hit.rigidbody != null)
                    hit.rigidbody.AddForceAtPosition(ray.direction * impactForce, hit.point, ForceMode.Impulse);

                SpawnBulletDecal(hit.point, hit.normal);
                SpawnImpactSparks(hit.point, hit.normal);

                if (impactClip != null)
                    AudioSource.PlayClipAtPoint(impactClip, hit.point, 0.55f);
            }

            SpawnTracer(startPos, endPos);
        }

        private void TriggerMuzzleVFX()
        {
            _muzzleFlashTimer = 0.048f;
            _slideKick = 1f;

            if (muzzlePointLight != null)
            {
                muzzlePointLight.enabled = true;
                muzzlePointLight.intensity = Random.Range(12f, 16f);
            }

            if (muzzleFlashMesh != null)
            {
                muzzleFlashMesh.enabled = true;
                muzzleFlashMesh.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float s = Random.Range(0.85f, 1.25f);
                muzzleFlashMesh.transform.localScale = new Vector3(s, s, s);
            }
        }

        private void UpdateMuzzleFlash()
        {
            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f)
                {
                    if (muzzlePointLight != null) muzzlePointLight.enabled = false;
                    if (muzzleFlashMesh != null) muzzleFlashMesh.enabled = false;
                }
            }
        }

        private void UpdateSlideKick()
        {
            if (slideTransform == null) return;
            _slideKick = Mathf.Lerp(_slideKick, 0f, 22f * Time.deltaTime);
            slideTransform.localPosition = _slideRestLocalPos - new Vector3(0f, 0f, _slideKick * 0.035f);
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            var go = new GameObject("BulletTracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.018f;
            lr.endWidth = 0.006f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (tracerMaterial != null) lr.sharedMaterial = tracerMaterial;
            go.AddComponent<GTATracerFade>();
        }

        private void EjectShellCasing()
        {
            if (ejectionPort == null) return;

            var casing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            casing.name = "BrassCasing";
            casing.transform.position = ejectionPort.position;
            casing.transform.rotation = ejectionPort.rotation * Quaternion.Euler(90f, 0f, 0f);
            casing.transform.localScale = new Vector3(0.011f, 0.018f, 0.011f);
            int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreLayer >= 0) casing.layer = ignoreLayer;

            var col = casing.GetComponent<Collider>();
            if (col != null && _playerController != null)
                Physics.IgnoreCollision(col, _playerController, true);

            var rend = casing.GetComponent<Renderer>();
            if (rend != null && brassCasingMaterial != null)
                rend.sharedMaterial = brassCasingMaterial;

            var rb = casing.AddComponent<Rigidbody>();
            rb.mass = 0.015f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Vector3 ejectDir = (ejectionPort.right * 1.4f + ejectionPort.up * 1.1f + Random.insideUnitSphere * 0.25f);
            rb.AddForce(ejectDir, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.Impulse);

            Destroy(casing, 3.0f);
        }

        private void SpawnBulletDecal(Vector3 point, Vector3 normal)
        {
            if (bulletDecalMaterial == null) return;

            GameObject decal;
            if (_decalPool.Count >= MaxActiveDecals)
            {
                decal = _decalPool.Dequeue();
            }
            else
            {
                decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
                decal.name = "BulletHoleDecal";
                Destroy(decal.GetComponent<Collider>());
                var rend = decal.GetComponent<Renderer>();
                rend.sharedMaterial = bulletDecalMaterial;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            decal.transform.position = point + normal * 0.009f;
            decal.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float s = Random.Range(0.11f, 0.16f);
            decal.transform.localScale = new Vector3(s, s, s);
            decal.SetActive(true);
            _decalPool.Enqueue(decal);
        }

        private void SpawnImpactSparks(Vector3 point, Vector3 normal)
        {
            var go = new GameObject("ImpactSparks");
            go.transform.position = point + normal * 0.02f;
            go.transform.rotation = Quaternion.LookRotation(normal);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = new Color(1.0f, 0.72f, 0.25f, 1f);
            main.gravityModifier = 1.4f;

            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.02f;

            var psRend = go.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                psRend.renderMode = ParticleSystemRenderMode.Billboard;
                psRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (sparkMaterial != null) psRend.sharedMaterial = sparkMaterial;
            }

            ps.Play();
            Destroy(go, 0.6f);
        }

        private IEnumerator ReloadRoutine()
        {
            if (reserveAmmo <= 0) yield break;
            _isReloading = true;
            mobileHUD?.UpdateAmmo(_currentMag, reserveAmmo, true);

            if (reloadClip != null && audioSource != null)
                audioSource.PlayOneShot(reloadClip, 0.8f);

            yield return new WaitForSeconds(reloadDuration);

            int needed = magazineCapacity - _currentMag;
            int taken = Mathf.Min(needed, reserveAmmo);
            _currentMag += taken;
            reserveAmmo -= taken;
            _isReloading = false;
            mobileHUD?.UpdateAmmo(_currentMag, reserveAmmo, false);
        }
    }
}
