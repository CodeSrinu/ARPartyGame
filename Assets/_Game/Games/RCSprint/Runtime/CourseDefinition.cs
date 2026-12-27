using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Single source of truth for the flat RC sprint course in the virtual course frame.
    /// Origin is the start-line centre on the floor; +Z points down-track. All values are metres.
    /// </summary>
    [CreateAssetMenu(fileName = "RCSprint_Course", menuName = "ARParty/RC Sprint Course")]
    public sealed class CourseDefinition : ScriptableObject
    {
        [Header("Course bounds on the XZ floor plane")]
        public Vector2 boundsMin = new Vector2(-0.7f, -0.5f);
        public Vector2 boundsMax = new Vector2(0.7f, 4.8f);

        [Header("Start and finish")]
        public Vector3 startPosition = Vector3.zero;
        public float startHeadingDegrees = 0f;
        public float finishZMetres = 4.1f;
        [Min(0.01f)] public float finishWidthMetres = 1.4f;

        [Header("Geometry rules")]
        [Min(0f)] public float minimumClearanceMetres = 0.15f;

        // Blocks are staggered alternately, 1.2 m apart down-track. At the measured
        // full-lock turning radius (0.49 m) a lane change of 0.5 m needs ~0.6 m of
        // forward travel plus recovery, so 1.2 m leaves a casual player room to
        // settle the car in the passing lane before the next gate.
        public CourseBlock[] blocks =
        {
            new CourseBlock("block_1", new Vector3(-0.25f, 0.035f, 0.9f), new Vector3(0.35f, 0.07f, 0.06f)),
            new CourseBlock("block_2", new Vector3(0.25f, 0.035f, 2.1f), new Vector3(0.35f, 0.07f, 0.06f)),
            new CourseBlock("block_3", new Vector3(-0.25f, 0.035f, 3.3f), new Vector3(0.35f, 0.07f, 0.06f)),
        };

        public float FinishCenterXMetres => (boundsMin.x + boundsMax.x) * 0.5f;

        /// <summary>Reject geometry that would be unusable, ambiguous or unsafe for the car.</summary>
        public bool TryValidate(out string error)
        {
            if (!Finite(boundsMin) || !Finite(boundsMax) ||
                boundsMax.x <= boundsMin.x || boundsMax.y <= boundsMin.y)
                return Fail("Course bounds must be finite with maximum greater than minimum on X and Z.", out error);

            if (!Finite(minimumClearanceMetres) || minimumClearanceMetres < 0f)
                return Fail("Minimum clearance must be finite and non-negative.", out error);

            if (!Finite(startPosition) || startPosition.y < 0f)
                return Fail("Start position must be finite and not below the floor.", out error);

            if (!Finite(startHeadingDegrees) || !Finite(finishZMetres) ||
                !Finite(finishWidthMetres) || finishWidthMetres <= 0f)
                return Fail("Start heading, finish line and finish width must be finite; finish width must be positive.", out error);

            float clearance = minimumClearanceMetres;
            if (startPosition.x < boundsMin.x + clearance || startPosition.x > boundsMax.x - clearance ||
                startPosition.z < boundsMin.y + clearance || startPosition.z > boundsMax.y - clearance)
                return Fail("Start position must sit inside course bounds with the required clearance.", out error);

            float finishMinX = FinishCenterXMetres - finishWidthMetres * 0.5f;
            float finishMaxX = FinishCenterXMetres + finishWidthMetres * 0.5f;
            if (finishMinX < boundsMin.x || finishMaxX > boundsMax.x ||
                finishZMetres < boundsMin.y + clearance || finishZMetres > boundsMax.y - clearance)
                return Fail("Finish line must fit inside course bounds with the required clearance.", out error);

            if (finishZMetres <= startPosition.z + clearance)
                return Fail("Finish line must be ahead of the start by at least the minimum clearance.", out error);

            if (blocks == null)
                return Fail("Course blocks array is missing.", out error);

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var aabbs = new List<BoundsXZ>(blocks.Length);
            for (int i = 0; i < blocks.Length; i++)
            {
                CourseBlock block = blocks[i];
                if (string.IsNullOrWhiteSpace(block.id))
                    return Fail($"Block {i} needs a non-empty id.", out error);
                if (!ids.Add(block.id))
                    return Fail($"Block id '{block.id}' is duplicated.", out error);

                if (!Finite(block.center) || !Finite(block.size) ||
                    block.size.x <= 0f || block.size.y <= 0f || block.size.z <= 0f)
                    return Fail($"Block '{block.id}' must have finite coordinates and positive size.", out error);

                if (block.center.y - block.size.y * 0.5f < -1e-4f)
                    return Fail($"Block '{block.id}' extends below the course floor.", out error);

                float minX = block.center.x - block.size.x * 0.5f;
                float maxX = block.center.x + block.size.x * 0.5f;
                float minZ = block.center.z - block.size.z * 0.5f;
                float maxZ = block.center.z + block.size.z * 0.5f;

                if (minX - clearance < boundsMin.x - 1e-4f || maxX + clearance > boundsMax.x + 1e-4f ||
                    minZ - clearance < boundsMin.y - 1e-4f || maxZ + clearance > boundsMax.y + 1e-4f)
                    return Fail($"Block '{block.id}' leaves course bounds or lacks boundary clearance.", out error);

                if (startPosition.x >= minX - clearance && startPosition.x <= maxX + clearance &&
                    startPosition.z >= minZ - clearance && startPosition.z <= maxZ + clearance)
                    return Fail($"Block '{block.id}' lacks clearance from the start position.", out error);

                if (finishZMetres >= minZ - clearance && finishZMetres <= maxZ + clearance &&
                    Overlap(finishMinX, finishMaxX, minX - clearance, maxX + clearance))
                    return Fail($"Block '{block.id}' lacks clearance from the finish line.", out error);

                var current = new BoundsXZ(minX, maxX, minZ, maxZ);
                for (int j = 0; j < aabbs.Count; j++)
                {
                    if (current.OverlapsWithClearance(aabbs[j], clearance))
                        return Fail($"Block '{block.id}' lacks clearance from block '{blocks[j].id}'.", out error);
                }

                aabbs.Add(current);
            }

            error = null;
            return true;
        }

        private static bool Overlap(float aMin, float aMax, float bMin, float bMax) => aMax > bMin && bMax > aMin;

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector2 value) => Finite(value.x) && Finite(value.y);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

        private readonly struct BoundsXZ
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public BoundsXZ(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool OverlapsWithClearance(BoundsXZ other, float clearance)
            {
                return MaxX + clearance > other.MinX && other.MaxX + clearance > MinX &&
                       MaxZ + clearance > other.MinZ && other.MaxZ + clearance > MinZ;
            }
        }
    }
}
