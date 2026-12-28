using System.Collections.Generic;
using ARParty.Core.AR;
using ARParty.Core.GameFlow;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ARParty.Games.BubbleRain
{
    /// <summary>
    /// Solo AR Bubble Rain prototype plugged into the platform's IMiniGameController.
    /// Spawns bubbles above the shared origin; tap/click pops them via camera center reticle or direct ray.
    /// M2 swaps SpawnBubble/PopBubble through NGO RPCs without rewriting bubble gameplay.
    /// </summary>
    public sealed class BubbleRainController : MonoBehaviour, IMiniGameController
    {
        [SerializeField] private BubbleRainConfig config;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform bubbleContainer;
        [SerializeField] private TMP_FontAsset popupFont;
        [SerializeField] private Material bubbleTemplateMaterial;

        private GameContext context;
        private readonly List<BubbleEntity> activeBubbles = new List<BubbleEntity>(48);
        private readonly List<FloatingPopup> activePopups = new List<FloatingPopup>(16);
        private readonly List<PopParticle> activeParticles = new List<PopParticle>(64);
        private readonly List<GroundRipple> activeRipples = new List<GroundRipple>(24);

        private Material sharedBubbleTemplateMat;
        private bool isRunning;
        private bool isFever;
        private int currentRound = 1;
        private float roundElapsed;
        private float spawnTimer;
        private int nextBubbleId = 1;

        private int comboStreak;
        private float lastPopTime = -999f;
        private float jamRemaining;
        private float wideBlastRemaining;
        private float freezeRemaining;
        private RoomPlaneScanner roomScanner;

        public string GameId => GameCatalog.BubbleRainId;
        public string DisplayName => "Bubble Rain";
        public float RoundDurationSeconds => config != null ? config.RoundDurationSeconds : 90f;
        public float FeverDurationSeconds => config != null ? config.FeverDurationSeconds : 15f;
        public int ActiveBubbleCount => activeBubbles.Count;
        public int CurrentRound => currentRound;
        public string CurrentRoundLabel => currentRound switch
        {
            1 => "R1 • WARM-UP",
            2 => "R2 • STORM",
            _ => "R3 • FEVER 2X"
        };
        public bool IsJammed => jamRemaining > 0f;
        public bool IsAimingAtBubble => IsLiveAimedBubble();
        public BubbleType AimedBubbleType => IsLiveAimedBubble() ? aimedBubble.Type : BubbleType.Normal;

        /// <summary>
        /// A bubble the crosshair may lock onto must still be alive, in the active list and
        /// not marked popped. This prevents stale references from flashing the cursor state
        /// after a pop, a wide-chain clear or a surface splash.
        /// </summary>
        private bool IsLiveAimedBubble()
        {
            return aimedBubble != null &&
                   !aimedBubble.IsPopped &&
                   aimedBubble.gameObject.activeInHierarchy &&
                   activeBubbles.Contains(aimedBubble);
        }
        public float WideBlastRemaining => wideBlastRemaining;
        public float JamRemaining => jamRemaining;

        private BubbleEntity aimedBubble;

        private struct FloatingPopup
        {
            public GameObject Root;
            public TextMeshPro Text;
            public float Remaining;
            public float Duration;
        }

        private struct PopParticle
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Remaining;
            public float StartScale;
            public Material Material;
        }

        private struct GroundRipple
        {
            public Transform Transform;
            public float Remaining;
            public float Duration;
            public float MaxRadius;
            public Material Material;
        }

        public void Initialize(GameContext gameContext)
        {
            context = gameContext;
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (bubbleContainer == null)
            {
                var containerGo = new GameObject("BubbleContainer");
                containerGo.transform.SetParent(transform, false);
                bubbleContainer = containerGo.transform;
            }

            EnsureTemplateMaterial();
        }

        public void StartRound()
        {
            ClearAll();
            isRunning = true;
            isFever = false;
            currentRound = 1;
            roundElapsed = 0f;
            spawnTimer = 0.15f;
            nextBubbleId = 1;
            comboStreak = 0;
            lastPopTime = -999f;
            jamRemaining = 0f;
            wideBlastRemaining = 0f;
            freezeRemaining = 0f;
            aimedBubble = null;

            SyncContainerToOrigin();

            // Spawn an immediate starter wave so the screen feels alive on frame 1.
            for (int i = 0; i < 8; i++)
            {
                SpawnRandomBubble(heightBias: 0.25f + (i % 6) * 0.13f);
            }
            if (roomScanner == null)
            {
                roomScanner = FindAnyObjectByType<RoomPlaneScanner>();
            }
            roomScanner?.LockScan();
        }

        public void EnterFeverPhase()
        {
            isFever = true;
            if (currentRound < 3)
            {
                currentRound = 3;
            }
            SpawnPopup(bubbleContainer.position + Vector3.up * 1.6f, "ROUND 3 • FEVER 2X!", new Color32(251, 191, 36, 255), 0.18f);
        }

        private void UpdateRoundPhase()
        {
            float total = Mathf.Max(3f, RoundDurationSeconds);
            int targetRound = roundElapsed < total / 3f ? 1
                : roundElapsed < (total * 2f) / 3f ? 2
                : 3;

            if (targetRound == currentRound)
            {
                return;
            }

            currentRound = targetRound;
            if (currentRound == 2)
            {
                context?.Feedback?.PlayChime();
                SpawnPopup(bubbleContainer.position + Vector3.up * 1.6f, "ROUND 2 • STORM!", new Color32(56, 189, 248, 255), 0.16f);
            }
            else if (currentRound == 3 && !isFever)
            {
                context?.Feedback?.PlayChime();
                EnterFeverPhase();
            }
        }

        public void EndRound()
        {
            isRunning = false;
            isFever = false;
            aimedBubble = null;
            ClearAll();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdatePopups(dt);
            UpdateParticles(dt);
            UpdateGroundRipples(dt);

            if (!isRunning || config == null)
            {
                return;
            }

            roundElapsed += dt;
            UpdateRoundPhase();
            if (jamRemaining > 0f) jamRemaining -= dt;
            if (wideBlastRemaining > 0f) wideBlastRemaining -= dt;
            if (freezeRemaining > 0f) freezeRemaining -= dt;

            if (comboStreak > 0 && (Time.time - lastPopTime) > config.ComboResetSeconds)
            {
                comboStreak = 0;
                context?.SetLocalCombo?.Invoke(0);
            }

            SyncContainerToOrigin();

            int playerCount = GetClampedPlayerCount();
            int maxBubbles = config.MaxActiveBubbles + Mathf.Max(0, playerCount - 1) * config.ExtraBubblesPerPlayer;

            // Spawning
            spawnTimer -= dt;
            if (spawnTimer <= 0f && activeBubbles.Count < maxBubbles)
            {
                SpawnRandomBubble();
                spawnTimer = GetCurrentSpawnInterval(playerCount);
            }

            // Falling simulation
            float speedMult = freezeRemaining > 0f ? config.FreezeSpeedFactor : 1f;
            for (int i = activeBubbles.Count - 1; i >= 0; i--)
            {
                BubbleEntity bubble = activeBubbles[i];
                if (bubble == null)
                {
                    activeBubbles.RemoveAt(i);
                    continue;
                }

                Vector3 prevPos = bubble.transform.position;
                bool alive = bubble.Tick(dt, speedMult);
                Vector3 currPos = bubble.transform.position;

                // Pop/splat when touching a locked real-world plane (floor, table, couch, or wall)
                Vector3 surfaceHit = currPos;
                bool hitPlane = roomScanner != null && roomScanner.CheckSurfaceHit(prevPos, currPos, bubble.transform.localScale.x * 0.5f, out surfaceHit);
                if (!alive || hitPlane)
                {
                    SpawnGroundDespawn(hitPlane ? surfaceHit : currPos, bubble.GetTintColor());
                    context?.Feedback?.PlayGroundSplash();
                    if (ReferenceEquals(aimedBubble, bubble)) aimedBubble = null;
                    bubble.MarkPopped();
                    activeBubbles.RemoveAt(i);
                    Destroy(bubble.gameObject);
                }
            }

            // Update live crosshair target lock (center of screen only)
            if (targetCamera != null)
            {
                Ray centerRay = targetCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                aimedBubble = FindClosestHitBubble(centerRay, 0f);
            }
            else
            {
                aimedBubble = null;
            }
        }

        /// <summary>
        /// Fires strictly through the center crosshair (bound to the dedicated FIRE button).
        /// </summary>
        public bool FireFromCrosshair()
        {
            if (!isRunning || config == null || targetCamera == null)
            {
                return false;
            }

            if (jamRemaining > 0f)
            {
                context?.Feedback?.PlayBuzzer();
                return false;
            }

            Ray centerRay = targetCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            BubbleEntity hit = FindClosestHitBubble(centerRay, 0f);
            if (hit == null)
            {
                ResetCombo();
                context?.Feedback?.PlayClick();
                return false;
            }

            PopBubble(hit, allowWideChain: true);
            aimedBubble = null;
            return true;
        }

        public bool TryShoot(Vector2 screenPosition)
        {
            return FireFromCrosshair();
        }

        public void PopBubble(BubbleEntity primary, bool allowWideChain)
        {
            if (primary == null || primary.IsPopped || config == null)
            {
                return;
            }

            Vector3 hitPos = primary.transform.position;
            Color hitColor = primary.GetTintColor();
            BubbleType type = primary.Type;

            RemoveBubble(primary);
            SpawnPopBurst(hitPos, hitColor);

            int feverMult = isFever ? 2 : 1;

            switch (type)
            {
                case BubbleType.Normal:
                {
                    comboStreak = Mathf.Min(comboStreak + 1, config.MaxComboMultiplier);
                    lastPopTime = Time.time;
                    int delta = config.NormalPoints * comboStreak * feverMult;
                    context?.AddLocalScore?.Invoke(delta);
                    context?.SetLocalCombo?.Invoke(comboStreak);
                    context?.Feedback?.PlayPop(comboStreak);
                    SpawnPopup(hitPos, $"+{delta}", Color.white, 0.12f);
                    break;
                }
                case BubbleType.Golden:
                {
                    comboStreak = Mathf.Min(comboStreak + 1, config.MaxComboMultiplier);
                    lastPopTime = Time.time;
                    int delta = config.GoldenPoints * comboStreak * feverMult;
                    context?.AddLocalScore?.Invoke(delta);
                    context?.SetLocalCombo?.Invoke(comboStreak);
                    context?.Feedback?.PlayChime();
                    SpawnPopup(hitPos, $"+{delta}", new Color32(251, 191, 36, 255), 0.16f);
                    break;
                }
                case BubbleType.Hazard:
                {
                    ResetCombo();
                    jamRemaining = config.HazardJamSeconds;
                    context?.AddLocalScore?.Invoke(config.HazardPenalty);
                    context?.Feedback?.PlayBuzzer();
                    SpawnPopup(hitPos, $"{config.HazardPenalty} JAM!", new Color32(255, 107, 107, 255), 0.16f);
                    break;
                }
                case BubbleType.WideBlast:
                {
                    wideBlastRemaining = config.WideBlastDuration;
                    context?.Feedback?.PlayChime();
                    SpawnPopup(hitPos, "WIDE BLAST!", new Color32(192, 132, 252, 255), 0.16f);
                    break;
                }
                case BubbleType.Freeze:
                {
                    freezeRemaining = config.FreezeDuration;
                    context?.Feedback?.PlayChime();
                    SpawnPopup(hitPos, "FREEZE!", new Color32(165, 243, 252, 255), 0.16f);
                    break;
                }
            }

            if (allowWideChain && wideBlastRemaining > 0f && type != BubbleType.Hazard)
            {
                float radiusSq = config.WideBlastRadius * config.WideBlastRadius;
                for (int i = activeBubbles.Count - 1; i >= 0; i--)
                {
                    BubbleEntity other = activeBubbles[i];
                    if (other == null || other.IsPopped || other.Type == BubbleType.Hazard)
                    {
                        continue;
                    }

                    if ((other.transform.position - hitPos).sqrMagnitude <= radiusSq)
                    {
                        PopBubble(other, allowWideChain: false);
                    }
                }
            }
        }

        /// <summary>
        /// True when the ray actually intersects the bubble's visible sphere (world radius
        /// derived from its rendered scale). An additive "assist" radius previously locked the
        /// cursor onto empty space around a bubble, which made the crosshair change state
        /// with no bubble under it.
        /// </summary>
        private BubbleEntity FindClosestHitBubble(Ray ray, float extraRadius)
        {
            BubbleEntity best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < activeBubbles.Count; i++)
            {
                BubbleEntity bubble = activeBubbles[i];
                if (bubble == null || bubble.IsPopped || !bubble.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 center = bubble.transform.position;
                Vector3 toCenter = center - ray.origin;
                float along = Vector3.Dot(toCenter, ray.direction);
                // Must be in front of the lens and beyond the near clipping plane.
                float minAlong = targetCamera != null ? targetCamera.nearClipPlane : 0.01f;
                if (along < minAlong)
                {
                    continue;
                }

                // Scale-aware visible radius in world metres (bubble mesh is a unit sphere).
                float worldScale = bubble.transform.lossyScale.x;
                float hitRadius = worldScale * 0.5f + extraRadius;
                float distSq = (toCenter - ray.direction * along).sqrMagnitude;
                if (distSq <= hitRadius * hitRadius && along < bestDist)
                {
                    bestDist = along;
                    best = bubble;
                }
            }

            return best;
        }

        private void SpawnRandomBubble(float heightBias = -1f)
        {
            BubbleType type = RollBubbleType();
            int playerCount = GetClampedPlayerCount();
            float outerRadius = config.SpawnRadius + Mathf.Max(0, playerCount - 1) * config.ExtraRadiusPerPlayer;
            float innerRadius = Mathf.Min(config.MinSpawnRadius, outerRadius * 0.5f);
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Lerp(innerRadius, outerRadius, Mathf.Sqrt(Random.value));
            float y = heightBias >= 0f
                ? Mathf.Lerp(config.FloorY + 0.6f, config.SpawnHeightMax, heightBias)
                : Random.Range(config.SpawnHeightMin, config.SpawnHeightMax);

            Vector3 localPos = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            float speed = Random.Range(config.FallSpeedMin, config.FallSpeedMax);
            if (type == BubbleType.Golden)
            {
                speed *= config.GoldenSpeedMultiplier;
            }

            float scale = config.BubbleScale;
            if (type == BubbleType.Golden) scale *= 0.88f;
            if (type == BubbleType.WideBlast || type == BubbleType.Freeze) scale *= 1.15f;

            GetBubbleVisuals(
                type,
                out Color tintCol,
                out Color rimCol,
                out float iridescence,
                out float centerOpacity,
                out float rimOpacity,
                out float wobble,
                out float pulse);

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = $"Bubble_{type}_{nextBubbleId}";
            go.transform.SetParent(bubbleContainer, false);

            var collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            EnsureTemplateMaterial();
            Material instanceMat = sharedBubbleTemplateMat != null ? new Material(sharedBubbleTemplateMat) : null;

            var entity = go.AddComponent<BubbleEntity>();
            entity.Initialize(
                nextBubbleId++,
                type,
                localPos,
                speed,
                config.SwayAmplitude,
                config.SwayFrequency,
                Random.Range(0f, Mathf.PI * 2f),
                config.FloorY,
                scale,
                instanceMat,
                tintCol,
                rimCol,
                iridescence,
                centerOpacity,
                rimOpacity,
                wobble,
                pulse);

            activeBubbles.Add(entity);
        }

        private BubbleType RollBubbleType()
        {
            float roll = Random.value;
            float goldenChance = currentRound == 3 ? config.GoldenChance * 1.6f : config.GoldenChance;
            float cursor = goldenChance;
            if (roll < cursor) return BubbleType.Golden;

            if (currentRound >= 2)
            {
                float hazardChance = currentRound == 2 ? config.HazardChance * 1.25f : config.HazardChance;
                cursor += hazardChance;
                if (roll < cursor) return BubbleType.Hazard;

                float wideChance = currentRound == 3 ? config.WideBlastChance * 1.5f : config.WideBlastChance;
                cursor += wideChance;
                if (roll < cursor) return BubbleType.WideBlast;

                cursor += config.FreezeChance;
                if (roll < cursor) return BubbleType.Freeze;
            }

            return BubbleType.Normal;
        }

        private int GetClampedPlayerCount()
        {
            int count = context?.GetPlayerCount != null ? context.GetPlayerCount() : 1;
            return Mathf.Clamp(count, 1, 6);
        }

        private float GetCurrentSpawnInterval(int playerCount)
        {
            float baseInterval = isFever
                ? config.FeverSpawnInterval
                : Mathf.Lerp(
                    config.StartSpawnInterval,
                    config.MinSpawnInterval,
                    Mathf.Clamp01(roundElapsed / Mathf.Max(1f, config.RoundDurationSeconds - config.FeverDurationSeconds)));

            float divisor = 1f + Mathf.Max(0, playerCount - 1) * config.SpawnRateBoostPerPlayer;
            return Mathf.Max(0.14f, baseInterval / divisor);
        }

        private void ResetCombo()
        {
            if (comboStreak != 0)
            {
                comboStreak = 0;
                context?.SetLocalCombo?.Invoke(0);
            }
        }

        private void RemoveBubble(BubbleEntity bubble)
        {
            if (ReferenceEquals(aimedBubble, bubble)) aimedBubble = null;
            bubble.MarkPopped();
            activeBubbles.Remove(bubble);
            Destroy(bubble.gameObject);
        }

        private void SyncContainerToOrigin()
        {
            if (bubbleContainer == null || context?.OriginProvider == null)
            {
                return;
            }

            Transform origin = context.OriginProvider.OriginTransform;
            if (origin != null)
            {
                bubbleContainer.SetPositionAndRotation(origin.position, origin.rotation);
            }
        }

        private void SpawnGroundDespawn(Vector3 worldPos, Color color)
        {
            EnsureTemplateMaterial();

            // Expanding flat splash disc on the floor
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "GroundSplash";
            var col = disc.GetComponent<Collider>();
            if (col != null) Destroy(col);

            disc.transform.position = worldPos;
            disc.transform.localScale = new Vector3(0.15f, 0.008f, 0.15f);

            var mat = new Material(sharedBubbleTemplateMat);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Color.Lerp(color, Color.white, 0.65f));
            if (mat.HasProperty("_CenterOpacity")) mat.SetFloat("_CenterOpacity", 0.25f);
            if (mat.HasProperty("_RimOpacity")) mat.SetFloat("_RimOpacity", 0.8f);
            if (mat.HasProperty("_WobbleAmount")) mat.SetFloat("_WobbleAmount", 0f);
            disc.GetComponent<Renderer>().sharedMaterial = mat;

            activeRipples.Add(new GroundRipple
            {
                Transform = disc.transform,
                Remaining = 0.28f,
                Duration = 0.28f,
                MaxRadius = 0.55f,
                Material = mat
            });

            // 3 tiny upward mist droplets
            for (int i = 0; i < 3; i++)
            {
                var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                drop.name = "SplashDrop";
                var dropCol = drop.GetComponent<Collider>();
                if (dropCol != null) Destroy(dropCol);

                drop.transform.position = worldPos;
                float startScale = Random.Range(0.035f, 0.06f);
                drop.transform.localScale = Vector3.one * startScale;

                var dMat = new Material(sharedBubbleTemplateMat);
                if (dMat.HasProperty("_TintColor")) dMat.SetColor("_TintColor", color);
                if (dMat.HasProperty("_RimColor")) dMat.SetColor("_RimColor", Color.white);
                if (dMat.HasProperty("_CenterOpacity")) dMat.SetFloat("_CenterOpacity", 0.35f);
                if (dMat.HasProperty("_WobbleAmount")) dMat.SetFloat("_WobbleAmount", 0f);
                drop.GetComponent<Renderer>().sharedMaterial = dMat;

                Vector3 horiz = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.7f, 1.3f), Random.Range(-0.8f, 0.8f));
                activeParticles.Add(new PopParticle
                {
                    Transform = drop.transform,
                    Velocity = horiz,
                    Remaining = 0.26f,
                    StartScale = startScale,
                    Material = dMat
                });
            }
        }

        private void UpdateGroundRipples(float dt)
        {
            for (int i = activeRipples.Count - 1; i >= 0; i--)
            {
                GroundRipple r = activeRipples[i];
                r.Remaining -= dt;
                if (r.Transform == null || r.Remaining <= 0f)
                {
                    if (r.Transform != null) Destroy(r.Transform.gameObject);
                    if (r.Material != null) Destroy(r.Material);
                    activeRipples.RemoveAt(i);
                    continue;
                }

                float progress = 1f - Mathf.Clamp01(r.Remaining / r.Duration);
                float diameter = Mathf.Lerp(0.15f, r.MaxRadius, progress);
                r.Transform.localScale = new Vector3(diameter, 0.006f, diameter);

                if (r.Material != null && r.Material.HasProperty("_RimOpacity"))
                {
                    r.Material.SetFloat("_RimOpacity", Mathf.Lerp(0.8f, 0f, progress));
                    r.Material.SetFloat("_CenterOpacity", Mathf.Lerp(0.25f, 0f, progress));
                }

                activeRipples[i] = r;
            }
        }

        private void SpawnPopBurst(Vector3 worldPos, Color color)
        {
            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                var shard = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shard.name = "PopShard";
                var col = shard.GetComponent<Collider>();
                if (col != null) Destroy(col);

                shard.transform.position = worldPos;
                float startScale = Random.Range(0.05f, 0.09f);
                shard.transform.localScale = Vector3.one * startScale;

                var mat = new Material(sharedBubbleTemplateMat);
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Color.Lerp(color, Color.white, 0.65f));
                if (mat.HasProperty("_CenterOpacity")) mat.SetFloat("_CenterOpacity", 0.35f);
                if (mat.HasProperty("_RimOpacity")) mat.SetFloat("_RimOpacity", 0.95f);
                if (mat.HasProperty("_WobbleAmount")) mat.SetFloat("_WobbleAmount", 0f);
                shard.GetComponent<Renderer>().sharedMaterial = mat;

                activeParticles.Add(new PopParticle
                {
                    Transform = shard.transform,
                    Velocity = Random.onUnitSphere * Random.Range(1.0f, 2.2f),
                    Remaining = 0.28f,
                    StartScale = startScale,
                    Material = mat
                });
            }
        }

        private void SpawnPopup(Vector3 worldPos, string label, Color color, float size)
        {
            var go = new GameObject("ScorePopup");
            go.transform.position = worldPos;
            if (targetCamera != null)
            {
                go.transform.rotation = Quaternion.LookRotation(go.transform.position - targetCamera.transform.position);
            }

            var tmp = go.AddComponent<TextMeshPro>();
            if (popupFont != null)
            {
                tmp.font = popupFont;
                tmp.fontSharedMaterial = popupFont.material;
            }
            tmp.text = label;
            tmp.fontSize = size * 14f;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;

            activePopups.Add(new FloatingPopup
            {
                Root = go,
                Text = tmp,
                Remaining = 0.65f,
                Duration = 0.65f
            });
        }

        private void UpdatePopups(float dt)
        {
            for (int i = activePopups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = activePopups[i];
                p.Remaining -= dt;
                if (p.Root == null || p.Remaining <= 0f)
                {
                    if (p.Root != null) Destroy(p.Root);
                    activePopups.RemoveAt(i);
                    continue;
                }

                p.Root.transform.position += Vector3.up * (0.7f * dt);
                if (targetCamera != null)
                {
                    p.Root.transform.rotation = Quaternion.LookRotation(p.Root.transform.position - targetCamera.transform.position);
                }

                if (p.Text != null)
                {
                    Color c = p.Text.color;
                    c.a = Mathf.Clamp01(p.Remaining / p.Duration);
                    p.Text.color = c;
                }

                activePopups[i] = p;
            }
        }

        private void UpdateParticles(float dt)
        {
            for (int i = activeParticles.Count - 1; i >= 0; i--)
            {
                PopParticle p = activeParticles[i];
                p.Remaining -= dt;
                if (p.Transform == null || p.Remaining <= 0f)
                {
                    if (p.Transform != null) Destroy(p.Transform.gameObject);
                    if (p.Material != null) Destroy(p.Material);
                    activeParticles.RemoveAt(i);
                    continue;
                }

                p.Velocity += Vector3.down * (3.5f * dt);
                p.Transform.position += p.Velocity * dt;
                float t = Mathf.Clamp01(p.Remaining / 0.28f);
                p.Transform.localScale = Vector3.one * (p.StartScale * t);
                activeParticles[i] = p;
            }
        }

        private void ClearAll()
        {
            for (int i = 0; i < activeBubbles.Count; i++)
            {
                if (activeBubbles[i] != null) Destroy(activeBubbles[i].gameObject);
            }
            activeBubbles.Clear();

            for (int i = 0; i < activePopups.Count; i++)
            {
                if (activePopups[i].Root != null) Destroy(activePopups[i].Root);
            }
            activePopups.Clear();

            for (int i = 0; i < activeParticles.Count; i++)
            {
                if (activeParticles[i].Transform != null) Destroy(activeParticles[i].Transform.gameObject);
                if (activeParticles[i].Material != null) Destroy(activeParticles[i].Material);
            }
            activeParticles.Clear();

            for (int i = 0; i < activeRipples.Count; i++)
            {
                if (activeRipples[i].Transform != null) Destroy(activeRipples[i].Transform.gameObject);
                if (activeRipples[i].Material != null) Destroy(activeRipples[i].Material);
            }
            activeRipples.Clear();
        }

        private void EnsureTemplateMaterial()
        {
            if (sharedBubbleTemplateMat != null)
            {
                return;
            }

            if (bubbleTemplateMaterial != null)
            {
                sharedBubbleTemplateMat = new Material(bubbleTemplateMaterial);
                return;
            }

            Shader soapShader = Shader.Find("ARParty/SoapBubble");
            if (soapShader != null)
            {
                sharedBubbleTemplateMat = new Material(soapShader);
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }

            sharedBubbleTemplateMat = new Material(urpLit);
            if (sharedBubbleTemplateMat.HasProperty("_Smoothness"))
            {
                sharedBubbleTemplateMat.SetFloat("_Smoothness", 0.96f);
            }
        }

        private static bool IsPointerOverUI(Vector2 screenPos)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            var data = new PointerEventData(EventSystem.current) { position = screenPos };
            var results = new List<RaycastResult>(4);
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0;
        }

        private static void GetBubbleVisuals(
            BubbleType type,
            out Color tintCol,
            out Color rimCol,
            out float iridescence,
            out float centerOpacity,
            out float rimOpacity,
            out float wobble,
            out float pulse)
        {
            switch (type)
            {
                case BubbleType.Golden:
                    tintCol = new Color(1.0f, 0.84f, 0.28f, 1f);
                    rimCol = new Color(1.0f, 0.94f, 0.58f, 1f);
                    iridescence = 0.7f;
                    centerOpacity = 0.14f;
                    rimOpacity = 0.96f;
                    wobble = 0.032f;
                    pulse = 0.12f;
                    break;
                case BubbleType.Hazard:
                    tintCol = new Color(0.95f, 0.18f, 0.18f, 1f);
                    rimCol = new Color(1.0f, 0.42f, 0.32f, 1f);
                    iridescence = 0.35f;
                    centerOpacity = 0.22f;
                    rimOpacity = 0.98f;
                    wobble = 0.042f;
                    pulse = 0.22f;
                    break;
                case BubbleType.WideBlast:
                    tintCol = new Color(0.76f, 0.48f, 1.0f, 1f);
                    rimCol = new Color(0.94f, 0.72f, 1.0f, 1f);
                    iridescence = 1.25f;
                    centerOpacity = 0.12f;
                    rimOpacity = 0.95f;
                    wobble = 0.04f;
                    pulse = 0.1f;
                    break;
                case BubbleType.Freeze:
                    tintCol = new Color(0.65f, 0.95f, 1.0f, 1f);
                    rimCol = new Color(0.92f, 0.99f, 1.0f, 1f);
                    iridescence = 0.9f;
                    centerOpacity = 0.16f;
                    rimOpacity = 0.97f;
                    wobble = 0.015f;
                    pulse = 0.06f;
                    break;
                default:
                    // Classic translucent iridescent soap bubble
                    tintCol = new Color(0.72f, 0.93f, 1.0f, 1f);
                    rimCol = new Color(0.90f, 0.98f, 1.0f, 1f);
                    iridescence = 1.45f;
                    centerOpacity = 0.07f;
                    rimOpacity = 0.90f;
                    wobble = 0.036f;
                    pulse = 0.0f;
                    break;
            }
        }

        private void OnDestroy()
        {
            ClearAll();
            if (sharedBubbleTemplateMat != null)
            {
                Destroy(sharedBubbleTemplateMat);
            }
        }
    }
}
