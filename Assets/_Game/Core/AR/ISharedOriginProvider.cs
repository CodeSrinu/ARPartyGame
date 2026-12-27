using System;
using UnityEngine;

namespace ARParty.Core.AR
{
    /// <summary>
    /// Provides a shared world origin (0, 0, 0) that all players align to before a mini-game starts.
    /// v1 uses MarkerOriginProvider; Cloud Anchors can later replace it behind this same interface.
    /// </summary>
    public interface ISharedOriginProvider
    {
        Transform OriginTransform { get; }
        bool IsAligned { get; }
        string StatusMessage { get; }

        event Action<bool> OnAlignmentChanged;

        void BeginAlignment();
        void ResetAlignment();
    }
}
