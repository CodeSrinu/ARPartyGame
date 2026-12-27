using System;

namespace ARParty.Core.GameFlow
{
    [Serializable]
    public struct PlayerEntry
    {
        public ulong ClientId;
        public string DisplayName;
        public int Score;
        public bool IsAligned;
        public bool IsHost;
    }
}
