using System;
using ARParty.RCCar.Sim;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Visual replica of the physics-only vehicle. Instantiates the Alex Lenk SportCar2 model
    /// scaled to the physics chassis, with wheel hubs steered/rolled from VehicleMotor state.
    /// The visual root follows the Rigidbody pose every Update (snap on reset) and never
    /// feeds anything back into physics.
    /// </summary>
    public sealed class RCCarVisual : IDisposable
    {
        private readonly Transform visualRoot;
        private readonly Transform[] steeredWheels;   // FL, FR
        private readonly Transform[] rollingWheels;  // FL, FR, BL, BR
        private readonly float wheelRadius;
        private readonly float visualGroundOffset;
        private float rollAngle;
        private float lastResetSequence;
        private float lastSignedTravel;
        private float smoothSteerVisual;

        public GameObject Root => visualRoot != null ? visualRoot.gameObject : null;
        public float SmoothSteerVisual => smoothSteerVisual;

        /// <param name="carPrefab">Prefab with FL/FR/BL/BR wheel children and a body child.
        /// Prefab scale is metres at scale 1 (the pack is real-car sized, so it is rescaled).</param>
        public RCCarVisual(GameObject carPrefab, VehicleConfig config, VehicleMotor motor,
            Material bodyMaterial, Material glassMaterial, Transform parent = null)
        {
            if (carPrefab == null) throw new ArgumentNullException(nameof(carPrefab));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (motor == null) throw new ArgumentNullException(nameof(motor));

            GameObject instance = UnityEngine.Object.Instantiate(carPrefab);
            instance.name = "RCSprint_CarVisual";
            visualRoot = instance.transform;
            if (parent != null) visualRoot.SetParent(parent, false);

            // Pack models are ~4.5 m long; our chassis is config.chassisSizeMetres.z long.
            // Match the physics chassis length (z) and keep the pack's proportions.
            var bodyFilter = instance.transform.Find(instance.name.Replace("RCSprint_", "")) ??
                             instance.transform.Find("SportCar2") ??
                             instance.transform.GetChild(0);
            float modelLength = 4.516f; // SportCar2 wheelbase-to-bumper length in metres at scale 1
            float scale = config.chassisSizeMetres.z / modelLength;
            visualRoot.localScale = Vector3.one * scale;

            // Apply our URP materials to every renderer.
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    // Glass sub-meshes keep glass, everything else uses our body material.
                    mats[i] = mats[i].name.Contains("Glass") ? glassMaterial : bodyMaterial;
                }
                renderer.sharedMaterials = mats;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            steeredWheels = new Transform[2];
            rollingWheels = new Transform[4];
            string[] wheelNames = { "FL", "FR", "BL", "BR" };
            for (int i = 0; i < wheelNames.Length; i++)
            {
                // The pack hierarchy stays untouched: wheel nodes pivot at their own centre,
                // so steering (Y) and roll (X) are composed in one quaternion per wheel.
                Transform wheel = instance.transform.Find(wheelNames[i]);
                if (wheel == null)
                    throw new InvalidOperationException("Car prefab is missing wheel node '" + wheelNames[i] + "'.");

                rollingWheels[i] = wheel;
                if (i < 2) steeredWheels[i] = wheel;
            }

            // Wheel radius from the mesh, scaled.
            var filter = rollingWheels[0].GetComponent<MeshFilter>();
            wheelRadius = filter != null && filter.sharedMesh != null
                ? filter.sharedMesh.bounds.extents.y * scale
                : 0.02f;

            // Use tyre bounds rather than body bounds: bumpers and decorative meshes can
            // extend lower than the tyres and otherwise make the wheels appear to float.
            Transform originalParent = visualRoot.parent;
            visualRoot.SetParent(null, true);
            visualRoot.position = Vector3.zero;
            visualRoot.rotation = Quaternion.identity;
            float lowestY = 0f;
            bool hasBounds = false;
            foreach (Transform wheel in rollingWheels)
            {
                foreach (Renderer renderer in wheel.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    float minY = renderer.bounds.min.y;
                    if (!hasBounds || minY < lowestY)
                    {
                        lowestY = minY;
                        hasBounds = true;
                    }
                }
            }
            visualGroundOffset = hasBounds ? -lowestY : 0f;
            if (originalParent != null) visualRoot.SetParent(originalParent, false);

            lastResetSequence = motor.ResetSequence;
            SyncToMotor(motor, true);
        }

        /// <summary>Follow the physics body; snap (no interpolation) right after a reset.</summary>
        public void Update(VehicleMotor motor, float steerVisual, float deltaTime)
        {
            if (motor == null || visualRoot == null) return;

            bool snap = motor.ResetSequence != lastResetSequence;
            if (snap) lastResetSequence = motor.ResetSequence;
            SyncToMotor(motor, snap);

            // Smooth the steering wheel visual a touch so small inputs look natural.
            smoothSteerVisual = Mathf.Lerp(smoothSteerVisual, steerVisual,
                deltaTime > 0f ? Mathf.Clamp01(deltaTime * 18f) : 1f);

            // Steer angle for the front wheels, composed with roll in one quaternion below.
            float steerDegrees = smoothSteerVisual * 35f;

            // Roll wheels from forward travel distance.
            Rigidbody body = motor.Body;
            Vector3 forward = motor.Body.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            float travel = Vector3.Dot(body.linearVelocity, forward) * deltaTime;
            rollAngle += travel / Mathf.Max(0.005f, wheelRadius) * Mathf.Rad2Deg;

            for (int i = 0; i < rollingWheels.Length; i++)
            {
                if (rollingWheels[i] == null) continue;
                bool front = i < 2;
                rollingWheels[i].localRotation = front
                    ? Quaternion.Euler(0f, steerDegrees, 0f) * Quaternion.Euler(rollAngle, 0f, 0f)
                    : Quaternion.Euler(rollAngle, 0f, 0f);
            }
        }

        public void Dispose()
        {
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }

        public void DisposeImmediate()
        {
            if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
        }

        private void SyncToMotor(VehicleMotor motor, bool snap)
        {
            Rigidbody body = motor.Body;
            visualRoot.position = body.position + body.rotation * Vector3.up * visualGroundOffset;
            visualRoot.rotation = body.rotation;
        }
    }
}
