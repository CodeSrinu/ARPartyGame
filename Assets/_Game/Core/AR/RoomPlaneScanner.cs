using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;

namespace ARParty.Core.AR
{
    /// <summary>Semantic bucket used for scan feedback and placement validation.</summary>
    public enum DetectedSurfaceKind
    {
        Unknown = 0,
        Floor = 1,
        Elevated = 2,
        Wall = 3
    }

    /// <summary>
    /// Pre-game room scanner using ARPlaneManager (Horizontal + Vertical) + ARPointCloudManager.
    /// Shows an amber pulsing hex grid while a surface is still being mapped, then settles into
    /// cyan (floor), green (elevated/table) or purple (wall). Also exposes device/tracking
    /// diagnostics for the scan UI and provides floor placement/anchor helpers for RC Sprint.
    /// </summary>
    public sealed class RoomPlaneScanner : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private ARPointCloudManager pointCloudManager;
        [SerializeField] private AROcclusionManager occlusionManager;
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private bool showDebugOverlayWhileScanning = true;
        [SerializeField] private float secondsToMarkSurfaceScanned = 1.6f;
        [SerializeField] private float minFloorAreaForPlacement = 0.45f;

        private sealed class TrackedPlaneState
        {
            public ARPlane Plane;
            public MeshCollider Collider;
            public Material InstanceMaterial;
            public float Age;
            public float Progress;
            public DetectedSurfaceKind Kind;
            public float Area;
        }

        private static readonly int ScanProgressId = Shader.PropertyToID("_ScanProgress");
        private static readonly int IsElevatedId = Shader.PropertyToID("_IsElevated");
        private static readonly int ScanOriginId = Shader.PropertyToID("_ScanOrigin");

        private readonly Dictionary<TrackableId, TrackedPlaneState> trackedPlanes = new Dictionary<TrackableId, TrackedPlaneState>(16);
        private bool isScanning;
        private bool isLocked;
        private bool isPlacementTracking;
        private Camera mainCamera;

        private bool hasLightEstimate;
        private float smoothedBrightness = -1f;
        private ARSessionState sessionState = ARSessionState.None;

        private int floorCount;
        private int wallCount;
        private int elevatedCount;
        private float floorArea;
        private bool planeSubsystemAvailable;
        private bool depthSupported;

        public bool IsScanning => isScanning;
        public bool IsLocked => isLocked;
        public int PlaneCount => trackedPlanes.Count;
        public int FloorCount => floorCount;
        public int WallCount => wallCount;
        public int ElevatedCount => elevatedCount;
        public float FloorAreaSquareMetres => floorArea;

        public ARSessionState SessionState => sessionState != ARSessionState.None ? sessionState : ARSession.state;
        public NotTrackingReason NotTrackingReason => ARSession.notTrackingReason;
        public bool IsTracking => SessionState == ARSessionState.SessionTracking;
        public bool HasLightEstimate => hasLightEstimate;
        public float Brightness => smoothedBrightness;
        public bool IsLowLight => hasLightEstimate && smoothedBrightness >= 0f && smoothedBrightness < 0.18f;
        public bool DepthSupported => depthSupported;
        public bool PlaneClassificationSupported =>
            planeManager != null && planeManager.descriptor != null && planeManager.descriptor.supportsClassification;

        /// <summary>True when an AR session is actually running (never true in the Editor).</summary>
        public bool IsARAvailable => !Application.isEditor &&
                                     (SessionState == ARSessionState.SessionTracking ||
                                      SessionState == ARSessionState.SessionInitializing ||
                                      SessionState == ARSessionState.Ready) &&
                                     planeSubsystemAvailable;

        public bool HasUsableScan => floorCount > 0 && floorArea >= minFloorAreaForPlacement;

