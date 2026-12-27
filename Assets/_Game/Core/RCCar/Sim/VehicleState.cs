using System;
using UnityEngine;

namespace ARParty.RCCar.Sim
{
    /// <summary>Simulation snapshot in course metres. Angular velocity and steering use radians.</summary>
    [Serializable]
    public readonly struct VehicleState
    {
        public uint Tick { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public Vector3 LinearVelocity { get; }
        public Vector3 AngularVelocity { get; }
        public float SteeringRadians { get; }
        public bool Grounded { get; }
        public bool Braking { get; }
        public bool Reversing { get; }
        public uint ResetSequence { get; }

        public VehicleState(uint tick, Vector3 position, Quaternion rotation, Vector3 linearVelocity,
            Vector3 angularVelocity, float steeringRadians, bool grounded, bool braking,
            bool reversing, uint resetSequence)
        {
            Tick = tick;
            Position = position;
            Rotation = rotation;
            LinearVelocity = linearVelocity;
            AngularVelocity = angularVelocity;
            SteeringRadians = steeringRadians;
            Grounded = grounded;
            Braking = braking;
            Reversing = reversing;
            ResetSequence = resetSequence;
        }
    }
}
