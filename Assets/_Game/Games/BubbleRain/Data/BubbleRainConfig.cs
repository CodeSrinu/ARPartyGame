using UnityEngine;

namespace ARParty.Games.BubbleRain
{
    [CreateAssetMenu(fileName = "BubbleRainConfig", menuName = "ARParty/Bubble Rain Config")]
    public sealed class BubbleRainConfig : ScriptableObject
    {
        [Header("Round Timing")]
        public float RoundDurationSeconds = 90f;
        public float FeverDurationSeconds = 15f;

        [Header("Spawn Zone (relative to shared origin)")]
        public float SpawnRadius = 2.6f;
        public float MinSpawnRadius = 0.7f;
        public float ExtraRadiusPerPlayer = 0.45f;
        public float SpawnHeightMin = 2.4f;
        public float SpawnHeightMax = 3.2f;
        public float FloorY = 0.15f;

        [Header("Spawn Pacing")]
        public float StartSpawnInterval = 0.85f;
        public float MinSpawnInterval = 0.32f;
        public float FeverSpawnInterval = 0.22f;
        public int MaxActiveBubbles = 28;
        public int ExtraBubblesPerPlayer = 5;
        public float SpawnRateBoostPerPlayer = 0.14f;

        [Header("Bubble Motion & Size")]
        public float FallSpeedMin = 0.55f;
        public float FallSpeedMax = 0.95f;
        public float GoldenSpeedMultiplier = 1.45f;
        public float BubbleScale = 0.34f;
        public float SwayAmplitude = 0.16f;
        public float SwayFrequency = 1.25f;

        [Header("Spawn Weights")]
        [Range(0f, 1f)] public float GoldenChance = 0.16f;
        [Range(0f, 1f)] public float HazardChance = 0.15f;
        [Range(0f, 1f)] public float WideBlastChance = 0.06f;
        // Disabled by default for v1: global slowdown hurts competitive scrambling (enable later to test).
        [Range(0f, 1f)] public float FreezeChance = 0.0f;

        [Header("Scoring & Blaster")]
        public int NormalPoints = 1;
        public int GoldenPoints = 5;
        public int HazardPenalty = -3;
        public float HazardJamSeconds = 2.0f;
        public float ComboResetSeconds = 3.0f;
        public int MaxComboMultiplier = 4;
        public float AimHitRadius = 0.28f;
        public float WideBlastDuration = 5.0f;
        public float WideBlastRadius = 0.95f;
        public float FreezeDuration = 3.0f;
        public float FreezeSpeedFactor = 0.3f;
    }
}