        public string TrackingStatusMessage
        {
            get
            {
                if (Application.isEditor) return "Editor preview — AR runs on device";
                switch (SessionState)
                {
                    case ARSessionState.Unsupported:
                        return "AR is not supported on this device";
                    case ARSessionState.SessionInitializing:
                        return "Starting camera — move the phone slowly";
                    case ARSessionState.SessionTracking:
                        if (IsLowLight) return "Low light — add light or face a brighter area";
                        return "Tracking stable";
                    case ARSessionState.Ready:
                        return "AR ready";
                    default:
                        break;
                }

                switch (NotTrackingReason)
                {
                    case NotTrackingReason.InsufficientLight:
                        return "Tracking lost — too dark, find more light";
                    case NotTrackingReason.InsufficientFeatures:
                        return "Tracking lost — point at a textured surface";
                    case NotTrackingReason.ExcessiveMotion:
                        return "Tracking lost — move the phone slowly";
                    case NotTrackingReason.CameraUnavailable:
                        return "Camera unavailable — close other camera apps";
                    case NotTrackingReason.Relocalizing:
                        return "Recovering tracking — hold steady";
                    case NotTrackingReason.Initializing:
                        return "Starting camera — move the phone slowly";
                    default:
                        return "Tracking not ready — move the phone slowly";
                }
            }
        }

        public string CapabilitySummary
        {
            get
            {
                if (Application.isEditor) return "Editor preview";
                if (SessionState == ARSessionState.Unsupported) return "AR unsupported device";
                string depth = depthSupported ? "Depth occlusion on" : "Depth occlusion unavailable";
                string classification = PlaneClassificationSupported ? "surface labels on" : "surface labels unavailable";
                return depth + " · " + classification;
            }
        }

        private void Awake()
        {
            if (planeManager == null) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (pointCloudManager == null) pointCloudManager = FindAnyObjectByType<ARPointCloudManager>();
            if (occlusionManager == null) occlusionManager = FindAnyObjectByType<AROcclusionManager>();
            if (cameraManager == null) cameraManager = FindAnyObjectByType<ARCameraManager>();
            mainCamera = Camera.main;
            DisableDepthProviders();

            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
                planeManager.enabled = false;
            }
            if (pointCloudManager != null)
            {
                pointCloudManager.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (planeManager != null)
            {
                planeManager.trackablesChanged.AddListener(OnPlanesChanged);
            }
            ARSession.stateChanged += OnSessionStateChanged;
            if (cameraManager != null)
            {
                cameraManager.frameReceived += OnCameraFrameReceived;
            }
            sessionState = ARSession.state;
        }

        private void OnDisable()
        {
            if (planeManager != null)
            {
                planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }
            ARSession.stateChanged -= OnSessionStateChanged;
            if (cameraManager != null)
            {
                cameraManager.frameReceived -= OnCameraFrameReceived;
            }
        }

