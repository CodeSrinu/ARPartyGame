using System;
using UnityEngine;

namespace ARParty.RCCar.Sim
{
    /// <summary>
    /// Planar arcade vehicle model on one dynamic Rigidbody in real metres, kilograms and seconds.
    /// Roll and pitch are constrained; steering and lateral grip produce yaw on the flat course.
    /// Apply() only reads the command, updates steering and adds forces/torque. It never steps physics.
    /// </summary>
    public sealed class VehicleMotor
    {
        public const float StopSpeedMetresPerSecond = 0.02f;
        private const float InputDeadzone = 0.001f;

        private readonly Rigidbody body;
        private readonly Collider chassisCollider;
        private readonly RaycastHit[] groundHits = new RaycastHit[6];

        private readonly float massKg;
        private readonly float maxSpeed;
        private readonly float stallForceNewtons;
        private readonly float dragBrake;
        private readonly float brakeAcceleration;
        private readonly float reverseDelay;
        private readonly float steeringLockRadians;
        private readonly float steeringRateRadiansPerSecond;
        private readonly float highSpeedSteeringReduction;
        private readonly float lateralGripPerSecond;
        private readonly float frictionCoefficient;
        private readonly float wheelbaseMetres;
        private readonly float yawResponsePerSecond;
        private readonly float maxYawAcceleration;
        private readonly float yawInertia;
        private readonly float halfChassisHeight;

        private Vector3 startPosition;
        private Quaternion startRotation = Quaternion.identity;

        private bool hasSoloBounds;
        private Rect soloBoundsXZ;

        private float steeringRadians;
        private float reverseHoldTimer;
        private bool reverseEngaged;
        private bool grounded;
        private bool braking;
        private bool reversing;
        private uint resetSequence;
        private uint lastTick;

        public Rigidbody Body => body;
        public Collider Collider => chassisCollider;
        public PhysicsMaterial RuntimeMaterial { get; internal set; }
        public float SteeringRadians => steeringRadians;
        public uint ResetSequence => resetSequence;
        public float MaxSpeedMetresPerSecond => maxSpeed;
        public int LastGroundProbeHits { get; private set; }

        public VehicleMotor(VehicleConfig config, Rigidbody body, Collider chassisCollider,
            Vector3 startPosition, Quaternion startRotation)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!config.TryValidate(out string validationError))
                throw new ArgumentException("Invalid vehicle config: " + validationError, nameof(config));
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (chassisCollider == null) throw new ArgumentNullException(nameof(chassisCollider));

            this.body = body;
            this.chassisCollider = chassisCollider;

            massKg = config.massKg;
            maxSpeed = config.maxSpeedMetresPerSecond;
            // Brushed-DC first-order model: v(t) = vmax * (1 - exp(-t/tau)), t90 = tau * ln(10).
            float tau = config.timeTo90PercentSeconds / Mathf.Log(10f);
            stallForceNewtons = massKg * maxSpeed / tau;
            dragBrake = config.dragBrake;
            brakeAcceleration = config.brakeAcceleration;
            reverseDelay = config.reverseDelaySeconds;
            steeringLockRadians = config.steeringLockDegrees * Mathf.Deg2Rad;
            steeringRateRadiansPerSecond = config.steeringRateDegreesPerSecond * Mathf.Deg2Rad;
            highSpeedSteeringReduction = config.highSpeedSteeringReduction;
            lateralGripPerSecond = config.lateralGripPerSecond;
            frictionCoefficient = config.frictionCoefficient;
            wheelbaseMetres = config.wheelbaseMetres;
            yawResponsePerSecond = config.yawResponsePerSecond;
            maxYawAcceleration = config.maxYawAccelerationRadiansPerSecond2;
            yawInertia = Mathf.Max(1e-6f, massKg * (config.chassisSizeMetres.x * config.chassisSizeMetres.x +
                                                      config.chassisSizeMetres.z * config.chassisSizeMetres.z) / 12f);
            halfChassisHeight = config.chassisSizeMetres.y * 0.5f;

            if (chassisCollider is BoxCollider boxCollider)
            {
                boxCollider.center = config.chassisCenterMetres;
                boxCollider.size = config.chassisSizeMetres;
            }

            body.mass = config.massKg;
            body.useGravity = true;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = config.centerOfMassMetres;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.maxDepenetrationVelocity = 2f;

