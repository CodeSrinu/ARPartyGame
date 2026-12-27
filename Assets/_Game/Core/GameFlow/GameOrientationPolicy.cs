using System;
using UnityEngine;

namespace ARParty.Core.GameFlow
{
    [Flags]
    public enum DeviceOrientationFlags
    {
        None = 0,
        Portrait = 1,
        PortraitUpsideDown = 2,
        LandscapeLeft = 4,
        LandscapeRight = 8
    }

    /// <summary>
    /// Per-game screen orientation policy (AGENTS.md "Orientation policy"):
    /// - Platform Home/Lobby/scan/results: portrait only.
    /// - Bubble Rain: portrait and both landscape directions.
    /// - RC Sprint: landscape left/right only.
    /// Auto-rotation stays on and the allowed-direction mask is restricted, so the
    /// OS rotation lock keeps working and no forced orientation is imposed.
    /// </summary>
    public static class GameOrientationPolicy
    {
        /// <summary>Platform shell (Home, Lobby, scan, results) is portrait only.</summary>
        public const DeviceOrientationFlags PlatformDefault = DeviceOrientationFlags.Portrait;

        public static DeviceOrientationFlags GetAllowed(string gameId)
        {
            switch (gameId)
            {
                case GameCatalog.BubbleRainId:
                    return DeviceOrientationFlags.Portrait |
                           DeviceOrientationFlags.LandscapeLeft |
                           DeviceOrientationFlags.LandscapeRight;

                case GameCatalog.RCSprintId:
                    return DeviceOrientationFlags.LandscapeLeft |
                           DeviceOrientationFlags.LandscapeRight;

                default:
                    return PlatformDefault;
            }
        }

        /// <summary>Apply an allowed-orientation mask to the device screen.</summary>
        public static void Apply(DeviceOrientationFlags allowed)
        {
            if (allowed == DeviceOrientationFlags.None)
            {
                allowed = PlatformDefault;
            }

            Screen.autorotateToPortrait = (allowed & DeviceOrientationFlags.Portrait) != 0;
            Screen.autorotateToPortraitUpsideDown = (allowed & DeviceOrientationFlags.PortraitUpsideDown) != 0;
            Screen.autorotateToLandscapeLeft = (allowed & DeviceOrientationFlags.LandscapeLeft) != 0;
            Screen.autorotateToLandscapeRight = (allowed & DeviceOrientationFlags.LandscapeRight) != 0;
            Screen.orientation = AutoRotationOrImmediate(allowed);
        }

        private static ScreenOrientation AutoRotationOrImmediate(DeviceOrientationFlags allowed)
        {
            bool landscapeOnly = (allowed & DeviceOrientationFlags.LandscapeLeft) != 0 &&
                                 (allowed & DeviceOrientationFlags.LandscapeRight) != 0 &&
                                 (allowed & DeviceOrientationFlags.Portrait) == 0;
            // RC Sprint (landscape-only) rotates into landscape immediately on entry;
            // every other policy keeps auto-rotation so the user's device orientation wins.
            return landscapeOnly ? ScreenOrientation.LandscapeLeft : ScreenOrientation.AutoRotation;
        }
    }
}