        private void OnSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            sessionState = args.state;
        }

        private void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            float? brightness = args.lightEstimation.averageBrightness;
            if (!brightness.HasValue)
            {
                float? lumens = args.lightEstimation.averageIntensityInLumens;
                if (lumens.HasValue) brightness = Mathf.Clamp01(lumens.Value / 2000f);
            }
            if (!brightness.HasValue) return;

            hasLightEstimate = true;
            smoothedBrightness = smoothedBrightness < 0f
                ? brightness.Value
                : Mathf.Lerp(smoothedBrightness, brightness.Value, 0.1f);
        }

        private void Update()
        {
            bool trackingUpdates = isScanning || isPlacementTracking;
            if (!trackingUpdates && trackedPlanes.Count == 0)
            {
                return;
            }

            if (mainCamera == null) mainCamera = Camera.main;
            Vector3 camPos = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
            float lowestY = GetLowestFloorYInternal(0f);
            float dt = Time.deltaTime;

            floorCount = 0;
            wallCount = 0;
            elevatedCount = 0;
            floorArea = 0f;

            foreach (var kvp in trackedPlanes)
            {
                TrackedPlaneState st = kvp.Value;
                if (st == null || st.Plane == null)
                {
                    continue;
                }

                ARPlane plane = st.Plane;
                bool tracked = plane.trackingState == TrackingState.Tracking && plane.subsumedBy == null;
                st.Kind = ClassifyPlane(plane, lowestY);
                st.Area = CalculateArea(plane);

                if (tracked)
                {
                    switch (st.Kind)
                    {
                        case DetectedSurfaceKind.Floor:
                            floorCount++;
                            floorArea += st.Area;
                            break;
                        case DetectedSurfaceKind.Elevated:
                            elevatedCount++;
                            break;
                        case DetectedSurfaceKind.Wall:
                            wallCount++;
                            break;
                    }
                }

                if (trackingUpdates)
                {
                    st.Age += dt;
                    st.Progress = Mathf.Clamp01(st.Age / Mathf.Max(0.4f, secondsToMarkSurfaceScanned));
                }

                if (st.InstanceMaterial != null)
                {
                    bool isElevated = st.Kind == DetectedSurfaceKind.Elevated || st.Kind == DetectedSurfaceKind.Wall;
                    st.InstanceMaterial.SetFloat(ScanProgressId, st.Progress);
                    st.InstanceMaterial.SetFloat(IsElevatedId, isElevated ? 1f : 0f);
                    st.InstanceMaterial.SetVector(ScanOriginId, new Vector4(camPos.x, camPos.y, camPos.z, 1f));
                }

                // While placing the car we still need plane meshes/colliders updated, but no
                // scan grid may be drawn over the live AR room.
                if (isPlacementTracking && !isScanning)
                {
                    ApplyPlaneVisibility(plane, false, keepVisualizer: true);
                }
            }
        }

        /// <summary>
        /// ARPlaneMeshVisualizer.Update re-enables MeshRenderer/LineRenderer while its component
        /// stays enabled for mesh/collider updates. Force renderers and point-cloud visuals off
        /// after all Update calls so placement and driving never draw scan grids over the room.
        /// </summary>
        private void LateUpdate()
        {
            if (!isPlacementTracking && !isLocked) return;

            if (planeManager != null)
            {
                foreach (ARPlane plane in planeManager.trackables)
                {
                    if (plane == null) continue;
                    var mr = plane.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled) mr.enabled = false;
                    var lr = plane.GetComponent<LineRenderer>();
                    if (lr != null && lr.enabled) lr.enabled = false;
                }
            }

            if (pointCloudManager != null)
            {
                foreach (ARPointCloud pc in pointCloudManager.trackables)
                {
                    if (pc == null) continue;
                    var vis = pc.GetComponent<ARPointCloudParticleVisualizer>();
                    if (vis != null && vis.enabled) vis.enabled = false;
                    var psr = pc.GetComponent<ParticleSystemRenderer>();
                    if (psr != null && psr.enabled) psr.enabled = false;
                }
            }
        }

        private void RefreshCapabilities()
        {
            planeSubsystemAvailable = planeManager != null && planeManager.subsystem != null;
            // Flat-floor scanning uses ARCore planes only. Environment depth is intentionally
            // not requested: on at least one Android device the ARCore depth thread crashes
            // natively (SIGSEGV in libarcore_c.so), and nothing in the game reads depth.
            depthSupported = false;
        }

        /// <summary>
        /// Keep ARCore's native depth provider off. The scanner never samples depth images;
        /// plane detection + polygon raycasting are sufficient for floor placement.
        /// </summary>
        public void DisableDepthProviders()
        {
            if (occlusionManager == null) occlusionManager = FindAnyObjectByType<AROcclusionManager>();
            if (occlusionManager == null) return;
            occlusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;
            occlusionManager.requestedHumanDepthMode = HumanSegmentationDepthMode.Disabled;
            occlusionManager.requestedHumanStencilMode = HumanSegmentationStencilMode.Disabled;
            occlusionManager.enabled = false;
        }

        public void BeginScan()
        {
            isScanning = true;
            isLocked = false;
            isPlacementTracking = false;

            if (planeManager == null) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (pointCloudManager == null) pointCloudManager = FindAnyObjectByType<ARPointCloudManager>();
            if (occlusionManager == null) occlusionManager = FindAnyObjectByType<AROcclusionManager>();
            if (cameraManager == null) cameraManager = FindAnyObjectByType<ARCameraManager>();
            DisableDepthProviders();

            if (planeManager != null)
            {
                planeManager.enabled = true;
                planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
                SetPlaneVisualsVisible(showDebugOverlayWhileScanning);
            }

            if (pointCloudManager != null)
            {
                pointCloudManager.enabled = true;
                SetPointCloudVisualsVisible(showDebugOverlayWhileScanning);
            }

            RefreshCapabilities();

            // A rescan restarts the "mapping" animation on existing planes so the user sees
            // the detector sweep over the room again instead of instantly-green old surfaces.
            foreach (var kvp in trackedPlanes)
            {
                if (kvp.Value == null) continue;
                kvp.Value.Age = 0f;
                kvp.Value.Progress = 0f;
            }
        }

        /// <summary>
        /// Keeps AR plane tracking alive while hiding the scan grid. Used during RC Sprint
        /// placement so colliders/anchor attachment stay current over the real floor.
        /// </summary>
        public IEnumerable<ARPlane> CurrentPlanes()
        {
            foreach (var state in trackedPlanes.Values)
                if (state.Plane != null && state.Plane.subsumedBy == null &&
                    state.Plane.trackingState == TrackingState.Tracking)
                    yield return state.Plane;
        }

        public void BeginPlacementTracking()
        {
            isScanning = false;
            isLocked = false;
            isPlacementTracking = true;

            if (planeManager == null) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (planeManager != null)
            {
                planeManager.enabled = true;
                planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
                foreach (var existing in planeManager.trackables)
                    if (existing != null && !trackedPlanes.ContainsKey(existing.trackableId))
                        RegisterOrRefreshPlane(existing);
                SetPlaneVisualsVisible(false, keepVisualizer: true);
            }
            if (pointCloudManager != null)
            {
                SetPointCloudVisualsVisible(false);
                pointCloudManager.enabled = false;
            }
            RefreshCapabilities();
        }

        public void LockScan()
        {
            isScanning = false;
            isLocked = true;
            isPlacementTracking = false;

            // Fully disable visualizers AND renderers so ARPlaneMeshVisualizer cannot re-enable grids in-game.
            if (planeManager != null)
            {
                SetPlaneVisualsVisible(false);
                planeManager.enabled = false;
            }

            if (pointCloudManager != null)
            {
                SetPointCloudVisualsVisible(false);
                pointCloudManager.enabled = false;
            }
        }

        public void ClearPlanes()
        {
            isScanning = false;
            isLocked = false;
            isPlacementTracking = false;

            foreach (var kvp in trackedPlanes)
            {
                if (kvp.Value != null && kvp.Value.InstanceMaterial != null)
                {
                    Destroy(kvp.Value.InstanceMaterial);
                }
            }
            trackedPlanes.Clear();
            floorCount = wallCount = elevatedCount = 0;
            floorArea = 0f;

            if (planeManager != null)
            {
                SetPlaneVisualsVisible(false);
                planeManager.enabled = false;
            }
            if (pointCloudManager != null)
            {
                SetPointCloudVisualsVisible(false);
                pointCloudManager.enabled = false;
            }
        }

        public bool TryGetLowestFloorY(float fallbackY, out float floorY)
        {
            bool found = false;
            float lowest = float.MaxValue;

            if (planeManager != null)
            {
                foreach (ARPlane plane in planeManager.trackables)
                {
                    if (plane != null && plane.alignment == PlaneAlignment.HorizontalUp &&
                        plane.trackingState == TrackingState.Tracking && plane.subsumedBy == null)
                    {
                        float y = plane.center.y;
                        if (y < lowest)
                        {
                            lowest = y;
                            found = true;
                        }
                    }
                }
            }

            floorY = found ? lowest : fallbackY;
            return found;
        }

        private float GetLowestFloorYInternal(float fallback)
        {
            TryGetLowestFloorY(fallback, out float y);
            return y;
        }

        /// <summary>
        /// Analytic floor placement: intersect the ray with each tracked horizontal-up plane
        /// and require the hit to land inside that plane's polygon with enough area for the car.
        /// </summary>
        public bool TryGetFloorPlacement(Ray ray, out Pose placementPose, out ARPlane hitPlane,
            out string failReason, float minimumArea = -1f)
        {
            if (minimumArea < 0f) minimumArea = minFloorAreaForPlacement;
            placementPose = default;
            hitPlane = null;
            failReason = "Point the camera at a clear patch of floor";

            if (!IsARAvailable)
            {
                failReason = "AR camera is not ready yet";
                return false;
            }

            if (!IsTracking)
            {
                failReason = TrackingStatusMessage;
                return false;
            }

            float bestDistance = float.MaxValue;
            ARPlane bestPlane = null;
            Vector3 bestPoint = Vector3.zero;

            foreach (var kvp in trackedPlanes)
            {
                ARPlane plane = kvp.Value != null ? kvp.Value.Plane : null;
                if (plane == null) continue;
                if (plane.alignment != PlaneAlignment.HorizontalUp) continue;
                bool tracked = plane.trackingState == TrackingState.Tracking && plane.subsumedBy == null;
                if (!FloorPlacementMath.IsCandidateUsable(tracked, plane.transform.up, kvp.Value.Area,
                        minimumArea, kvp.Value.Kind == DetectedSurfaceKind.Elevated))
                {
                    continue;
                }

                Vector3 originLocal = plane.transform.InverseTransformPoint(ray.origin);
                Vector3 dirLocal = plane.transform.InverseTransformDirection(ray.direction);
                if (Mathf.Abs(dirLocal.y) < 1e-4f) continue;

                float t = -originLocal.y / dirLocal.y;
                if (t <= 0f || t > 20f || t >= bestDistance) continue;

                Vector3 hitLocal = originLocal + dirLocal * t;
                hitLocal.y = 0f;
                if (!IsInsidePolygon(plane, hitLocal.x, hitLocal.z)) continue;

                Vector3 worldPoint = plane.transform.TransformPoint(hitLocal);
                bestDistance = t;
                bestPlane = plane;
                bestPoint = worldPoint;
            }

            if (bestPlane == null)
            {
                failReason = floorCount > 0
                    ? "Hit point is outside the detected floor — aim lower"
                    : "No floor detected yet — sweep the phone slowly at the floor";
                return false;
            }

            Vector3 viewForward = ray.direction;
            if (viewForward.sqrMagnitude < 1e-4f && mainCamera != null) viewForward = mainCamera.transform.forward;
            hitPlane = bestPlane;
            placementPose = FloorPlacementMath.BuildPose(bestPoint, bestPlane.transform.up, viewForward);
            failReason = null;
            return true;
        }

        /// <summary>
        /// Create an AR anchor attached to the plane. If anchoring is unavailable (Editor,
        /// unsupported hardware) a plain transform is returned so the caller still has a
        /// stable parent; <paramref name="anchor"/> is null in that case.
        /// </summary>
        public Transform CreateAnchorAt(Pose pose, ARPlane plane, out ARAnchor anchor)
        {
            anchor = null;
            ARAnchorManager anchorManager = FindAnyObjectByType<ARAnchorManager>();
            if (anchorManager == null)
            {
                XROrigin origin = FindAnyObjectByType<XROrigin>();
                if (origin != null)
                {
                    anchorManager = origin.gameObject.AddComponent<ARAnchorManager>();
                }
            }

            if (anchorManager != null && plane != null && anchorManager.enabled && anchorManager.subsystem != null)
            {
                try
                {
                    anchor = anchorManager.AttachAnchor(plane, pose);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("RoomPlaneScanner: AttachAnchor failed: " + ex.Message);
                }
            }

            if (anchor != null)
            {
                return anchor.transform;
            }

            var fallback = new GameObject("RCSprint_FallbackAnchor");
            fallback.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return fallback.transform;
        }

        public void ReleaseAnchor(ARAnchor anchor, Transform fallbackAnchor)
        {
            if (anchor != null)
            {
                ARAnchorManager anchorManager = FindAnyObjectByType<ARAnchorManager>();
                if (anchorManager != null && anchorManager.enabled && anchorManager.subsystem != null)
                {
                    try { anchorManager.TryRemoveAnchor(anchor); }
                    catch (Exception) { }
                }
            }
            else if (fallbackAnchor != null)
            {
                Destroy(fallbackAnchor.gameObject);
            }
        }

        public bool CheckSurfaceHit(Vector3 prevPos, Vector3 currPos, float bubbleRadius, out Vector3 hitPoint)
        {
            hitPoint = currPos;
            if (trackedPlanes.Count == 0)
            {
                return false;
            }

            Vector3 delta = currPos - prevPos;
            float dist = delta.magnitude;
            if (dist < 0.0001f)
            {
                return false;
            }

            Vector3 dir = delta / dist;
            foreach (var kvp in trackedPlanes)
            {
                MeshCollider mc = kvp.Value != null ? kvp.Value.Collider : null;
                if (mc == null || !mc.enabled || mc.sharedMesh == null)
                {
                    continue;
                }

                if (mc.Raycast(new Ray(prevPos, dir), out RaycastHit hit, dist + bubbleRadius * 0.65f))
                {
                    hitPoint = hit.point;
                    return true;
                }
            }

            return false;
        }

        private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            for (int i = 0; i < args.added.Count; i++)
            {
                RegisterOrRefreshPlane(args.added[i]);
            }

            for (int i = 0; i < args.updated.Count; i++)
            {
                RegisterOrRefreshPlane(args.updated[i]);
            }

            for (int i = 0; i < args.removed.Count; i++)
            {
                var id = args.removed[i].Key;
                if (trackedPlanes.TryGetValue(id, out TrackedPlaneState st) && st.InstanceMaterial != null)
                {
                    Destroy(st.InstanceMaterial);
                }
                trackedPlanes.Remove(id);
            }
        }

        private void RegisterOrRefreshPlane(ARPlane plane)
        {
            if (plane == null)
            {
                return;
            }

            var meshFilter = plane.GetComponent<MeshFilter>();
            var meshCollider = plane.GetComponent<MeshCollider>();
            if (meshCollider == null)
            {
                meshCollider = plane.gameObject.AddComponent<MeshCollider>();
                meshCollider.convex = false;
            }

            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                meshCollider.sharedMesh = meshFilter.sharedMesh;
            }

            if (!trackedPlanes.TryGetValue(plane.trackableId, out TrackedPlaneState st))
            {
                Material instMat = null;
                var mr = plane.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                {
                    instMat = new Material(mr.sharedMaterial);
                    instMat.SetFloat(ScanProgressId, 0f);
                    mr.sharedMaterial = instMat;
                }

                st = new TrackedPlaneState
                {
                    Plane = plane,
                    Collider = meshCollider,
                    InstanceMaterial = instMat,
                    Age = 0f,
                    Progress = 0f
                };
                trackedPlanes[plane.trackableId] = st;
            }
            else
            {
                st.Plane = plane;
                st.Collider = meshCollider;
            }

            bool show = (isScanning && showDebugOverlayWhileScanning);
            ApplyPlaneVisibility(plane, show, keepVisualizer: isPlacementTracking || show);
        }

        private void SetPlaneVisualsVisible(bool visible, bool keepVisualizer = false)
        {
            if (planeManager == null)
            {
                return;
            }

            foreach (ARPlane plane in planeManager.trackables)
            {
                if (plane != null)
                {
                    ApplyPlaneVisibility(plane, visible, keepVisualizer);
                }
            }
        }

        private static void ApplyPlaneVisibility(ARPlane plane, bool visible, bool keepVisualizer = false)
        {
            // Disable ARPlaneMeshVisualizer first so it cannot re-enable MeshRenderer/LineRenderer mid-game.
            // For placement tracking we keep the visualizer active (it updates mesh/collider) but
            // force the renderers off so no grid is drawn over the real room.
            var vis = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (vis != null) vis.enabled = visible || keepVisualizer;

            var mr = plane.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = visible;

            var lr = plane.GetComponent<LineRenderer>();
            if (lr != null) lr.enabled = visible;
        }

        private void SetPointCloudVisualsVisible(bool visible)
        {
            if (pointCloudManager == null)
            {
                return;
            }

            foreach (ARPointCloud pc in pointCloudManager.trackables)
            {
                if (pc == null) continue;
                var vis = pc.GetComponent<ARPointCloudParticleVisualizer>();
                if (vis != null) vis.enabled = visible;
                var psr = pc.GetComponent<ParticleSystemRenderer>();
                if (psr != null) psr.enabled = visible;
                pc.gameObject.SetActive(visible);
            }
        }

        public DetectedSurfaceKind ClassifyPlane(ARPlane plane, float lowestFloorY)
        {
            if (plane == null) return DetectedSurfaceKind.Unknown;
            if (plane.alignment == PlaneAlignment.Vertical)
            {
                return DetectedSurfaceKind.Wall;
            }
            if (plane.alignment == PlaneAlignment.HorizontalUp)
            {
                PlaneClassifications flags = plane.classifications;
                if ((flags & (PlaneClassifications.Table | PlaneClassifications.Couch |
                              PlaneClassifications.SeatOfAnyType)) != 0)
                {
                    return DetectedSurfaceKind.Elevated;
                }
                if ((flags & PlaneClassifications.Floor) != 0)
                {
                    return DetectedSurfaceKind.Floor;
                }
                return (plane.center.y - lowestFloorY) > 0.35f
                    ? DetectedSurfaceKind.Elevated
                    : DetectedSurfaceKind.Floor;
            }
            return DetectedSurfaceKind.Wall;
        }

        private static float CalculateArea(ARPlane plane)
        {
            if (plane == null) return 0f;
            var boundary = plane.boundary;
            int count = boundary.Length;
            if (count < 3)
            {
                return Mathf.Max(0f, plane.size.x * plane.size.y);
            }

            double twiceArea = 0d;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = boundary[i];
                Vector2 b = boundary[(i + 1) % count];
                twiceArea += (double)a.x * b.y - (double)b.x * a.y;
            }
            return (float)Math.Abs(twiceArea) * 0.5f;
        }

        private static bool IsInsidePolygon(ARPlane plane, float x, float z)
        {
            var boundary = plane.boundary;
            int count = boundary.Length;
            if (count < 3)
            {
                // Fallback to the plane's axis-aligned size if the polygon isn't available.
                return Mathf.Abs(x) <= plane.size.x * 0.5f && Mathf.Abs(z) <= plane.size.y * 0.5f;
            }

            bool inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float xi = boundary[i].x, zi = boundary[i].y;
                float xj = boundary[j].x, zj = boundary[j].y;
                bool intersect = ((zi > z) != (zj > z)) &&
                                 (x < (xj - xi) * (z - zi) / (zj - zi + 1e-9f) + xi);
                if (intersect) inside = !inside;
            }
            return inside;
        }
    }
}
