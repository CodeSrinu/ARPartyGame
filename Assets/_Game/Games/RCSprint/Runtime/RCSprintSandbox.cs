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
        private GameObject cameraRoot;
        private GameObject modelRoom, dashboard;
        private readonly Material virtualGround, virtualWall, virtualTrim;
        private static Mesh cube;
        static Transform Trim(Transform parent, Vector3 pos, Vector3 size, Material material)
        {
            if (cube == null)
            {
                var prototype = GameObject.CreatePrimitive(PrimitiveType.Cube);
                prototype.SetActive(false);
                cube = prototype.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(prototype);
            }
            var go = new GameObject("Trim");
            go.transform.SetParent(parent,false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        void BuildReplica()
        {
            modelRoom = new GameObject("Virtual arena");
            modelRoom.transform.SetParent(Root.transform,false);
            Trim(modelRoom.transform,new Vector3(0,-.007f,.5f),new Vector3(6,.01f,6),virtualGround);
            for (int i=-5;i<=5;i++)
            {
                Trim(modelRoom.transform,new Vector3(i*.5f,-.001f,.5f),new Vector3(.006f,.001f,6),virtualTrim);
                Trim(modelRoom.transform,new Vector3(0,-.001f,i*.5f+.5f),new Vector3(6,.001f,.006f),virtualTrim);
            }
            foreach (var box in Root.GetComponentsInChildren<BoxCollider>())
            {
                if (box.name!="DetectedSurface" && box.name!="ScanEdge" &&
                    box.GetComponent<VirtualBoundaryMarker>()==null) continue;
                var rail = Trim(modelRoom.transform,Root.transform.InverseTransformPoint(box.transform.position),
                    new Vector3(box.size.x,.055f,box.size.z),virtualWall);
                rail.localRotation = Quaternion.Inverse(Root.transform.rotation)*box.transform.rotation;
                rail.localPosition = new Vector3(rail.localPosition.x,.0275f,rail.localPosition.z);
                Trim(rail,new Vector3(0,.5f,0),new Vector3(1,.07f,1),virtualTrim);
            }
        }
        void ConfigureView()
        {
            bool cockpit = View == CameraView.Cockpit;
            if (arMode && View != CameraView.AR && modelRoom == null) BuildReplica();
            if (modelRoom != null) modelRoom.SetActive(View != CameraView.AR);
            carVisual.Root.SetActive(!cockpit);
            if (cockpit && dashboard == null)
            {
                dashboard = new GameObject("Dash");
                dashboard.transform.SetParent(cameraRoot.transform,false);
                Trim(dashboard.transform,new Vector3(0,-.029f,.05f),new Vector3(.19f,.02f,.021f),virtualGround);
                Trim(dashboard.transform,new Vector3(0,-.019f,.048f),new Vector3(.13f,.001f,.004f),virtualTrim);
                foreach(int side in new[]{-1,1})
                    Trim(dashboard.transform,new Vector3(side*.049f,0,.052f),new Vector3(.004f,.07f,.006f),virtualWall).localRotation=Quaternion.Euler(0,0,side*15);
            }
            if (dashboard != null) dashboard.SetActive(cockpit);
        }
        private Camera chaseCamera;
        private readonly AudioSource motorAudio;
        private readonly AudioSource impactAudio;
        private readonly AudioClip impactClip;
        private readonly VehicleImpactSensor impactSensor;

        /// <summary>
        /// Camera views. AR keeps the tracked phone camera (default in AR free-drive). Chase is
        /// a virtual third-person view and Cockpit is the closest virtual onboard approximation:
        /// the imported SportCar2 model has no seats/dashboard/interior, so a true cockpit view
        /// is not possible and the roof view renders the clearly virtual car/world instead.
        /// </summary>
        public enum CameraView
        {
            AR = 0,
            Chase = 1,
            Cockpit = 2
        }

        public const float ImpactRateLimitSeconds = 0.3f;

        private readonly float finishZ;
        private readonly bool arMode;
        private bool finished;
        private float audioPitchIdle;
        private int currentTick;
        private int lastImpactTick = -1;
        private float topSpeedThisRun;
        private DriveCommand lastCommand;
        private bool cameraPositionInitialized;

        /// <summary>Layer used to isolate the virtual sandbox world from the AR camera (legacy fallback).</summary>
        public const int ARLayer = 31;

        public GameObject Root { get; }
        public RCCarInputRouter Input { get; private set; }
        public VehicleMotor Motor => motor;
        public bool IsARMode => arMode;
        /// <summary>Camera switching is available in AR free-drive and the virtual fallback.</summary>
        public bool SupportsCameraSwitch => true;
        public bool Paused { get; set; }
        /// <summary>Motor loop source (2D so it stays audible as the phone moves away from the car).</summary>
        public AudioSource MotorAudioSource => motorAudio;
        /// <summary>Short impact thump source (2D, rate-limited with the impact events).</summary>
        public AudioSource ImpactAudioSource => impactAudio;
        public bool HasImpactAudioClip => impactClip != null;
        public float SpeedMetresPerSecond { get; private set; }
        public bool Finished => finished;
        public DriveCommand LastCommand => lastCommand;
        public float LastImpactSpeed { get; private set; }
        public bool LastImpactWasBoundary { get; private set; }
        public string LastImpactSummary { get; private set; } = "none";
        public int ObstacleImpactCount { get; private set; }
        public int BoundaryImpactCount { get; private set; }
        public int ImpactAudioPlayCount { get; private set; }

        /// <summary>Raised with speed in m/s whenever the sandbox ticks (50 Hz).</summary>
        public event Action<float> OnSpeedChanged;

        /// <summary>Raised once when the car crosses the finish line.</summary>
        public event Action OnFinished;

        /// <summary>Raised on actual obstacle contact impacts (rate-limited feedback).</summary>
        public event Action<float> OnImpact;

        /// <summary>Raised when the car touches the invisible virtual driving boundary (rate-limited).</summary>
        public event Action<float> OnBoundaryImpact;

        public RCSprintSandbox(CourseDefinition definition, VehicleConfig config,
            GameObject carPrefab, Material groundMaterial, Material lineMaterial,
            Material blockMaterial, Material wallMaterial, Material carBodyMaterial,
            Material carGlassMaterial, RCCarInputRouter input,
            Vector3 courseOriginWorld, Quaternion courseOriginRotation,
            AudioClip motorClip, Transform parent = null, bool arMode = false)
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
            this.arMode = arMode;
            virtualGround = groundMaterial;
            virtualWall = wallMaterial;
            virtualTrim = lineMaterial;
            Input = input;
            finishZ = definition.finishZMetres;

            // ---- World root (course-local frame parented to an optional AR anchor) ----
            Root = new GameObject("RCSprint_SandboxWorld");
            if (parent != null) Root.transform.SetParent(parent, false);
            Root.transform.localPosition = courseOriginWorld;
            Root.transform.localRotation = courseOriginRotation;

            if (arMode)
            {
                // ---- AR free-drive: bounded invisible floor only. Race geometry and visuals
                // are intentionally disabled for this milestone and remain in the builders. ----
                courseRuntime = CourseSimBuilder.BuildFreeDriveGround(
                    new Vector3(0f, 0f, 0.5f), 6f, 6f, Root.transform);
                courseVisuals = null;
            }
            else
            {
                // ---- Physics course (default physics scene, zero-friction ground) ----
                courseRuntime = CourseSimBuilder.Build(definition, null, null, Root.transform);

                // ---- Visual course ----
                courseVisuals = CourseVisualBuilder.Build(definition, groundMaterial, lineMaterial,
                    blockMaterial, wallMaterial, Root.transform);
            }

            // ---- Vehicle: physics first, then visual replica ----
            // startPosition is in course-local coordinates; the physics body lives in world
            // space under Root (the AR anchor), so convert the pose and solo bounds.
            Quaternion localStartRotation = Quaternion.Euler(0f, definition.startHeadingDegrees, 0f);
            Vector3 localStartPosition = definition.startPosition;
            Vector3 worldStartPosition = Root.transform.TransformPoint(localStartPosition);
            Quaternion worldStartRotation = Root.transform.rotation * localStartRotation;

            Rect? soloBounds = null;
            if (!arMode)
            {
                Vector3 bMin = Root.transform.TransformPoint(new Vector3(definition.boundsMin.x, 0f, definition.boundsMin.y));
                Vector3 bMax = Root.transform.TransformPoint(new Vector3(definition.boundsMax.x, 0f, definition.boundsMax.y));
                soloBounds = Rect.MinMaxRect(
                    Mathf.Min(bMin.x, bMax.x), Mathf.Min(bMin.z, bMax.z),
                    Mathf.Max(bMin.x, bMax.x), Mathf.Max(bMin.z, bMax.z));
            }

            motor = VehicleFactory.Create(config, worldStartPosition, worldStartRotation,
                soloBounds, Root.transform, name: "RCSprint_Vehicle");
            motor.SetStartPose(worldStartPosition, worldStartRotation);
            if (arMode) motor.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            carVisual = new RCCarVisual(carPrefab, config, motor, carBodyMaterial, carGlassMaterial, Root.transform);

            // Real contact-based collision sensor on the physics body.
            impactSensor = motor.Body.gameObject.AddComponent<VehicleImpactSensor>();
            impactSensor.Impact += HandleVehicleImpact;

            if (!arMode)
            {
                // Virtual sandbox creates its chase camera up front. AR mode creates the virtual
                // camera lazily only when the player switches away from the tracked AR view.
                CreateVirtualCamera();
            }
            else
            {
                cameraRoot = null;
                chaseCamera = null;
            }
            View = arMode ? CameraView.AR : CameraView.Chase;

            // ---- Motor audio on the car ----
            var audioGo = new GameObject("MotorAudio");
            audioGo.transform.SetParent(motor.Body.transform, false);
            motorAudio = audioGo.AddComponent<AudioSource>();
            if (motorClip != null)
            {
                motorAudio.clip = motorClip;
                motorAudio.loop = true;
                motorAudio.playOnAwake = false;
                // Controller feedback must remain audible while the phone moves away from
                // the tiny AR car. Spatial distance should not mute the motor on mobile.
                motorAudio.spatialBlend = 0f;
                motorAudio.rolloffMode = AudioRolloffMode.Linear;
                motorAudio.maxDistance = 8f;
                motorAudio.minDistance = 0.3f;
                motorAudio.volume = 0f;
            }

            // ---- Impact audio (procedural short thump, 2D so it is audible near the phone) ----
            var impactAudioGo = new GameObject("ImpactAudio");
            impactAudioGo.transform.SetParent(Root.transform, false);
            impactAudio = impactAudioGo.AddComponent<AudioSource>();
            impactAudio.playOnAwake = false;
            impactAudio.loop = false;
            impactAudio.spatialBlend = 0f;
            impactClip = CreateImpactClip();
            impactAudio.clip = impactClip;

            audioPitchIdle = 0.8f;
            lastImpactTick = -1;
        }

        /// <summary>Virtual render camera (chase/roof). Null in AR mode until a virtual view is chosen.</summary>
        public Camera ChaseCamera => chaseCamera;
        public CameraView View { get; private set; }
        /// <summary>True while a virtual camera is rendering instead of the tracked AR camera.</summary>
        public bool IsVirtualViewActive => View != CameraView.AR && chaseCamera != null && chaseCamera.enabled;

        /// <summary>Cycle camera views without touching vehicle physics, input or AR tracking.</summary>
        public CameraView CycleCamera()
        {
            if (View == CameraView.AR) SetCameraView(CameraView.Chase);
            else if (View == CameraView.Chase) SetCameraView(CameraView.Cockpit);
            else SetCameraView(arMode ? CameraView.AR : CameraView.Chase);
            return View;
        }

        /// <summary>
        /// Select a camera view. Switching only changes camera visibility/pose; the Rigidbody,
        /// motor state, input router and AR anchor/tracking are left untouched.
        /// </summary>
        public void SetCameraView(CameraView view)
        {
            if (view == CameraView.AR && !arMode) view = CameraView.Chase;
            View = view;
            if (view != CameraView.AR) EnsureVirtualCamera();
            ConfigureView();

            if (View == CameraView.AR)
            {
                if (chaseCamera != null) chaseCamera.enabled = false;
                cameraPositionInitialized = false;
                return;
            }

            EnsureVirtualCamera();
            if (chaseCamera != null)
            {
                chaseCamera.enabled = true;
                UpdateChaseCamera(0f, true);
            }
        }

        private void CreateVirtualCamera()
        {
            cameraRoot = new GameObject("ChaseCamera");
            cameraRoot.transform.SetParent(Root.transform, false);
            chaseCamera = cameraRoot.AddComponent<Camera>();
            chaseCamera.clearFlags = CameraClearFlags.SolidColor;
            chaseCamera.backgroundColor = HexColor("#0B1120");
            chaseCamera.fieldOfView = 60f;
            chaseCamera.nearClipPlane = 0.01f;
            chaseCamera.farClipPlane = 60f;
            chaseCamera.depth = 10f;
            chaseCamera.cullingMask = ~0;
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
            {
                cameraRoot.AddComponent<AudioListener>();
            }
            cameraPositionInitialized = false;
        }

        private void EnsureVirtualCamera()
        {
            if (chaseCamera == null) CreateVirtualCamera();
        }

        /// <summary>Reset the car to the start line and clear the run state.</summary>
        public void ResetCar()
        {
            if (arMode) motor.SetStartPose(Root.transform.position, Root.transform.rotation);
            motor.ResetToStart();
            finished = false;
            topSpeedThisRun = 0f;
            lastImpactTick = -1;
            cameraPositionInitialized = false;
        }

        /// <summary>Bind this sandbox to the global fixed-tick host.</summary>
        public void BindTo(SimWorld host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            host.Bind(this);
        }

        /// <summary>Rebind live input (touch controls share the UI router; keyboard is the fallback).</summary>
        public void SetInputRouter(RCCarInputRouter router)
        {
            if (router != null) Input = router;
        }

        // ---------------- ISimTickable ----------------

        public void SimTick(uint tick, float dt)
        {
            currentTick = (int)tick;
            if (Paused)
            {
                // Tracking loss / invalid anchor: freeze the car safely in place and stop
                // accepting drive input until tracking recovers or the player re-places it.
                Rigidbody parked = motor.Body;
                if (parked != null)
                {
                    if (!parked.isKinematic)
                    {
                        parked.linearVelocity = Vector3.zero;
                        parked.angularVelocity = Vector3.zero;
                    }
                    else
                    {
                        parked.isKinematic = false;
                        parked.linearVelocity = Vector3.zero;
                        parked.angularVelocity = Vector3.zero;
                    }
                }
                SpeedMetresPerSecond = 0f;
                return;
            }

            DriveCommand command = Input.Sample(tick);
            lastCommand = command;

            // Brake pedal doubles as reverse once the car has come to rest (Dr. Driving style):
            // while still rolling forward it only brakes; at standstill holding brake requests
            // reverse through the motor's existing stop-delay path, so the car can back away
            // from an obstacle. Gas still has priority when pressed together.
            DriveCommand motorCommand = command;
            if (command.Brake > 0.1f && command.Throttle <= 0.001f && !command.ResetRequested)
            {
                Vector3 forward = motor.Body.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 1e-6f) forward.Normalize();
                float forwardSpeed = Vector3.Dot(motor.Body.linearVelocity, forward);
                if (forwardSpeed <= VehicleMotor.StopSpeedMetresPerSecond + 0.02f)
                {
                    motorCommand = new DriveCommand(tick, command.Steer, -Mathf.Clamp01(command.Brake), 0f, false);
                }
            }

            motor.Apply(motorCommand, dt);

            Rigidbody body = motor.Body;
            Vector3 flat = body.linearVelocity;
            flat.y = 0f;
            SpeedMetresPerSecond = flat.magnitude;
            if (SpeedMetresPerSecond > topSpeedThisRun) topSpeedThisRun = SpeedMetresPerSecond;
            OnSpeedChanged?.Invoke(SpeedMetresPerSecond);

            // Finish detection: only for the race template; AR free-drive has no finish line.
            if (!arMode)
            {
                Vector3 local = Root.transform.InverseTransformPoint(body.position);
                if (!finished && local.z >= finishZ)
                {
                    finished = true;
                    OnFinished?.Invoke();
                }
            }
        }

        private void HandleVehicleImpact(VehicleImpact impact)
        {
            if (Paused) return;

            // Rate-limit repeated contact events (pushing into a wall, bounce chatter) using
            // simulation ticks so manual Physics.Simulate tests and real time behave alike.
            int minGapTicks = Mathf.Max(1, Mathf.RoundToInt(ImpactRateLimitSeconds / SimWorld.TickSeconds));
            if (lastImpactTick >= 0 && currentTick - lastImpactTick < minGapTicks) return;
            lastImpactTick = currentTick;

            LastImpactSpeed = impact.Speed;
            LastImpactWasBoundary = impact.IsVirtualBoundary;
            LastImpactSummary = (impact.IsVirtualBoundary ? "virtual-boundary" : "obstacle") +
                                ":" + impact.OtherName +
                                "@" + impact.Point.ToString("F2") +
                                " speed=" + impact.Speed.ToString("F2");

            float normalized = Mathf.Clamp01(impact.Speed /
                Mathf.Max(0.1f, config.maxSpeedMetresPerSecond));
            PlayImpactAudio(normalized, impact.IsVirtualBoundary);

            if (impact.IsVirtualBoundary)
            {
                BoundaryImpactCount++;
                OnBoundaryImpact?.Invoke(impact.Speed);
            }
            else
            {
                ObstacleImpactCount++;
                OnImpact?.Invoke(impact.Speed);
                VibrateImpact(impact.Speed);
            }
        }

        private void PlayImpactAudio(float normalizedSpeed, bool isBoundary)
        {
            if (impactAudio == null || impactClip == null) return;

            impactAudio.pitch = isBoundary
                ? 0.8f
                : Mathf.Lerp(1.15f, 0.9f, normalizedSpeed);
            float volume = isBoundary
                ? 0.35f
                : Mathf.Lerp(0.45f, 0.9f, normalizedSpeed);
            impactAudio.PlayOneShot(impactClip, volume);
            ImpactAudioPlayCount++;
        }

        private static void VibrateImpact(float speed)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (!Application.isEditor && speed >= 0.35f)
            {
                Handheld.Vibrate();
            }
