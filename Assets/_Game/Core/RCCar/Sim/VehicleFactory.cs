using System;
using UnityEngine;

namespace ARParty.RCCar.Sim
{
    /// <summary>Creates a configured physics-only vehicle in the default physics scene.</summary>
    public static class VehicleFactory
    {
        public const float DefaultChassisDynamicFriction = 0.02f;
        public const float DefaultChassisStaticFriction = 0.02f;

        public static VehicleMotor Create(VehicleConfig config, Vector3 startPosition, Quaternion startRotation,
            Rect? soloBoundsXZ = null, Transform parent = null, PhysicsMaterial chassisMaterial = null,
            string name = "RCCar")
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!config.TryValidate(out string error))
                throw new ArgumentException("Invalid vehicle config: " + error, nameof(config));

            bool ownsMaterial = chassisMaterial == null;
            if (ownsMaterial)
            {
                chassisMaterial = new PhysicsMaterial("RCAutoChassis")
                {
                    dynamicFriction = DefaultChassisDynamicFriction,
                    staticFriction = DefaultChassisStaticFriction,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            var root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(startPosition, startRotation);

            var box = root.AddComponent<BoxCollider>();
            box.center = config.chassisCenterMetres;
            box.size = config.chassisSizeMetres;
            // Default contact offsets are large relative to a 25 cm RC chassis.
            box.contactOffset = 0.001f;
            box.sharedMaterial = chassisMaterial;

            var body = root.AddComponent<Rigidbody>();
            var motor = new VehicleMotor(config, body, box, startPosition, startRotation);
            if (ownsMaterial) motor.RuntimeMaterial = chassisMaterial;
            if (soloBoundsXZ.HasValue) motor.SetSoloBounds(soloBoundsXZ.Value);
            return motor;
        }

        public static void Destroy(VehicleMotor motor, bool immediate = false)
        {
            if (motor == null) return;
            DestroyObject(motor.Body != null ? motor.Body.gameObject : null, immediate);
            DestroyObject(motor.RuntimeMaterial, immediate);
        }

        private static void DestroyObject(UnityEngine.Object target, bool immediate)
        {
            if (target == null) return;
            if (immediate) UnityEngine.Object.DestroyImmediate(target);
            else UnityEngine.Object.Destroy(target);
        }
    }
}
