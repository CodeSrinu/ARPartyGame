using System;
using UnityEngine;

namespace ARParty.Core.AR
{
    /// <summary>
    /// Fallback origin provider for Editor testing and devices without a physical marker nearby.
    /// </summary>
    public sealed class SimulatedOriginProvider : MonoBehaviour, ISharedOriginProvider
    {
        [SerializeField] private Transform originTransform;
        [SerializeField] private Vector3 defaultPosition = new Vector3(0f, 0f, 2.5f);
        [SerializeField] private float spawnDistanceFromCamera = 2.6f;

        public Transform OriginTransform => originTransform != null ? originTransform : transform;
        public bool IsAligned { get; private set; }
        public string StatusMessage { get; private set; } = "Simulated origin ready";

        public event Action<bool> OnAlignmentChanged;

        public void BeginAlignment()
        {
            IsAligned = false;
            StatusMessage = "Face open space and tap Simulate Align";
            OnAlignmentChanged?.Invoke(false);
        }

        public void AlignNow()
        {
            Transform target = OriginTransform;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (flatForward.sqrMagnitude < 0.001f)
                {
                    flatForward = Vector3.forward;
                }
                flatForward.Normalize();

                // Anchor rain slightly below eye level so bubbles fall comfortably across view.
                Vector3 pos = cam.transform.position + flatForward * spawnDistanceFromCamera;
                pos.y = cam.transform.position.y - 1.4f;
                target.SetPositionAndRotation(pos, Quaternion.LookRotation(flatForward, Vector3.up));
            }
            else if (originTransform == null)
            {
                target.position = defaultPosition;
                target.rotation = Quaternion.identity;
            }

            IsAligned = true;
            StatusMessage = "Test origin locked";
            OnAlignmentChanged?.Invoke(true);
        }

        public void ResetAlignment()
        {
            IsAligned = false;
            StatusMessage = "Simulated origin reset";
            OnAlignmentChanged?.Invoke(false);
        }
    }
}
