using System.Collections.Generic;
using ARParty.Games.RCSprint;
using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;

namespace ARParty.RCCar.Tests
{
    public sealed class HandlingTests
    {
        private const float Dt = SimWorld.TickSeconds;
        private const float PositionTolerance = 0.0001f;
        private const float VelocityTolerance = 0.0001f;
        private const float AngleToleranceDegrees = 0.01f;

        private SimulationMode previousSimulationMode;
        private VehicleConfig config;
        private CourseDefinition definition;
        private CourseRuntime course;
        private VehicleMotor vehicle;
        private uint tick;

        [SetUp]
        public void SetUp()
        {
            previousSimulationMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            config = ScriptableObject.CreateInstance<VehicleConfig>();
            definition = ScriptableObject.CreateInstance<CourseDefinition>();
            definition.boundsMin = new Vector2(-2.5f, -2f);
            definition.boundsMax = new Vector2(2.5f, 12f);
            definition.startPosition = Vector3.zero;
            definition.finishZMetres = 10f;
            definition.finishWidthMetres = 3f;
            definition.blocks = new CourseBlock[0];
            Assert.That(definition.TryValidate(out string error), Is.True, error);
            course = CourseSimBuilder.Build(definition, null, null, null, "RCSprint_HandlingCourse");
            vehicle = CreateVehicle("RCCar_HandlingTest");
            tick = 0;
        }

        [TearDown]
        public void TearDown()
        {
            if (vehicle != null) VehicleFactory.Destroy(vehicle, true);
            vehicle = null;
            if (course != null) course.DisposeImmediate();
            course = null;
            if (definition != null) Object.DestroyImmediate(definition);
            if (config != null) Object.DestroyImmediate(config);
            Physics.simulationMode = previousSimulationMode;
        }

        private VehicleMotor CreateVehicle(string name)
        {
            var bounds = new Rect(definition.boundsMin.x, definition.boundsMin.y,
                definition.boundsMax.x - definition.boundsMin.x, definition.boundsMax.y - definition.boundsMin.y);
            return VehicleFactory.Create(config, definition.startPosition, Quaternion.identity, bounds, null, null, name);
        }

        private VehicleState Step(float steer = 0f, float throttle = 0f, float brake = 0f, bool reset = false)
        {
            tick++;
            vehicle.Apply(new DriveCommand(tick, steer, throttle, brake, reset), Dt);
            Physics.Simulate(Dt);
            return vehicle.GetState();
        }

        private void Settle(int ticks = 5)
        {
            for (int i = 0; i < ticks; i++) Step();
        }

        private static float HorizontalSpeed(VehicleState state)
        {
            return new Vector2(state.LinearVelocity.x, state.LinearVelocity.z).magnitude;
        }

        private static float SignedYawDegrees(Quaternion rotation)
        {
            float yaw = rotation.eulerAngles.y;
            return yaw > 180f ? yaw - 360f : yaw;
        }

        [Test]
        public void AccelerationReachesTopSpeedAndT90Targets()
        {
            Settle();
            float targetT90 = config.timeTo90PercentSeconds;
            float observedT90 = -1f;
            VehicleState last = default;
            for (int i = 1; i <= 200; i++)
            {
                last = Step(0f, 1f, 0f);
                if (observedT90 < 0f && last.LinearVelocity.z >= 0.9f * config.maxSpeedMetresPerSecond)
                    observedT90 = i * Dt;
            }

            Assert.That(last.Grounded, Is.True);
            Assert.That(observedT90, Is.EqualTo(targetT90).Within(targetT90 * 0.1f), "0-to-90% acceleration time");
            Assert.That(last.LinearVelocity.z, Is.EqualTo(config.maxSpeedMetresPerSecond).Within(config.maxSpeedMetresPerSecond * 0.05f), "top speed");
        }

