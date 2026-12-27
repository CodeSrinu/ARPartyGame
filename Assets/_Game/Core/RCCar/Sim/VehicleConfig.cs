using UnityEngine;

namespace ARParty.RCCar.Sim
{
    [CreateAssetMenu(fileName = "RCCar_Config", menuName = "ARParty/RC Car Config")]
    public sealed class VehicleConfig : ScriptableObject
    {
        [Header("Chassis — metres and kilograms")]
        [Min(0.001f)] public float massKg = 1.5f;
        public Vector3 chassisSizeMetres = new Vector3(0.13f, 0.06f, 0.25f);
        public Vector3 chassisCenterMetres = new Vector3(0f, 0.03f, 0f);
        public Vector3 centerOfMassMetres = new Vector3(0f, 0.02f, 0f);

        [Header("Motor and brakes")]
        [Min(0.001f)] public float maxSpeedMetresPerSecond = 1.2f;
        [Min(0.001f)] public float timeTo90PercentSeconds = 0.8f;
        [Range(0f, 1f)] public float dragBrake = 0.1f;
        [Min(0.001f)] public float brakeAcceleration = 3f; // m/s²
        [Min(0f)] public float reverseDelaySeconds = 0.2f;

        [Header("Steering and grip")]
        [Range(1f, 80f)] public float steeringLockDegrees = 30f;
        [Min(0.001f)] public float steeringRateDegreesPerSecond = 400f;
        [Range(0f, 1f)] public float highSpeedSteeringReduction = 0.4f;
        [Min(0f)] public float lateralGripPerSecond = 8f;
        [Min(0.001f)] public float frictionCoefficient = 0.9f;
        [Min(0.001f)] public float wheelbaseMetres = 0.17f;
        [Min(0.001f)] public float yawResponsePerSecond = 25f;
        [Min(0.001f)] public float maxYawAccelerationRadiansPerSecond2 = 60f;

        /// <summary>Reject invalid configuration before creating a simulation body.</summary>
        public bool TryValidate(out string error)
        {
            if (!Positive(massKg) || !Positive(maxSpeedMetresPerSecond) ||
                !Positive(timeTo90PercentSeconds) || !Positive(brakeAcceleration) ||
                !Positive(steeringRateDegreesPerSecond) || !Positive(frictionCoefficient))
                return Fail("Mass, speed, acceleration, timing, steering rate and friction must be finite and positive.", out error);
            if (!Finite(chassisSizeMetres) || chassisSizeMetres.x <= 0f ||
                chassisSizeMetres.y <= 0f || chassisSizeMetres.z <= 0f ||
                !Finite(chassisCenterMetres) || !Finite(centerOfMassMetres))
                return Fail("Chassis size must be positive and all chassis coordinates finite.", out error);
            if (!Positive(wheelbaseMetres) || wheelbaseMetres > chassisSizeMetres.z ||
                !Positive(yawResponsePerSecond) || !Positive(maxYawAccelerationRadiansPerSecond2))
                return Fail("Wheelbase must be positive and no longer than the chassis; yaw tuning must be finite and positive.", out error);
            if (!Unit(dragBrake) || !Unit(highSpeedSteeringReduction) ||
                !NonNegative(reverseDelaySeconds) || !NonNegative(lateralGripPerSecond) ||
                !Positive(steeringLockDegrees) || steeringLockDegrees >= 90f)
                return Fail("Invalid steering, grip, brake or reverse settings.", out error);
            error = null;
            return true;
        }

        private static bool Fail(string message, out string error) { error = message; return false; }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        private static bool Positive(float value) => Finite(value) && value > 0f;
        private static bool NonNegative(float value) => Finite(value) && value >= 0f;
        private static bool Unit(float value) => Finite(value) && value >= 0f && value <= 1f;
    }
}
