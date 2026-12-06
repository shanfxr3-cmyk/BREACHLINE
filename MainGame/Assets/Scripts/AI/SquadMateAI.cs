using UnityEngine;
using UnityEngine.AI;

namespace TacticalFPS
{
    /// <summary>
    /// Friendly tactical squad mate (P7 + P4):
    /// follows player formation on NavMesh, seeks cover in firefights, and engages visible hostiles.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class SquadMateAI : MonoBehaviour
    {
        [SerializeField] private Transform followLeader;
        [SerializeField] private Vector3 formationOffset = new Vector3(-2.4f, 0f, -2.2f);
        [SerializeField] private float fireInterval = 0.34f;
        [SerializeField] private float damagePerShot = 18f;

        private NavMeshAgent _agent;
        private Animator _animator;
        private TacticalAudioManager _audio;
        private float _nextFireTime;
        private float _repathTimer;
        private LayerMask _losMask = ~0;
        private readonly RaycastHit[] _losHits = new RaycastHit[8];

        private static readonly int HashForward = Animator.StringToHash("Forward");
        private static readonly int HashOnGround = Animator.StringToHash("OnGround");
        private static readonly int HashCarrying = Animator.StringToHash("Carrying");

        public void Configure(Vector3 offset) => formationOffset = offset;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _animator = GetComponentInChildren<Animator>();
            _losMask &= ~LayerMask.GetMask("Ignore Raycast", "UI", "Player", "Weapon");
            SanitizeRenderers();
        }

        private void Start()
        {
            _nextFireTime = Time.time + 1.25f;
            _audio = FindFirstObjectByType<TacticalAudioManager>();
            if (followLeader == null)
            {
                var fps = FindFirstObjectByType<FPSController>();
                if (fps != null) followLeader = fps.transform;
            }
            AttachAIWeaponProp();
            EnsureOnNavMesh();
            SanitizeRenderers();
        }

        private void SanitizeRenderers()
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
            if (_animator == null) return;
            Transform propAnchor = _animator.transform.Find("challenger_RightHandProp");
            if (propAnchor == null) propAnchor = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (propAnchor != null && transform.Find("AI_CarbineProp") == null && propAnchor.Find("AI_CarbineProp") == null)
                WeaponViewFactory.BuildAIWeaponProp(propAnchor, isFriendly: true);
        }

        private void EnsureOnNavMesh()
        {
            if (_agent != null && _agent.enabled && !_agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }
        }

        private void Update()
        {
            EnsureOnNavMesh();
            if (!_agent.isOnNavMesh) return;

            if (TacticalAI.CeasefireInspectMode)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
                _agent.velocity = Vector3.zero;
                if (_animator != null)
                {
                    _animator.SetFloat(HashForward, 0f);
                    _animator.SetBool(HashOnGround, true);
                    _animator.SetBool(HashCarrying, true);
                }
                return;
            }

            TacticalAI target = FindVisibleHostile();
            if (target != null)
            {
                Vector3 toHostile = target.transform.position - transform.position;
                toHostile.y = 0f;
                if (toHostile.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHostile), 10f * Time.deltaTime);

                if (Time.time >= _nextFireTime)
                {
                    _nextFireTime = Time.time + fireInterval + Random.Range(0.05f, 0.18f);
                    Vector3 eye = transform.position + Vector3.up * 1.45f;
                    Vector3 aim = target.transform.position + Vector3.up * 1.25f;
                    Vector3 dir = (aim - eye).normalized;
                    dir = Quaternion.Euler(Random.Range(-2.5f, 2.5f), Random.Range(-2.5f, 2.5f), 0f) * dir;

                    _audio?.PlayGunshot(eye, WeaponCategory.Carbine, suppressed: true);
                    int hitCount = Physics.RaycastNonAlloc(eye, dir, _losHits, 32f, _losMask, QueryTriggerInteraction.Ignore);
                    float bestD = float.MaxValue;
                    RaycastHit bestHit = default;
                    bool hasHit = false;
                    for (int i = 0; i < hitCount; i++)
                    {
                        if (_losHits[i].transform.IsChildOf(transform)) continue;
                        if (_losHits[i].distance < bestD)
                        {
                            bestD = _losHits[i].distance;
                            bestHit = _losHits[i];
                            hasHit = true;
                        }
                    }

                    if (hasHit)
                    {
                        var hz = bestHit.collider.GetComponent<HitZone>();
                        if (hz != null) hz.ForwardDamage(damagePerShot, bestHit.point, bestHit.normal, dir, gameObject);
                        else bestHit.collider.GetComponentInParent<IDamageable>()?.ApplyDamage(damagePerShot, bestHit.point, bestHit.normal, dir, HitZoneType.Torso, gameObject);
                    }
                }
            }

            _repathTimer -= Time.deltaTime;
            if (_repathTimer <= 0f && followLeader != null)
            {
                _repathTimer = 0.65f;
                Vector3 desired = followLeader.TransformPoint(formationOffset);
                if (Vector3.Distance(transform.position, desired) > 2.2f &&
                    NavMesh.SamplePosition(desired, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
                {
                    _agent.SetDestination(hit.position);
                }
            }

            if (_animator != null)
            {
                float spd = Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(0.1f, _agent.speed));
                _animator.SetFloat(HashForward, spd);
                _animator.SetBool(HashOnGround, true);
                _animator.SetBool(HashCarrying, target != null);
            }
        }

        private TacticalAI FindVisibleHostile()
        {
            TacticalAI best = null;
            float bestDistSq = 28f * 28f;
            Vector3 eye = transform.position + Vector3.up * 1.45f;

            for (int i = 0; i < TacticalAI.ActiveHostiles.Count; i++)
            {
                TacticalAI h = TacticalAI.ActiveHostiles[i];
                if (h == null || !h.IsAlive) continue;

                Vector3 aim = h.transform.position + Vector3.up * 1.3f;
                float dSq = (aim - eye).sqrMagnitude;
                if (dSq >= bestDistSq) continue;

                if (!Physics.Linecast(eye, aim, out RaycastHit hit, _losMask, QueryTriggerInteraction.Ignore) ||
                    hit.transform.IsChildOf(h.transform))
                {
                    bestDistSq = dSq;
                    best = h;
                }
            }
            return best;
        }
    }
}
