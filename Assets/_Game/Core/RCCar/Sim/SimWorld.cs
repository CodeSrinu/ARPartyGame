using System;
using UnityEngine;

namespace ARParty.RCCar.Sim
{
    /// <summary>
    /// Top-level fixed-tick host. It uses the engine's default 3D physics scene at the
    /// project's 50 Hz fixed timestep (0.02 s) with one engine step per tick.
    /// Tests that need fast deterministic stepping switch Physics.simulationMode to
    /// Script and call Physics.Simulate(dt) explicitly after Step(dt).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class SimWorld : MonoBehaviour
    {
        public const float TickRateHz = 50f;
        public const float TickSeconds = 1f / TickRateHz;

        private ISimTickable tickable;

        public uint Tick { get; private set; }

        public void Bind(ISimTickable target)
        {
            tickable = target;
        }

        /// <summary>Detach only the specified simulation, preserving any newer binding.</summary>
        public void Unbind(ISimTickable target)
        {
            if (ReferenceEquals(tickable, target)) tickable = null;
        }

        public void ResetTick()
        {
            Tick = 0;
        }

        /// <summary>Advance one 50 Hz tick and let the bound simulation apply its forces.</summary>
        public void Step()
        {
            Step(TickSeconds);
        }

        /// <summary>
        /// Advance one tick. This never calls Physics.Simulate; the engine simulates after
        /// FixedUpdate in auto mode, or the caller does explicitly in manual tests.
        /// </summary>
        public void Step(float dt)
        {
            if (!(dt > 0f) || float.IsNaN(dt) || float.IsInfinity(dt))
            {
                throw new ArgumentOutOfRangeException(nameof(dt), dt, "Tick duration must be finite and positive.");
            }

            Tick++;
            tickable?.SimTick(Tick, dt);
        }

        private void FixedUpdate()
        {
            Step(Time.fixedDeltaTime);
        }
    }
}