        [Test]
        public void FullBrakeFromTopSpeedStopsWithinQuarterMetre()
        {
            Settle();
            VehicleState moving = default;
            for (int i = 0; i < 160; i++) moving = Step(0f, 1f, 0f);
            Assert.That(moving.LinearVelocity.z, Is.GreaterThan(0.95f * config.maxSpeedMetresPerSecond));

            float startZ = moving.Position.z;
            VehicleState stopped = moving;
            float stopTime = -1f;
            for (int i = 1; i <= 100; i++)
            {
                stopped = Step(0f, 0f, 1f);
                if (HorizontalSpeed(stopped) <= 0.01f)
                {
                    stopTime = i * Dt;
                    break;
                }
            }

            Assert.That(stopTime, Is.GreaterThan(0f), "car did not stop under full brake");
            Assert.That(stopped.Braking, Is.True);
            Assert.That(stopped.Position.z - startZ, Is.LessThanOrEqualTo(0.25f), "braking distance from top speed");

            float restingZ = stopped.Position.z;
            for (int i = 0; i < 10; i++) stopped = Step(0f, 0f, 1f);
            Assert.That(HorizontalSpeed(stopped), Is.LessThanOrEqualTo(0.005f));
            Assert.That(Mathf.Abs(stopped.Position.z - restingZ), Is.LessThanOrEqualTo(0.005f));
        }

        [Test]
        public void SteeringLockToLockTakesAboutFifteenHundredthsOfASecond()
        {
            Settle();
            float lockRadians = config.steeringLockDegrees * Mathf.Deg2Rad;
            int guard = 0;
            while (vehicle.SteeringRadians > -lockRadians + 1e-4f && guard++ < 50) Step(-1f);
            Assert.That(vehicle.SteeringRadians, Is.EqualTo(-lockRadians).Within(1e-3f));

            int ticksToOppositeLock = 0;
            while (vehicle.SteeringRadians < lockRadians - 1e-3f && ticksToOppositeLock < 50)
            {
                Step(1f);
                ticksToOppositeLock++;
            }

            Assert.That(ticksToOppositeLock * Dt, Is.EqualTo(0.15f).Within(0.02f));
            Assert.That(vehicle.SteeringRadians, Is.EqualTo(lockRadians).Within(2e-3f));
        }

        [Test]
        public void LowSpeedFullLockTurningRadiusIsWithinTarget()
        {
            Settle();
            for (int i = 0; i < 150; i++) Step(1f, 0.25f, 0f);

            const int samples = 100;
            float speedSum = 0f;
            float yawRateSum = 0f;
            for (int i = 0; i < samples; i++)
            {
                VehicleState state = Step(1f, 0.25f, 0f);
                Assert.That(state.Grounded, Is.True);
                speedSum += HorizontalSpeed(state);
                yawRateSum += Mathf.Abs(state.AngularVelocity.y);
            }

            float averageSpeed = speedSum / samples;
            float averageYawRate = yawRateSum / samples;
            Assert.That(averageSpeed, Is.GreaterThan(0.15f));
            Assert.That(averageYawRate, Is.GreaterThan(0.1f));
            float radius = averageSpeed / averageYawRate;
            Assert.That(radius, Is.LessThanOrEqualTo(0.45f), $"turning radius {radius:F3} m");
            Assert.That(radius, Is.GreaterThan(0.1f), "sanity check: car should actually be turning");
        }

        [Test]
        public void StraightLineDriftOverThreeMetresIsWithinFiveCentimetres()
        {
            Settle();
            float startX = vehicle.Body.position.x;
            VehicleState last = default;
            int guard = 0;
            while (guard++ < 250)
            {
                last = Step(0f, 1f, 0f);
                if (last.Position.z >= 3f) break;
            }

            Assert.That(last.Position.z, Is.GreaterThanOrEqualTo(3f));
            Assert.That(Mathf.Abs(last.Position.x - startX), Is.LessThanOrEqualTo(0.05f), "lateral drift over 3 m");
            Assert.That(Mathf.Abs(SignedYawDegrees(last.Rotation)), Is.LessThanOrEqualTo(1f));
        }

        [Test]
        public void VehicleSettlesToRestAfterSpawnWithinOneSecond()
        {
            VehicleState state = default;
            for (int i = 0; i < 50; i++) state = Step();
            Assert.That(state.LinearVelocity.magnitude, Is.LessThanOrEqualTo(0.01f));
            Assert.That(Mathf.Abs(state.AngularVelocity.y), Is.LessThanOrEqualTo(0.01f));
            Assert.That(state.Grounded, Is.True);
            Assert.That(Mathf.Abs(state.Position.x), Is.LessThanOrEqualTo(0.002f));
            Assert.That(Mathf.Abs(state.Position.z), Is.LessThanOrEqualTo(0.002f));
        }

