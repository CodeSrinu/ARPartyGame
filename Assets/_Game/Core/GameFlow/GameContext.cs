using System;
using ARParty.Core.AR;
using ARParty.Core.Feedback;

namespace ARParty.Core.GameFlow
{
    public sealed class GameContext
    {
        public ISharedOriginProvider OriginProvider { get; }
        public FeedbackService Feedback { get; }
        public Action<int> AddLocalScore { get; }
        public Action<int> SetLocalCombo { get; }
        public Func<int> GetPlayerCount { get; }

        public GameContext(
            ISharedOriginProvider originProvider,
            FeedbackService feedback,
            Action<int> addLocalScore,
            Action<int> setLocalCombo,
            Func<int> getPlayerCount = null)
        {
            OriginProvider = originProvider;
            Feedback = feedback;
            AddLocalScore = addLocalScore;
            SetLocalCombo = setLocalCombo;
            GetPlayerCount = getPlayerCount;
        }
    }
}
