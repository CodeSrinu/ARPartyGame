using UnityEngine;

namespace ARParty.Games.BubbleRain
{
    /// <summary>
    /// Individual falling AR bubble entity. Simulates smooth downward rain and gentle sway locally.
    /// </summary>
    public sealed class BubbleEntity : MonoBehaviour
    {
        public int BubbleId { get; private set; }
        public BubbleType Type { get; private set; }
        public bool IsPopped { get; private set; }

        private Vector3 startLocalPos;
        private float fallSpeed;
        private float swayAmplitude;
        private float swayFrequency;
        private float swayPhase;
        private float floorY;
        private float elapsed;
        private float baseScale;
        private Material runtimeMaterial;

        public void Initialize(
            int bubbleId,
            BubbleType type,
            Vector3 localPos,
            float fallSpeed,
            float swayAmplitude,
            float swayFrequency,
            float swayPhase,
            float floorY,
            float scale,
            Material materialInstance,
            Color baseColor,
            Color rimColor,
            float iridescenceStrength,
            float centerOpacity,
            float rimOpacity,
            float wobbleAmount,
            float pulseAmount)
        {
            BubbleId = bubbleId;
            Type = type;
            IsPopped = false;
            startLocalPos = localPos;
            this.fallSpeed = fallSpeed;
            this.swayAmplitude = swayAmplitude;
            this.swayFrequency = swayFrequency;
            this.swayPhase = swayPhase;
            this.floorY = floorY;
            elapsed = 0f;
            baseScale = scale;

            transform.localPosition = localPos;
            transform.localScale = Vector3.one * scale;

            var renderer = GetComponent<Renderer>();
            if (renderer != null && materialInstance != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                runtimeMaterial = materialInstance;
                renderer.sharedMaterial = runtimeMaterial;

                if (runtimeMaterial.HasProperty("_TintColor"))
                {
                    runtimeMaterial.SetColor("_TintColor", baseColor);
                }
                else if (runtimeMaterial.HasProperty("_BaseColor"))
                {
                    runtimeMaterial.SetColor("_BaseColor", baseColor);
                }

                if (runtimeMaterial.HasProperty("_RimColor")) runtimeMaterial.SetColor("_RimColor", rimColor);
                if (runtimeMaterial.HasProperty("_IridescenceStrength")) runtimeMaterial.SetFloat("_IridescenceStrength", iridescenceStrength);
                if (runtimeMaterial.HasProperty("_CenterOpacity")) runtimeMaterial.SetFloat("_CenterOpacity", centerOpacity);
                if (runtimeMaterial.HasProperty("_RimOpacity")) runtimeMaterial.SetFloat("_RimOpacity", rimOpacity);
                if (runtimeMaterial.HasProperty("_WobbleAmount")) runtimeMaterial.SetFloat("_WobbleAmount", wobbleAmount);
                if (runtimeMaterial.HasProperty("_PulseAmount")) runtimeMaterial.SetFloat("_PulseAmount", pulseAmount);
                if (runtimeMaterial.HasProperty("_Phase")) runtimeMaterial.SetFloat("_Phase", swayPhase);
            }
        }

        /// <summary>
        /// Advances bubble motion. Returns false when it falls below floorY and should be removed.
        /// </summary>
        public bool Tick(float deltaTime, float speedMultiplier)
        {
            if (IsPopped)
            {
                return false;
            }

            elapsed += deltaTime * speedMultiplier;
            float y = startLocalPos.y - (fallSpeed * elapsed);
            float x = startLocalPos.x + Mathf.Sin(elapsed * swayFrequency + swayPhase) * swayAmplitude;
            float z = startLocalPos.z + Mathf.Cos(elapsed * swayFrequency * 0.7f + swayPhase) * swayAmplitude;

            transform.localPosition = new Vector3(x, y, z);

            if (Type == BubbleType.Hazard || Type == BubbleType.Golden)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 6f + swayPhase) * 0.08f;
                transform.localScale = Vector3.one * (baseScale * pulse);
            }

            return y > floorY;
        }

        public Color GetTintColor()
        {
            if (runtimeMaterial == null)
            {
                return Color.cyan;
            }

            if (runtimeMaterial.HasProperty("_TintColor"))
            {
                return runtimeMaterial.GetColor("_TintColor");
            }

            return runtimeMaterial.HasProperty("_BaseColor")
                ? runtimeMaterial.GetColor("_BaseColor")
                : runtimeMaterial.color;
        }

        public void MarkPopped()
        {
            IsPopped = true;
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }
    }
}
