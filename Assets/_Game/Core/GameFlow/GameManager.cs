using System;
using ARParty.Core.AR;
using ARParty.Core.Feedback;
using UnityEngine;

namespace ARParty.Core.GameFlow
{
    /// <summary>
    /// Central coordinator for the AR Party Game platform shell.
    /// Drives Home -> Lobby -> Aligning -> Countdown -> Playing -> Fever -> Results.
    /// Mini-games plug in through IMiniGameController; networking plugs into PartySessionState in M2.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private MonoBehaviour originProviderBehaviour;
        [SerializeField] private SimulatedOriginProvider simulatedOriginFallback;
        [SerializeField] private RoomPlaneScanner roomScanner;
        [SerializeField] private FeedbackService feedbackService;
        [SerializeField] private MonoBehaviour activeMiniGameBehaviour;

        [Header("Timing")]
        [SerializeField] private float countdownDurationSeconds = 3f;
        [SerializeField] private float defaultRoundDurationSeconds = 90f;
        [SerializeField] private float defaultFeverDurationSeconds = 15f;

        private ISharedOriginProvider originProvider;
        private IMiniGameController activeMiniGame;
        private bool feverTriggered;

        public PartySessionState Session { get; } = new PartySessionState();
        public MatchState CurrentState { get; private set; } = MatchState.Home;
        public float TimeRemaining { get; private set; }
        public int LocalScore { get; private set; }
        public int LocalCombo { get; private set; }
        public ISharedOriginProvider OriginProvider => originProvider;
        public FeedbackService Feedback => feedbackService;

        public event Action<MatchState> OnStateChanged;
        public event Action<float> OnTimerChanged;
        public event Action<int, int> OnScoreOrComboChanged;

        private void Awake()
        {
            originProvider = originProviderBehaviour as ISharedOriginProvider;
            if (originProvider == null && simulatedOriginFallback != null)
            {
                originProvider = simulatedOriginFallback;
            }

            if (originProvider != null)
            {
                originProvider.OnAlignmentChanged += HandleAlignmentChanged;
            }

            activeMiniGame = activeMiniGameBehaviour as IMiniGameController;
            if (activeMiniGame != null)
            {
                activeMiniGame.Initialize(new GameContext(
                    originProvider,
                    feedbackService,
                    AddLocalScore,
                    SetLocalCombo,
                    () => Mathf.Max(1, Session.Players.Count)));
            }
        }

        private void OnDestroy()
        {
            if (originProvider != null)
            {
                originProvider.OnAlignmentChanged -= HandleAlignmentChanged;
            }
        }

        private void Start()
        {
            SetState(MatchState.Home);
        }

        private void Update()
        {
            if (CurrentState != MatchState.Countdown &&
                CurrentState != MatchState.Playing &&
                CurrentState != MatchState.Fever)
            {
                return;
            }

            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining < 0f)
            {
                TimeRemaining = 0f;
            }

            OnTimerChanged?.Invoke(TimeRemaining);

            if (CurrentState == MatchState.Countdown && TimeRemaining <= 0f)
            {
                BeginActiveRound();
                return;
            }

            if (CurrentState == MatchState.Playing)
            {
                float feverAt = activeMiniGame != null ? activeMiniGame.FeverDurationSeconds : defaultFeverDurationSeconds;
                if (!feverTriggered && TimeRemaining <= feverAt)
                {
                    feverTriggered = true;
                    activeMiniGame?.EnterFeverPhase();
                    feedbackService?.PlayChime();
                    SetState(MatchState.Fever);
                }
            }

