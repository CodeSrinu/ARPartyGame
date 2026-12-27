using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARParty.Core.AR
{
    /// <summary>
    /// Aligns the shared room origin to a tracked reference image using AR Foundation 6.x APIs.
    /// </summary>
    public sealed class MarkerOriginProvider : MonoBehaviour, ISharedOriginProvider
    {
        [SerializeField] private ARTrackedImageManager trackedImageManager;
        [SerializeField] private Transform originTransform;
        [SerializeField] private string targetImageName = "";

        private bool isSearching;

        public Transform OriginTransform => originTransform != null ? originTransform : transform;
        public bool IsAligned { get; private set; }
        public string StatusMessage { get; private set; } = "Ready to scan marker";

        public event Action<bool> OnAlignmentChanged;

        private void OnEnable()
        {
            if (trackedImageManager != null)
            {
                trackedImageManager.trackablesChanged.AddListener(HandleTrackablesChanged);
            }
        }

        private void OnDisable()
        {
            if (trackedImageManager != null)
            {
                trackedImageManager.trackablesChanged.RemoveListener(HandleTrackablesChanged);
            }
        }

        public void BeginAlignment()
        {
            isSearching = true;
            IsAligned = false;

            if (trackedImageManager != null && trackedImageManager.referenceLibrary != null)
            {
                trackedImageManager.enabled = true;
                StatusMessage = "Point camera at the shared marker card";
            }
            else
            {
                StatusMessage = "Move slowly over floor & walls";
            }

            OnAlignmentChanged?.Invoke(false);
        }

        public void ResetAlignment()
        {
            isSearching = false;
            IsAligned = false;
            StatusMessage = "Alignment reset";
            OnAlignmentChanged?.Invoke(false);
        }

        private void HandleTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (!isSearching || IsAligned)
            {
                return;
            }

            foreach (var image in args.added)
            {
                if (TryLockImage(image)) return;
            }

            foreach (var image in args.updated)
            {
                if (TryLockImage(image)) return;
            }
        }

        private bool TryLockImage(ARTrackedImage image)
        {
            if (image == null || image.trackingState != TrackingState.Tracking)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(targetImageName) && image.referenceImage.name != targetImageName)
            {
                return false;
            }

            Transform target = OriginTransform;
            Vector3 flatForward = Vector3.ProjectOnPlane(image.transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }

            target.SetPositionAndRotation(image.transform.position, Quaternion.LookRotation(flatForward.normalized, Vector3.up));
            isSearching = false;
            IsAligned = true;
            StatusMessage = "Room aligned";
            OnAlignmentChanged?.Invoke(true);
            return true;
        }
    }
}