        [Test]
        public void CoastingDecelerationMatchesDragBrakeConfigWithoutHiddenFriction()
        {
            Settle();
            const float initialSpeed = 1f;
            vehicle.Body.linearVelocity = new Vector3(0f, 0f, initialSpeed);
            vehicle.Body.angularVelocity = Vector3.zero;

            for (int i = 0; i < 50; i++) Step();

            float tau = config.timeTo90PercentSeconds / Mathf.Log(10f);
            float decayPerSecond = config.dragBrake / tau;
            float expected = initialSpeed * Mathf.Pow(1f - decayPerSecond * Dt, 50);
            float actual = vehicle.Body.linearVelocity.z;
            Assert.That(vehicle.Body.linearDamping, Is.Zero);
            Assert.That(vehicle.Body.angularDamping, Is.Zero);
            Assert.That(actual, Is.GreaterThan(0.5f), "car should coast, not stop instantly");
            Assert.That(actual, Is.EqualTo(expected).Within(0.02f), $"coasting speed expected {expected:F3}, got {actual:F3}");
        }

        [Test]
        public void ReverseEngagesOnlyAfterStopDelayFromStandstill()
        {
            Settle();
            float startZ = vehicle.Body.position.z;
            float firstReverseTime = -1f;
            bool movedOrReversedBeforeDelay = false;
            VehicleState last = default;
            for (int i = 1; i <= 50; i++)
            {
                last = Step(0f, -1f, 0f);
                float time = i * Dt;
                if (last.Reversing && firstReverseTime < 0f) firstReverseTime = time;
                if (time < config.reverseDelaySeconds - 1e-4f &&
                    (last.Reversing || last.LinearVelocity.z < -0.01f || last.Position.z < startZ - 0.002f))
                    movedOrReversedBeforeDelay = true;
            }

            Assert.That(movedOrReversedBeforeDelay, Is.False, "reverse must wait for the stop delay");
            Assert.That(firstReverseTime, Is.GreaterThanOrEqualTo(config.reverseDelaySeconds - 1e-4f));
            Assert.That(firstReverseTime, Is.LessThanOrEqualTo(config.reverseDelaySeconds + 0.08f));
            Assert.That(last.Reversing, Is.True);
            Assert.That(last.LinearVelocity.z, Is.LessThan(-0.15f));
            Assert.That(last.Position.z, Is.LessThan(startZ - 0.02f));
        }

        [Test]
        public void ForwardToReverseBrakesThenWaitsForStopDelay()
        {
            Settle();
            for (int i = 0; i < 50; i++) Step(0f, 1f, 0f);

            float stopTime = -1f;
            float reverseTime = -1f;
            float time = 0f;
            for (int i = 1; i <= 160; i++)
            {
                VehicleState state = Step(0f, -1f, 0f);
                time = i * Dt;
                if (stopTime < 0f && HorizontalSpeed(state) <= VehicleMotor.StopSpeedMetresPerSecond + 0.005f)
                    stopTime = time;
                if (reverseTime < 0f && state.Reversing)
                    reverseTime = time;

                Assert.That(
                    stopTime >= 0f && reverseTime < 0f && time > stopTime + 0.12f && time < stopTime + 0.18f && state.Reversing,
                    Is.False, $"reverse engaged too early at t={time:F2}s (stopped at {stopTime:F2}s)");
            }

            Assert.That(stopTime, Is.GreaterThan(0f), "car never stopped under reverse request");
            Assert.That(reverseTime, Is.GreaterThan(0f), "reverse never engaged");
            Assert.That(reverseTime - stopTime, Is.GreaterThanOrEqualTo(config.reverseDelaySeconds - 0.03f));
            Assert.That(reverseTime - stopTime, Is.LessThanOrEqualTo(config.reverseDelaySeconds + 0.15f));
        }