#endif
        }

        private static AudioClip CreateImpactClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.14f;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[sampleCount];
            uint seed = 0x9E3779B9u;
            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleCount;
                float frequency = Mathf.Lerp(170f, 55f, t);
                phase += 2f * Mathf.PI * frequency / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                float envelope = Mathf.Exp(-t * 6.5f);
                float transient = Mathf.Exp(-t * 28f) * noise * 0.55f;
                float thump = Mathf.Sin(phase) * 0.65f;
                data[i] = Mathf.Clamp((thump + transient) * envelope * 0.75f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("FX_CarImpact", sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------- Per-frame visuals ----------------

        /// <summary>Call once per rendered frame: chase camera, wheels, HUD values, audio.</summary>
        public void UpdatePresentation(float deltaTime)
        {
            if (carVisual != null)
            {
                carVisual.Update(motor, CurrentSteer(), deltaTime);
            }

            if (View != CameraView.AR && chaseCamera != null && chaseCamera.enabled)
            {
                UpdateChaseCamera(deltaTime, false);
            }

            if (motorAudio != null && motorAudio.clip != null)
            {
                float speed01 = Mathf.Clamp01(SpeedMetresPerSecond / Mathf.Max(0.1f, config.maxSpeedMetresPerSecond));
                float target = 0f;
                float pitch = audioPitchIdle;
                if (!Paused && (SpeedMetresPerSecond > 0.02f || KeyboardThrottleHeld()))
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

        private void UpdateChaseCamera(float deltaTime, bool snap)
        {
            Rigidbody body = motor.Body;
            Vector3 flatForward = body.transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            flatForward.Normalize();

            // Desired anchor: behind and above the car, in world space. Cockpit is the closest
            // onboard approximation because the imported car model has no cockpit interior.
            Vector3 desiredPosition = View == CameraView.Cockpit
                ? body.position - flatForward * 0.20f + Vector3.up * 0.52f
                : body.position - flatForward * 0.55f + Vector3.up * 0.35f;
            if (View == CameraView.Cockpit)
            {
                cameraRoot.transform.SetPositionAndRotation(body.position + Vector3.up*.082f + flatForward*.025f,
                    Quaternion.LookRotation(flatForward,Vector3.up)*Quaternion.Euler(6,0,0));
                return;
            }
            if (snap || !cameraPositionInitialized)
            {
                cameraRoot.transform.position = desiredPosition;
                cameraPositionInitialized = true;
            }
            else
            {
                float lerp = deltaTime > 0f ? Mathf.Clamp01(deltaTime * 5f) : 1f;
                cameraRoot.transform.position = Vector3.Lerp(cameraRoot.transform.position, desiredPosition, lerp);
            }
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
            if (impactSensor != null) impactSensor.Impact -= HandleVehicleImpact;
            if (carVisual != null) { if (immediate) carVisual.DisposeImmediate(); else carVisual.Dispose(); }
            if (courseVisuals != null) { if (immediate) courseVisuals.DisposeImmediate(); else courseVisuals.Dispose(); }
            if (courseRuntime != null) courseRuntime.Dispose();
            if (motor != null) VehicleFactory.Destroy(motor, immediate);
            if (Root != null) destroy(Root);
            if (impactClip != null) destroy(impactClip);
        }

        private static Color HexColor(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }
    }
}
