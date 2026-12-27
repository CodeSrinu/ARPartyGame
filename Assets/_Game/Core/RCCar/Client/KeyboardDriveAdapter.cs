using System;
using ARParty.RCCar.Sim;
using UnityEngine.InputSystem;

namespace ARParty.RCCar.Client
{
    /// <summary>Read-only view over keyboard keys so keyboard mapping can be tested without hardware.</summary>
    public interface IKeyboardDriveSource
    {
        bool IsPressed(Key key);
    }

    /// <summary>Reads the current Input System keyboard.</summary>
    public sealed class InputSystemKeyboardDriveSource : IKeyboardDriveSource
    {
        public bool IsPressed(Key key)
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard[key].isPressed;
        }
    }

    /// <summary>
    /// Maps keyboard keys to a DriveCommand. Keys are read when sampled, so releasing every
    /// key produces neutral on the very next tick without waiting for a frame update.
    /// A/D or arrows steer, W/Up is throttle, S/Down/Space is brake.
    /// </summary>
    public sealed class KeyboardDriveAdapter : IDriveInput
    {
        private readonly IKeyboardDriveSource source;

        public KeyboardDriveAdapter(IKeyboardDriveSource source)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public void Read(out float steer, out float throttle, out float brake)
        {
            steer = 0f;
            throttle = 0f;
            brake = 0f;

            bool left = source.IsPressed(Key.A) || source.IsPressed(Key.LeftArrow);
            bool right = source.IsPressed(Key.D) || source.IsPressed(Key.RightArrow);
            if (left != right)
            {
                // Positive steer turns right, matching VehicleMotor's yaw convention.
                steer = right ? 1f : -1f;
            }

            if (source.IsPressed(Key.W) || source.IsPressed(Key.UpArrow)) throttle = 1f;
            if (source.IsPressed(Key.S) || source.IsPressed(Key.DownArrow) || source.IsPressed(Key.Space)) brake = 1f;
        }

        public DriveCommand Sample(uint tick)
        {
            Read(out float steer, out float throttle, out float brake);
            return new DriveCommand(tick, steer, throttle, brake);
        }
    }
}
