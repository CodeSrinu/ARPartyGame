using System;
using UnityEngine;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Native share boundary. Android uses the system share sheet (ACTION_SEND via JNI);
    /// other platforms fall back to the clipboard so the action is never a dead button.
    /// </summary>
    public interface IShareService
    {
        bool IsSupported { get; }
        bool Share(string title, string message);
    }

    public sealed class SystemShareService : IShareService
    {
        private const string IntentClass = "android.content.Intent";
        private const string UnityPlayerClass = "com.unity3d.player.UnityPlayer";

        private readonly IClipboard clipboard;

        public SystemShareService(IClipboard clipboard)
        {
            this.clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        }

        public bool IsSupported => Application.platform == RuntimePlatform.Android;

        public bool Share(string title, string message)
        {
            if (!IsSupported)
            {
                // Desktop/editor: keep the invitation reachable through the clipboard.
                clipboard.SetText(message ?? string.Empty);
                return false;
            }

            try
            {
                using var unityPlayer = new AndroidJavaClass(UnityPlayerClass);
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var intentClass = new AndroidJavaClass(IntentClass);
                using var intent = new AndroidJavaObject(IntentClass);

                intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                intent.Call<AndroidJavaObject>("setType", "text/plain");
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), title ?? "");
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), message ?? "");

                using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, title ?? "Share");
                activity.Call("startActivity", chooser);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Native share sheet unavailable: " + ex.Message);
                clipboard.SetText(message ?? string.Empty);
                return false;
            }
        }
    }
}