        [Test]
        public void HundredSeededImpactsAgainstThinBlockHaveNoPassThrough()
        {
            VehicleFactory.Destroy(vehicle, true);
            vehicle = null;

            var impactCourse = ScriptableObject.CreateInstance<CourseDefinition>();
            try
            {
                impactCourse.boundsMin = new Vector2(-0.8f, -0.5f);
                impactCourse.boundsMax = new Vector2(0.8f, 3.8f);
                impactCourse.startPosition = Vector3.zero;
                impactCourse.finishZMetres = 3f;
                impactCourse.finishWidthMetres = 1f;
                impactCourse.minimumClearanceMetres = 0.15f;
                impactCourse.blocks = new[]
                {
                    new CourseBlock("thin", new Vector3(0f, 0.035f, 1f), new Vector3(0.25f, 0.07f, 0.06f))
                };
                Assert.That(impactCourse.TryValidate(out string error), Is.True, error);
                course.DisposeImmediate();
                course = CourseSimBuilder.Build(impactCourse, null, null, null, "RCSprint_ImpactCourse");

                var wideBounds = new Rect(-4f, -4f, 8f, 12f);
                vehicle = VehicleFactory.Create(config, impactCourse.startPosition, Quaternion.identity,
                    wideBounds, null, null, "RCCar_ImpactTest");
                vehicle.ClearSoloBounds();

                CourseBlock block = impactCourse.blocks[0];
                Transform blockTransform = course.BlockColliders[0].transform;
                Vector3 initialBlockPosition = blockTransform.position;
                Quaternion initialBlockRotation = blockTransform.rotation;
                float halfCarWidth = config.chassisSizeMetres.x * 0.5f;
                float halfCarLength = config.chassisSizeMetres.z * 0.5f;
                int contacts = 0;

                for (int seed = 1; seed <= 100; seed++)
                {
                    var rng = new System.Random(seed * 7919 + 17);
                    float angleDegrees;
                    float targetX;
                    int kind = seed % 4;
                    if (kind == 0)
                    {
                        angleDegrees = 0f;
                        targetX = block.center.x + ((float)rng.NextDouble() * 2f - 1f) * 0.04f;
                    }
                    else if (kind == 1)
                    {
                        angleDegrees = ((float)rng.NextDouble() * 2f - 1f) * 28f;
                        targetX = block.center.x + ((float)rng.NextDouble() * 2f - 1f) * 0.05f;
                    }
                    else if (kind == 2)
                    {
                        float side = rng.Next(2) == 0 ? -1f : 1f;
                        angleDegrees = side * (8f + (float)rng.NextDouble() * 12f);
                        targetX = block.center.x + side * (block.size.x * 0.5f - 0.02f);
                    }
                    else
                    {
                        angleDegrees = ((float)rng.NextDouble() * 2f - 1f) * 16f;
                        targetX = block.center.x + ((float)rng.NextDouble() * 2f - 1f) * 0.06f;
                    }

                    Quaternion rotation = Quaternion.Euler(0f, angleDegrees, 0f);
                    Vector3 direction = rotation * Vector3.forward;
                    Vector3 contactPoint = new Vector3(targetX, 0f, block.Min.z);
                    Vector3 start = contactPoint - direction * (halfCarLength + 0.35f);
                    start.y = 0f;

                    vehicle.ResetToStart();
                    vehicle.Body.position = start;
                    vehicle.Body.rotation = rotation;
                    vehicle.Body.transform.SetPositionAndRotation(start, rotation);
                    vehicle.Body.linearVelocity = direction * config.maxSpeedMetresPerSecond;
                    vehicle.Body.angularVelocity = Vector3.zero;
                    Physics.SyncTransforms();

                    bool touched = false;
                    for (int i = 0; i < 35; i++)
                    {
                        VehicleState state = Step(0f, 1f, 0f);
                        Vector3 pos = state.Position;
                        if (pos.x > block.Min.x && pos.x < block.Max.x && pos.z > block.Min.z && pos.z < block.Max.z)
                            Assert.Fail($"seed {seed}: car centre penetrated block at {pos}");

                        float yawRadians = state.Rotation.eulerAngles.y * Mathf.Deg2Rad;
                        float cos = Mathf.Abs(Mathf.Cos(yawRadians));
                        float sin = Mathf.Abs(Mathf.Sin(yawRadians));
                        float blockHalfX = block.size.x * 0.5f;
                        float blockHalfZ = block.size.z * 0.5f;
                        float localDx = pos.x - block.center.x;
                        float localDz = pos.z - block.center.z;
                        float rotatedDx = localDx * cos - localDz * sin;
                        float rotatedDz = localDx * sin + localDz * cos;
                        float projectedBlockX = blockHalfX * cos + blockHalfZ * sin;
                        float projectedBlockZ = blockHalfX * sin + blockHalfZ * cos;
                        if (Mathf.Abs(rotatedDx) <= halfCarWidth + projectedBlockX + 0.015f &&
                            Mathf.Abs(rotatedDz) <= halfCarLength + projectedBlockZ + 0.015f)
                            touched = true;

                        if (pos.z > block.Max.z + 0.005f &&
                            Mathf.Abs(pos.x - block.center.x) < blockHalfX + halfCarWidth - 0.005f)
                            Assert.Fail($"seed {seed}: car passed through block at {pos}");
                    }

                    if (touched) contacts++;
                    Assert.That(Vector3.Distance(blockTransform.position, initialBlockPosition), Is.LessThan(1e-5f),
                        $"seed {seed}: block moved");
                    Assert.That(Quaternion.Angle(blockTransform.rotation, initialBlockRotation), Is.LessThan(1e-3f),
                        $"seed {seed}: block rotated");
                    Assert.That(course.BlockColliders[0].GetComponent<Rigidbody>(), Is.Null);
                }

                Assert.That(contacts, Is.EqualTo(100), "every seeded run must actually reach the block");
            }
            finally
            {
                if (course != null) course.DisposeImmediate();
                Object.DestroyImmediate(impactCourse);
            }
        }

