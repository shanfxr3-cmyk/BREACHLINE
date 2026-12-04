using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Package-free analytical two-bone IK solver for humanoid arms onto weapon GripPoint / SupportPoint.
    /// Runs after weapon AimRoot placement so hands always match the weapon without 1-frame lag.
    /// </summary>
    public static class TwoBoneIKSolver
    {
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
            float maxReach = (abLen + bcLen) * 0.995f;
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
            // Keep animated carrying hand orientation relative to forearm instead of snapping to arbitrary Euler guesses.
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
    }
}
