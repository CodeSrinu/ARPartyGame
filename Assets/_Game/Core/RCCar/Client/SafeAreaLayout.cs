using UnityEngine;
using UnityEngine.UIElements;

namespace ARParty.RCCar.Client
{
    /// <summary>Padding in UI Toolkit reference pixels derived from the device safe area.</summary>
    public readonly struct SafeAreaPadding
    {
        public readonly float Left;
        public readonly float Top;
        public readonly float Right;
        public readonly float Bottom;

        public SafeAreaPadding(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }
    }

    /// <summary>
    /// Converts Screen.safeArea (bottom-left origin, device pixels) into UI Toolkit padding
    /// for a panel that scales a portrait reference resolution to the full screen.
    /// </summary>
    public static class SafeAreaLayout
    {
        public static SafeAreaPadding Calculate(Rect safeArea, float screenWidth, float screenHeight,
            float targetWidth, float targetHeight)
        {
            if (!(screenWidth > 0f) || !(screenHeight > 0f) || !(targetWidth > 0f) || !(targetHeight > 0f))
                return default;
            if (!(safeArea.width > 0f) || !(safeArea.height > 0f)) return default;

            float xMin = Mathf.Clamp01(safeArea.xMin / screenWidth);
            float xMax = Mathf.Clamp01(safeArea.xMax / screenWidth);
            float yMin = Mathf.Clamp01(safeArea.yMin / screenHeight);
            float yMax = Mathf.Clamp01(safeArea.yMax / screenHeight);
            if (xMax <= xMin || yMax <= yMin) return default;

            return new SafeAreaPadding(
                xMin * targetWidth,
                (1f - yMax) * targetHeight,
                (1f - xMax) * targetWidth,
                yMin * targetHeight);
        }

        public static void Apply(VisualElement root, Rect safeArea, float screenWidth, float screenHeight)
        {
            if (root == null) return;
            SafeAreaPadding padding = Calculate(safeArea, screenWidth, screenHeight,
                root.resolvedStyle.width, root.resolvedStyle.height);
            root.style.paddingLeft = padding.Left;
            root.style.paddingTop = padding.Top;
            root.style.paddingRight = padding.Right;
            root.style.paddingBottom = padding.Bottom;
        }
    }
}
