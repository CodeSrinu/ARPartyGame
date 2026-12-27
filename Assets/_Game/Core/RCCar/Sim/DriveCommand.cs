using System;

namespace ARParty.RCCar.Sim
{
    /// <summary>
    /// One tick of driver intent. Positive throttle requests forward drive.
    /// Negative throttle brakes forward motion before requesting reverse after the configured stop delay.
    /// Brake is an independent 0–1 request that takes priority over drive.
    /// </summary>
    [Serializable]
    public readonly struct DriveCommand
    {
        public uint Tick { get; }
        public float Steer { get; }
        public float Throttle { get; }
        public float Brake { get; }
        public bool ResetRequested { get; }

        public DriveCommand(uint tick, float steer, float throttle, float brake, bool resetRequested = false)
        {
            Tick = tick;
            Steer = ClampFinite(steer, -1f, 1f);
            Throttle = ClampFinite(throttle, -1f, 1f);
            Brake = ClampFinite(brake, 0f, 1f);
            ResetRequested = resetRequested;
        }

        public static DriveCommand Neutral(uint tick) => new DriveCommand(tick, 0f, 0f, 0f);

        private static float ClampFinite(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