            if ((CurrentState == MatchState.Playing || CurrentState == MatchState.Fever) && TimeRemaining <= 0f)
            {
                FinishRound();
            }
        }

        public void EnterLobby(string playerName)
        {
            Session.SetLocalPlayerName(playerName);
            feedbackService?.PlayClick();
            SetState(MatchState.Lobby);
        }

        public bool HasScannedRoom { get; private set; }
        public void HostParty()
        {
            Session.HostLocalRoom();
            feedbackService?.PlayClick();
        }

        public void BeginRoomScanOnly()
        {
            if (!Session.IsInRoom)
            {
                Session.HostLocalRoom();
            }

            originProvider?.BeginAlignment();
            roomScanner?.BeginScan();
            feedbackService?.PlayClick();
            SetState(MatchState.Aligning);
        }

        public void FinishScanAndEnterLobby()
        {
            HasScannedRoom = true;
            roomScanner?.LockScan();
            if (simulatedOriginFallback != null)
            {
                simulatedOriginFallback.AlignNow();
            }
            Session.SetLocalAlignment(true);
            feedbackService?.PlayChime();
            SetState(MatchState.Lobby);
        }

        public void JoinParty(string roomCode)
        {
            Session.TryJoinLocalRoom(roomCode);
            feedbackService?.PlayClick();
        }

        public void SelectGame(string gameId)
        {
            Session.SelectGame(gameId);
            feedbackService?.PlayClick();
        }

        public void StartAlignmentFlow()
        {
            if (!Session.IsInRoom)
            {
                Session.HostLocalRoom();
            }

            originProvider?.BeginAlignment();
            roomScanner?.BeginScan();
            feedbackService?.PlayClick();
            SetState(MatchState.Aligning);
        }

        public void SimulateAlignment()
        {
            if (simulatedOriginFallback != null)
            {
                simulatedOriginFallback.AlignNow();
                if (!ReferenceEquals(originProvider, simulatedOriginFallback))
                {
                    Session.SetLocalAlignment(true);
                    feedbackService?.PlayChime();
                    BeginCountdown();
                }
                return;
            }

            Session.SetLocalAlignment(true);
            feedbackService?.PlayChime();
            BeginCountdown();
        }

        public void BeginCountdown()
        {
            LocalScore = 0;
            LocalCombo = 0;
            feverTriggered = false;
            roomScanner?.LockScan();
            Session.ResetScores();
            TimeRemaining = countdownDurationSeconds;
            OnScoreOrComboChanged?.Invoke(LocalScore, LocalCombo);
            OnTimerChanged?.Invoke(TimeRemaining);
            SetState(MatchState.Countdown);
        }

        public void ReturnToLobby()
        {
            if (CurrentState == MatchState.Playing || CurrentState == MatchState.Fever)
            {
                activeMiniGame?.EndRound();
            }

            originProvider?.ResetAlignment();
            feedbackService?.PlayClick();
            SetState(MatchState.Lobby);
        }

        public void ReturnToHome()
        {
            if (CurrentState == MatchState.Playing || CurrentState == MatchState.Fever)
            {
                activeMiniGame?.EndRound();
            }

            Session.LeaveRoom();
            HasScannedRoom = false;
            roomScanner?.ClearPlanes();
            originProvider?.ResetAlignment();
            feedbackService?.PlayClick();
            SetState(MatchState.Home);
        }

        public void Rematch()
        {
            feedbackService?.PlayClick();
            BeginCountdown();
        }

        public void AddLocalScore(int delta)
        {
            LocalScore = Mathf.Max(0, LocalScore + delta);
            Session.SetLocalScore(LocalScore);
            OnScoreOrComboChanged?.Invoke(LocalScore, LocalCombo);
        }

        public void SetLocalCombo(int combo)
        {
            LocalCombo = Mathf.Max(0, combo);
            OnScoreOrComboChanged?.Invoke(LocalScore, LocalCombo);
        }

        private void BeginActiveRound()
        {
            float duration = activeMiniGame != null ? activeMiniGame.RoundDurationSeconds : defaultRoundDurationSeconds;
            TimeRemaining = duration;
            feverTriggered = false;
            activeMiniGame?.StartRound();
            feedbackService?.PlayChime();
            OnTimerChanged?.Invoke(TimeRemaining);
            SetState(MatchState.Playing);
        }

        private void FinishRound()
        {
            activeMiniGame?.EndRound();
            feedbackService?.PlayChime();
            SetState(MatchState.Results);
        }

        private void HandleAlignmentChanged(bool aligned)
        {
            Session.SetLocalAlignment(aligned);
            if (aligned && CurrentState == MatchState.Aligning)
            {
                feedbackService?.PlayChime();
                BeginCountdown();
            }
        }

        private void SetState(MatchState next)
        {
            CurrentState = next;
            OnStateChanged?.Invoke(next);
        }
    }
}