        [Test]
        public void InitialOverlapDoesNotLaunchVehicleOutOfBounds()
        {
            VehicleFactory.Destroy(vehicle, true);
            vehicle = null;

            var overlapDefinition = ScriptableObject.CreateInstance<CourseDefinition>();
            try
            {
                overlapDefinition.boundsMin = new Vector2(-0.8f, -0.5f);
                overlapDefinition.boundsMax = new Vector2(0.8f, 3.8f);
                overlapDefinition.startPosition = Vector3.zero;
                overlapDefinition.finishZMetres = 3f;
                overlapDefinition.finishWidthMetres = 1f;
                overlapDefinition.minimumClearanceMetres = 0.15f;
                overlapDefinition.blocks = new[]
                {
                    new CourseBlock("block", new Vector3(0f, 0.035f, 0.35f), new Vector3(0.25f, 0.07f, 0.06f))
                };
                Assert.That(overlapDefinition.TryValidate(out string error), Is.True, error);
                course.DisposeImmediate();
                course = CourseSimBuilder.Build(overlapDefinition, null, null, null, "RCSprint_OverlapCourse");

                var bounds = new Rect(overlapDefinition.boundsMin.x, overlapDefinition.boundsMin.y,
                    overlapDefinition.boundsMax.x - overlapDefinition.boundsMin.x,
                    overlapDefinition.boundsMax.y - overlapDefinition.boundsMin.y);
                vehicle = VehicleFactory.Create(config, new Vector3(0f, 0f, 0.35f), Quaternion.identity,
                    bounds, null, null, "RCCar_OverlapTest");

                VehicleState last = default;
                for (int i = 0; i < 50; i++) last = Step();
                Assert.That(bounds.Contains(new Vector2(last.Position.x, last.Position.z)), Is.True,
                    $"overlap launch left bounds at {last.Position}");
                Assert.That(last.LinearVelocity.magnitude, Is.LessThan(2f));
            }
            finally
            {
                if (course != null) course.DisposeImmediate();
                Object.DestroyImmediate(overlapDefinition);
            }
        }

