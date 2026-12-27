using System;
using ARParty.Core.GameFlow;

namespace ARParty.Core.Networking
{
    /// <summary>
    /// Lightweight transport seam for M2 multiplayer (Unity Multiplayer Services 2.6.0).
    /// Keeps UI and mini-games decoupled from networking SDK specifics and avoids heavy Entities/Burst deps.
    /// </summary>
    public interface IMultiplayerSessionBridge
    {
        bool IsConnected { get; }
        bool IsHost { get; }
        string ActiveRoomCode { get; }

        event Action<string> OnRoomCreated;
        event Action<string> OnRoomJoined;
        event Action<string> OnError;
        event Action OnDisconnected;

        void HostRoom(string displayName);
        void JoinRoom(string roomCode, string displayName);
        void LeaveRoom();
        void BroadcastRoundStart(string gameId, int seed);
        void BroadcastBubblePop(int bubbleId, int newScore);
    }

    /// <summary>
    /// Local mock implementation used for solo Editor & single-device testing.
    /// </summary>
    public sealed class LocalMockSessionBridge : IMultiplayerSessionBridge
    {
        public bool IsConnected { get; private set; }
        public bool IsHost { get; private set; }
        public string ActiveRoomCode { get; private set; } = string.Empty;

        public event Action<string> OnRoomCreated;
        public event Action<string> OnRoomJoined;
        public event Action<string> OnError;
        public event Action OnDisconnected;

        public void HostRoom(string displayName)
        {
            IsConnected = true;
            IsHost = true;
            ActiveRoomCode = GenerateCode();
            OnRoomCreated?.Invoke(ActiveRoomCode);
        }

        public void JoinRoom(string roomCode, string displayName)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                OnError?.Invoke("Room code cannot be empty.");
                return;
            }

            IsConnected = true;
            IsHost = false;
            ActiveRoomCode = roomCode.Trim().ToUpperInvariant();
            OnRoomJoined?.Invoke(ActiveRoomCode);
        }

        public void LeaveRoom()
        {
            IsConnected = false;
            IsHost = false;
            ActiveRoomCode = string.Empty;
            OnDisconnected?.Invoke();
        }

        public void BroadcastRoundStart(string gameId, int seed) { }
        public void BroadcastBubblePop(int bubbleId, int newScore) { }

        private static string GenerateCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] code = new char[PartySessionState.RoomCodeLength];
            var rng = new System.Random();
            for (int i = 0; i < code.Length; i++)
            {
                code[i] = chars[rng.Next(chars.Length)];
            }

            return new string(code);
        }
    }
}
