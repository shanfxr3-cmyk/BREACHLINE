using UnityEngine;

namespace TacticalFPS
{
    public enum WeaponFireMode { Semi, Auto, Shotgun }
    public enum WeaponCategory { Sidearm, SMG, Carbine, Shotgun, Marksman }
    public enum OpticType { Iron, Reflex, Magnified2x }

    /// <summary>
    /// ScriptableObject defining an original fictional tactical weapon:
    /// ballistics, deterministic recoil pattern, penetration, suppressor, optic, and IK grip sockets.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "TacticalFPS/Weapon Config")]
    public class WeaponConfig : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "kestrel9";
        public string displayName = "KESTREL-9";
        public WeaponCategory category = WeaponCategory.Sidearm;
        public WeaponFireMode fireMode = WeaponFireMode.Semi;

        [Header("Ballistics")]
        public float baseDamage = 32f;
        public float rpm = 360f;
        public int pellets = 1;
        public float maxRange = 120f;
        public float hipSpreadDeg = 2.2f;
        public float adsSpreadDeg = 0.25f;
        public int magazineSize = 15;
        public int reserveAmmoMax = 105;
        public float reloadDuration = 1.35f;

        [Header("Penetration")]
        [Tooltip("0 = none, 1 = thin wood/drywall, 2 = reinforced partition, 3 = light metal")]
        [Range(0, 3)] public int penetrationPower = 1;
        [Range(0.1f, 0.9f)] public float penetrationDamageRetention = 0.55f;

        [Header("Recoil Pattern (X = Yaw deg, Y = Pitch deg)")]
        public Vector2[] recoilPattern = new Vector2[]
        {
            new Vector2(0.0f, 1.4f),
            new Vector2(0.25f, 1.6f),
            new Vector2(-0.2f, 1.8f),
            new Vector2(0.35f, 1.7f),
            new Vector2(-0.3f, 1.9f),
        };
        public float recoilPatternResetSeconds = 0.42f;
        public float kickbackPosZ = -0.032f;
        public float kickPitchDeg = 4.5f;

        [Header("Suppressor & Optics")]
        public bool supportsSuppressor = true;
        public bool startSuppressed = false;
        public float suppressedDamageMultiplier = 0.92f;
        public float unsuppressedNoiseRadius = 28f;
        public float suppressedNoiseRadius = 7.5f;
        public OpticType opticType = OpticType.Iron;
        public float adsFov = 50f;

        [Header("Procedural Silhouette & IK Sockets")]
        public float receiverLength = 0.20f;
        public float barrelLength = 0.14f;
        public Vector3 gripLocalPos = new Vector3(0f, -0.055f, -0.04f);
        public Vector3 supportLocalPos = new Vector3(0f, -0.045f, 0.03f);
        public Vector3 sightLocalPos = new Vector3(0f, 0.045f, -0.02f);
        public Vector3 muzzleLocalPos = new Vector3(0f, 0.022f, 0.22f);
        public Color primaryColor = new Color(0.13f, 0.14f, 0.16f, 1f);
        public Color accentColor = new Color(0.24f, 0.25f, 0.22f, 1f);
    }
}
