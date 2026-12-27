using System;

namespace ARParty.Core.GameFlow
{
    [Serializable]
    public sealed class MiniGameDescriptor
    {
        public string GameId;
        public string DisplayName;
        public string Tagline;
        public string PlayerRange;
        public int RoundSeconds;
        /// <summary>True when the game can be selected in the lobby (including clearly labelled TEST entries).</summary>
        public bool IsAvailable;
        /// <summary>True for a technical test entry that is not yet a normal production game.</summary>
        public bool IsTestOnly;

        public bool IsProductionReady => IsAvailable && !IsTestOnly;

        public MiniGameDescriptor(string gameId, string displayName, string tagline, string playerRange, int roundSeconds, bool isAvailable, bool isTestOnly = false)
        {
            GameId = gameId;
            DisplayName = displayName;
            Tagline = tagline;
            PlayerRange = playerRange;
            RoundSeconds = roundSeconds;
            IsAvailable = isAvailable;
            IsTestOnly = isTestOnly;
        }
    }

    public static class GameCatalog
    {
        public const string BubbleRainId = "bubble_rain";
        public const string RCSprintId = "rc_sprint";
        public const string TreasureHuntId = "treasure_hunt";
        public const string HotBombId = "hot_bomb";
        public const string ZoneControlId = "zone_control";

        /// <summary>Full catalogue, including future games that are hidden from the lobby selector.</summary>
        public static MiniGameDescriptor[] GetGames()
        {
            return new[]
            {
                new MiniGameDescriptor(
                    BubbleRainId,
                    "Bubble Rain",
                    "Aim and pop falling AR bubbles before your friends do.",
                    "1-6 players",
                    90,
                    true),
                new MiniGameDescriptor(
                    RCSprintId,
                    "RC Sprint",
                    "Drive a tiny RC car through an AR sprint course.",
                    "1-2 players",
                    75,
                    true,
                    false),
                new MiniGameDescriptor(
                    TreasureHuntId,
                    "Treasure Hunt",
                    "Auto-hidden relics in your room with proximity radar.",
                    "2-6 players",
                    120,
                    false),
                new MiniGameDescriptor(
                    HotBombId,
                    "Hot Bomb",
                    "Find code digits around the room and defuse together.",
                    "2-6 players",
                    90,
                    false),
                new MiniGameDescriptor(
                    ZoneControlId,
                    "Zone Control",
                    "Move into glowing floor zones to steal points.",
                    "2-6 players",
                    90,
                    false)
            };
        }

        /// <summary>Games shown in the lobby dropdown: playable titles plus labelled test entries.</summary>
        public static MiniGameDescriptor[] GetLobbyGames()
        {
            MiniGameDescriptor[] all = GetGames();
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].IsAvailable) count++;
            }

            var visible = new MiniGameDescriptor[count];
            int write = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].IsAvailable) visible[write++] = all[i];
            }

            return visible;
        }

        public static MiniGameDescriptor FindById(string gameId)
        {
            MiniGameDescriptor[] games = GetGames();
            for (int i = 0; i < games.Length; i++)
            {
                if (games[i].GameId == gameId)
                {
                    return games[i];
                }
            }

            return games[0];
        }
    }
}
