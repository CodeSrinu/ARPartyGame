using System;
using System.Collections.Generic;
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


        /// <summary>
        /// Bounded zero-friction slab for AR free-driving: keeps the car supported on the
        /// confirmed floor height without race obstacles or automatic reset boundaries.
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

            return new CourseRuntime(root, groundCollider, new List<BoxCollider>(), groundMaterial, null, true, false);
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
