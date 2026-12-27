using System;
using System.Text;
using ARParty.Core.GameFlow;
using TMPro;
using UnityEngine;

namespace ARParty.Core.UI
{
    [Serializable]
    public sealed class GameCardBinding
    {
        public string GameId;
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Background;
        public TMP_Text TitleText;
        public TMP_Text StatusText;
    }

    /// <summary>
    /// Platform UI shell driving Home, Lobby, Alignment, In-Game HUD, Countdown, and Results screens.
    /// </summary>
    public sealed class PlatformUIController : MonoBehaviour
    {
        [Header("Core")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private MonoBehaviour bubbleShooterBehaviour;

        [Header("Screen Panels")]
        [SerializeField] private GameObject backdropPanel;
        [SerializeField] private GameObject homePanel;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject aligningPanel;
        [SerializeField] private GameObject countdownPanel;
        [SerializeField] private GameObject gameHudPanel;
        [SerializeField] private GameObject resultsPanel;

        [Header("Home Controls")]
        [SerializeField] private TMP_InputField playerNameInput;
        [SerializeField] private UnityEngine.UI.Button enterLobbyButton;
        [SerializeField] private UnityEngine.UI.Button quickScanButton;
        [SerializeField] private GameObject joinCodePopup;
        [SerializeField] private UnityEngine.UI.Button joinPopupConfirmButton;
        [SerializeField] private UnityEngine.UI.Button joinPopupCancelButton;

        [Header("Lobby Controls")]
        [SerializeField] private GameObject lobbyTabContent;
        [SerializeField] private GameObject gamesTabContent;
        [SerializeField] private GameObject socialTabContent;
        [SerializeField] private UnityEngine.UI.Button lobbyTabButton;
        [SerializeField] private UnityEngine.UI.Button gamesTabButton;
        [SerializeField] private UnityEngine.UI.Button socialTabButton;
        [SerializeField] private TMP_Text lobbyTabLabel;
        [SerializeField] private TMP_Text gamesTabLabel;
        [SerializeField] private TMP_Text socialTabLabel;
        [SerializeField] private UnityEngine.UI.Button hostRoomButton;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private UnityEngine.UI.Button joinRoomButton;
        [SerializeField] private TMP_Text roomCodeText;
        [SerializeField] private TMP_Text lobbyStatusText;
        [SerializeField] private GameObject playersBox;
        [SerializeField] private TMP_Text playersHeaderText;
        [SerializeField] private TMP_Text playerListText;
        [SerializeField] private TMP_Dropdown gameSelectorDropdown;
        [SerializeField] private GameCardBinding[] gameCards;
        [SerializeField] private Sprite selectedCardSprite;
        [SerializeField] private Sprite availableCardSprite;
        [SerializeField] private Sprite lockedCardSprite;
        [SerializeField] private UnityEngine.UI.Button startMatchButton;
        [SerializeField] private UnityEngine.UI.Button rescanRoomButton;
        [SerializeField] private UnityEngine.UI.Button lobbyBackButton;

        [Header("Alignment Controls")]
        [SerializeField] private TMP_Text alignmentStatusText;
        [SerializeField] private UnityEngine.UI.Button simulateAlignButton;
        [SerializeField] private UnityEngine.UI.Button alignBackButton;
        private ARParty.Core.AR.RoomPlaneScanner roomScanner;
        private float scanElapsedSeconds;
        private TMP_Text simulateAlignLabel;

        [Header("Countdown & HUD")]
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private TMP_Text hudTimerText;
        [SerializeField] private UnityEngine.UI.Image hudTimerFillImage;
        [SerializeField] private TMP_Text hudScoreText;
        [SerializeField] private GameObject hudComboPill;
        [SerializeField] private TMP_Text hudComboText;
        [SerializeField] private TMP_Text hudPhaseBadgeText;
        [SerializeField] private UnityEngine.UI.Button hudExitButton;
        [SerializeField] private GameObject powerUpBadge;
        [SerializeField] private TMP_Text powerUpTimerText;
        [SerializeField] private UnityEngine.UI.Button fireButton;
        [SerializeField] private UnityEngine.UI.Image fireButtonImage;
        [SerializeField] private TMP_Text fireButtonLabel;
        [SerializeField] private UnityEngine.UI.Image reticleImage;

        [Header("Results Controls")]
        [SerializeField] private TMP_Text resultsTitleText;
        [SerializeField] private TMP_Text resultsScoresText;
        [SerializeField] private UnityEngine.UI.Button rematchButton;
        [SerializeField] private UnityEngine.UI.Button resultsLobbyButton;

        private readonly StringBuilder listBuilder = new StringBuilder(256);
        private ARParty.Games.BubbleRain.BubbleRainController bubbleShooter;

        private void Awake()
        {
            bubbleShooter = bubbleShooterBehaviour as ARParty.Games.BubbleRain.BubbleRainController;
            roomScanner = FindAnyObjectByType<ARParty.Core.AR.RoomPlaneScanner>();
            if (simulateAlignButton != null)
            {
                simulateAlignLabel = simulateAlignButton.GetComponentInChildren<TMP_Text>();
            }
            WireButtons();
        }

        private void Update()
        {
            if (gameManager == null)
            {
                return;
            }

            if (gameManager.CurrentState == MatchState.Aligning)
            {
                UpdateScanningUi();
                return;
            }

            if (gameManager.CurrentState != MatchState.Playing && gameManager.CurrentState != MatchState.Fever)
            {
                return;
            }

            if (bubbleShooter == null)
            {
                bubbleShooter = FindAnyObjectByType<ARParty.Games.BubbleRain.BubbleRainController>();
            }

            if (bubbleShooter == null)
            {
                return;
            }

            if (reticleImage != null)
            {
                if (bubbleShooter.IsJammed)
                {
                    reticleImage.color = PlatformPalette.AccentCoral;
                    reticleImage.rectTransform.localScale = Vector3.one * 0.92f;
                }
                else if (bubbleShooter.IsAimingAtBubble)
                {
                    Color lockCol = bubbleShooter.AimedBubbleType switch
                    {
                        ARParty.Games.BubbleRain.BubbleType.Golden => PlatformPalette.AccentGold,
                        ARParty.Games.BubbleRain.BubbleType.Hazard => PlatformPalette.AccentCoral,
                        ARParty.Games.BubbleRain.BubbleType.WideBlast => new Color32(192, 132, 252, 255),
                        ARParty.Games.BubbleRain.BubbleType.Freeze => new Color32(165, 243, 252, 255),
                        _ => PlatformPalette.AccentCyan
                    };
                    reticleImage.color = lockCol;
                    float pulse = 1.08f + Mathf.Sin(Time.time * 12f) * 0.04f;
                    reticleImage.rectTransform.localScale = Vector3.one * pulse;
                }
                else
                {
                    reticleImage.color = new Color(1f, 1f, 1f, 0.72f);
                    reticleImage.rectTransform.localScale = Vector3.one;
                }
            }

            if (fireButtonImage != null)
            {
                fireButtonImage.color = bubbleShooter.IsJammed
                    ? PlatformPalette.AccentCoral
                    : PlatformPalette.FireOrange;
            }

            if (fireButtonLabel != null)
            {
                fireButtonLabel.text = bubbleShooter.IsJammed ? "JAM!" : "FIRE";
                fireButtonLabel.color = PlatformPalette.White;
            }

            if (hudPhaseBadgeText != null)
            {
                hudPhaseBadgeText.text = bubbleShooter.CurrentRoundLabel;
                hudPhaseBadgeText.color = bubbleShooter.CurrentRound switch
                {
                    2 => PlatformPalette.Cyan,
                    3 => PlatformPalette.GoldStar,
                    _ => PlatformPalette.White
                };
            }

            if (powerUpBadge != null)
            {
                bool activeWide = bubbleShooter.WideBlastRemaining > 0f;
                if (powerUpBadge.activeSelf != activeWide)
                {
                    powerUpBadge.SetActive(activeWide);
                }

                if (activeWide && powerUpTimerText != null)
                {
                    powerUpTimerText.text = $"{Mathf.CeilToInt(bubbleShooter.WideBlastRemaining)}s";
                }
            }
        }

        private void OnEnable()
        {
            if (gameManager == null)
            {
                return;
            }

            gameManager.OnStateChanged += HandleStateChanged;
            gameManager.OnTimerChanged += HandleTimerChanged;
            gameManager.OnScoreOrComboChanged += HandleScoreOrComboChanged;
            gameManager.Session.OnSessionChanged += RefreshLobby;

            HandleStateChanged(gameManager.CurrentState);
            RefreshLobby();
            HandleScoreOrComboChanged(gameManager.LocalScore, gameManager.LocalCombo);
            HandleTimerChanged(gameManager.TimeRemaining);
        }

        private void OnDisable()
        {
            if (gameManager == null)
            {
                return;
            }

            gameManager.OnStateChanged -= HandleStateChanged;
            gameManager.OnTimerChanged -= HandleTimerChanged;
            gameManager.OnScoreOrComboChanged -= HandleScoreOrComboChanged;
            gameManager.Session.OnSessionChanged -= RefreshLobby;
        }

        private void PlayUiClick()
        {
            gameManager?.Feedback?.PlayClick();
        }

        private void WireButtons()
        {
            if (enterLobbyButton != null) enterLobbyButton.onClick.AddListener(() => { PlayUiClick(); OnEnterLobbyClicked(); });
            if (quickScanButton != null) quickScanButton.onClick.AddListener(() => { PlayUiClick(); OnQuickScanClicked(); });
            if (lobbyTabButton != null) lobbyTabButton.onClick.AddListener(() => { PlayUiClick(); ShowLobbyTabIndex(0); });
            if (gamesTabButton != null) gamesTabButton.onClick.AddListener(() => { PlayUiClick(); ShowLobbyTabIndex(1); });
            if (socialTabButton != null) socialTabButton.onClick.AddListener(() => { PlayUiClick(); ShowLobbyTabIndex(2); });
            if (hostRoomButton != null) hostRoomButton.onClick.AddListener(() => { PlayUiClick(); OnHostFromHomeClicked(); });
            if (joinRoomButton != null) joinRoomButton.onClick.AddListener(() => { PlayUiClick(); OnOpenJoinPopupClicked(); });
            if (joinPopupConfirmButton != null) joinPopupConfirmButton.onClick.AddListener(() => { PlayUiClick(); OnJoinRoomClicked(); });
            if (joinPopupCancelButton != null) joinPopupCancelButton.onClick.AddListener(() => { PlayUiClick(); SetActive(joinCodePopup, false); });
            if (startMatchButton != null) startMatchButton.onClick.AddListener(() => { PlayUiClick(); OnStartMatchClicked(); });
            if (rescanRoomButton != null) rescanRoomButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.BeginRoomScanOnly(); });
            if (lobbyBackButton != null) lobbyBackButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.ReturnToHome(); });
            if (simulateAlignButton != null) simulateAlignButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.FinishScanAndEnterLobby(); });
            if (alignBackButton != null) alignBackButton.onClick.AddListener(() =>
            {
                PlayUiClick();
                if (gameManager != null && gameManager.HasScannedRoom)
                {
                    gameManager.ReturnToLobby();
                }
                else
                {
                    gameManager?.ReturnToHome();
                }
            });
            if (hudExitButton != null) hudExitButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.ReturnToLobby(); });
            if (fireButton != null) fireButton.onClick.AddListener(OnFireClicked);
            if (rematchButton != null) rematchButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.Rematch(); });
            if (resultsLobbyButton != null) resultsLobbyButton.onClick.AddListener(() => { PlayUiClick(); gameManager?.ReturnToLobby(); });

            if (gameSelectorDropdown != null)
            {
                gameSelectorDropdown.onValueChanged.AddListener(OnGameDropdownChanged);
            }

            if (gameCards == null)
            {
                return;
            }

            for (int i = 0; i < gameCards.Length; i++)
            {
                GameCardBinding card = gameCards[i];
                if (card == null || card.Button == null)
                {
                    continue;
                }

                string capturedId = card.GameId;
                card.Button.onClick.AddListener(() => { PlayUiClick(); gameManager?.SelectGame(capturedId); });
            }
        }

        private void OnGameDropdownChanged(int index)
        {
            PlayUiClick();
            MiniGameDescriptor[] games = GameCatalog.GetGames();
            if (index >= 0 && index < games.Length)
            {
                gameManager?.SelectGame(games[index].GameId);
            }
        }

        private void OnEnterLobbyClicked()
        {
            string name = playerNameInput != null ? playerNameInput.text : "Player 1";
            gameManager?.EnterLobby(name);
        }

        private void OnQuickScanClicked()
        {
            string name = playerNameInput != null ? playerNameInput.text : "Player 1";
            gameManager?.Session.SetLocalPlayerName(name);
            gameManager?.StartAlignmentFlow();
        }

        private void OnHostFromHomeClicked()
        {
            string name = playerNameInput != null ? playerNameInput.text : "Player 1";
            gameManager?.Session.SetLocalPlayerName(name);
            gameManager?.BeginRoomScanOnly();
        }

        private void OnStartMatchClicked()
        {
            if (gameManager == null)
            {
                return;
            }

            if (gameManager.HasScannedRoom)
            {
                gameManager.BeginCountdown();
            }
            else
            {
                gameManager.BeginRoomScanOnly();
            }
        }

        private void OnOpenJoinPopupClicked()
        {
            if (joinCodePopup != null)
            {
                SetActive(joinCodePopup, true);
                if (joinCodeInput != null)
                {
                    joinCodeInput.ActivateInputField();
                }
                return;
            }

            OnJoinRoomClicked();
        }

        private void OnJoinRoomClicked()
        {
            string name = playerNameInput != null ? playerNameInput.text : "Player 1";
            string code = joinCodeInput != null ? joinCodeInput.text : "";
            if (string.IsNullOrWhiteSpace(code))
            {
                if (joinCodeInput != null) joinCodeInput.ActivateInputField();
                if (lobbyStatusText != null) lobbyStatusText.text = "Enter a room code to join.";
                return;
            }

            SetActive(joinCodePopup, false);
            gameManager?.EnterLobby(name);
            gameManager?.JoinParty(code);
        }

        public void ShowLobbyTab(bool showLobby)
        {
            ShowLobbyTabIndex(showLobby ? 0 : 1);
        }

        public void ShowLobbyTabIndex(int tabIndex)
        {
            SetActive(lobbyTabContent, tabIndex == 0);
            SetActive(gamesTabContent, tabIndex == 1);
            SetActive(socialTabContent, tabIndex == 2);

            if (lobbyTabLabel != null)
            {
                lobbyTabLabel.color = tabIndex == 0 ? PlatformPalette.Cyan : PlatformPalette.TextSecondary;
            }

            if (gamesTabLabel != null)
            {
                gamesTabLabel.color = tabIndex == 1 ? PlatformPalette.Cyan : PlatformPalette.TextSecondary;
            }

            if (socialTabLabel != null)
            {
                socialTabLabel.color = tabIndex == 2 ? PlatformPalette.Cyan : PlatformPalette.TextSecondary;
            }
        }

        private void OnFireClicked()
        {
            if (bubbleShooter == null)
            {
                bubbleShooter = FindAnyObjectByType<ARParty.Games.BubbleRain.BubbleRainController>();
            }

            bubbleShooter?.FireFromCrosshair();
        }

        private void HandleStateChanged(MatchState state)
        {
            bool showBackdrop = state == MatchState.Home || state == MatchState.Lobby || state == MatchState.Results;
            SetActive(backdropPanel, showBackdrop);
            SetActive(homePanel, state == MatchState.Home);
            SetActive(lobbyPanel, state == MatchState.Lobby);
            SetActive(aligningPanel, state == MatchState.Aligning);
            SetActive(countdownPanel, state == MatchState.Countdown);
            SetActive(gameHudPanel, state == MatchState.Playing || state == MatchState.Fever);
            SetActive(resultsPanel, state == MatchState.Results);
            if (state != MatchState.Home)
            {
                SetActive(joinCodePopup, false);
            }

            if (state == MatchState.Lobby)
            {
                ShowLobbyTab(true);
            }

            if (state == MatchState.Aligning)
            {
                scanElapsedSeconds = 0f;
                if (roomScanner == null)
                {
                    roomScanner = FindAnyObjectByType<ARParty.Core.AR.RoomPlaneScanner>();
                }
                UpdateScanningUi();
            }

            if (state == MatchState.Playing || state == MatchState.Fever)
            {
                if (hudPhaseBadgeText != null)
                {
                    MiniGameDescriptor selected = GameCatalog.FindById(gameManager.Session.SelectedGameId);
                    hudPhaseBadgeText.text = state == MatchState.Fever
                        ? "FEVER 2X"
                        : selected.DisplayName.ToUpperInvariant();
                    hudPhaseBadgeText.color = state == MatchState.Fever
                        ? PlatformPalette.Cyan
                        : PlatformPalette.White;
                }
            }

            if (state == MatchState.Results)
            {
                RefreshResults();
            }
        }

        private void UpdateScanningUi()
        {
            const float minScanSeconds = 5f;
            const int minPlanesRequired = 2;

            scanElapsedSeconds += Time.unscaledDeltaTime;
            int planes = roomScanner != null ? roomScanner.PlaneCount : 0;
            bool meetsMinimum = planes >= minPlanesRequired && scanElapsedSeconds >= minScanSeconds;
            bool allowClick = meetsMinimum || Application.isEditor;

            if (simulateAlignButton != null)
            {
                simulateAlignButton.interactable = allowClick;
                var img = simulateAlignButton.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    img.color = meetsMinimum
                        ? PlatformPalette.JoinBlue
                        : (Application.isEditor ? PlatformPalette.Slate : PlatformPalette.Disabled);
                }
            }

            if (simulateAlignLabel != null)
            {
                simulateAlignLabel.text = meetsMinimum
                    ? "DONE SCANNING"
                    : (Application.isEditor ? "SKIP SCAN (TEST)" : "SCANNING...");
            }

            if (alignmentStatusText != null)
            {
                if (meetsMinimum)
                {
                    alignmentStatusText.text = $"Ready — {planes} surfaces mapped";
                }
                else if (Application.isEditor)
                {
                    alignmentStatusText.text = "No AR camera in Editor — real scan runs on phone";
                }
                else
                {
                    int secsLeft = Mathf.CeilToInt(Mathf.Max(0f, minScanSeconds - scanElapsedSeconds));
                    alignmentStatusText.text = secsLeft > 0
                        ? $"Surfaces: {planes}/{minPlanesRequired}  •  Scan {secsLeft}s more"
                        : $"Surfaces: {planes}/{minPlanesRequired}  •  Move over floor & wall";
                }
            }
        }

        private void HandleTimerChanged(float seconds)
        {
            if (gameManager == null)
            {
                return;
            }

            if (gameManager.CurrentState == MatchState.Countdown && countdownText != null)
            {
                int ceil = Mathf.CeilToInt(seconds);
                countdownText.text = ceil > 0 ? ceil.ToString() : "GO!";
            }

            if (hudTimerText != null)
            {
                int whole = Mathf.CeilToInt(Mathf.Max(0f, seconds));
                hudTimerText.text = $"{whole}s";
            }

            if (hudTimerFillImage != null)
            {
                MiniGameDescriptor selected = GameCatalog.FindById(gameManager.Session.SelectedGameId);
                float total = Mathf.Max(1f, selected.RoundSeconds);
                hudTimerFillImage.fillAmount = Mathf.Clamp01(seconds / total);
            }
        }

        private void HandleScoreOrComboChanged(int score, int combo)
        {
            if (hudScoreText != null)
            {
                hudScoreText.text = score.ToString();
            }

            if (hudComboPill != null)
            {
                bool showCombo = combo > 1;
                if (hudComboPill.activeSelf != showCombo)
                {
                    hudComboPill.SetActive(showCombo);
                }
            }

            if (hudComboText != null)
            {
                hudComboText.text = $"x{Mathf.Max(1, combo)}";
                hudComboText.color = PlatformPalette.TextPrimary;
            }
        }

        private void RefreshLobby()
        {
            if (gameManager == null)
            {
                return;
            }

            PartySessionState session = gameManager.Session;
            if (roomCodeText != null)
            {
                roomCodeText.text = session.IsInRoom ? session.RoomCode : "-----";
            }

            if (lobbyStatusText != null)
            {
                lobbyStatusText.text = string.IsNullOrEmpty(session.StatusMessage)
                    ? "Host a room or enter a friend's code."
                    : session.StatusMessage;
            }

            if (playersBox != null)
            {
                SetActive(playersBox, session.IsInRoom);
            }

            if (playersHeaderText != null)
            {
                playersHeaderText.text = $"<color=#22C55E>●</color>  Players · {session.Players.Count}";
            }

            if (playerListText != null)
            {
                listBuilder.Clear();
                if (session.IsInRoom)
                {
                    for (int i = 0; i < session.Players.Count; i++)
                    {
                        PlayerEntry p = session.Players[i];
                        string role = p.IsHost
                            ? "<color=#A855F7>HOST</color>"
                            : "<color=#38BDF8>GUEST</color>";
                        string align = p.IsAligned
                            ? "<color=#22C55E>● READY</color>"
                            : "<color=#F59E0B>● WAITING</color>";
                        listBuilder.AppendLine($"{p.DisplayName}    {role}    {align}");
                    }
                }

                playerListText.text = listBuilder.ToString().TrimEnd();
            }

            if (gameCards != null)
            {
                for (int i = 0; i < gameCards.Length; i++)
                {
                    GameCardBinding card = gameCards[i];
                    if (card == null)
                    {
                        continue;
                    }

                    MiniGameDescriptor descriptor = GameCatalog.FindById(card.GameId);
                    bool isSelected = session.SelectedGameId == descriptor.GameId;

                    if (card.Background != null)
                    {
                        if (!descriptor.IsAvailable)
                        {
                            card.Background.color = PlatformPalette.Disabled;
                        }
                        else if (isSelected)
                        {
                            card.Background.color = PlatformPalette.JoinBlue;
                        }
                        else
                        {
                            card.Background.color = PlatformPalette.Slate;
                        }
                    }

                    if (card.TitleText != null)
                    {
                        card.TitleText.text = descriptor.DisplayName.ToUpperInvariant();
                        card.TitleText.color = PlatformPalette.White;
                    }

                    if (card.StatusText != null)
                    {
                        card.StatusText.text = descriptor.IsAvailable
                            ? (isSelected ? $"{descriptor.RoundSeconds}s • READY" : $"{descriptor.PlayerRange} • {descriptor.RoundSeconds}s")
                            : "SOON";
                        card.StatusText.color = isSelected ? PlatformPalette.Cyan : PlatformPalette.TextSecondary;
                    }
                }
            }
        }

        private void RefreshResults()
        {
            if (gameManager == null)
            {
                return;
            }

            if (resultsTitleText != null)
            {
                resultsTitleText.text = $"{gameManager.Session.LocalPlayerName} — {gameManager.LocalScore} PTS";
            }

            if (resultsScoresText != null)
            {
                listBuilder.Clear();
                var players = gameManager.Session.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    listBuilder.AppendLine($"{i + 1}. {players[i].DisplayName} — {players[i].Score} pts");
                }

                resultsScoresText.text = listBuilder.Length > 0
                    ? listBuilder.ToString().TrimEnd()
                    : $"1. {gameManager.Session.LocalPlayerName} — {gameManager.LocalScore} pts";
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }
    }
}
