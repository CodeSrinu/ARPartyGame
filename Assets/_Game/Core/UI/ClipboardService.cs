using UnityEngine;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Clipboard boundary so the lobby's copy action can be verified without depending on
    /// the OS clipboard, which is not reliable inside the Unity Editor test runner
    /// (GUIUtility.systemCopyBuffer can return stale desktop content mid-run).
    /// Production uses <see cref="SystemClipboard"/>; tests inject a recording fake.
    /// </summary>
    public interface IClipboard
    {
        void SetText(string text);
        string GetText();
    }

    /// <summary>Real clipboard backed by Unity's platform-agnostic system copy buffer.</summary>
    public sealed class SystemClipboard : IClipboard
    {
        public void SetText(string text) => GUIUtility.systemCopyBuffer = text ?? string.Empty;
        public string GetText() => GUIUtility.systemCopyBuffer;
    }
}
