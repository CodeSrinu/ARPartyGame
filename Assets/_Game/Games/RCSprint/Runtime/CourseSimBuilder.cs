using System;
using System.Collections.Generic;
using ARParty.RCCar.Sim;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>Lifetime handle for a built course in the default 3D physics scene.</summary>
    public sealed class CourseRuntime : IDisposable
    {
        public GameObject Root { get; }
        public BoxCollider GroundCollider { get; }
        public IReadOnlyList<BoxCollider> BlockColliders { get; }
        public PhysicsMaterial GroundMaterial { get; }
        public PhysicsMaterial BlockMaterial { get; }
        public bool OwnsGroundMaterial { get; }
        public bool OwnsBlockMaterial { get; }

        public CourseRuntime(GameObject root, BoxCollider groundCollider, IReadOnlyList<BoxCollider> blockColliders,
            PhysicsMaterial groundMaterial, PhysicsMaterial blockMaterial, bool ownsGroundMaterial, bool ownsBlockMaterial)
        {
            Root = root;
            GroundCollider = groundCollider;
            BlockColliders = blockColliders;
            GroundMaterial = groundMaterial;
            BlockMaterial = blockMaterial;
            OwnsGroundMaterial = ownsGroundMaterial;
            OwnsBlockMaterial = ownsBlockMaterial;
        }

        public void Dispose()
        {
            Dispose(!Application.isPlaying);
        }

        /// <summary>Immediate cleanup for tests and deterministic scene rebuilds.</summary>
        public void DisposeImmediate()
        {
            Dispose(true);
        }

        private void Dispose(bool immediate)
        {
            DestroyObject(Root, immediate);
            if (OwnsGroundMaterial) DestroyObject(GroundMaterial, immediate);
            if (OwnsBlockMaterial) DestroyObject(BlockMaterial, immediate);
        }

        private static void DestroyObject(UnityEngine.Object target, bool immediate)
        {
            if (target == null) return;
            if (immediate) UnityEngine.Object.DestroyImmediate(target);
            else UnityEngine.Object.Destroy(target);
        }
    }

    /// <summary>
    /// Builds static course colliders from the single <see cref="CourseDefinition"/> source.
    /// Uses the default physics scene; no collision layer or project setting is changed.
    /// </summary>
    public static class CourseSimBuilder
    {
        public const float GroundThicknessMetres = 0.05f;
        public const float GroundMarginMetres = 1.5f;
        // Zero ground friction: the vehicle model supplies all longitudinal, lateral and yaw
        // tyre forces explicitly, so contact friction must not add hidden drag (audit C5).
        public const float DefaultGroundDynamicFriction = 0f;
        public const float DefaultGroundStaticFriction = 0f;
        public const float DefaultBlockFriction = 0.05f;
        public const float FreeDriveBoundaryInsetMetres = 0.2f;
        public const float FreeDriveBoundaryHeightMetres = 0.3f;
        public const float FreeDriveBoundaryThicknessMetres = 0.04f;


        /// <summary>
        /// Bounded zero-friction slab for AR free-driving: keeps the car supported on the
        /// confirmed floor height without race obstacles or automatic reset boundaries.
        /// A conservative, invisible virtual driving boundary (four static colliders marked
        /// with <see cref="VirtualBoundaryMarker"/>) follows the same placement frame so the
        /// car cannot drive off the slab. It is gameplay-only, not a detected real wall, and
        /// is inset from the slab edge by more than the chassis half-length.
        /// </summary>
        public static CourseRuntime BuildFreeDriveGround(Vector3 centerLocal, float widthMetres,
            float depthMetres, Transform parent = null, string rootName = "RCCar_FreeDriveGround")
        {
            if (!(widthMetres > 0f) || !(depthMetres > 0f))
                throw new ArgumentOutOfRangeException(nameof(widthMetres), "Free-drive ground must have positive dimensions.");

            var groundMaterial = new PhysicsMaterial("RCAutoGround")
            {
                dynamicFriction = DefaultGroundDynamicFriction,
                staticFriction = DefaultGroundStaticFriction,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };

            var root = new GameObject(rootName);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            var groundObject = new GameObject("Ground");
            groundObject.transform.SetParent(root.transform, false);
            groundObject.transform.localPosition = centerLocal + Vector3.down * (GroundThicknessMetres * 0.5f);
            var groundCollider = groundObject.AddComponent<BoxCollider>();
            groundCollider.size = new Vector3(widthMetres, GroundThicknessMetres, depthMetres);
            groundCollider.contactOffset = 0.001f;
            groundCollider.sharedMaterial = groundMaterial;

            BuildFreeDriveBoundary(root.transform, centerLocal, widthMetres, depthMetres, groundMaterial);

            return new CourseRuntime(root, groundCollider, new List<BoxCollider>(), groundMaterial, null, true, false);
        }

        /// <summary>
        /// Four invisible static walls just inside the placement-frame slab edge. Colliders only
        /// (no renderer) so the boundary is invisible during normal driving; names and the
        /// <see cref="VirtualBoundaryMarker"/> component distinguish it from real obstacles.
        /// </summary>
        private static void BuildFreeDriveBoundary(Transform groundRoot, Vector3 centerLocal,
            float widthMetres, float depthMetres, PhysicsMaterial material)
        {
            float inset = FreeDriveBoundaryInsetMetres;
            float halfWidth = Mathf.Max(0.1f, widthMetres * 0.5f - inset);
            float halfDepth = Mathf.Max(0.1f, depthMetres * 0.5f - inset);
            float height = FreeDriveBoundaryHeightMetres;
            float thickness = FreeDriveBoundaryThicknessMetres;
            float y = centerLocal.y + height * 0.5f;

            var boundaryRoot = new GameObject("VirtualBoundary");
            boundaryRoot.transform.SetParent(groundRoot, false);
            boundaryRoot.transform.localPosition = Vector3.zero;
            boundaryRoot.transform.localRotation = Quaternion.identity;

            CreateBoundaryWall(boundaryRoot.transform, "VirtualBoundary_West", material,
                new Vector3(centerLocal.x - halfWidth, y, centerLocal.z),
                new Vector3(thickness, height, halfDepth * 2f + thickness));
            CreateBoundaryWall(boundaryRoot.transform, "VirtualBoundary_East", material,
                new Vector3(centerLocal.x + halfWidth, y, centerLocal.z),
                new Vector3(thickness, height, halfDepth * 2f + thickness));
            CreateBoundaryWall(boundaryRoot.transform, "VirtualBoundary_South", material,
                new Vector3(centerLocal.x, y, centerLocal.z - halfDepth),
                new Vector3(halfWidth * 2f + thickness, height, thickness));
            CreateBoundaryWall(boundaryRoot.transform, "VirtualBoundary_North", material,
                new Vector3(centerLocal.x, y, centerLocal.z + halfDepth),
                new Vector3(halfWidth * 2f + thickness, height, thickness));
        }

        private static void CreateBoundaryWall(Transform parent, string name, PhysicsMaterial material,
            Vector3 localPosition, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = localPosition;
            wall.transform.localRotation = Quaternion.identity;
            var collider = wall.AddComponent<BoxCollider>();
            collider.size = size;
            collider.contactOffset = 0.001f;
            collider.sharedMaterial = material;
            wall.AddComponent<VirtualBoundaryMarker>();
        }

        public static CourseRuntime Build(CourseDefinition definition,
            PhysicsMaterial groundMaterial = null,
            PhysicsMaterial blockMaterial = null,
            Transform parent = null,
            string rootName = "RCCar_Course")
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!definition.TryValidate(out string error))
                throw new ArgumentException("Invalid course definition: " + error, nameof(definition));

            bool ownsGroundMaterial = groundMaterial == null;
            if (ownsGroundMaterial)
            {
                groundMaterial = new PhysicsMaterial("RCAutoGround")
                {
                    dynamicFriction = DefaultGroundDynamicFriction,
                    staticFriction = DefaultGroundStaticFriction,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            bool ownsBlockMaterial = blockMaterial == null;
            if (ownsBlockMaterial)
            {
                blockMaterial = new PhysicsMaterial("RCAutoBlock")
                {
                    dynamicFriction = DefaultBlockFriction,
                    staticFriction = DefaultBlockFriction,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            var root = new GameObject(rootName);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            Vector2 min = definition.boundsMin;
            Vector2 max = definition.boundsMax;
            float width = max.x - min.x + GroundMarginMetres * 2f;
            float depth = max.y - min.y + GroundMarginMetres * 2f;
            float centerX = (min.x + max.x) * 0.5f;
            float centerZ = (min.y + max.y) * 0.5f;

            var groundObject = new GameObject("Ground");
            groundObject.transform.SetParent(root.transform, false);
            groundObject.transform.localPosition = new Vector3(centerX, -GroundThicknessMetres * 0.5f, centerZ);
            var groundCollider = groundObject.AddComponent<BoxCollider>();
            groundCollider.size = new Vector3(width, GroundThicknessMetres, depth);
            groundCollider.sharedMaterial = groundMaterial;

            var blockColliders = new List<BoxCollider>(definition.blocks.Length);
            for (int i = 0; i < definition.blocks.Length; i++)
            {
                CourseBlock block = definition.blocks[i];
                var blockObject = new GameObject("Block_" + block.id);
                blockObject.transform.SetParent(root.transform, false);
                blockObject.transform.localPosition = block.center;
                var collider = blockObject.AddComponent<BoxCollider>();
                collider.size = block.size;
                collider.sharedMaterial = blockMaterial;
                blockColliders.Add(collider);
            }

            return new CourseRuntime(root, groundCollider, blockColliders, groundMaterial, blockMaterial,
                ownsGroundMaterial, ownsBlockMaterial);
        }
    }
}
