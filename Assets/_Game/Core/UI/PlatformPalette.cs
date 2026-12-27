using UnityEngine;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Clean platform color palette inspired by the arcade party reference.
    /// </summary>
    public static class PlatformPalette
    {
        public static readonly Color Navy = new Color32(15, 23, 42, 255);          // #0F172A (Backdrop)
        public static readonly Color Slate = new Color32(30, 41, 59, 245);         // #1E293B (Cards / Secondary)
        public static readonly Color NavBar = new Color32(17, 24, 39, 248);        // #111827 (Bottom nav bar)
        public static readonly Color Cyan = new Color32(56, 189, 248, 255);        // #38BDF8 (Highlights / Active)
        public static readonly Color JoinBlue = new Color32(37, 99, 235, 255);     // #2563EB (Join Room tile)
        public static readonly Color HostPurple = new Color32(124, 58, 237, 255);  // #7C3AED (Host Room tile)
        public static readonly Color FireOrange = new Color32(249, 115, 22, 255);  // #F97316 (Fire button)
        public static readonly Color GoldStar = new Color32(245, 158, 11, 255);    // #F59E0B (Score star / Time bar)
        public static readonly Color White = new Color32(248, 250, 252, 255);      // #F8FAFC (Text / Icons)

        // Semantic aliases
        public static readonly Color Backdrop = Navy;
        public static readonly Color Surface = Slate;
        public static readonly Color SurfaceAlt = new Color32(41, 54, 77, 245);
        public static readonly Color HudPill = new Color32(30, 41, 59, 232);
        public static readonly Color AccentCyan = Cyan;
        public static readonly Color AccentCoral = new Color32(248, 113, 113, 255);
        public static readonly Color AccentGold = GoldStar;
        public static readonly Color SuccessGreen = new Color32(34, 197, 94, 255);
        public static readonly Color TextPrimary = White;
        public static readonly Color TextSecondary = new Color32(180, 194, 214, 255);
        public static readonly Color TextDark = Navy;
        public static readonly Color Disabled = new Color32(30, 41, 59, 175);
    }
}
