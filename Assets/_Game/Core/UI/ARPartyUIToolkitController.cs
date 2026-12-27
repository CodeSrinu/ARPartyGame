using System.Collections.Generic;
using System.Text;
using ARParty.Core.AR;
using ARParty.Core.GameFlow;
using ARParty.Games.BubbleRain;
using ARParty.RCCar.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Modern UI Toolkit controller driving Home (v3), Join Popup, Lobby (v4),
    /// Room Scan overlay, Countdown, Bubble Rain HUD, RC Sprint test sandbox, and Results.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ARPartyUIToolkitController : MonoBehaviour
    {
        private const string ControlsResourceName = "RCCarControls";

        [SerializeField] private GameManager gameManager;
        [SerializeField] private RoomPlaneScanner roomScanner;
        [SerializeField] private BubbleRainController bubbleShooter;

        private UIDocument uiDocument;
        private VisualElement backdrop;
        private VisualElement homeScreen;
        private VisualElement joinCodePopup;
        private VisualElement lobbyScreen;
        private VisualElement scanScreen;
        private VisualElement countdownScreen;
        private VisualElement hudScreen;
        private VisualElement resultsScreen;
        private VisualElement sandboxScreen;
        private VisualElement rcControlsHost;

        private TextField playerNameField;
        private TextField homeJoinCodeField;
        private TextField joinCodeField;
        private Button editNameButton;
        private Button roomCodeButton;
        private Label roomCodeLabel;
        private Label playersHeaderLabel;
        private VisualElement playersRowsContainer;
        private Button gameSelectButton;
        private VisualElement gameIcon;
        private Label gameNameLabel;
        private VisualElement gameListPopup;
        private readonly List<Button> gameChoiceButtons = new List<Button>();
        private Label gamePermissionHint;
        private Button startGameButton;
        private Button sandboxExitButton;
        private Button sandboxResetButton;
        private Label sandboxSpeedLabel;
        private Label sandboxFinishedLabel;

        private Label scanStatusLabel;
        private Button doneScanningButton;
        private Label countdownLabel;

        private Label hudScoreLabel;
        private Label hudComboLabel;
        private Label hudTimerLabel;
        private VisualElement hudTimerBarFill;
        private VisualElement hudCrosshair;
        private Label hudPhaseLabel;
        private Label hudPowerUpLabel;
        private Button fireButton;

        private Label resultsTitleLabel;
        private Label resultsScoresLabel;

        private RCCarControlsView rcControlsView;
        private ARParty.Games.RCSprint.RCSprintSandboxHost sandboxHost;
        private Rect lastSandboxSafeArea;
        private int lastSandboxScreenWidth;
        private int lastSandboxScreenHeight;

        private readonly List<MiniGameDescriptor> lobbyGames = new List<MiniGameDescriptor>();
        private bool gameListOpen;
        private float copiedFeedbackUntil;

        private float scanElapsedSeconds;
        private readonly StringBuilder sb = new StringBuilder(128);

        private void Awake()
        {
            uiDocument = GetComponent<UIDocument>();
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (roomScanner == null) roomScanner = FindAnyObjectByType<RoomPlaneScanner>();
            if (bubbleShooter == null) bubbleShooter = FindAnyObjectByType<BubbleRainController>();
        }

        private void OnEnable()
        {
            BindVisualElements();

            if (gameManager != null)
            {
                gameManager.OnStateChanged += HandleStateChanged;
                gameManager.OnTimerChanged += HandleTimerChanged;
                gameManager.OnScoreOrComboChanged += HandleScoreOrComboChanged;
                gameManager.Session.OnSessionChanged += RefreshLobby;

                HandleStateChanged(gameManager.CurrentState);
                RefreshLobby();
                HandleScoreOrComboChanged(gameManager.LocalScore, gameManager.LocalCombo);
                HandleTimerChanged(gameManager.TimeRemaining);
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnStateChanged -= HandleStateChanged;
                gameManager.OnTimerChanged -= HandleTimerChanged;
                gameManager.OnScoreOrComboChanged -= HandleScoreOrComboChanged;
                gameManager.Session.OnSessionChanged -= RefreshLobby;
            }

            UnbindSandboxControls();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            rcControlsView?.OnApplicationFocus(hasFocus);
        }

        private void OnApplicationPause(bool isPaused)
        {
            rcControlsView?.OnApplicationPause(isPaused);
        }

        private void BindVisualElements()
        {
            VisualElement root = uiDocument.rootVisualElement;
            if (root == null) return;

            backdrop = root.Q<VisualElement>("Backdrop");
            homeScreen = root.Q<VisualElement>("HomeScreen");
            joinCodePopup = root.Q<VisualElement>("JoinCodePopup");
            lobbyScreen = root.Q<VisualElement>("LobbyScreen");
            scanScreen = root.Q<VisualElement>("ScanScreen");
            countdownScreen = root.Q<VisualElement>("CountdownScreen");
            hudScreen = root.Q<VisualElement>("HudScreen");
            resultsScreen = root.Q<VisualElement>("ResultsScreen");
            sandboxScreen = root.Q<VisualElement>("SandboxScreen");
            rcControlsHost = root.Q<VisualElement>("RCCarControlsHost");

            playerNameField = root.Q<TextField>("PlayerNameField");
            homeJoinCodeField = root.Q<TextField>("HomeJoinCodeField");
            joinCodeField = root.Q<TextField>("JoinCodeField");
            editNameButton = root.Q<Button>("EditNameButton");
            ConfigureTextInput(playerNameField, "Your name");
            ConfigureTextInput(homeJoinCodeField, "Room code to join...");
            ConfigureTextInput(joinCodeField, "Room code to join...");

            roomCodeButton = root.Q<Button>("RoomCodeButton");
            roomCodeLabel = root.Q<Label>("RoomCodeLabel");
            playersHeaderLabel = root.Q<Label>("PlayersHeaderLabel");
            playersRowsContainer = root.Q<VisualElement>("PlayersRowsContainer");
            gameSelectButton = root.Q<Button>("GameSelectButton");
            gameIcon = root.Q<VisualElement>("GameIcon");
            gameNameLabel = root.Q<Label>("GameNameLabel");
            gameListPopup = root.Q<VisualElement>("GameListPopup");
            gameChoiceButtons.Clear();
            for (int i = 0; ; i++)
            {
                Button choice = root.Q<Button>("GameChoice" + i);
                if (choice == null) break;
                gameChoiceButtons.Add(choice);
            }
            gamePermissionHint = root.Q<Label>("GamePermissionHint");
            startGameButton = root.Q<Button>("StartGameButton");
            sandboxExitButton = root.Q<Button>("SandboxExitButton");
            sandboxResetButton = root.Q<Button>("SandboxResetButton");
            sandboxSpeedLabel = root.Q<Label>("SandboxSpeedLabel");
            sandboxFinishedLabel = root.Q<Label>("SandboxFinishedLabel");

            scanStatusLabel = root.Q<Label>("ScanStatusLabel");
            doneScanningButton = root.Q<Button>("DoneScanningButton");
            countdownLabel = root.Q<Label>("CountdownLabel");

            hudScoreLabel = root.Q<Label>("HudScoreLabel");
            hudComboLabel = root.Q<Label>("HudComboLabel");
            hudTimerLabel = root.Q<Label>("HudTimerLabel");
            hudTimerBarFill = root.Q<VisualElement>("HudTimerBarFill");
            hudCrosshair = root.Q<VisualElement>("HudCrosshair");
            hudPhaseLabel = root.Q<Label>("HudPhaseLabel");
            hudPowerUpLabel = root.Q<Label>("HudPowerUpLabel");
            fireButton = root.Q<Button>("FireButton");

            resultsTitleLabel = root.Q<Label>("ResultsTitleLabel");
            resultsScoresLabel = root.Q<Label>("ResultsScoresLabel");

            BindSandboxControls();

            // The pencil is a real button in the icon gutter; it only focuses the name field.
            editNameButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                FocusPlayerNameFieldAtEnd();
            });

            // Bind buttons
            roomCodeButton?.RegisterCallback<ClickEvent>(_ =>
            {
                CopyRoomCodeToClipboard();
            });

            gameSelectButton?.RegisterCallback<ClickEvent>(_ =>
            {
                if (gameManager == null || !gameManager.Session.IsHost) return;
                PlayClick();
                SetGameListOpen(!gameListOpen);
            });

            for (int i = 0; i < gameChoiceButtons.Count; i++)
            {
                int choiceIndex = i;
                gameChoiceButtons[i].RegisterCallback<ClickEvent>(_ =>
                {
                    if (choiceIndex < 0 || choiceIndex >= lobbyGames.Count) return;
                    PlayClick();
                    gameManager?.SelectGame(lobbyGames[choiceIndex].GameId);
                    SetGameListOpen(false);
                });
            }

            sandboxResetButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                FindAnyObjectByType<ARParty.Games.RCSprint.RCSprintSandboxHost>()?.ResetCar();
                Show(sandboxFinishedLabel, false);
            });

            root.Q<Button>("JoinRoomButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                string inlineCode = homeJoinCodeField != null ? homeJoinCodeField.value : "";
                if (!string.IsNullOrWhiteSpace(inlineCode))
                {
                    SavePlayerName();
                    Show(joinCodePopup, false);
                    gameManager?.EnterLobby(GetPlayerName());
                    gameManager?.JoinParty(inlineCode.Trim());
                    return;
                }
                Show(joinCodePopup, true);
                joinCodeField?.Focus();
            });
            root.Q<Button>("HostRoomButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                SavePlayerName();
                gameManager?.BeginRoomScanOnly();
            });
            root.Q<Button>("QuickScanButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                SavePlayerName();
                gameManager?.BeginRoomScanOnly();
            });
            root.Q<Button>("JoinCancelButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                Show(joinCodePopup, false);
            });
            root.Q<Button>("JoinConfirmButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                string code = joinCodeField != null ? joinCodeField.value : "";
                if (string.IsNullOrWhiteSpace(code)) return;
                SavePlayerName();
                Show(joinCodePopup, false);
                gameManager?.EnterLobby(GetPlayerName());
                gameManager?.JoinParty(code.Trim());
            });
            root.Q<Button>("LobbyLeaveButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.ReturnToHome();
            });
            root.Q<Button>("RescanRoomButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.BeginRoomScanOnly();
            });
            startGameButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.StartSelectedGame();
            });
            sandboxExitButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.ReturnToLobby();
            });
            doneScanningButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.FinishScanAndEnterLobby();
            });
            root.Q<Button>("ScanBackButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                if (gameManager != null && gameManager.HasScannedRoom) gameManager.ReturnToLobby();
                else gameManager?.ReturnToHome();
            });
            root.Q<Button>("HudExitButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.ReturnToLobby();
            });
            fireButton?.RegisterCallback<ClickEvent>(_ =>
            {
                if (bubbleShooter == null) bubbleShooter = FindAnyObjectByType<BubbleRainController>();
                bubbleShooter?.FireFromCrosshair();
            });
            root.Q<Button>("RematchButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.Rematch();
            });
            root.Q<Button>("ResultsLobbyButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                gameManager?.ReturnToLobby();
            });

            SetupGameDropdown();
        }

        private void ConfigureTextInput(TextField field, string placeholder)
        {
            if (field == null) return;

            field.textEdition.placeholder = placeholder;
            field.textEdition.hidePlaceholderOnFocus = false;
            field.textEdition.isReadOnly = false;

            // Caret and selection colours are set through the Unity USS custom properties
            // (--unity-cursor-color / --unity-selection-color) in ARPartyTheme.uss.
            VisualElement wrapper = field.parent;
            if (wrapper != null)
            {
                field.RegisterCallback<FocusInEvent>(_ => wrapper.AddToClassList("is-focused"));
                field.RegisterCallback<FocusOutEvent>(_ => wrapper.RemoveFromClassList("is-focused"));
            }

            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;

                if (field == joinCodeField)
                {
                    string code = joinCodeField.value;
                    if (string.IsNullOrWhiteSpace(code)) return;
                    SavePlayerName();
                    Show(joinCodePopup, false);
                    gameManager?.EnterLobby(GetPlayerName());
                    gameManager?.JoinParty(code.Trim());
                }
                else if (field == playerNameField)
                {
                    SavePlayerName();
                    field.Blur();
                }

                evt.StopPropagation();
            });
        }

        private void FocusPlayerNameFieldAtEnd()
        {
            if (playerNameField == null) return;

            playerNameField.Focus();
            int length = playerNameField.value != null ? playerNameField.value.Length : 0;
            if (playerNameField.textSelection != null)
            {
                playerNameField.textSelection.selectIndex = length;
                playerNameField.textSelection.cursorIndex = length;
            }
        }

        private void SetupGameDropdown()
        {
            MiniGameDescriptor[] games = GameCatalog.GetLobbyGames();
            lobbyGames.Clear();
            for (int i = 0; i < games.Length; i++)
            {
                lobbyGames.Add(games[i]);
            }

            SetGameListOpen(false);
        }

        private void SetGameListOpen(bool open)
        {
            gameListOpen = open;
            Show(gameListPopup, open);
            gameSelectButton?.EnableInClassList("is-open", open);
        }

        private void SyncGameUi(PartySessionState session)
        {
            MiniGameDescriptor selected = GameCatalog.FindById(session.SelectedGameId);
            if (gameNameLabel != null) gameNameLabel.text = selected.DisplayName;

            if (gameIcon != null)
            {
                gameIcon.EnableInClassList("is-rcsprint",
                    selected.GameId == GameCatalog.RCSprintId);
            }

            for (int i = 0; i < gameChoiceButtons.Count; i++)
            {
                if (i >= lobbyGames.Count)
                {
                    Show(gameChoiceButtons[i], false);
                    continue;
                }

                MiniGameDescriptor d = lobbyGames[i];
                Button button = gameChoiceButtons[i];
                Label label = button.Q<Label>("GameChoiceLabel" + i);
                if (label != null) label.text = d.DisplayName;
                button.EnableInClassList("is-selected", d.GameId == selected.GameId);

                // Per-game icon inside each choice row.
                VisualElement icon = button.Q<VisualElement>(className: "game-icon");
                if (icon != null)
                {
                    icon.EnableInClassList("is-rcsprint", d.GameId == GameCatalog.RCSprintId);
                }
            }
        }

        private void CopyRoomCodeToClipboard()
        {
            if (gameManager == null) return;
            PartySessionState session = gameManager.Session;
            if (!session.IsInRoom) return;

            PlayClick();
            string code = session.RoomCode;
            GUIUtility.systemCopyBuffer = code;

            // Brief "Copied" feedback, then restore the code text.
            if (roomCodeLabel != null) roomCodeLabel.text = "Copied";
            roomCodeButton?.AddToClassList("is-copied");
            copiedFeedbackUntil = Time.unscaledTime + 1.1f;
        }

        private void BindSandboxControls()
        {
            if (rcControlsHost == null) return;

            rcControlsHost.Clear();
            VisualTreeAsset template = Resources.Load<VisualTreeAsset>(ControlsResourceName);
            if (template == null) return;

            TemplateContainer instance = template.Instantiate();
            instance.AddToClassList("rc-controls-template");
            rcControlsHost.Add(instance);
            rcControlsView = new RCCarControlsView(instance);
            rcControlsView.SetVisible(false);
            lastSandboxSafeArea = default;
        }

        private void UnbindSandboxControls()
        {
            if (rcControlsView != null)
            {
                rcControlsView.Dispose();
                rcControlsView = null;
            }

            rcControlsHost?.Clear();
        }

        private void ApplySandboxSafeArea(bool force)
        {
            if (sandboxScreen == null) return;
            Rect safeArea = Screen.safeArea;
            if (!force && safeArea == lastSandboxSafeArea &&
                Screen.width == lastSandboxScreenWidth && Screen.height == lastSandboxScreenHeight)
            {
                return;
            }

            lastSandboxSafeArea = safeArea;
            lastSandboxScreenWidth = Screen.width;
            lastSandboxScreenHeight = Screen.height;
            SafeAreaPadding padding = SafeAreaLayout.Calculate(safeArea, Screen.width, Screen.height,
                sandboxScreen.resolvedStyle.width, sandboxScreen.resolvedStyle.height);
            sandboxScreen.style.paddingLeft = Mathf.Max(18f, padding.Left);
            sandboxScreen.style.paddingRight = Mathf.Max(18f, padding.Right);
            sandboxScreen.style.paddingTop = Mathf.Max(20f, padding.Top);
            sandboxScreen.style.paddingBottom = Mathf.Max(18f, padding.Bottom);
        }

        private void Update()
        {
            if (gameManager == null) return;

            // Restore the room code after the brief "Copied" feedback.
            if (copiedFeedbackUntil > 0f && Time.unscaledTime >= copiedFeedbackUntil)
            {
                copiedFeedbackUntil = 0f;
                roomCodeButton?.RemoveFromClassList("is-copied");
                if (roomCodeLabel != null && gameManager.Session.IsInRoom)
                {
                    roomCodeLabel.text = gameManager.Session.RoomCode;
                }
            }

            if (gameManager.CurrentState == MatchState.Aligning)
            {
                UpdateScanningUi();
                return;
            }

            if (gameManager.CurrentState == MatchState.Sandbox)
            {
                ApplySandboxSafeArea(false);
                rcControlsView?.Poll();

                if (sandboxHost == null)
                {
                    sandboxHost = FindAnyObjectByType<ARParty.Games.RCSprint.RCSprintSandboxHost>();
                }

                if (sandboxHost != null)
                {
                    if (sandboxSpeedLabel != null)
                    {
                        sandboxSpeedLabel.text = sandboxHost.SpeedMetresPerSecond.ToString("0.0");
                    }

                    Show(sandboxFinishedLabel, sandboxHost.Finished);
                }

                return;
            }

            if (gameManager.CurrentState != MatchState.Playing && gameManager.CurrentState != MatchState.Fever)
            {
                return;
            }

            if (bubbleShooter == null) bubbleShooter = FindAnyObjectByType<BubbleRainController>();
            if (bubbleShooter == null) return;

            if (hudCrosshair != null)
            {
                if (bubbleShooter.IsJammed)
                {
                    hudCrosshair.style.unityBackgroundImageTintColor = new StyleColor(PlatformPalette.AccentCoral);
                    hudCrosshair.style.scale = new StyleScale(new Vector2(0.9f, 0.9f));
                }
                else if (bubbleShooter.IsAimingAtBubble)
                {
                    Color lockCol = bubbleShooter.AimedBubbleType switch
                    {
                        BubbleType.Golden => PlatformPalette.GoldStar,
                        BubbleType.Hazard => PlatformPalette.AccentCoral,
                        BubbleType.WideBlast => new Color32(192, 132, 252, 255),
                        _ => PlatformPalette.Cyan
                    };
                    hudCrosshair.style.unityBackgroundImageTintColor = new StyleColor(lockCol);
                    float pulse = 1.08f + Mathf.Sin(Time.time * 12f) * 0.04f;
                    hudCrosshair.style.scale = new StyleScale(new Vector2(pulse, pulse));
                }
                else
                {
                    hudCrosshair.style.unityBackgroundImageTintColor = new StyleColor(new Color(1f, 1f, 1f, 0.9f));
                    hudCrosshair.style.scale = new StyleScale(Vector2.one);
                }
            }

            if (fireButton != null)
            {
                fireButton.EnableInClassList("fire-button-jammed", bubbleShooter.IsJammed);
                fireButton.text = bubbleShooter.IsJammed ? "JAM!" : "FIRE";
            }

            if (hudPhaseLabel != null)
            {
                hudPhaseLabel.text = bubbleShooter.CurrentRoundLabel;
                hudPhaseLabel.style.color = bubbleShooter.CurrentRound switch
                {
                    2 => new StyleColor(PlatformPalette.Cyan),
                    3 => new StyleColor(PlatformPalette.GoldStar),
                    _ => new StyleColor(PlatformPalette.White)
                };
            }

            if (hudPowerUpLabel != null)
            {
                bool activeWide = bubbleShooter.WideBlastRemaining > 0f;
                Show(hudPowerUpLabel, activeWide);
                if (activeWide)
                {
                    hudPowerUpLabel.text = $"WIDE  {Mathf.CeilToInt(bubbleShooter.WideBlastRemaining)}s";
                }
            }
        }

        private void HandleStateChanged(MatchState state)
        {
            Show(backdrop, state == MatchState.Home || state == MatchState.Lobby || state == MatchState.Results || state == MatchState.Sandbox);
            Show(homeScreen, state == MatchState.Home);
            Show(lobbyScreen, state == MatchState.Lobby);
            Show(scanScreen, state == MatchState.Aligning);
            Show(countdownScreen, state == MatchState.Countdown);
            Show(hudScreen, state == MatchState.Playing || state == MatchState.Fever);
            Show(resultsScreen, state == MatchState.Results);
            Show(sandboxScreen, state == MatchState.Sandbox);

            if (state != MatchState.Home) Show(joinCodePopup, false);

            bool inSandbox = state == MatchState.Sandbox;
            rcControlsView?.SetVisible(inSandbox);
            if (inSandbox)
            {
                ApplySandboxSafeArea(true);
                sandboxHost = null;
                Show(sandboxFinishedLabel, false);
            }
            else
            {
                sandboxHost = null;
            }

            if (state == MatchState.Aligning)
            {
                scanElapsedSeconds = 0f;
                if (roomScanner == null) roomScanner = FindAnyObjectByType<RoomPlaneScanner>();
                UpdateScanningUi();
            }

            if (state == MatchState.Lobby) RefreshLobby();
            if (state == MatchState.Results) RefreshResults();
        }

        private void UpdateScanningUi()
        {
            const float minScanSeconds = 5f;
            const int minPlanesRequired = 2;

            scanElapsedSeconds += Time.unscaledDeltaTime;
            int planes = roomScanner != null ? roomScanner.PlaneCount : 0;
            bool meetsMinimum = planes >= minPlanesRequired && scanElapsedSeconds >= minScanSeconds;
            bool allowClick = meetsMinimum || Application.isEditor;

            if (doneScanningButton != null)
            {
                doneScanningButton.SetEnabled(allowClick);
                doneScanningButton.text = meetsMinimum
                    ? "DONE SCANNING"
                    : (Application.isEditor ? "SKIP SCAN (TEST)" : "SCANNING...");
            }

            if (scanStatusLabel != null)
            {
                if (meetsMinimum)
                {
                    scanStatusLabel.text = $"Ready — {planes} surfaces mapped";
                }
                else if (Application.isEditor)
                {
                    scanStatusLabel.text = "No AR camera in Editor — real scan runs on phone";
                }
                else
                {
                    int secsLeft = Mathf.CeilToInt(Mathf.Max(0f, minScanSeconds - scanElapsedSeconds));
                    scanStatusLabel.text = secsLeft > 0
                        ? $"Surfaces: {planes}/{minPlanesRequired}  •  Scan {secsLeft}s more"
                        : $"Surfaces: {planes}/{minPlanesRequired}  •  Move over floor & wall";
                }
            }
        }

        private void HandleTimerChanged(float seconds)
        {
            if (gameManager == null) return;
            if (gameManager.CurrentState == MatchState.Countdown && countdownLabel != null)
            {
                int ceil = Mathf.CeilToInt(seconds);
                countdownLabel.text = ceil > 0 ? ceil.ToString() : "GO!";
            }

            if (hudTimerLabel != null)
            {
                hudTimerLabel.text = $"{Mathf.CeilToInt(Mathf.Max(0f, seconds))}s";
            }

            if (hudTimerBarFill != null)
            {
                MiniGameDescriptor selected = GameCatalog.FindById(gameManager.Session.SelectedGameId);
                float pct = Mathf.Clamp01(seconds / Mathf.Max(1f, selected.RoundSeconds)) * 100f;
                hudTimerBarFill.style.width = Length.Percent(pct);
            }
        }

        private void HandleScoreOrComboChanged(int score, int combo)
        {
            if (hudScoreLabel != null) hudScoreLabel.text = score.ToString();
            if (hudComboLabel != null)
            {
                Show(hudComboLabel, combo > 1);
                hudComboLabel.text = $"x{Mathf.Max(1, combo)}";
            }
        }

        public void ShowPreviewState(string screenName)
        {
            Show(backdrop, screenName != "scan" && screenName != "hud" && screenName != "countdown");
            Show(homeScreen, screenName == "home");
            Show(joinCodePopup, screenName == "join");
            Show(lobbyScreen, screenName == "lobby");
            Show(scanScreen, screenName == "scan");
            Show(countdownScreen, screenName == "countdown");
            Show(hudScreen, screenName == "hud");
            Show(resultsScreen, screenName == "results");
            Show(sandboxScreen, screenName == "sandbox");
            rcControlsView?.SetVisible(screenName == "sandbox");

            if (screenName == "lobby")
            {
                PopulateSampleLobbyRows();
            }
            else if (screenName == "hud")
            {
                PopulateSampleHud();
            }
            else if (screenName == "sandbox")
            {
                ApplySandboxSafeArea(true);
            }
        }

        private void PopulateSampleLobbyRows()
        {
            if (playersHeaderLabel != null) playersHeaderLabel.text = "Players · 2";
            if (roomCodeLabel != null) roomCodeLabel.text = "K7P2";
            if (playersRowsContainer == null) return;
            playersRowsContainer.Clear();
            playersRowsContainer.Add(CreatePlayerRow("Player 1", true, true));
            playersRowsContainer.Add(CreatePlayerRow("Alex", false, false));
        }

        private void PopulateSampleHud()
        {
            if (hudScoreLabel != null) hudScoreLabel.text = "1240";
            if (hudComboLabel != null)
            {
                Show(hudComboLabel, true);
                hudComboLabel.text = "x3";
            }
            if (hudTimerLabel != null) hudTimerLabel.text = "67s";
            if (hudTimerBarFill != null) hudTimerBarFill.style.width = Length.Percent(74f);
        }

        private void RefreshLobby()
        {
            if (gameManager == null) return;
            PartySessionState session = gameManager.Session;

            if (roomCodeLabel != null) roomCodeLabel.text = session.IsInRoom ? session.RoomCode : "-----";
            if (playersHeaderLabel != null) playersHeaderLabel.text = $"Players · {session.Players.Count}";

            if (playersRowsContainer != null)
            {
                playersRowsContainer.Clear();
                for (int i = 0; i < session.Players.Count; i++)
                {
                    PlayerEntry p = session.Players[i];
                    playersRowsContainer.Add(CreatePlayerRow(p.DisplayName, p.IsHost, p.IsAligned));
                }
            }

            bool canControlLobby = session.IsHost;
            SyncGameUi(session);
            gameSelectButton?.SetEnabled(canControlLobby);
            startGameButton?.SetEnabled(canControlLobby);
            if (!canControlLobby) SetGameListOpen(false);
            Show(gamePermissionHint, !canControlLobby);
        }

        private static VisualElement CreatePlayerRow(string displayName, bool isHost, bool isReady)
        {
            var row = new VisualElement();
            row.AddToClassList("player-row");

            var left = new VisualElement();
            left.AddToClassList("player-left");

            var avatar = new VisualElement();
            avatar.AddToClassList("avatar-circle");
            avatar.AddToClassList(isHost ? "avatar-host" : "avatar-guest");

            var nameLbl = new Label(displayName);
            nameLbl.AddToClassList("player-name");

            var roleLbl = new Label(isHost ? "HOST" : "GUEST");
            roleLbl.AddToClassList("role-pill");
            roleLbl.AddToClassList(isHost ? "role-host" : "role-guest");

            left.Add(avatar);
            left.Add(nameLbl);
            left.Add(roleLbl);

            var status = new VisualElement();
            status.AddToClassList("player-status");
            status.AddToClassList(isReady ? "status-ready" : "status-waiting");

            var statusDot = new VisualElement();
            statusDot.AddToClassList("status-dot");

            var statusLbl = new Label(isReady ? "READY" : "WAITING");
            statusLbl.AddToClassList("status-text");

            status.Add(statusDot);
            status.Add(statusLbl);

            row.Add(left);
            row.Add(status);
            return row;
        }

        private void RefreshResults()
        {
            if (gameManager == null) return;
            if (resultsTitleLabel != null)
            {
                resultsTitleLabel.text = $"{gameManager.Session.LocalPlayerName} — {gameManager.LocalScore} PTS";
            }

            if (resultsScoresLabel != null)
            {
                sb.Clear();
                var players = gameManager.Session.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    sb.AppendLine($"{i + 1}. {players[i].DisplayName} — {players[i].Score} pts");
                }
                resultsScoresLabel.text = sb.Length > 0
                    ? sb.ToString().TrimEnd()
                    : $"1. {gameManager.Session.LocalPlayerName} — {gameManager.LocalScore} pts";
            }
        }

        private string GetPlayerName()
        {
            string val = playerNameField != null ? playerNameField.value : "Player 1";
            return string.IsNullOrWhiteSpace(val) ? "Player 1" : val.Trim();
        }

        private void SavePlayerName()
        {
            gameManager?.Session.SetLocalPlayerName(GetPlayerName());
        }

        private void PlayClick()
        {
            gameManager?.Feedback?.PlayClick();
        }

        private static void Show(VisualElement el, bool visible)
        {
            if (el != null) el.EnableInClassList("hidden", !visible);
        }
    }
}
