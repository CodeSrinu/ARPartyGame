namespace ARParty.Core.GameFlow
{
    /// <summary>
    /// Contract implemented by every mini-game plugged into the AR Party Game platform.
    /// </summary>
    public interface IMiniGameController
    {
        string GameId { get; }
        string DisplayName { get; }
        float RoundDurationSeconds { get; }
        float FeverDurationSeconds { get; }

        void Initialize(GameContext context);
        void StartRound();
        void EnterFeverPhase();
        void EndRound();
    }
}
