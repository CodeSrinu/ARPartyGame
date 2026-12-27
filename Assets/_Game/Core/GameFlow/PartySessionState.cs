using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARParty.Core.GameFlow
{
    /// <summary>
    /// Local session & lobby state model for the platform shell.
    /// Room hosting/joining currently runs locally as a clean stub; M2 connects Unity Multiplayer Services + NGO here.
    /// </summary>
    public sealed class PartySessionState
    {
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public const int RoomCodeLength = 5;
        public const int MaxPlayers = 6;

        public string LocalPlayerName { get; private set; } = "Player 1";
        public string RoomCode { get; private set; } = "";
        public bool IsHost { get; private set; }
        public bool IsInRoom => !string.IsNullOrEmpty(RoomCode);
        public string SelectedGameId { get; private set; } = GameCatalog.BubbleRainId;
        public string StatusMessage { get; private set; } = "";

        private readonly List<PlayerEntry> players = new List<PlayerEntry>();
        public IReadOnlyList<PlayerEntry> Players => players;

        public event Action OnSessionChanged;

        public void SetLocalPlayerName(string rawName)
        {
            string trimmed = string.IsNullOrWhiteSpace(rawName) ? "Player 1" : rawName.Trim();
            if (trimmed.Length > 16)
            {
                trimmed = trimmed.Substring(0, 16);
            }

            LocalPlayerName = trimmed;

            if (players.Count > 0)
            {
                PlayerEntry self = players[0];
                self.DisplayName = LocalPlayerName;
                players[0] = self;
            }

            OnSessionChanged?.Invoke();
        }

        public void HostLocalRoom()
        {
            RoomCode = GenerateRoomCode();
            IsHost = true;
            StatusMessage = $"Room {RoomCode} created (local preview until M2 networking)";
            players.Clear();
            players.Add(new PlayerEntry
            {
                ClientId = 0,
                DisplayName = LocalPlayerName,
                Score = 0,
                IsAligned = false,
                IsHost = true
            });
            OnSessionChanged?.Invoke();
        }

        public bool TryJoinLocalRoom(string rawCode)
        {
            string code = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length != RoomCodeLength)
            {
                StatusMessage = $"Enter a {RoomCodeLength}-character room code";
                OnSessionChanged?.Invoke();
                return false;
            }

            RoomCode = code;
            IsHost = false;
            StatusMessage = $"Joined {RoomCode} (local preview until M2 networking)";
            players.Clear();
            players.Add(new PlayerEntry
            {
                ClientId = 0,
                DisplayName = LocalPlayerName,
                Score = 0,
                IsAligned = false,
                IsHost = false
            });
            players.Add(new PlayerEntry
            {
                ClientId = 1,
                DisplayName = "Host",
                Score = 0,
                IsAligned = true,
                IsHost = true
            });
            OnSessionChanged?.Invoke();
            return true;
        }

        public void LeaveRoom()
        {
            RoomCode = "";
            IsHost = false;
            StatusMessage = "";
            players.Clear();
            OnSessionChanged?.Invoke();
        }

        public bool SelectGame(string gameId)
        {
            if (IsInRoom && !IsHost)
            {
                StatusMessage = "Only the host can choose the game";
                OnSessionChanged?.Invoke();
                return false;
            }

            MiniGameDescriptor descriptor = GameCatalog.FindById(gameId);
            if (!descriptor.IsAvailable)
            {
                StatusMessage = $"{descriptor.DisplayName} is coming later — select Bubble Rain for v1";
                OnSessionChanged?.Invoke();
                return false;
            }

            SelectedGameId = descriptor.GameId;
            StatusMessage = descriptor.IsTestOnly
                ? $"Selected {descriptor.DisplayName} test sandbox"
                : $"Selected {descriptor.DisplayName}";
            OnSessionChanged?.Invoke();
            return true;
        }

        public void SetLocalAlignment(bool aligned)
        {
            if (players.Count == 0)
            {
                return;
            }

            PlayerEntry self = players[0];
            self.IsAligned = aligned;
            players[0] = self;
            OnSessionChanged?.Invoke();
        }

        public void SetLocalScore(int score)
        {
            if (players.Count == 0)
            {
                return;
            }

            PlayerEntry self = players[0];
            self.Score = Mathf.Max(0, score);
            players[0] = self;
            OnSessionChanged?.Invoke();
        }

        public void ResetScores()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PlayerEntry p = players[i];
                p.Score = 0;
                players[i] = p;
            }

            OnSessionChanged?.Invoke();
        }

        private static string GenerateRoomCode()
        {
            char[] buffer = new char[RoomCodeLength];
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = CodeAlphabet[UnityEngine.Random.Range(0, CodeAlphabet.Length)];
            }

            return new string(buffer);
        }
    }
}
