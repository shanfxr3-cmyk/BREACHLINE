using UnityEngine;

namespace TacticalFPS
{
    public enum HitZoneType { Torso, Head, Limb, ArmorPlate }

    public interface IDamageable
    {
        void ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDirection, HitZoneType zone, GameObject attacker);
    }

    /// <summary>
    /// Attaches to character/target hitboxes to apply zone multipliers and forward damage to the parent IDamageable.
    /// </summary>
    public class HitZone : MonoBehaviour
    {
        [SerializeField] private HitZoneType zoneType = HitZoneType.Torso;
        [SerializeField] private float damageMultiplier = 1f;

        private IDamageable _owner;

        public HitZoneType ZoneType => zoneType;
        public float Multiplier => damageMultiplier;

        public void Configure(HitZoneType type, float mult)
        {
            zoneType = type;
            damageMultiplier = mult;
        }

        private void Awake()
        {
            _owner = GetComponentInParent<IDamageable>();
        }

        public bool ForwardDamage(float baseDamage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDir, GameObject attacker)
        {
            if (_owner == null) _owner = GetComponentInParent<IDamageable>();
            if (_owner == null) return false;

            _owner.ApplyDamage(baseDamage * damageMultiplier, hitPoint, hitNormal, hitDir, zoneType, attacker);
            return true;
        }
    }
}
