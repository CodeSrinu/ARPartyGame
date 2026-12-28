using System;
using ARParty.Games.RCSprint;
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

        public LocalDriveLink GuestLink { get; private set; }
        public string GuestStatus { get; private set; } = "Invite driver on Wi-Fi";
        public bool GuestPresent => GuestLink != null && GuestLink.Read(out _,out _);

        public void ToggleGuest()
        {
            if (GuestLink != null) { CloseGuest(); return; }
            if (!Session.IsHost || Session.SelectedGameId != GameCatalog.RCSprintId || CurrentState != MatchState.Lobby) return;
            try
            {
                var address = LocalDriveLink.LocalAddress();
                var page = Resources.Load<TextAsset>("RCSprint/Controller");
                if (page == null) throw new InvalidOperationException("Missing controller");
                GuestLink = new LocalDriveLink(address,page.text,UnityEngine.Random.Range(100000,1000000).ToString());
                GuestStatus = GuestLink.Invite;
            }
            catch(Exception e)
            {
                GuestStatus = "Check Wi-Fi and tap to retry";
                Debug.LogWarning("Guest unavailable: "+e.Message);
            }
        }

        private void CloseGuest()
        {
            GuestLink?.Dispose();
            GuestLink = null;
            GuestStatus = "Invite driver on Wi-Fi";
        }

        private void OnDestroy()
        {
            CloseGuest();
            if (originProvider != null)
            {
                originProvider.OnAlignmentChanged -= HandleAlignmentChanged;
            }
        }

        private void Start()
        {
            SetState(MatchState.Home);
        }

        private bool pendingLandscapeAutoRotation;

        private void Update()
        {
            // Landscape-only games rotate to landscape immediately on entry (see
            // GameOrientationPolicy), then switch back to AutoRotation as soon as the
            // device is physically landscape so the user can flip between both directions.
            if (pendingLandscapeAutoRotation && !Application.isEditor && Screen.width > Screen.height)
            {
                pendingLandscapeAutoRotation = false;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }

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

        /// <summary>
        /// Attempts to join a live room. Returns false (and leaves the current state alone)
        /// when the code does not match a real, available session — no fake joins.
        /// </summary>
        public bool JoinParty(string roomCode)
        {
            bool joined = Session.TryJoinLocalRoom(roomCode);
            if (joined) feedbackService?.PlayClick();
            else feedbackService?.PlayBuzzer();
            return joined;
        }

        public bool SelectGame(string gameId)
        {
            bool selected = Session.SelectGame(gameId);
            if (selected && gameId != GameCatalog.RCSprintId) CloseGuest();
            if (selected) feedbackService?.PlayClick();
            return selected;
        }

        /// <summary>
        /// Orientation policy (AGENTS.md): gameplay states use the selected game's allowed
        /// orientations; every other platform state is portrait only. Called from SetState
        /// so every transition — including scan, results and guest paths — stays consistent.
        /// </summary>
        private void ApplyOrientationForState(MatchState state)
        {
            bool inGameplay = state == MatchState.Countdown ||
                              state == MatchState.Playing ||
                              state == MatchState.Fever ||
                              state == MatchState.Sandbox;
            DeviceOrientationFlags allowed = inGameplay
                ? GameOrientationPolicy.GetAllowed(Session.SelectedGameId)
                : GameOrientationPolicy.PlatformDefault;
            GameOrientationPolicy.Apply(allowed);
            pendingLandscapeAutoRotation =
                (allowed & DeviceOrientationFlags.Portrait) == 0 &&
                (allowed & (DeviceOrientationFlags.LandscapeLeft | DeviceOrientationFlags.LandscapeRight)) != 0;
        }

        /// <summary>
        /// Starts the game chosen in the lobby. Bubble Rain runs the normal countdown; a
        /// test-only entry (RC Sprint until the race is ready) opens the labelled test sandbox.
        /// </summary>
        public bool StartSelectedGame()
        {
            if (!Session.IsHost) return false;

            MiniGameDescriptor selected = GameCatalog.FindById(Session.SelectedGameId);
            if (!selected.IsAvailable) return false;

            if (!HasScannedRoom)
            {
                BeginRoomScanOnly();
                return true;
            }

            // RC Sprint is the single-player driving experience until the full race is P3.
            if (selected.GameId == GameCatalog.RCSprintId)
            {
                BeginTestSandbox();
                return true;
            }

            BeginCountdown();
            return true;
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
            MiniGameDescriptor selected = GameCatalog.FindById(Session.SelectedGameId);
            if (selected.GameId == GameCatalog.RCSprintId)
            {
                BeginTestSandbox();
                return;
            }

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

        private GameObject activeSandboxHost;

        private void BeginTestSandbox()
        {
            LocalScore = 0;
            LocalCombo = 0;
            feverTriggered = false;
            // RC Sprint's host decides whether AR placement or the virtual fallback runs, and
            // keeps plane tracking alive until the course is anchored. Locking here would
            // destroy the plane trackables the placement preview needs.
            Session.ResetScores();
            TimeRemaining = 0f;
            OnScoreOrComboChanged?.Invoke(LocalScore, LocalCombo);
            OnTimerChanged?.Invoke(TimeRemaining);
            StartRCSprintSandbox();
            SetState(MatchState.Sandbox);
        }

        /// <summary>
        /// Create the RC Sprint sandbox world at runtime. Assets are loaded from the
        /// RCSprint Resources folder so no scene edit is required.
        /// </summary>
        private void StartRCSprintSandbox()
        {
            StopRCSprintSandbox();
            var host = new GameObject("RCSprint_SandboxHost");
            // Parent to the GameManager so the sandbox is destroyed with the platform scene
            // and never leaks into the active boot scene during repeated enter/exit cycles.
            host.transform.SetParent(transform, false);
            var sandboxHost = host.AddComponent<ARParty.Games.RCSprint.RCSprintSandboxHost>();
            sandboxHost.ConfigureFromResources();
            sandboxHost.GuestLink = GuestLink;
            activeSandboxHost = host;
        }

        private void StopRCSprintSandbox()
        {
            if (activeSandboxHost != null)
            {
                if (Application.isPlaying) Destroy(activeSandboxHost);
                else DestroyImmediate(activeSandboxHost);
                activeSandboxHost = null;
            }
        }

        public void ReturnToLobby()
        {
            if (CurrentState == MatchState.Playing || CurrentState == MatchState.Fever)
            {
                activeMiniGame?.EndRound();
            }

            if (CurrentState == MatchState.Sandbox)
            {
                StopRCSprintSandbox();
            }

            if (GuestLink != null) GuestLink.Snapshot = "{}";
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

            if (CurrentState == MatchState.Sandbox)
            {
                StopRCSprintSandbox();
            }

            CloseGuest();
            Session.LeaveRoom();
            HasScannedRoom = false;
            roomScanner?.ClearPlanes();
            if (GuestLink != null) GuestLink.Snapshot = "{}";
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
            ApplyOrientationForState(next);
            OnStateChanged?.Invoke(next);
        }
    }
}
