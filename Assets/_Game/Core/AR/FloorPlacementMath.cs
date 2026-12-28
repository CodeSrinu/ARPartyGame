using UnityEngine;

namespace ARParty.Core.AR
{
    /// <summary>
    /// Pure floor-candidate validation shared by AR placement and tests. Kept free of AR
    /// Foundation types so placement rules can be checked without a device.
    /// </summary>
    public static class FloorPlacementMath
    {
        public const float DefaultMaxNormalAngleDegrees = 10f;
        public const float DefaultMinimumFloorArea = 0.45f;

        public static bool IsUpwardFloorNormal(Vector3 normal, float maxAngleDegrees = DefaultMaxNormalAngleDegrees)
        {
            if (normal.sqrMagnitude < 1e-6f) return false;
            float dot = Vector3.Dot(normal.normalized, Vector3.up);
            return dot >= Mathf.Cos(maxAngleDegrees * Mathf.Deg2Rad);
        }

        public static bool IsCandidateUsable(bool tracking, Vector3 planeNormal, float areaSquareMetres,
            float minimumArea = DefaultMinimumFloorArea, bool elevated = false)
        {
            return tracking && !elevated &&
                   areaSquareMetres >= minimumArea &&
                   IsUpwardFloorNormal(planeNormal);
        }

        public static Pose BuildPose(Vector3 hitPoint, Vector3 planeUp, Vector3 viewForward)
        {
            Vector3 up = planeUp.sqrMagnitude > 1e-6f ? planeUp.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(viewForward, up);
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Vector3.ProjectOnPlane(Vector3.forward, up);
            }
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            return new Pose(hitPoint, Quaternion.LookRotation(forward, up));
        }
    }
}
