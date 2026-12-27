using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;

namespace ARParty.RCCar.Tests
{
    public sealed class DriveContractTests
    {
        [Test]
        public void AxesAreClampedAndResetIsPreserved()
        {
            var command = new DriveCommand(42, -3f, 4f, 2f, true);
            Assert.That(command.Tick, Is.EqualTo(42u));
            Assert.That(command.Steer, Is.EqualTo(-1f));
            Assert.That(command.Throttle, Is.EqualTo(1f));
            Assert.That(command.Brake, Is.EqualTo(1f));
            Assert.That(command.ResetRequested, Is.True);
            Assert.That(new DriveCommand(1, 3f, -3f, -2f).Throttle, Is.EqualTo(-1f));
            Assert.That(new DriveCommand(1, 3f, -3f, -2f).Brake, Is.Zero);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void NonFiniteAxesBecomeNeutral(float value)
        {
            var command = new DriveCommand(7, value, value, value, true);
            Assert.That(command.Steer, Is.Zero);
            Assert.That(command.Throttle, Is.Zero);
            Assert.That(command.Brake, Is.Zero);
            Assert.That(command.ResetRequested, Is.True);
        }

        [Test]
        public void NeutralPreservesTickAndHasNoActions()
        {
            var command = DriveCommand.Neutral(9);
            Assert.That(command.Tick, Is.EqualTo(9u));
            Assert.That(command.Steer, Is.Zero);
            Assert.That(command.Throttle, Is.Zero);
            Assert.That(command.Brake, Is.Zero);
            Assert.That(command.ResetRequested, Is.False);
        }

        [Test]
        public void StatePreservesResetSequence()
        {
            var state = new VehicleState(3, Vector3.zero, Quaternion.identity, Vector3.zero,
                Vector3.zero, 0f, true, false, false, 12);
            Assert.That(state.ResetSequence, Is.EqualTo(12u));
        }
    }
}
