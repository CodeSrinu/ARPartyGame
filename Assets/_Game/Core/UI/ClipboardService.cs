using System;
using UnityEngine;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Clipboard boundary so the lobby's copy action can be verified without depending on
    /// the OS clipboard, which is not reliable inside the Unity Editor test runner
    /// (GUIUtility.systemCopyBuffer can return stale or empty desktop content mid-run).
    /// Production uses <see cref="SystemClipboard"/>; tests inject a recording fake.
    /// </summary>
    public interface IClipboard
    {
        void SetText(string text);
        string GetText();
    }

    /// <summary>
    /// Real clipboard. On Android the text goes through the platform ClipboardManager over JNI
    /// (the API Android's own paste UI reads); everywhere else Unity's system copy buffer is used.
    /// </summary>
    public sealed class SystemClipboard : IClipboard
    {
        private const string UnityPlayerClass = "com.unity3d.player.UnityPlayer";
        private const string ContextClass = "android.content.Context";
        private const string ClipDataClass = "android.content.ClipData";

        public void SetText(string text)
        {
            string value = text ?? string.Empty;

            if (Application.platform == RuntimePlatform.Android)
            {
                if (TrySetAndroidClipboard(value)) return;
            }

            GUIUtility.systemCopyBuffer = value;
        }

        public string GetText()
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                string androidText = TryGetAndroidClipboard();
                if (!string.IsNullOrEmpty(androidText)) return androidText;
            }

            return GUIUtility.systemCopyBuffer;
        }

        private static bool TrySetAndroidClipboard(string value)
        {
            try
            {
                using var unityPlayer = new AndroidJavaClass(UnityPlayerClass);
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var contextClass = new AndroidJavaClass(ContextClass);
                using var clipboard = activity.Call<AndroidJavaObject>("getSystemService",
                    contextClass.GetStatic<string>("CLIPBOARD_SERVICE"));
                if (clipboard == null) return false;

                using var clipDataClass = new AndroidJavaClass(ClipDataClass);
                using var clip = clipDataClass.CallStatic<AndroidJavaObject>("newPlainText",
                    "ARParty room code", value);
                clipboard.Call("setPrimaryClip", clip);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Android clipboard unavailable, falling back to Unity copy buffer: " + ex.Message);
                return false;
            }
        }

        private static string TryGetAndroidClipboard()
        {
            try
            {
                using var unityPlayer = new AndroidJavaClass(UnityPlayerClass);
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var contextClass = new AndroidJavaClass(ContextClass);
                using var clipboard = activity.Call<AndroidJavaObject>("getSystemService",
                    contextClass.GetStatic<string>("CLIPBOARD_SERVICE"));
                if (clipboard == null) return null;

                using var clip = clipboard.Call<AndroidJavaObject>("getPrimaryClip");
                if (clip == null) return null;
                int count = clip.Call<int>("getItemCount");
                if (count <= 0) return null;
                using var item = clip.Call<AndroidJavaObject>("getItemAt", 0);
                return item?.Call<string>("getText")?.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
