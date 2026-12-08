using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TacticalFPS
{
    /// <summary>
    /// Tactical enemy AI on NavMesh:
    /// - Hearing (gunshots & sprint footsteps via AINoiseSystem)
    /// - Cover seeking & flanking (>45 deg lateral offset around target)
    /// - Suppression reaction (near-miss rays force crouch/cover & degrade accuracy)
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class TacticalAI : MonoBehaviour, IDamageable, IHearingListener
    {
        public static readonly List<TacticalAI> ActiveHostiles = new List<TacticalAI>(32);

        /// <summary>
        /// Temporary visual inspection mode: when true, every soldier stands still in idle stance and nobody deals or takes damage.
        /// </summary>
        public static bool CeasefireInspectMode = false;

        public enum AIState { Patrol, Investigate, CombatCover, Flanking, Suppressed, Dead }

        [Header("Stats")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float sightRange = 30f;
        [SerializeField] private float fireInterval = 0.28f;
        [SerializeField] private float bulletDamage = 11f;
        [SerializeField] private float baseInaccuracyDeg = 3.5f;

        private NavMeshAgent _agent;
        private Animator _animator;
        private TacticalAudioManager _audio;
        private CoverNode _reservedCover;
        private LayerMask _losMask = ~0;

        private float _health;
        private AIState _state = AIState.Patrol;
        private Transform _target;
        private Vector3 _lastKnownThreatPos;
        private float _suppression;
        private float _nextFireTime;
        private float _repathTimer;
        private float _patrolTimer;
        private float _lastSightTime = -10f;
        private Vector3 _spawnPos;
        private bool _flankPreference;
        private WeaponViewFactory.AIWeaponMount _weaponMount;
        private readonly RaycastHit[] _losHits = new RaycastHit[8];

        private static readonly int HashForward = Animator.StringToHash("Forward");
        private static readonly int HashCrouch = Animator.StringToHash("Crouch");
        private static readonly int HashOnGround = Animator.StringToHash("OnGround");
        private static readonly int HashCarrying = Animator.StringToHash("Carrying");

        private static Transform _sharedPlayerTarget;
        private static TacticalAudioManager _sharedAudio;
        private float _nextLosCheckTime;
        private bool _cachedSeesTarget;
        private float _lastAnimSpeed = -1f;
        private bool _lastAnimCrouch;
        private bool _lastAnimCarrying;
        private Collider[] _cachedColliders;
        private Vector3 _lastHitDir;

        public bool IsAlive => _state != AIState.Dead;
        public AIState CurrentState => _state;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _animator = GetComponentInChildren<Animator>();
            _health = maxHealth;
            _spawnPos = transform.position;
            _flankPreference = (GetInstanceID() & 1) == 0;
            _losMask &= ~LayerMask.GetMask("Ignore Raycast", "UI", "Weapon");
            HideSwordProps();
            EnsureHitZones();
            _cachedColliders = GetComponentsInChildren<Collider>(true);
        }

        private void OnEnable()
        {
            if (!ActiveHostiles.Contains(this)) ActiveHostiles.Add(this);
            AINoiseSystem.Register(this);
        }

        private void OnDisable()
        {
            ActiveHostiles.Remove(this);
            AINoiseSystem.Unregister(this);
            _reservedCover?.Release(gameObject);
        }

        private void Start()
        {
            _nextFireTime = Time.time + 1.15f;
            _nextLosCheckTime = Time.time + (Mathf.Abs(GetInstanceID()) % 5) * 0.032f;
            if (_sharedAudio == null) _sharedAudio = FindFirstObjectByType<TacticalAudioManager>();
            _audio = _sharedAudio;
            if (_sharedPlayerTarget == null)
            {
                var player = FindFirstObjectByType<FPSController>();
                if (player != null) _sharedPlayerTarget = player.transform;
            }
            _target = _sharedPlayerTarget;
            if (_animator != null)
            {
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                _animator.SetBool(HashOnGround, true);
            }
            _cachedColliders = GetComponentsInChildren<Collider>(true);
            AttachAIWeaponProp();
            EnsureOnNavMesh();
            HideSwordProps();
        }

        private void HideSwordProps()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "AI_CarbineProp" || (r.transform.parent != null && r.transform.parent.name == "AI_CarbineProp"))
                    continue;
                if (FPSController.IsJunkCharacterRenderer(r))
                    r.enabled = false;
            }
        }

        private void AttachAIWeaponProp()
        {
            _weaponMount = WeaponViewFactory.CreateAndAttachAIWeapon(_animator, transform, isFriendly: false);
        }

        private void LateUpdate()
        {
            if (_state == AIState.Dead || _weaponMount == null) return;
            if (_target != null && (transform.position - _target.position).sqrMagnitude > 34f * 34f)
                return;
            WeaponViewFactory.UpdateAIWeaponTwoHandIK(_weaponMount);
        }

        private void EnsureOnNavMesh()
        {
            if (_agent != null && _agent.enabled && !_agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }
        }

        private void EnsureHitZones()
        {
            if (GetComponentInChildren<HitZone>() != null) return;

            var torsoGo = new GameObject("HitZone_Torso");
            torsoGo.transform.SetParent(transform, false);
            torsoGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var torsoCol = torsoGo.AddComponent<CapsuleCollider>();
            torsoCol.radius = 0.28f;
            torsoCol.height = 1.25f;
            torsoGo.AddComponent<HitZone>().Configure(HitZoneType.Torso, 1.0f);

            var headGo = new GameObject("HitZone_Head");
            headGo.transform.SetParent(transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.64f, 0f);
            var headCol = headGo.AddComponent<SphereCollider>();
            headCol.radius = 0.16f;
            headGo.AddComponent<HitZone>().Configure(HitZoneType.Head, 2.5f);
        }

        private void Update()
        {
            if (_state == AIState.Dead) return;

            if (CeasefireInspectMode)
            {
                EnsureOnNavMesh();
                if (_agent != null && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                    _agent.velocity = Vector3.zero;
                }
                if (_animator != null)
                {
                    _animator.SetFloat(HashForward, 0f);
                    _animator.SetBool(HashCrouch, false);
                    _animator.SetBool(HashOnGround, true);
                    _animator.SetBool(HashCarrying, true);
                }
                return;
            }

            _suppression = Mathf.Max(0f, _suppression - 0.28f * Time.deltaTime);

            if (_target == null)
            {
                if (_sharedPlayerTarget == null)
                {
                    var p = FindFirstObjectByType<FPSController>();
                    if (p != null) _sharedPlayerTarget = p.transform;
                }
                _target = _sharedPlayerTarget;
            }

            if (Time.time >= _nextLosCheckTime)
            {
                _nextLosCheckTime = Time.time + 0.15f;
                _cachedSeesTarget = _target != null && HasLineOfSight(_target.position + Vector3.up * 1.4f);
            }
            bool seesTarget = _cachedSeesTarget;
            if (seesTarget)
            {
                _lastSightTime = Time.time;
                _lastKnownThreatPos = _target.position;
                if (_state == AIState.Patrol || _state == AIState.Investigate)
                    _state = _flankPreference ? AIState.Flanking : AIState.CombatCover;
            }

            if (_suppression >= 0.55f && _state != AIState.Dead)
                _state = AIState.Suppressed;
            else if (_state == AIState.Suppressed && _suppression < 0.25f)
                _state = _flankPreference ? AIState.Flanking : AIState.CombatCover;

            if (_agent != null && _agent.enabled && !_agent.isOnNavMesh)
                EnsureOnNavMesh();
            UpdateBehavior(seesTarget);
            UpdateAnimator();
        }

        private void UpdateBehavior(bool seesTarget)
        {
            if (!_agent.isOnNavMesh) return;

            _repathTimer -= Time.deltaTime;
            switch (_state)
            {
                case AIState.Patrol:
                    _patrolTimer -= Time.deltaTime;
                    if (_patrolTimer <= 0f)
                    {
                        _patrolTimer = Random.Range(3.5f, 6f);
                        Vector3 rand = _spawnPos + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                        if (NavMesh.SamplePosition(rand, out NavMeshHit navHit, 4f, NavMesh.AllAreas))
                            _agent.SetDestination(navHit.position);
                    }
                    break;

                case AIState.Investigate:
                    if (_repathTimer <= 0f)
                    {
                        _repathTimer = 0.8f;
                        if (NavMesh.SamplePosition(_lastKnownThreatPos, out NavMeshHit invHit, 3f, NavMesh.AllAreas))
                            _agent.SetDestination(invHit.position);
                    }
                    if (!_agent.pathPending && _agent.remainingDistance <= 1.2f)
                        _state = AIState.Patrol;
                    break;

                case AIState.CombatCover:
                case AIState.Flanking:
                    if (_repathTimer <= 0f)
                    {
                        _repathTimer = 1.4f;
                        AssignTacticalCover(_state == AIState.Flanking);
                    }
                    if (seesTarget && Time.time >= _nextFireTime)
                    {
                        FacePoint(_lastKnownThreatPos);
                        FireAtTarget();
                    }
                    break;

                case AIState.Suppressed:
                    if (_repathTimer <= 0f)
                    {
                        _repathTimer = 1.0f;
                        AssignTacticalCover(flank: false);
                    }
                    // Rare panic blindfire only if target pushes right up close
                    if (seesTarget && _target != null && Vector3.Distance(transform.position, _target.position) < 6f && Time.time >= _nextFireTime)
                    {
                        FacePoint(_target.position);
                        FireAtTarget(extraScatterDeg: 8f);
                    }
                    break;
            }
        }

        private void AssignTacticalCover(bool flank)
        {
            CoverNode best = null;
            float bestScore = float.MinValue;
            Vector3 threatVec = _lastKnownThreatPos - transform.position;
            Vector3 threatDir = threatVec.sqrMagnitude > 0.001f ? threatVec.normalized : Vector3.forward;

            for (int i = 0; i < CoverNode.All.Count; i++)
            {
                CoverNode node = CoverNode.All[i];
                if (node == null || !node.isActiveAndEnabled || !node.IsAvailableFor(gameObject)) continue;

                Vector3 nodeToThreat = _lastKnownThreatPos - node.transform.position;
                float distToThreatSq = nodeToThreat.sqrMagnitude;
                if (distToThreatSq < 12.25f || distToThreatSq > 676f) continue;

                Vector3 nodeDir = nodeToThreat * (1f / Mathf.Sqrt(distToThreatSq));
                float shieldDot = Vector3.Dot(node.CoverNormal, -nodeDir);
                float distToAgentSq = (transform.position - node.transform.position).sqrMagnitude;
                float score = shieldDot * 4f - distToAgentSq * 0.018f;

                if (flank)
                {
                    float flankDot = Mathf.Abs(Vector3.Dot(threatDir, nodeDir));
                    if (flankDot < 0.70f) score += 6f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = node;
                }
            }

            if (best != null)
            {
                if (_reservedCover != best)
                {
                    _reservedCover?.Release(gameObject);
                    _reservedCover = best;
                    _reservedCover.Reserve(gameObject);
                }
                _agent.SetDestination(best.transform.position);
            }
        }

        private void FireAtTarget(float extraScatterDeg = 0f)
        {
            if (_target == null) return;
            _nextFireTime = Time.time + fireInterval + Random.Range(0.05f, 0.22f);

            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 aimPoint = _target.position + Vector3.up * 1.25f;
            Vector3 dir = (aimPoint - eye).normalized;

            float scatter = baseInaccuracyDeg + extraScatterDeg + _suppression * 6f;
            dir = Quaternion.Euler(Random.Range(-scatter, scatter), Random.Range(-scatter, scatter), 0f) * dir;

            _audio?.PlayGunshot(eye, WeaponCategory.Carbine, suppressed: false);

            int count = Physics.RaycastNonAlloc(eye, dir, _losHits, sightRange, _losMask, QueryTriggerInteraction.Ignore);
            float nearestDist = float.MaxValue;
            RaycastHit nearestHit = default;
            bool foundHit = false;
            for (int i = 0; i < count; i++)
            {
                if (_losHits[i].transform.IsChildOf(transform)) continue;
                if (_losHits[i].distance < nearestDist)
                {
                    nearestDist = _losHits[i].distance;
                    nearestHit = _losHits[i];
                    foundHit = true;
                }
            }

            Vector3 tracerStart = _weaponMount != null && _weaponMount.WeaponRoot != null ? _weaponMount.WeaponRoot.position + dir * 0.32f : eye;
            Vector3 tracerEnd = foundHit ? nearestHit.point : (eye + dir * 32f);
            WeaponController.SpawnWorldMuzzleFlash(tracerStart);
            WeaponController.SpawnWorldTracer(tracerStart, tracerEnd, new Color(1.0f, 0.44f, 0.16f, 0.92f), new Color(1.0f, 0.28f, 0.10f, 0.18f));

            if (foundHit)
            {
                var playerHealth = nearestHit.collider.GetComponentInParent<PlayerHealth>();
                if (playerHealth != null)
                    playerHealth.ApplyDamage(bulletDamage, nearestHit.point, nearestHit.normal, dir, HitZoneType.Torso, gameObject);
            }
        }

        private bool HasLineOfSight(Vector3 targetEye)
        {
            Vector3 eye = transform.position + Vector3.up * 1.48f;
            Vector3 toTarget = targetEye - eye;
            float dist = toTarget.magnitude;
            if (dist > sightRange) return false;

            int count = Physics.RaycastNonAlloc(eye, toTarget / Mathf.Max(0.001f, dist), _losHits, dist, _losMask, QueryTriggerInteraction.Ignore);
            float nearestDist = float.MaxValue;
            RaycastHit nearestHit = default;
            bool foundHit = false;
            for (int i = 0; i < count; i++)
            {
                if (_losHits[i].transform.IsChildOf(transform)) continue;
                if (_losHits[i].distance < nearestDist)
                {
                    nearestDist = _losHits[i].distance;
                    nearestHit = _losHits[i];
                    foundHit = true;
                }
            }

            if (foundHit)
                return nearestHit.transform.IsChildOf(_target) || nearestHit.transform == _target;

            return true;
        }

        private void FacePoint(Vector3 point)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
        }

        private void UpdateAnimator()
        {
            if (_animator == null) return;
            float speedNorm = _agent.enabled ? Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(0.1f, _agent.speed)) : 0f;
            if (Mathf.Abs(speedNorm - _lastAnimSpeed) > 0.02f)
            {
                _lastAnimSpeed = speedNorm;
                _animator.SetFloat(HashForward, speedNorm);
            }
            bool crouch = _state == AIState.Suppressed;
            if (crouch != _lastAnimCrouch)
            {
                _lastAnimCrouch = crouch;
                _animator.SetBool(HashCrouch, crouch);
            }
            bool carrying = _state != AIState.Patrol;
            if (carrying != _lastAnimCarrying)
            {
                _lastAnimCarrying = carrying;
                _animator.SetBool(HashCarrying, carrying);
            }
        }

        public void OnNoiseHeard(Vector3 position, float radius, GameObject source)
        {
            if (CeasefireInspectMode || _state == AIState.Dead || source == gameObject) return;
            if (source != null && source.GetComponent<TacticalAI>() != null) return;

            if (Time.time - _lastSightTime > 2.0f)
                _lastKnownThreatPos = position;

            if (_state == AIState.Patrol)
                _state = AIState.Investigate;
        }

        public void AddSuppression(float amount)
        {
            if (CeasefireInspectMode || _state == AIState.Dead) return;
            _suppression = Mathf.Clamp01(_suppression + amount);
        }

        public void ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDirection, HitZoneType zone, GameObject attacker)
        {
            if (CeasefireInspectMode || _state == AIState.Dead) return;

            _lastHitDir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : -transform.forward;
            _health -= damage;
            AddSuppression(0.32f);
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.Move(hitDirection * 0.08f);
            if (attacker != null)
            {
                _lastKnownThreatPos = attacker.transform.position;
                if (_state == AIState.Patrol || _state == AIState.Investigate)
                    _state = AIState.CombatCover;
            }

            if (_health <= 0f)
                Die();
        }

        private void Die()
        {
            _state = AIState.Dead;
            _reservedCover?.Release(gameObject);
            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.enabled = false;
            }
            if (_cachedColliders != null)
            {
                for (int i = 0; i < _cachedColliders.Length; i++)
                    if (_cachedColliders[i] != null) _cachedColliders[i].enabled = false;
            }
            if (_animator != null)
                _animator.enabled = false;

            MissionManager.Instance?.RegisterHostileEliminated();
            enabled = false;
            StartCoroutine(CollapseRoutine());
            Destroy(gameObject, 6f);
        }

        private System.Collections.IEnumerator CollapseRoutine()
        {
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            Vector3 flatHit = new Vector3(_lastHitDir.x, 0f, _lastHitDir.z);
            if (flatHit.sqrMagnitude < 0.01f) flatHit = -transform.forward;
            else flatHit.Normalize();

            Vector3 tipAxis = Vector3.Cross(Vector3.up, flatHit);
            if (tipAxis.sqrMagnitude < 0.01f) tipAxis = transform.right;
            Quaternion endRot = Quaternion.AngleAxis(84f, tipAxis.normalized) * startRot;

            const float duration = 0.26f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = t * t * (3f - 2f * t);
                transform.rotation = Quaternion.Slerp(startRot, endRot, ease);
                transform.position = startPos + Vector3.down * (0.16f * ease);
                yield return null;
            }
        }

        public static void BroadcastNearMiss(Vector3 rayOrigin, Vector3 rayDir, float maxDist, GameObject attacker)
        {
            for (int i = 0; i < ActiveHostiles.Count; i++)
            {
                TacticalAI ai = ActiveHostiles[i];
                if (ai == null || !ai.IsAlive || ai.gameObject == attacker) continue;

                Vector3 head = ai.transform.position + Vector3.up * 1.5f;
                float proj = Vector3.Dot(head - rayOrigin, rayDir);
                if (proj < 0f || proj > maxDist) continue;

                Vector3 closest = rayOrigin + rayDir * proj;
                if ((head - closest).sqrMagnitude <= 4.4f) // ~2.1m suppression radius
                    ai.AddSuppression(0.42f);
            }
        }
    }
}