        [Test]
        public void ResetRequestAndOutOfBoundsRecoveryZeroStateAndIncrementSequence()
        {
            Settle();
            for (int i = 0; i < 50; i++) Step(0.5f, 0.8f, 0f);
            VehicleState moving = vehicle.GetState();
            Assert.That(HorizontalSpeed(moving), Is.GreaterThan(0.2f));

            VehicleState reset = Step(reset: true);
            Assert.That(reset.ResetSequence, Is.EqualTo(1u));
            Assert.That(Vector3.Distance(reset.Position, definition.startPosition), Is.LessThan(0.002f));
            Assert.That(reset.LinearVelocity.magnitude, Is.LessThan(1e-4f));
            Assert.That(reset.AngularVelocity.magnitude, Is.LessThan(1e-4f));
            Assert.That(reset.SteeringRadians, Is.Zero);
            Assert.That(reset.Braking, Is.False);
            Assert.That(reset.Reversing, Is.False);

            for (int i = 0; i < 40; i++) Step(0.3f, 0.8f, 0f);
            float outsideZ = definition.boundsMax.y + 0.5f;
            vehicle.Body.position = new Vector3(0f, 0f, outsideZ);
            vehicle.Body.transform.position = vehicle.Body.position;
            vehicle.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();

            uint sequenceBefore = vehicle.ResetSequence;
            float elapsed = 0f;
            VehicleState recovered = vehicle.GetState();
            for (int i = 1; i <= 100; i++)
            {
                recovered = Step();
                elapsed = i * Dt;
                if (recovered.ResetSequence > sequenceBefore) break;
            }

            Assert.That(elapsed, Is.LessThanOrEqualTo(2f));
            Assert.That(recovered.ResetSequence, Is.EqualTo(sequenceBefore + 1u));
            Assert.That(Vector3.Distance(recovered.Position, definition.startPosition), Is.LessThan(0.002f));
            Assert.That(HorizontalSpeed(recovered), Is.LessThan(0.01f));
        }

        [Test]
        public void SameRecordedInputsAtThirtyAndSixtyFramesPerSecondAgree()
        {
            // Remove the SetUp vehicle so the two rate runs start on an empty course;
            // otherwise it overlaps the run vehicle and perturbs each run differently.
            VehicleFactory.Destroy(vehicle, true);
            vehicle = null;

            VehicleState state30 = RunRecordedAtRenderRate(30, out int frames30);
            VehicleState state60 = RunRecordedAtRenderRate(60, out int frames60);

            Assert.That(frames30, Is.LessThan(frames60));
            Assert.That(Vector3.Distance(state30.Position, state60.Position), Is.LessThanOrEqualTo(PositionTolerance));
            Assert.That(Vector3.Distance(state30.LinearVelocity, state60.LinearVelocity), Is.LessThanOrEqualTo(VelocityTolerance));
            Assert.That(Quaternion.Angle(state30.Rotation, state60.Rotation), Is.LessThanOrEqualTo(AngleToleranceDegrees));
            Assert.That(state30.ResetSequence, Is.EqualTo(state60.ResetSequence));
        }

        private static DriveCommand RecordedCommand(uint commandTick)
        {
            float steer = commandTick > 20u && commandTick <= 90u ? 0.8f : 0f;
            float throttle = commandTick <= 100u ? 1f : 0f;
            float brake = commandTick > 100u && commandTick <= 110u ? 1f : 0f;
            return new DriveCommand(commandTick, steer, throttle, brake);
        }

        private VehicleState RunRecordedAtRenderRate(int renderFps, out int frameCount)
        {
            var bounds = new Rect(definition.boundsMin.x, definition.boundsMin.y,
                definition.boundsMax.x - definition.boundsMin.x, definition.boundsMax.y - definition.boundsMin.y);
            VehicleMotor motor = VehicleFactory.Create(config, definition.startPosition, Quaternion.identity,
                bounds, null, null, "RCCar_RateTest_" + renderFps);
            try
            {
                const int totalTicks = 150;
                double frameDt = 1.0 / renderFps;
                double accumulator = 0d;
                int simulatedTicks = 0;
                frameCount = 0;
                while (simulatedTicks < totalTicks)
                {
                    accumulator += frameDt;
                    while (accumulator + 1e-9 >= Dt && simulatedTicks < totalTicks)
                    {
                        accumulator -= Dt;
                        simulatedTicks++;
                        uint commandTick = (uint)simulatedTicks;
                        motor.Apply(RecordedCommand(commandTick), Dt);
                        Physics.Simulate(Dt);
                    }

                    frameCount++;
                    if (frameCount > 100000) Assert.Fail("render loop did not finish");
                }

                return motor.GetState();
            }
            finally
            {
                VehicleFactory.Destroy(motor, true);
            }
        }
    }
}
