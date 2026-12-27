using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;

namespace ARParty.RCCar.Tests
{
    public sealed class VehicleConfigTests
    {
        private VehicleConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<VehicleConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        [Test]
        public void DefaultsAreValid()
        {
            Assert.That(config.TryValidate(out var error), Is.True, error);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidMassIsRejected(float mass)
        {
            config.massKg = mass;
            Assert.That(config.TryValidate(out var error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void InvalidDimensionsAndCoordinatesAreRejected()
        {
            config.chassisSizeMetres = new Vector3(1f, 0f, 1f);
            Assert.That(config.TryValidate(out _), Is.False);
            config.chassisSizeMetres = Vector3.one;
            config.centerOfMassMetres = new Vector3(0f, float.NaN, 0f);
            Assert.That(config.TryValidate(out _), Is.False);
        }

        [Test]
        public void InvalidRangesAreRejected()
        {
            config.dragBrake = 1.1f;
            Assert.That(config.TryValidate(out _), Is.False);
            config.dragBrake = 0f;
            config.steeringLockDegrees = 90f;
            Assert.That(config.TryValidate(out _), Is.False);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(0.3f)]
        [TestCase(float.NaN)]
        public void InvalidWheelbaseIsRejected(float wheelbase)
        {
            config.wheelbaseMetres = wheelbase;
            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidYawTuningIsRejected(float value)
        {
            config.yawResponsePerSecond = value;
            Assert.That(config.TryValidate(out string error), Is.False);
            config.yawResponsePerSecond = 25f;
            config.maxYawAccelerationRadiansPerSecond2 = value;
            Assert.That(config.TryValidate(out error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }
    }
}
