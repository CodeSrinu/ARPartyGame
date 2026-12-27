using System;
using ARParty.RCCar.Client;
using ARParty.RCCar.Sim;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Single-player RC Sprint sandbox: builds course + car + chase camera + HUD values,
    /// steps the fixed-tick simulation from live touch/keyboard input and exposes speed,
    /// reset and finish feedback. Single-player only; multiplayer comes after approval.
    /// </summary>
    public sealed class RCSprintSandbox : ISimTickable, IDisposable
    {
        private readonly CourseDefinition definition;
        private readonly VehicleConfig config;
        private readonly CourseRuntime courseRuntime;
        private readonly CourseVisualBuilder.Visuals courseVisuals;
        private readonly VehicleMotor motor;
        private readonly RCCarVisual carVisual;
        private readonly GameObject cameraRoot;
        private readonly Camera chaseCamera;
        private readonly AudioSource motorAudio;

        private readonly float finishZ;
        private bool finished;
        private float audioPitchIdle;
        private int lastImpactTick;
        private float topSpeedThisRun;
        private float lastSpeed;

        public GameObject Root { get; }
        public RCCarInputRouter Input { get; }
        public VehicleMotor Motor => motor;
        public float SpeedMetresPerSecond { get; private set; }
        public bool Finished => finished;

        /// <summary>Raised with speed in m/s whenever the sandbox ticks (50 Hz).</summary>
        public event Action<float> OnSpeedChanged;

        /// <summary>Raised once when the car crosses the finish line.</summary>
        public event Action OnFinished;

        /// <summary>Raised on hard obstacle impacts (rate-limited feedback).</summary>
        public event Action<float> OnImpact;

        public RCSprintSandbox(CourseDefinition definition, VehicleConfig config,
            GameObject carPrefab, Material groundMaterial, Material lineMaterial,
            Material blockMaterial, Material wallMaterial, Material carBodyMaterial,
            Material carGlassMaterial, RCCarInputRouter input,
            Vector3 courseOriginWorld, Quaternion courseOriginRotation,
            AudioClip motorClip, Transform parent = null)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!definition.TryValidate(out string courseError))
                throw new ArgumentException("Invalid course definition: " + courseError, nameof(definition));
            if (!config.TryValidate(out string configError))
                throw new ArgumentException("Invalid vehicle config: " + configError, nameof(config));

            this.definition = definition;
            this.config = config;
            Input = input;
            finishZ = definition.finishZMetres;

            // ---- World root (virtual sandbox frame placed anywhere) ----
            Root = new GameObject("RCSprint_SandboxWorld");
            if (parent != null) Root.transform.SetParent(parent, false);
            Root.transform.SetPositionAndRotation(courseOriginWorld, courseOriginRotation);

            // ---- Physics course (default physics scene, zero-friction ground) ----
            courseRuntime = CourseSimBuilder.Build(definition, null, null, Root.transform);

            // ---- Visual course ----
            courseVisuals = CourseVisualBuilder.Build(definition, groundMaterial, lineMaterial,
                blockMaterial, wallMaterial, Root.transform);

            // ---- Vehicle: physics first, then visual replica ----
            Quaternion startRotation = Quaternion.Euler(0f, definition.startHeadingDegrees, 0f);
            Vector3 startPosition = definition.startPosition;
            motor = VehicleFactory.Create(config, startPosition, startRotation,
                new Rect(definition.boundsMin, definition.boundsMax - definition.boundsMin),
                Root.transform, name: "RCSprint_Vehicle");
            motor.SetStartPose(startPosition, startRotation);

            carVisual = new RCCarVisual(carPrefab, config, motor, carBodyMaterial, carGlassMaterial, Root.transform);

            // ---- Chase camera (child of world root, sees car through walls) ----
            cameraRoot = new GameObject("ChaseCamera");
            cameraRoot.transform.SetParent(Root.transform, false);
            chaseCamera = cameraRoot.AddComponent<Camera>();
            chaseCamera.clearFlags = CameraClearFlags.SolidColor;
            chaseCamera.backgroundColor = HexColor("#0B1120");
            chaseCamera.fieldOfView = 60f;
            chaseCamera.nearClipPlane = 0.01f;
            chaseCamera.farClipPlane = 60f;
            chaseCamera.depth = 10f; // renders on top of the AR camera background
            chaseCamera.cullingMask = ~0; // sandbox layers only later; for now everything
            cameraRoot.AddComponent<AudioListener>();

            // ---- Motor audio on the car ----
            var audioGo = new GameObject("MotorAudio");
            audioGo.transform.SetParent(motor.Body.transform, false);
            motorAudio = audioGo.AddComponent<AudioSource>();
            if (motorClip != null)
            {
                motorAudio.clip = motorClip;
                motorAudio.loop = true;
                motorAudio.playOnAwake = false;
                motorAudio.spatialBlend = 1f;
                motorAudio.rolloffMode = AudioRolloffMode.Linear;
                motorAudio.maxDistance = 8f;
                motorAudio.minDistance = 0.3f;
                motorAudio.volume = 0f;
            }

            audioPitchIdle = 0.8f;
            lastImpactTick = -1;
        }

        public Camera ChaseCamera => chaseCamera;

        /// <summary>Reset the car to the start line and clear the run state.</summary>
        public void ResetCar()
        {
            motor.ResetToStart();
            finished = false;
            topSpeedThisRun = 0f;
        }

        /// <summary>Bind this sandbox to the global fixed-tick host.</summary>
        public void BindTo(SimWorld host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            host.Bind(this);
        }

        // ---------------- ISimTickable ----------------

        public void SimTick(uint tick, float dt)
        {
            DriveCommand command = Input.Sample(tick);
            motor.Apply(command, dt);

            Rigidbody body = motor.Body;
            Vector3 flat = body.linearVelocity;
            flat.y = 0f;
            SpeedMetresPerSecond = flat.magnitude;
            if (SpeedMetresPerSecond > topSpeedThisRun) topSpeedThisRun = SpeedMetresPerSecond;
            OnSpeedChanged?.Invoke(SpeedMetresPerSecond);

            // Finish detection: car centre crosses finish plane moving forward.
            Vector3 local = Root.transform.InverseTransformPoint(body.position);
            if (!finished && local.z >= finishZ)
            {
                finished = true;
                OnFinished?.Invoke();
            }

            // Impact feedback from sudden velocity loss (rate-limited to once per 0.3 s).
            if (tick - lastImpactTick > (uint)(0.3f / dt))
            {
                float speedNow = flat.magnitude;
                if (speedNow > 0.15f && speedNow < lastSpeed - 0.12f)
                {
                    lastImpactTick = (int)tick;
                    OnImpact?.Invoke(speedNow);
                }
            }
            lastSpeed = flat.magnitude;
        }

        // ---------------- Per-frame visuals ----------------

        /// <summary>Call once per rendered frame: chase camera, wheels, HUD values, audio.</summary>
        public void UpdatePresentation(float deltaTime)
        {
            if (carVisual != null)
            {
                carVisual.Update(motor, CurrentSteer(), deltaTime);
            }

            if (chaseCamera != null)
            {
                UpdateChaseCamera(deltaTime);
            }

            if (motorAudio != null && motorAudio.clip != null)
            {
                float speed01 = Mathf.Clamp01(SpeedMetresPerSecond / Mathf.Max(0.1f, config.maxSpeedMetresPerSecond));
                float target = 0f;
                float pitch = audioPitchIdle;
                if (Input.HasActiveTouch || KeyboardThrottleHeld())
                {
                    target = 0.55f + speed01 * 0.35f;
                    pitch = audioPitchIdle + speed01 * 0.9f;
                }

                motorAudio.volume = Mathf.Lerp(motorAudio.volume, target, deltaTime > 0f ? deltaTime * 8f : 1f);
                motorAudio.pitch = Mathf.Lerp(motorAudio.pitch, pitch, deltaTime > 0f ? deltaTime * 6f : 1f);
                if (!motorAudio.isPlaying && motorAudio.volume > 0.01f) motorAudio.Play();
                if (motorAudio.isPlaying && motorAudio.volume < 0.01f) motorAudio.Stop();
            }
        }

        private float CurrentSteer()
        {
            // The controls view samples its router; reflection-free access is via Input.Sample,
            // but the visual only needs the current steer, so re-sample without side effects.
            DriveCommand command = Input.Sample(0);
            return command.Steer;
        }

        private bool KeyboardThrottleHeld()
        {
            DriveCommand command = Input.Sample(0);
            return command.Throttle > 0f;
        }

        private void UpdateChaseCamera(float deltaTime)
        {
            Rigidbody body = motor.Body;
            Vector3 flatForward = body.transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            flatForward.Normalize();

            // Desired anchor: behind and above the car, in world space.
            Vector3 desiredPosition = body.position - flatForward * 0.55f + Vector3.up * 0.35f;
            float lerp = deltaTime > 0f ? Mathf.Clamp01(deltaTime * 5f) : 1f;
            cameraRoot.transform.position = Vector3.Lerp(cameraRoot.transform.position, desiredPosition, lerp);
            cameraRoot.transform.rotation = Quaternion.LookRotation(body.position + flatForward * 0.4f - cameraRoot.transform.position + Vector3.up * 0.05f, Vector3.up);
        }

        public void Dispose()
        {
            Dispose(!Application.isPlaying);
        }

        public void DisposeImmediate()
        {
            Dispose(true);
        }

        private void Dispose(bool immediate)
        {
            Action<UnityEngine.Object> destroy = immediate
                ? (Action<UnityEngine.Object>)UnityEngine.Object.DestroyImmediate
                : UnityEngine.Object.Destroy;
            if (carVisual != null) { if (immediate) carVisual.DisposeImmediate(); else carVisual.Dispose(); }
            if (courseVisuals != null) { if (immediate) courseVisuals.DisposeImmediate(); else courseVisuals.Dispose(); }
            if (courseRuntime != null) courseRuntime.Dispose();
            if (motor != null) VehicleFactory.Destroy(motor, immediate);
            if (Root != null) destroy(Root);
        }

        private static Color HexColor(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }
    }
}
