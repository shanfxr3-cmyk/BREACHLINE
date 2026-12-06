using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Package-free analytical two-bone IK solver for humanoid arms onto weapon GripPoint / SupportPoint,
    /// including anatomical knuckle-derived hand alignment so both FPS and AI hands grip weapons cleanly.
    /// </summary>
    public static class TwoBoneIKSolver
    {
        public struct HandBasis
        {
            public bool Valid;
            public Quaternion LocalToStandardHand; // maps hand local axes -> (+Z fingers, +Y back of hand)
            public float WristToPalmMeters;
        }

        public static HandBasis ComputeHandBasis(Animator anim, bool isRight)
        {
            var basis = new HandBasis { Valid = false, LocalToStandardHand = Quaternion.identity, WristToPalmMeters = 0.055f };
            if (anim == null) return basis;

            Transform hand = anim.GetBoneTransform(isRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform middle = anim.GetBoneTransform(isRight ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            Transform index = anim.GetBoneTransform(isRight ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            Transform little = anim.GetBoneTransform(isRight ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            if (hand == null || middle == null) return basis;

            Vector3 fingerWorld = middle.position - hand.position;
            float knuckleDist = fingerWorld.magnitude;
            if (knuckleDist < 0.01f) return basis;

            Vector3 fingerLocal = hand.InverseTransformDirection(fingerWorld.normalized);
            Vector3 acrossWorld = (index != null && little != null)
                ? (little.position - index.position)
                : Vector3.zero;

            Vector3 palmLocal;
            if (acrossWorld.sqrMagnitude > 1e-6f)
            {
                Vector3 acrossLocal = hand.InverseTransformDirection(acrossWorld.normalized);
                palmLocal = isRight
                    ? Vector3.Cross(acrossLocal, fingerLocal)
                    : Vector3.Cross(fingerLocal, acrossLocal);
            }
            else
            {
                Transform forearm = anim.GetBoneTransform(isRight ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                Vector3 fallbackUp = forearm != null ? hand.InverseTransformDirection(Vector3.up) : Vector3.up;
                palmLocal = -fallbackUp;
            }

            if (palmLocal.sqrMagnitude < 1e-6f) return basis;
            palmLocal.Normalize();
            Vector3 backOfHandLocal = -palmLocal;

            Quaternion stdFromHand = Quaternion.LookRotation(fingerLocal, backOfHandLocal);
            basis.LocalToStandardHand = Quaternion.Inverse(stdFromHand);
            basis.WristToPalmMeters = Mathf.Clamp(knuckleDist * 0.65f, 0.035f, 0.085f);
            basis.Valid = true;
            return basis;
        }

        public static void SolveLimb(
            Transform upper,
            Transform lower,
            Transform tip,
            Vector3 targetPos,
            Quaternion targetRot,
            Vector3 poleWorldPos,
            float weight)
        {
            if (upper == null || lower == null || tip == null || weight <= 0.001f)
                return;

            weight = Mathf.Clamp01(weight);

            Vector3 aPos = upper.position;
            Vector3 bPos = lower.position;
            Vector3 cPos = tip.position;

            float abLen = Vector3.Distance(aPos, bPos);
            float bcLen = Vector3.Distance(bPos, cPos);
            if (abLen < 0.001f || bcLen < 0.001f) return;

            Vector3 target = Vector3.Lerp(cPos, targetPos, weight);
            Vector3 toTarget = target - aPos;
            float maxReach = (abLen + bcLen) * 0.992f;
            float minReach = Mathf.Abs(abLen - bcLen) + 0.01f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);

            Vector3 dir = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : upper.forward;

            // Compute bend plane normal from pole vector
            Vector3 poleDir = poleWorldPos - aPos;
            Vector3 bendNormal = Vector3.Cross(dir, poleDir);
            if (bendNormal.sqrMagnitude < 1e-6f)
                bendNormal = Vector3.Cross(dir, Vector3.up);
            if (bendNormal.sqrMagnitude < 1e-6f)
                bendNormal = Vector3.right;
            bendNormal.Normalize();

            // Law of cosines for upper-arm bend angle
            float cosAngleA = Mathf.Clamp((abLen * abLen + dist * dist - bcLen * bcLen) / (2f * abLen * dist), -1f, 1f);
            float angleA = Mathf.Acos(cosAngleA) * Mathf.Rad2Deg;

            Vector3 bendAxis = Vector3.Cross(bendNormal, dir).normalized;
            if (Vector3.Dot(bendAxis, poleDir) < 0f)
                bendAxis = -bendAxis;

            Vector3 rotAxis = Vector3.Cross(dir, bendAxis);
            Vector3 desiredUpperDir = Quaternion.AngleAxis(angleA, rotAxis.sqrMagnitude > 1e-6f ? rotAxis.normalized : bendNormal) * dir;

            // Rotate upper arm so (bPos - aPos) aligns with desiredUpperDir
            Vector3 currentUpperDir = (bPos - aPos).normalized;
            if (currentUpperDir.sqrMagnitude > 1e-6f && desiredUpperDir.sqrMagnitude > 1e-6f)
            {
                if (Vector3.Dot(currentUpperDir, desiredUpperDir) < -0.999f)
                {
                    upper.rotation = Quaternion.AngleAxis(180f, bendNormal) * upper.rotation;
                }
                else
                {
                    Quaternion upperDelta = Quaternion.FromToRotation(currentUpperDir, desiredUpperDir);
                    upper.rotation = upperDelta * upper.rotation;
                }
            }

            // Recompute lower dir after upper rotation and align forearm to (target - lower.position)
            Vector3 currentLowerDir = (tip.position - lower.position).normalized;
            Vector3 desiredLowerDir = (target - lower.position).normalized;
            if (currentLowerDir.sqrMagnitude > 1e-6f && desiredLowerDir.sqrMagnitude > 1e-6f)
            {
                if (Vector3.Dot(currentLowerDir, desiredLowerDir) < -0.999f)
                {
                    lower.rotation = Quaternion.AngleAxis(180f, bendNormal) * lower.rotation;
                }
                else
                {
                    Quaternion lowerDelta = Quaternion.FromToRotation(currentLowerDir, desiredLowerDir);
                    lower.rotation = lowerDelta * lower.rotation;
                }
            }
        }

        /// <summary>
        /// Aligns both arms cleanly onto a weapon's GripPoint (right hand) and SupportPoint (left hand)
        /// using anatomical palm orientation and wrist-to-palm offset so palms grip the weapon instead of floating left.
        /// </summary>
        public static void SolveWeaponTwoHandIK(
            Transform rUpper, Transform rLower, Transform rHand, HandBasis rBasis,
            Transform lUpper, Transform lLower, Transform lHand, HandBasis lBasis,
            Transform weaponRoot, Transform gripPt, Transform supportPt,
            Vector3 rightPole, Vector3 leftPole, bool isSidearm)
        {
            if (weaponRoot == null || gripPt == null || rUpper == null) return;

            Vector3 gFwd = weaponRoot.forward;
            Vector3 gUp = weaponRoot.up;
            Vector3 gRight = weaponRoot.right;

            // Right hand: palm faces inward (-gRight) & slightly forward, fingers wrap left/forward around pistol grip
            Vector3 rFingerDir = (gFwd * 0.42f - gRight * 0.86f - gUp * 0.28f).normalized;
            Vector3 rPalmNormal = (-gRight * 0.88f + gFwd * 0.42f - gUp * 0.20f).normalized;
            float rOffset = rBasis.Valid ? rBasis.WristToPalmMeters : 0.055f;
            Vector3 rWristTarget = gripPt.position - rFingerDir * rOffset + gRight * 0.022f - gUp * 0.008f;

            SolveLimb(rUpper, rLower, rHand, rWristTarget, gripPt.rotation, rightPole, 1f);
            if (rHand != null && rBasis.Valid)
                rHand.rotation = Quaternion.LookRotation(rFingerDir, -rPalmNormal) * rBasis.LocalToStandardHand;

            if (supportPt == null || lUpper == null) return;

            // Left hand: cups upward under forend on rifles/SMGs, or wraps right-hand grip on sidearms
            Vector3 lFingerDir = isSidearm
                ? (gRight * 0.78f + gFwd * 0.56f + gUp * 0.24f).normalized
                : (gRight * 0.78f + gFwd * 0.42f + gUp * 0.46f).normalized;
            Vector3 lPalmNormal = isSidearm
                ? (gRight * 0.84f + gUp * 0.44f + gFwd * 0.30f).normalized
                : (gUp * 0.88f + gRight * 0.42f + gFwd * 0.18f).normalized;
            float lOffset = lBasis.Valid ? lBasis.WristToPalmMeters : 0.052f;
            Vector3 lWristTarget = supportPt.position
                - lFingerDir * (lOffset * 0.85f)
                - gUp * (isSidearm ? 0.016f : 0.036f)
                - gRight * (isSidearm ? 0.018f : 0.016f);

            SolveLimb(lUpper, lLower, lHand, lWristTarget, supportPt.rotation, leftPole, 1f);
            if (lHand != null && lBasis.Valid)
                lHand.rotation = Quaternion.LookRotation(lFingerDir, -lPalmNormal) * lBasis.LocalToStandardHand;
        }
    }
}
