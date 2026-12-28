using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Allocation-free analytic two-bone arm IK solver using the law of cosines.
    /// Smoothly extends both segments proportionally past rest reach while retaining
    /// a slight natural elbow bend (matching The Long Drive's tactile reach feel).
    /// </summary>
    public static class TwoBoneArmIK
    {
        public static void Solve(
            Vector3 shoulderPos,
            Vector3 targetWristPos,
            Vector3 poleHintDir,
            float baseUpperLength,
            float baseForearmLength,
            float maxStretchFactor,
            out Vector3 elbowPos,
            out float upperLength,
            out float forearmLength)
        {
            float safeUpper = Mathf.Max(0.05f, baseUpperLength);
            float safeForearm = Mathf.Max(0.05f, baseForearmLength);
            float restTotal = safeUpper + safeForearm;
            float maxStretch = Mathf.Max(1f, maxStretchFactor);

            upperLength = safeUpper;
            forearmLength = safeForearm;

            Vector3 toTarget = targetWristPos - shoulderPos;
            float dist = toTarget.magnitude;

            Vector3 safePole = poleHintDir.sqrMagnitude > 0.0001f ? poleHintDir.normalized : Vector3.down;

            // Degenerate target very close to shoulder.
            if (dist < 0.02f)
            {
                elbowPos = shoulderPos + safePole * (safeUpper * 0.65f);
                return;
            }

            Vector3 dir = toTarget / dist;

            // Proportionally stretch when reaching past 96% of rest reach, keeping ~0.8% slack for a subtle bend.
            float stretchThreshold = restTotal * 0.96f;
            if (dist > stretchThreshold)
            {
                float desiredTotal = Mathf.Min(dist / 0.992f, restTotal * maxStretch);
                float scale = desiredTotal / restTotal;
                upperLength = safeUpper * scale;
                forearmLength = safeForearm * scale;
            }

            // Clamp effective distance for the law of cosines to valid triangle bounds.
            float minReach = Mathf.Abs(upperLength - forearmLength) + 0.001f;
            float maxReach = (upperLength + forearmLength) * 0.999f;
            float clampedDist = Mathf.Clamp(dist, minReach, maxReach);

            // Law of cosines: distance along shoulder->target axis and perpendicular height to elbow.
            float cosAngle = (upperLength * upperLength + clampedDist * clampedDist - forearmLength * forearmLength)
                / (2f * upperLength * clampedDist);
            cosAngle = Mathf.Clamp(cosAngle, -1f, 1f);
            float along = upperLength * cosAngle;
            float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));

            // Project pole vector onto plane perpendicular to shoulder->target axis.
            Vector3 bendDir = Vector3.ProjectOnPlane(safePole, dir);
            if (bendDir.sqrMagnitude < 0.0001f)
            {
                bendDir = Vector3.Cross(dir, Vector3.up);
                if (bendDir.sqrMagnitude < 0.0001f)
                {
                    bendDir = Vector3.Cross(dir, Vector3.right);
                }
            }

            bendDir.Normalize();
            elbowPos = shoulderPos + dir * along + bendDir * height;
        }
    }
}