            this.startPosition = startPosition;
            this.startRotation = startRotation;
            PlaceAt(startPosition, startRotation);
            resetSequence = 0;
        }

        /// <summary>Enable solo out-of-bounds recovery inside this XZ rectangle (x = X, y = Z).</summary>
        public void SetSoloBounds(Rect boundsXZ)
        {
            if (!Finite(boundsXZ.x) || !Finite(boundsXZ.y) || !Finite(boundsXZ.width) || !Finite(boundsXZ.height) ||
                boundsXZ.width <= 0f || boundsXZ.height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(boundsXZ), "Bounds must be finite with positive width and height.");
            hasSoloBounds = true;
            soloBoundsXZ = boundsXZ;
        }

        public void ClearSoloBounds()
        {
            hasSoloBounds = false;
        }

        public void SetStartPose(Vector3 position, Quaternion rotation)
        {
            if (!Finite(position) || !IsFinite(rotation))
                throw new ArgumentOutOfRangeException(nameof(position), "Start pose must be finite.");
            startPosition = position;
            startRotation = rotation;
        }

        /// <summary>Reset to the validated start pose, zero velocities and clear all cached input state.</summary>
        public void ResetToStart()
        {
            PlaceAt(startPosition, startRotation);
            steeringRadians = 0f;
            reverseHoldTimer = 0f;
            reverseEngaged = false;
            braking = false;
            reversing = false;
            grounded = CheckGrounded();
            resetSequence++;
        }

        /// <summary>
        /// Apply one driver command for dt seconds. Call once per fixed tick before Physics.Simulate
        /// (manual test mode) or inside FixedUpdate (engine automatic simulation).
        /// </summary>
        public void Apply(DriveCommand command, float dt)
        {
            if (!(dt > 0f) || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt), dt, "Tick duration must be finite and positive.");

            lastTick = command.Tick;

            if (command.ResetRequested)
            {
                ResetToStart();
                return;
            }

            if (hasSoloBounds && !soloBoundsXZ.Contains(new Vector2(body.position.x, body.position.z)))
            {
                ResetToStart();
                return;
            }

            Vector3 forward = ForwardOnPlane();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            float forwardSpeed = Vector3.Dot(body.linearVelocity, forward);

            UpdateSteering(command.Steer, forwardSpeed, dt);
            grounded = CheckGrounded();
            braking = false;
            reversing = false;

            if (!grounded)
            {
                reverseHoldTimer = 0f;
                reverseEngaged = false;
                return;
            }

            float longitudinalAcceleration = ResolveLongitudinalAcceleration(command, forwardSpeed, dt);
            if (Mathf.Abs(longitudinalAcceleration) > 1e-6f)
                body.AddForce(forward * (massKg * longitudinalAcceleration), ForceMode.Force);

            // Lateral grip removes sideways velocity with an acceleration cap set by tyre friction.
            float lateralSpeed = Vector3.Dot(body.linearVelocity, right);
            if (Mathf.Abs(lateralSpeed) > 1e-5f)
            {
                float gripLimit = frictionCoefficient * Mathf.Abs(Physics.gravity.y);
                float lateralAcceleration = Mathf.Clamp(-lateralSpeed * lateralGripPerSecond, -gripLimit, gripLimit);
                body.AddForce(right * (massKg * lateralAcceleration), ForceMode.Force);
            }

            // Yaw-rate servo tracks the kinematic bicycle target for the current steering angle.
            float targetYawRate = forwardSpeed * Mathf.Tan(steeringRadians) / wheelbaseMetres;
            float currentYawRate = body.angularVelocity.y;
            float yawAcceleration = Mathf.Clamp((targetYawRate - currentYawRate) * yawResponsePerSecond,
                -maxYawAcceleration, maxYawAcceleration);
            if (Mathf.Abs(yawAcceleration) > 1e-5f)
                body.AddTorque(Vector3.up * (yawInertia * yawAcceleration), ForceMode.Force);
        }

        public VehicleState GetState()
        {
            return new VehicleState(lastTick, body.position, body.rotation, body.linearVelocity,
                body.angularVelocity, steeringRadians, grounded, braking, reversing, resetSequence);
        }

        private void UpdateSteering(float steerInput, float forwardSpeed, float dt)
        {
            float speedFraction = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maxSpeed);
            float allowedAngle = steeringLockRadians * (1f - highSpeedSteeringReduction * speedFraction);
            float targetAngle = Mathf.Clamp(steerInput, -1f, 1f) * allowedAngle;
            steeringRadians = Mathf.MoveTowards(steeringRadians, targetAngle,
                steeringRateRadiansPerSecond * dt);
        }

        private float ResolveLongitudinalAcceleration(DriveCommand command, float forwardSpeed, float dt)
        {
            float throttle = command.Throttle;
            float brake = command.Brake;

            if (brake > InputDeadzone)
            {
                reverseHoldTimer = 0f;
                reverseEngaged = false;
                braking = brake > InputDeadzone;
                return StopAcceleration(forwardSpeed, brakeAcceleration * brake, dt);
            }

            if (throttle > InputDeadzone)
            {
                reverseHoldTimer = 0f;
                reverseEngaged = false;
                if (forwardSpeed < -StopSpeedMetresPerSecond)
                {
                    braking = true;
                    return StopAcceleration(forwardSpeed, brakeAcceleration * throttle, dt);
                }

                return stallForceNewtons * (throttle - forwardSpeed / maxSpeed) / massKg;
            }

            if (throttle < -InputDeadzone)
            {
                if (forwardSpeed > StopSpeedMetresPerSecond)
                {
                    reverseHoldTimer = 0f;
                    reverseEngaged = false;
                    braking = true;
                    return StopAcceleration(forwardSpeed, brakeAcceleration * Mathf.Abs(throttle), dt);
                }

                if (!reverseEngaged)
                {
                    // Hold the car at rest while the stop delay runs before permitting reverse.
                    reverseHoldTimer += dt;
                    braking = true;
                    if (reverseHoldTimer + 1e-5f < reverseDelay)
                        return StopAcceleration(forwardSpeed, brakeAcceleration, dt);

                    reverseEngaged = true;
                }

                reversing = true;
                braking = false;
                return stallForceNewtons * (throttle - forwardSpeed / maxSpeed) / massKg;
            }

            reverseHoldTimer = 0f;
            reverseEngaged = false;
            // ESC drag brake: deceleration is proportional to speed and vanishes at rest.
            if (Mathf.Abs(forwardSpeed) <= 1e-5f) return 0f;
            return -dragBrake * (stallForceNewtons / massKg) * (forwardSpeed / maxSpeed);
        }

        private static float StopAcceleration(float forwardSpeed, float maxDeceleration, float dt)
        {
            float absSpeed = Mathf.Abs(forwardSpeed);
            if (absSpeed <= 1e-5f) return 0f;
            float deceleration = Mathf.Min(maxDeceleration, absSpeed / dt);
            return -Mathf.Sign(forwardSpeed) * deceleration;
        }

        private Vector3 ForwardOnPlane()
        {
            Vector3 forward = body.rotation * Vector3.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector3.forward;
        }

        private bool CheckGrounded()
        {
            Vector3 localCenter = chassisCollider is BoxCollider box ? box.center : new Vector3(0f, halfChassisHeight, 0f);
            Vector3 worldCenter = body.position + body.rotation * localCenter;
            float probeDistance = halfChassisHeight + 0.03f;
            int count = Physics.RaycastNonAlloc(worldCenter, Vector3.down, groundHits, probeDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            LastGroundProbeHits = count;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == chassisCollider) continue;
                if (hit.normal.y > 0.5f) return true;
            }

            return false;
        }

        /// <summary>Diagnostic probe: returns the first non-self collider below the chassis.</summary>
        public bool TryProbeGround(out RaycastHit hit)
        {
            Vector3 localCenter = chassisCollider is BoxCollider box ? box.center : new Vector3(0f, halfChassisHeight, 0f);
            Vector3 worldCenter = body.position + body.rotation * localCenter;
            float distance = halfChassisHeight + 0.25f;
            RaycastHit[] hits = Physics.RaycastAll(worldCenter, Vector3.down, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == chassisCollider) continue;
                hit = hits[i];
                return true;
            }
            hit = default;
            return false;
        }

        private void PlaceAt(Vector3 position, Quaternion rotation)
        {
            body.position = position;
            body.rotation = rotation;
            body.transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

        private static bool IsFinite(Quaternion value) =>
            Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);
    }
}
