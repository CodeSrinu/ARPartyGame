using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARParty.Core.AR
{
    /// <summary>
    /// Pre-game room scanner using ARPlaneManager (Horizontal + Vertical) + ARPointCloudManager.
    /// Shows amber pulsing hex grid while actively scanning a surface, transitioning smoothly to
    /// cyan (floor), green (elevated/table), or purple (wall) once mapped.
    /// Disables ARPlaneMeshVisualizer + renderers + point cloud cleanly on LockScan() so zero scan
    /// visuals appear during gameplay, while keeping static MeshColliders active for Bubble Rain pops.
    /// </summary>
    public sealed class RoomPlaneScanner : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private ARPointCloudManager pointCloudManager;
        [SerializeField] private bool showDebugOverlayWhileScanning = true;
        [SerializeField] private float secondsToMarkSurfaceScanned = 1.6f;

        private sealed class TrackedPlaneState
        {
            public ARPlane Plane;
            public MeshCollider Collider;
            public Material InstanceMaterial;
            public float Age;
            public float Progress;
        }

        private static readonly int ScanProgressId = Shader.PropertyToID("_ScanProgress");
        private static readonly int IsElevatedId = Shader.PropertyToID("_IsElevated");
        private static readonly int ScanOriginId = Shader.PropertyToID("_ScanOrigin");

        private readonly Dictionary<TrackableId, TrackedPlaneState> trackedPlanes = new Dictionary<TrackableId, TrackedPlaneState>(16);
        private bool isScanning;
        private bool isLocked;
        private Camera mainCamera;

        public bool IsScanning => isScanning;
        public bool IsLocked => isLocked;
        public int PlaneCount => trackedPlanes.Count;

        private void Awake()
        {
            if (planeManager == null) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (pointCloudManager == null) pointCloudManager = FindAnyObjectByType<ARPointCloudManager>();
            mainCamera = Camera.main;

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
        }

        private void OnDisable()
        {
            if (planeManager != null)
            {
                planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }
        }

        private void Update()
        {
            if (!isScanning || trackedPlanes.Count == 0)
            {
                return;
            }

            if (mainCamera == null) mainCamera = Camera.main;
            Vector3 camPos = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
            float lowestY = GetLowestFloorYInternal(0f);
            float dt = Time.deltaTime;

            foreach (var kvp in trackedPlanes)
            {
                TrackedPlaneState st = kvp.Value;
                if (st == null || st.Plane == null || st.InstanceMaterial == null)
                {
                    continue;
                }

                st.Age += dt;
                st.Progress = Mathf.Clamp01(st.Age / Mathf.Max(0.4f, secondsToMarkSurfaceScanned));

                bool isElevated = st.Plane.alignment == PlaneAlignment.HorizontalUp && (st.Plane.center.y - lowestY) > 0.35f;
                st.InstanceMaterial.SetFloat(ScanProgressId, st.Progress);
                st.InstanceMaterial.SetFloat(IsElevatedId, isElevated ? 1f : 0f);
                st.InstanceMaterial.SetVector(ScanOriginId, new Vector4(camPos.x, camPos.y, camPos.z, 1f));
            }
        }

        public void BeginScan()
        {
            isScanning = true;
            isLocked = false;

            if (planeManager == null) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (pointCloudManager == null) pointCloudManager = FindAnyObjectByType<ARPointCloudManager>();

            if (planeManager != null)
            {
                planeManager.enabled = true;
                SetPlaneVisualsVisible(showDebugOverlayWhileScanning);
            }

            if (pointCloudManager != null)
            {
                pointCloudManager.enabled = true;
                SetPointCloudVisualsVisible(showDebugOverlayWhileScanning);
            }
        }

        public void LockScan()
        {
            isScanning = false;
            isLocked = true;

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

            foreach (var kvp in trackedPlanes)
            {
                if (kvp.Value != null && kvp.Value.InstanceMaterial != null)
                {
                    Destroy(kvp.Value.InstanceMaterial);
                }
            }
            trackedPlanes.Clear();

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
                    if (plane != null && plane.alignment == PlaneAlignment.HorizontalUp)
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

            bool show = isScanning && showDebugOverlayWhileScanning;
            ApplyPlaneVisibility(plane, show);
        }

        private void SetPlaneVisualsVisible(bool visible)
        {
            if (planeManager == null)
            {
                return;
            }

            foreach (ARPlane plane in planeManager.trackables)
            {
                if (plane != null)
                {
                    ApplyPlaneVisibility(plane, visible);
                }
            }
        }

        private static void ApplyPlaneVisibility(ARPlane plane, bool visible)
        {
            // Disable ARPlaneMeshVisualizer first so it cannot re-enable MeshRenderer/LineRenderer mid-game.
            var vis = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (vis != null) vis.enabled = visible;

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
    }
}
