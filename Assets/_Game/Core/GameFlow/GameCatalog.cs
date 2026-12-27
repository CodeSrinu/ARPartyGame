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
        public bool IsAvailable;

        public MiniGameDescriptor(string gameId, string displayName, string tagline, string playerRange, int roundSeconds, bool isAvailable)
        {
            GameId = gameId;
            DisplayName = displayName;
            Tagline = tagline;
            PlayerRange = playerRange;
            RoundSeconds = roundSeconds;
            IsAvailable = isAvailable;
        }
    }

    public static class GameCatalog
    {
        public const string BubbleRainId = "bubble_rain";
        public const string TreasureHuntId = "treasure_hunt";
        public const string HotBombId = "hot_bomb";
        public const string ZoneControlId = "zone_control";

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
