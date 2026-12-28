using System;
using System.Collections.Generic;
using ARParty.Core.AR;
using ARParty.RCCar.Client;
using ARParty.RCCar.Sim;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Scene host for RC Sprint. On an AR-capable phone it asks the player to confirm
    /// a detected floor patch, anchors a bounded course there and drives the existing car
    /// over the real room with the AR camera background visible. In the Editor or on
    /// hardware without AR it falls back to the original virtual sandbox.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RCSprintSandboxHost : MonoBehaviour
    {
        [Header("Assets")]
        [SerializeField] private CourseDefinition courseDefinition;
        [SerializeField] private VehicleConfig vehicleConfig;
        [SerializeField] private GameObject carVisualPrefab;

        [Header("Materials (URP)")]
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Material blockMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material carBodyMaterial;
        [SerializeField] private Material carGlassMaterial;

        [Header("Audio")]
        [SerializeField] private AudioClip motorLoopClip;

        [Header("Placement")]
        [Tooltip("Fallback virtual sandbox offset from the camera (Editor / no AR).")]
        [SerializeField] private Vector3 courseOffsetFromCamera = new Vector3(0f, -1.1f, 1.4f);

        private enum HostMode
        {
            None = 0,
            Placing = 1,
            DrivingAR = 2,
            Virtual = 3
        }

        private SimWorld simWorld;
        private RCSprintSandbox sandbox;
        private RoomPlaneScanner roomScanner;
        private bool destroyed;

        private HostMode mode = HostMode.None;
        private ARAnchor arAnchor;
        private Transform anchorTransform;
        private GameObject fallbackAnchorObject;

        private Transform placementPreviewRoot;
        private Material placementPreviewMaterial;
        private LineRenderer placementFootprintLine;
        private LineRenderer placementRingLine;
        private LineRenderer placementArrowLine;

        private Pose pendingPose;
        private Vector3? rejectedPosition;
        private ARPlane pendingPlane;
        private bool placementValid;
        private string placementHint = "Point the camera at a clear patch of floor";
        private bool trackingLost;
        public bool MenuPaused { get; set; }
        public RoomArena Arena { get; private set; }
        private string trackingMessage = "";

        private Camera arCamera;
        private RCCarInputRouter externalInput;
        private float nextDriveDiagnosticTime;

        public RCSprintSandbox Sandbox => sandbox;
        public bool IsRunning => sandbox != null;

        /// <summary>True while waiting for the player to confirm a floor patch.</summary>
        public bool IsPlacing => mode == HostMode.Placing;

        /// <summary>True when the course is anchored in AR (as opposed to the Editor fallback).</summary>
        public bool IsARMode => mode == HostMode.Placing || mode == HostMode.DrivingAR;

        public bool PlacementValid => placementValid;
        public string PlacementHint => placementHint;
        public bool IsTrackingLost => trackingLost;
        public string TrackingMessage => trackingMessage;
        public string CameraViewLabel => sandbox == null
            ? "AR"
            : CameraLabelFor(sandbox.View, sandbox.IsARMode);

        /// <summary>
        /// Player-facing camera label. In AR mode virtual views are explicitly marked
        /// "VIRTUAL" because they show the sandbox world, not the real room feed.
        /// </summary>
        public static string CameraLabelFor(RCSprintSandbox.CameraView view, bool isArMode)
        {
            switch (view)
            {
                case RCSprintSandbox.CameraView.AR:
                    return "AR";
                case RCSprintSandbox.CameraView.Cockpit:
                    return isArMode ? "VIRTUAL · COCKPIT" : "COCKPIT";
                default:
                    return isArMode ? "VIRTUAL · CHASE" : "CHASE";
            }
        }
        public bool SupportsCameraSwitch => mode == HostMode.Virtual || mode == HostMode.DrivingAR;

        /// <summary>UI hook: latest speed in m/s.</summary>
        public float SpeedMetresPerSecond => sandbox != null ? sandbox.SpeedMetresPerSecond : 0f;

        /// <summary>UI hook: true once this run crossed the finish.</summary>
        public bool Finished => sandbox != null && sandbox.Finished;

        public event System.Action<float> OnSpeedChanged
        {
            add { if (sandbox != null) sandbox.OnSpeedChanged += value; }
            remove { if (sandbox != null) sandbox.OnSpeedChanged -= value; }
        }

        public event System.Action OnFinished
        {
            add { if (sandbox != null) sandbox.OnFinished += value; }
            remove { if (sandbox != null) sandbox.OnFinished -= value; }
        }

        private System.Action<float> impactHandlers;
        private System.Action<float> boundaryImpactHandlers;

        public event System.Action<float> OnImpact
        {
            add
            {
                impactHandlers += value;
                if (sandbox != null) sandbox.OnImpact += value;
            }
            remove
            {
                impactHandlers -= value;
                if (sandbox != null) sandbox.OnImpact -= value;
            }
        }

        public event System.Action<float> OnBoundaryImpact
        {
            add
            {
                boundaryImpactHandlers += value;
                if (sandbox != null) sandbox.OnBoundaryImpact += value;
            }
            remove
            {
                boundaryImpactHandlers -= value;
                if (sandbox != null) sandbox.OnBoundaryImpact -= value;
            }
        }

        private void HookSandboxEvents()
        {
            if (sandbox == null) return;
            if (impactHandlers != null) sandbox.OnImpact += impactHandlers;
            if (boundaryImpactHandlers != null) sandbox.OnBoundaryImpact += boundaryImpactHandlers;
        }

        private void Awake()
        {
            simWorld = gameObject.AddComponent<SimWorld>();
        }

        /// <summary>
        /// Runtime asset wiring without scene edits: loads the course, config, car prefab,
        /// materials and motor loop clip from the RCSprint Resources folder.
        /// </summary>
        public bool ConfigureFromResources()
        {
            courseDefinition = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            vehicleConfig = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            carVisualPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");

            groundMaterial = Resources.Load<Material>("RCSprint/RCSprint_Ground");
            lineMaterial = Resources.Load<Material>("RCSprint/RCSprint_Line");
            blockMaterial = Resources.Load<Material>("RCSprint/RCSprint_Block");
            wallMaterial = Resources.Load<Material>("RCSprint/RCSprint_Wall");
            carBodyMaterial = Resources.Load<Material>("RCSprint/RCSprint_CarBody");
            carGlassMaterial = Resources.Load<Material>("RCSprint/RCSprint_CarGlass");

            motorLoopClip = Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop");

            bool ok = courseDefinition != null && vehicleConfig != null && carVisualPrefab != null &&
                      groundMaterial != null && lineMaterial != null && blockMaterial != null &&
                      wallMaterial != null && carBodyMaterial != null && carGlassMaterial != null;
            if (!ok)
            {
                Debug.LogError("RCSprintSandboxHost: missing sandbox assets in Resources/RCSprint. " +
                               "course=" + (courseDefinition != null) + " config=" + (vehicleConfig != null) +
                               " car=" + (carVisualPrefab != null), this);
            }

            return ok;
        }

        /// <summary>UI controller supplies the live touch router so pedals/steering reach the sim.</summary>
        public void SetInputRouter(RCCarInputRouter router)
        {
            if (router == null) return;
            externalInput = router;
            if (sandbox != null) sandbox.SetInputRouter(router);
        }

        private void Start()
        {
            if (courseDefinition == null || vehicleConfig == null || carVisualPrefab == null)
            {
                Debug.LogError("RCSprintSandboxHost is missing serialized references; sandbox cannot start.", this);
                enabled = false;
                return;
            }

            roomScanner = FindAnyObjectByType<RoomPlaneScanner>();
            if (roomScanner != null && roomScanner.IsARAvailable)
            {
                BeginPlacement();
            }
            else
            {
                StartVirtualSandbox();
            }
        }

        // ---------------- AR placement flow ----------------

        private void BeginPlacement()
        {
            mode = HostMode.Placing;
            placementValid = false;
            placementHint = "Point the camera at a clear patch of floor";
            trackingLost = false;
            trackingMessage = "";

            arCamera = Camera.main;
            roomScanner?.BeginPlacementTracking();
            EnsurePlacementPreview();
            if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
            Debug.Log("RCSprintSandboxHost: entering floor placement mode");
        }

        private void EnsurePlacementPreview()
        {
            if (placementPreviewRoot != null) return;

            var rootGo = new GameObject("RCSprint_PlacementPreview");
            placementPreviewRoot = rootGo.transform;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                placementPreviewMaterial = new Material(shader);
                placementPreviewMaterial.SetColor("_Color", Color.white);
                if (placementPreviewMaterial.HasProperty("_BaseColor"))
                {
                    placementPreviewMaterial.SetColor("_BaseColor", Color.white);
                }
            }

            // Footprint covers the car plus a small wheel clearance, outline only - no solid disc.
            placementFootprintLine = CreatePreviewLine(rootGo.transform, "Footprint",
                BuildRoundedRectangle(0.17f, 0.28f, 0.055f, 40), 0.013f, true);
            placementRingLine = CreatePreviewLine(rootGo.transform, "Ring",
                BuildCircle(0.43f, 56), 0.007f, true);
            placementArrowLine = CreatePreviewLine(rootGo.transform, "Arrow",
                new[]
                {
                    new Vector3(-0.055f, 0f, 0.07f),
                    new Vector3(0f, 0f, 0.15f),
                    new Vector3(0.055f, 0f, 0.07f)
                }, 0.010f, false);

            rootGo.SetActive(false);
        }

        private LineRenderer CreatePreviewLine(Transform parent, string name, Vector3[] points,
            float width, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = width;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (placementPreviewMaterial != null) line.sharedMaterial = placementPreviewMaterial;
            line.startColor = new Color(0.22f, 0.74f, 0.97f, 0.75f);
            line.endColor = new Color(0.22f, 0.74f, 0.97f, 0.75f);
            return line;
        }

        private static Vector3[] BuildCircle(float radius, int segments)
        {
            var points = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                points[i] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            return points;
        }

        private static Vector3[] BuildRoundedRectangle(float halfWidth, float halfLength,
            float cornerRadius, int totalSegments)
        {
            var points = new List<Vector3>(totalSegments);
            float r = Mathf.Min(cornerRadius, Mathf.Min(halfWidth, halfLength));
            int perCorner = Mathf.Max(4, totalSegments / 4);
            Vector2[] centers =
            {
                new Vector2(halfWidth - r, halfLength - r),
                new Vector2(-halfWidth + r, halfLength - r),
                new Vector2(-halfWidth + r, -halfLength + r),
                new Vector2(halfWidth - r, -halfLength + r)
            };
            float[] startAngles = { 0f, 90f, 180f, 270f };
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i < perCorner; i++)
                {
                    float angle = (startAngles[c] + (i / (float)perCorner) * 90f) * Mathf.Deg2Rad;
                    points.Add(new Vector3(
                        centers[c].x + Mathf.Cos(angle) * r,
                        0f,
                        centers[c].y + Mathf.Sin(angle) * r));
                }
            }
            return points.ToArray();
        }

        private void AnimatePlacementPreview()
        {
            if (placementPreviewRoot == null || !placementPreviewRoot.gameObject.activeSelf) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);

            Color footprint = new Color(0.22f, 0.74f, 0.97f, 0.55f + 0.32f * pulse);
            if (placementFootprintLine != null)
            {
                placementFootprintLine.startColor = footprint;
                placementFootprintLine.endColor = footprint;
            }
            Color ring = new Color(0.13f, 0.77f, 0.35f, 0.22f + 0.26f * pulse);
            if (placementRingLine != null)
            {
                placementRingLine.startColor = ring;
                placementRingLine.endColor = ring;
            }
            Color arrow = new Color(1f, 0.55f, 0.2f, 0.65f + 0.3f * pulse);
            if (placementArrowLine != null)
            {
                placementArrowLine.startColor = arrow;
                placementArrowLine.endColor = arrow;
            }
            float scale = 1f + 0.02f * pulse;
            placementPreviewRoot.localScale = new Vector3(scale, 1f, scale);
        }

        private void UpdatePlacementPreview()
        {
            if (roomScanner == null)
            {
                placementValid = false;
                placementHint = "AR scanner unavailable";
                if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
                return;
            }

            if (arCamera == null) arCamera = Camera.main;

            if (!roomScanner.IsTracking)
            {
                placementValid = false;
                placementHint = roomScanner.TrackingStatusMessage;
                if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
                return;
            }

            if (arCamera == null)
            {
                placementValid = false;
                placementHint = "Camera unavailable";
                return;
            }

            Ray centerRay = arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (roomScanner.TryGetFloorPlacement(centerRay, out Pose pose, out ARPlane plane, out string reason))
            {
                if (rejectedPosition.HasValue && Vector3.Distance(rejectedPosition.Value, pose.position) < .08f)
                {
                    placementValid = false;
                    placementHint = "Aim farther inside a clear floor patch";
                    return;
                }
                rejectedPosition = null;
                pendingPose = pose;
                pendingPlane = plane;
                placementValid = true;
                placementHint = "Floor ready - tap PLACE CAR";
                if (placementPreviewRoot != null)
                {
                    placementPreviewRoot.gameObject.SetActive(true);
                    placementPreviewRoot.SetPositionAndRotation(
                        pose.position + Vector3.up * 0.008f, pose.rotation);
                    AnimatePlacementPreview();
                }
            }
            else
            {
                placementValid = false;
                placementHint = reason;
                if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>UI hook: confirm the currently previewed floor patch and anchor the course.</summary>
        public bool ConfirmPlacement()
        {
            if (mode != HostMode.Placing)
            {
                return false;
            }

            if (!placementValid || roomScanner == null)
            {
                placementHint = "No valid floor under the reticle - aim at the detected floor and hold steady";
                Debug.Log("RCSprintSandboxHost: placement rejected - " + placementHint);
                return false;
            }

            Pose pose = pendingPose;
            ARPlane plane = pendingPlane;
            if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);

            try
            {
                anchorTransform = roomScanner.CreateAnchorAt(pose, plane, out ARAnchor anchor);
                arAnchor = anchor;
                fallbackAnchorObject = anchor == null ? anchorTransform.gameObject : null;
                if (anchor == null)
                {
                    Debug.LogWarning("RCSprintSandboxHost: AR anchor unavailable; using a fixed fallback anchor at " + pose.position);
                }
                else
                {
                    Debug.Log("RCSprintSandboxHost: AR anchor created at " + pose.position);
                }

                Arena = RoomArena.Capture(roomScanner, plane, anchorTransform);
                if (!Arena.Fits(Vector2.zero))
                {
                    ReleaseAnchor();
                    placementValid = false;
                    rejectedPosition = pose.position;
                    placementHint = "Aim farther inside a clear floor patch";
                    return false;
                }
                StartARSandbox(anchorTransform);
                placementHint = "Course placed";
                Debug.Log("RCSprintSandboxHost: placement complete - driving mode active");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("RCSprintSandboxHost: placement failed: " + ex);
                DisposeSandbox();
                placementHint = "Could not place the course - try again";
                ReleaseAnchor();
                return false;
            }
        }

        private void StartARSandbox(Transform anchorParent)
        {
            var inputRouter = externalInput ?? new RCCarInputRouter(new InputSystemKeyboardDriveSource());

            // Free-drive AR: visible through the real tracked AR camera with correct ARCore
            // pose/projection. The virtual chase camera is not created in AR mode.
            sandbox = new RCSprintSandbox(
                courseDefinition, vehicleConfig, carVisualPrefab,
                groundMaterial, lineMaterial, blockMaterial, wallMaterial,
                carBodyMaterial, carGlassMaterial, inputRouter,
                Vector3.zero, Quaternion.identity, motorLoopClip,
                anchorParent, arMode: true);

            Arena.Build(sandbox.Root.transform);
            // Keep Bubble Rain's raw meshes out of the RC solver.
            foreach (var tracked in roomScanner.CurrentPlanes())
                if (tracked.TryGetComponent<MeshCollider>(out var mesh) && mesh.enabled)
                    Physics.IgnoreCollision(sandbox.Motor.Collider,mesh);
            Physics.SyncTransforms();
            Debug.Log($"RC arena: {Arena.Floor.Count} floor edges, {Arena.Lines.Count-Arena.Floor.Count} obstacle segments.");
            // Guarantee zero scan grids/plane meshes survive into driving.
            roomScanner?.LockScan();

            HookSandboxEvents();
            sandbox.BindTo(simWorld);
            mode = HostMode.DrivingAR;
            trackingLost = false;
            trackingMessage = "";
            if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
        }

        private void UpdateARTracking()
        {
            bool tracking = roomScanner != null && roomScanner.IsTracking;
            if (arAnchor != null)
            {
                tracking &= arAnchor.trackingState == TrackingState.Tracking;
            }
            else if (anchorTransform == null)
            {
                tracking = false;
            }

            if (!tracking)
            {
                if (!trackingLost)
                {
                    trackingLost = true;
                    trackingMessage = roomScanner != null
                        ? roomScanner.TrackingStatusMessage
                        : "Tracking lost — hold the phone steady";
                }
            }
            else if (trackingLost)
            {
                trackingLost = false;
                trackingMessage = "";
            }

            if (sandbox != null) sandbox.Paused = trackingLost;
        }

        /// <summary>UI hook: drop the current course anchor and return to the placement reticle.</summary>
        public void Recalibrate()
        {
            if (!IsARMode) return;

            DisposeSandbox();
            ReleaseAnchor();
            BeginPlacement();
        }

        // ---------------- Virtual fallback sandbox ----------------

        private void StartVirtualSandbox()
        {
            mode = HostMode.Virtual;
            roomScanner?.LockScan();
            if (placementPreviewRoot != null) placementPreviewRoot.gameObject.SetActive(false);
            Debug.Log("RCSprintSandboxHost: AR placement unavailable - starting the virtual sandbox");
            trackingLost = false;
            trackingMessage = "";

            var inputRouter = externalInput ?? new RCCarInputRouter(new InputSystemKeyboardDriveSource());

            Camera main = Camera.main;
            Vector3 origin = main != null
                ? main.transform.position + main.transform.rotation * courseOffsetFromCamera
                : new Vector3(0f, 0f, 1.4f);
            origin.y = main != null ? main.transform.position.y + courseOffsetFromCamera.y : 0f;

            sandbox = new RCSprintSandbox(
                courseDefinition, vehicleConfig, carVisualPrefab,
                groundMaterial, lineMaterial, blockMaterial, wallMaterial,
                carBodyMaterial, carGlassMaterial, inputRouter,
                origin, Quaternion.identity, motorLoopClip);

            HookSandboxEvents();
            sandbox.BindTo(simWorld);
        }

        private void Update()
        {
            if (mode == HostMode.Placing)
            {
                UpdatePlacementPreview();
            }
            else
            {
                if (placementPreviewRoot != null && placementPreviewRoot.gameObject.activeSelf)
                {
                    placementPreviewRoot.gameObject.SetActive(false);
                }
                if (mode == HostMode.DrivingAR)
                {
                    UpdateARTracking();
                }
            }

            if (sandbox == null) return;
            sandbox.Paused = trackingLost || MenuPaused;
            sandbox.UpdatePresentation(Time.deltaTime);
            if (guest!=null) guestVisual.Update(guest,guest.SteeringRadians*Mathf.Rad2Deg/35f,Time.deltaTime);
            MaybeLogDriveDiagnostics();
        }

        /// <summary>
        /// Rate-limited live drive diagnostics (at most once a second while the player is
        /// commanding the car). Logs the complete input -> physics -> visual chain so a
        /// stationary or floating car can be traced on a real device via logcat.
        /// </summary>
        private void MaybeLogDriveDiagnostics()
        {
            if (Time.unscaledTime < nextDriveDiagnosticTime) return;
            RCSprintSandbox active = sandbox;
            if (active == null) return;

            DriveCommand command = active.LastCommand;
            bool activeInput = command.Throttle > 0.01f || command.Brake > 0.01f ||
                               Mathf.Abs(command.Steer) > 0.01f || active.SpeedMetresPerSecond > 0.02f;
            if (!activeInput) return;

            nextDriveDiagnosticTime = Time.unscaledTime + 1f;
            Rigidbody body = active.Motor != null ? active.Motor.Body : null;
            if (body == null) return;

            VehicleState state = active.Motor.GetState();
            bool hasGroundHit = active.Motor.TryProbeGround(out RaycastHit groundHit);
            string groundInfo = hasGroundHit
                ? groundHit.collider.name + "@" + groundHit.point.ToString("F2") + " n.y=" + groundHit.normal.y.ToString("F2")
                : "none";
            Debug.Log("[RCSprintDiag] throttle=" + command.Throttle.ToString("F2") +
                      " steer=" + command.Steer.ToString("F2") +
                      " paused=" + active.Paused +
                      " arMode=" + IsARMode +
                      " scannerTracking=" + (roomScanner != null && roomScanner.IsTracking) +
                      " anchorTracking=" + (arAnchor != null ? arAnchor.trackingState.ToString() : "none") +
                      " trackingLost=" + trackingLost +
                      " grounded=" + state.Grounded +
                      " groundProbes=" + active.Motor.LastGroundProbeHits +
                      " ticks=" + (simWorld != null ? simWorld.Tick : 0) +
                      " kinematic=" + body.isKinematic +
                      " simMode=" + Physics.simulationMode +
                      " speed=" + active.SpeedMetresPerSecond.ToString("F2") +
                      " velocity=" + body.linearVelocity.ToString("F2") +
                      " position=" + body.position.ToString("F3") +
                      " camera=" + active.View +
                      " lastImpact=" + active.LastImpactSummary +
                      " groundHit=" + groundInfo);
        }

        private void OnDestroy()
        {
            if (destroyed) return;
            destroyed = true;
            DisposeSandbox();
            ReleaseAnchor();
            roomScanner?.LockScan();
            if (placementPreviewRoot != null) Destroy(placementPreviewRoot.gameObject);
            if (placementPreviewMaterial != null) Destroy(placementPreviewMaterial);
        }

        // The lobby owns the optional listener across restarts.
        public LocalDriveLink GuestLink { get; set; }
        private VehicleMotor guest;
        private RCCarVisual guestVisual;
        private float nextSnapshot;
        private string mapJson;

        private void FixedUpdate()
        {
            if (GuestLink == null || sandbox == null) return;
            if (!GuestLink.Read(out int turn,out int drive))
            {
                RemoveDriver();
                return;
            }
            var frame=sandbox.Root.transform;
            if (guest == null)
            {
                for (int i=0;i<16;i++)
                {
                    float angle = Mathf.PI*i/8;
                    var p=new Vector2(.35f*Mathf.Cos(angle),.35f*Mathf.Sin(angle));
                    if (Arena != null && !Arena.Fits(p)) continue;
                    var start=frame.TransformPoint(new Vector3(p.x,0,p.y));
                    if (Vector3.Distance(start,sandbox.Motor.Body.position)<.32f ||
                        Physics.CheckBox(start+Vector3.up*.04f,new Vector3(.07f,.026f,.135f),frame.rotation,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    guest=VehicleFactory.Create(vehicleConfig,start,frame.rotation,null,frame,name:"GuestCar");
                    guest.Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    guestVisual=new RCCarVisual(carVisualPrefab,vehicleConfig,guest,carBodyMaterial,carGlassMaterial,frame);
                    if (roomScanner != null)
                        foreach(var plane in roomScanner.CurrentPlanes())
                            if(plane.TryGetComponent<MeshCollider>(out var mesh) && mesh.enabled)
                                Physics.IgnoreCollision(guest.Collider,mesh);
                    var flag=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    flag.GetComponent<Collider>().enabled=false;
                    flag.transform.SetParent(guest.Body.transform,false);
                    flag.transform.localPosition=Vector3.up*.122f;
                    flag.transform.localScale=Vector3.one*.028f;
                    flag.GetComponent<Renderer>().sharedMaterial=lineMaterial;
                    break;
                }
                if(guest == null) return;
            }
            if (sandbox.Paused || MenuPaused || trackingLost)
            {
                guest.Body.linearVelocity=Vector3.zero;
                guest.Body.angularVelocity=Vector3.zero;
            }
            else guest.Apply(new DriveCommand(simWorld.Tick,turn,drive,0),Time.fixedDeltaTime);
            if(Time.unscaledTime < nextSnapshot) return;
            nextSnapshot=Time.unscaledTime+.05f;
            if(mapJson==null)
            {
                var walls=new List<string>();
                foreach(var box in frame.GetComponentsInChildren<BoxCollider>())
                {
                    if(box.attachedRigidbody!=null || box.name=="Ground") continue;
                    var v=box.size.x>box.size.z ? Vector3.right*box.size.x*.5f : Vector3.forward*box.size.z*.5f;
                    var a=frame.InverseTransformPoint(box.transform.TransformPoint(-v));
                    var b=frame.InverseTransformPoint(box.transform.TransformPoint(v));
                    int edge=box.GetComponent<VirtualBoundaryMarker>()!=null ? 1:0;
                    walls.Add(FormattableString.Invariant($"[{a.x:F3},{a.z:F3},{b.x:F3},{b.z:F3},{edge}]"));
                }
                mapJson=string.Join(",",walls);
            }
            string PoseOf(Rigidbody car)
            {
                var p=frame.InverseTransformPoint(car.position);
                var yaw=(Quaternion.Inverse(frame.rotation)*car.rotation).eulerAngles.y;
                return FormattableString.Invariant($"[{p.x:F3},{p.z:F3},{yaw:F1}]");
            }
            GuestLink.Snapshot="{\"paused\":"+(sandbox.Paused?"true":"false")+",\"cars\":["+PoseOf(sandbox.Motor.Body)+","+PoseOf(guest.Body)+"],\"lines\":["+mapJson+"]}";
        }

        private void RemoveDriver()
        {
            if(guest==null) return;
            guestVisual.Dispose();
            VehicleFactory.Destroy(guest);
            guest=null;
            guestVisual=null;
            if(GuestLink!=null) GuestLink.Snapshot="{}";
        }

        private void DisposeSandbox()
        {
            RemoveDriver();
            mapJson=null;
            Arena=null;
            if (sandbox != null)
            {
                if (simWorld != null) simWorld.Unbind(sandbox);
                sandbox.Dispose();
                sandbox = null;
            }
        }

        private void ReleaseAnchor()
        {
            if (arAnchor != null || fallbackAnchorObject != null)
            {
                if (roomScanner != null)
                {
                    roomScanner.ReleaseAnchor(arAnchor, fallbackAnchorObject != null ? fallbackAnchorObject.transform : null);
                }
                else if (fallbackAnchorObject != null)
                {
                    Destroy(fallbackAnchorObject);
                }
            }
            arAnchor = null;
            anchorTransform = null;
            fallbackAnchorObject = null;
        }

        /// <summary>UI hook: reset the car to the start line.</summary>
        public void ResetCar()
        {
            sandbox?.ResetCar();
        }

        /// <summary>UI hook: cycle AR / virtual chase / virtual roof camera views.</summary>
        public void CycleCamera()
        {
            sandbox?.CycleCamera();
        }
    }
}
