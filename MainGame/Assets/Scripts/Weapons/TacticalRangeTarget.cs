using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Reactive steel/plywood CQB range silhouette target:
    /// tilts back smoothly on ballistic hits (with headshots dropping it flat for 3.5s before resetting).
    /// </summary>
    public class TacticalRangeTarget : MonoBehaviour, IDamageable
    {
        [SerializeField] private Transform hingePivot;
        [SerializeField] private float resetSeconds = 3.5f;

        private float _targetPitch;
        private float _currentPitch;
        private float _resetTimer;
        private float _recoilPitch;

        public void Configure(Transform pivot, float resetDelay = 3.5f)
        {
            hingePivot = pivot;
            resetSeconds = Mathf.Max(0.8f, resetDelay);
        }

        public void ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDirection, HitZoneType zone, GameObject attacker)
        {
            if (zone == HitZoneType.Head || damage >= 28f)
            {
                _targetPitch = -82f;
                _resetTimer = resetSeconds;
            }
            else
            {
                _recoilPitch = -22f;
            }
        }

        private void Update()
        {
            if (hingePivot == null) return;

            if (_resetTimer > 0f)
            {
                _resetTimer -= Time.deltaTime;
                if (_resetTimer <= 0f)
                    _targetPitch = 0f;
            }

            _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, 12f * Time.deltaTime);
            float goal = Mathf.Clamp(_targetPitch + _recoilPitch, -85f, 0f);
            float speed = goal < _currentPitch ? 22f : 9f;
            _currentPitch = Mathf.Lerp(_currentPitch, goal, speed * Time.deltaTime);
            hingePivot.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);
        }
    }
}
