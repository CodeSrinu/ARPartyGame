using System;
using System.Collections.Generic;
using ARParty.RCCar.Sim;

namespace ARParty.RCCar.Client
{
    public enum DriveControl
    {
        Steer = 0,
        Gas = 1,
        Brake = 2
    }

    /// <summary>
    /// Merges keyboard and multi-touch intents into one DriveCommand. Each touch control owns
    /// at most one pointer ID, and each pointer ID owns at most one control. Suspend/Resume
    /// models focus loss, pause, disable and view switches: suspended input is neutral on the
    /// next Sample and stale pointer IDs are forgotten.
    /// </summary>
    public sealed class RCCarInputRouter : IDriveInput
    {
        public const int NoPointer = int.MinValue;

        private readonly KeyboardDriveAdapter keyboard;
        private readonly Dictionary<int, DriveControl> pointerControls = new Dictionary<int, DriveControl>();
        private int steerPointerId = NoPointer;
        private int gasPointerId = NoPointer;
        private int brakePointerId = NoPointer;
        private float touchSteer;
        internal float ReturningSteer { get; set; }
        private bool suspended;

        public RCCarInputRouter(IKeyboardDriveSource keyboardSource)
        {
            if (keyboardSource == null) throw new ArgumentNullException(nameof(keyboardSource));
            keyboard = new KeyboardDriveAdapter(keyboardSource);
        }

        public bool IsSuspended => suspended;
        public bool HasActiveTouch => pointerControls.Count > 0;

        public bool TryBeginSteer(int pointerId)
        {
            if (suspended) return false;
            if (pointerControls.TryGetValue(pointerId, out DriveControl existing))
                return existing == DriveControl.Steer;
            if (steerPointerId != NoPointer) return false;

            pointerControls[pointerId] = DriveControl.Steer;
            steerPointerId = pointerId;
            touchSteer = 0f;
            return true;
        }

        public bool TrySetSteer(int pointerId, float value)
        {
            if (suspended || steerPointerId != pointerId) return false;
            touchSteer = ClampFinite(value, -1f, 1f);
            return true;
        }

        public bool TryBeginPedal(int pointerId, DriveControl pedal)
        {
            if (suspended) return false;
            if (pedal != DriveControl.Gas && pedal != DriveControl.Brake) return false;
            if (pointerControls.TryGetValue(pointerId, out DriveControl existing))
                return existing == pedal;

            if (pedal == DriveControl.Gas)
            {
                if (gasPointerId != NoPointer) return false;
                gasPointerId = pointerId;
            }
            else
            {
                if (brakePointerId != NoPointer) return false;
                brakePointerId = pointerId;
            }

            pointerControls[pointerId] = pedal;
            return true;
        }

        /// <summary>Release the pointer from whichever control owns it. Unknown IDs are ignored.</summary>
        public bool ReleasePointer(int pointerId)
        {
            if (!pointerControls.TryGetValue(pointerId, out DriveControl control)) return false;
            pointerControls.Remove(pointerId);

            if (control == DriveControl.Steer)
            {
                if (steerPointerId == pointerId)
                {
                    steerPointerId = NoPointer;
                    touchSteer = 0f;
                }
            }
            else if (control == DriveControl.Gas)
            {
                if (gasPointerId == pointerId) gasPointerId = NoPointer;
            }
            else
            {
                if (brakePointerId == pointerId) brakePointerId = NoPointer;
            }

            return true;
        }

        public bool IsPedalHeld(int pointerId, DriveControl pedal)
        {
            if (pedal == DriveControl.Steer) return false;
            return pointerControls.TryGetValue(pointerId, out DriveControl control) && control == pedal;
        }

        public void ReleaseAllPointers()
        {
            pointerControls.Clear();
            ReturningSteer = 0f;
            steerPointerId = NoPointer;
            gasPointerId = NoPointer;
            brakePointerId = NoPointer;
            touchSteer = 0f;
        }

        /// <summary>Neutralize immediately and ignore input until Resume is called.</summary>
        public void Suspend()
        {
            suspended = true;
            ReleaseAllPointers();
        }

        /// <summary>Allow fresh input again. Any pointer that was down before must press again.</summary>
        public void Resume()
        {
            // The view re-applies its interactive state during normal frame updates.
            // Preserve held pointers unless this is an actual transition from suspension.
            if (!suspended) return;
            suspended = false;
            ReleaseAllPointers();
        }

        public DriveCommand Sample(uint tick)
        {
            if (suspended) return DriveCommand.Neutral(tick);

            keyboard.Read(out float keyboardSteer, out float keyboardThrottle, out float keyboardBrake);

            float steer = steerPointerId != NoPointer ? touchSteer : keyboardSteer != 0f ? keyboardSteer : ReturningSteer;
            float throttle = gasPointerId != NoPointer ? 1f : keyboardThrottle;
            float brake = brakePointerId != NoPointer ? 1f : keyboardBrake;
            return new DriveCommand(tick, steer, throttle, brake);
        }

        private static float ClampFinite(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
