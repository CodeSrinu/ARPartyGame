using UnityEngine;

namespace ARParty.Core.Feedback
{
    /// <summary>
    /// Shared audio & safe haptic helper for the platform UI and mini-games.
    /// Uses assigned AudioClip assets (44.1kHz WAVs in Assets/_Game/Audio) with procedural fallbacks.
    /// </summary>
    public sealed class FeedbackService : MonoBehaviour
    {
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private bool enableSound = true;
        [SerializeField] private bool enableHaptics = true;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private AudioClip[] popClips;
        [SerializeField] private AudioClip groundSplashClip;
        [SerializeField] private AudioClip chimeClip;
        [SerializeField] private AudioClip buzzerClip;

        private AudioClip runtimePopFallback;
        private float lastGroundSplashTime = -10f;

        private void Awake()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                }
            }

            if (clickClip == null) clickClip = CreateTone("UI_Click", 620f, 0.045f, 0.25f);
            if (popClips == null || popClips.Length == 0) runtimePopFallback = CreateBubblePopClip("FX_BubblePop");
            if (groundSplashClip == null) groundSplashClip = CreateTone("FX_GroundSplash", 340f, 0.055f, 0.12f, pitchSweep: 0.45f);
            if (chimeClip == null) chimeClip = CreateTone("FX_Chime", 880f, 0.18f, 0.3f, pitchSweep: 1.35f);
            if (buzzerClip == null) buzzerClip = CreateTone("FX_Buzzer", 170f, 0.22f, 0.35f, pitchSweep: 0.7f);
        }

        public void PlayClick()
        {
            PlayClip(clickClip, Random.Range(0.96f, 1.04f), 0.7f);
        }

        public void PlayPop(int combo = 1)
        {
            float basePitch = Mathf.Clamp(0.94f + (combo - 1) * 0.07f, 0.94f, 1.48f);
            float pitch = basePitch * Random.Range(0.96f, 1.04f);
            AudioClip clip = (popClips != null && popClips.Length > 0)
                ? popClips[Random.Range(0, popClips.Length)]
                : runtimePopFallback;
            PlayClip(clip, pitch, 0.85f);
            PulseLight();
        }

        public void PlayGroundSplash()
        {
            if (Time.unscaledTime - lastGroundSplashTime < 0.14f)
            {
                return;
            }

            lastGroundSplashTime = Time.unscaledTime;
            PlayClip(groundSplashClip, Random.Range(0.9f, 1.12f), 0.42f);
        }

        public void PlayChime()
        {
            PlayClip(chimeClip, 1f, 0.9f);
            PulseLight();
        }

        public void PlayBuzzer()
        {
            PlayClip(buzzerClip, Random.Range(0.97f, 1.03f), 0.75f);
            PulseLight();
        }

        public void PulseLight()
        {
            if (!enableHaptics)
            {
                return;
            }
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        private void PlayClip(AudioClip clip, float pitch, float volume = 1f)
        {
            if (!enableSound || audioSource == null || clip == null)
            {
                return;
            }

            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateTone(string clipName, float startFreq, float durationSeconds, float volume, float pitchSweep = 1f)
        {
            const int sampleRate = 22050;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * durationSeconds));
            float[] data = new float[sampleCount];

            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleCount;
                float freq = Mathf.Lerp(startFreq, startFreq * pitchSweep, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float envelope = 1f - t;
                data[i] = Mathf.Sin(phase) * envelope * volume;
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBubblePopClip(string clipName)
        {
            const int sampleRate = 22050;
            const float duration = 0.068f;
            int sampleCount = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[sampleCount];

            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleCount;
                // Quick snap transient followed by rapid downward resonant pop
                float freq = Mathf.Lerp(980f, 210f, Mathf.Pow(t, 0.55f));
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float env = Mathf.Pow(1f - t, 1.8f);
                float snap = i < 45 ? (1f - i / 45f) * 0.35f : 0f;
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * env * 0.65f) + snap, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
