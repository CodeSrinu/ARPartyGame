using System.Collections.Generic;
using System.Text;
using ARParty.Core.AR;
using ARParty.Core.GameFlow;
using ARParty.Games.BubbleRain;
using UnityEngine;
using UnityEngine.UIElements;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Modern UI Toolkit controller driving Home (v3), Join Popup, Lobby (v4),
    /// Room Scan overlay, Countdown, Bubble Rain HUD, and Results.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ARPartyUIToolkitController : MonoBehaviour
    {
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

        private TextField playerNameField;
        private TextField homeJoinCodeField;
        private TextField joinCodeField;
        private Label roomCodeLabel;
        private Label playersHeaderLabel;
        private VisualElement playersRowsContainer;
        private DropdownField gameDropdown;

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

            playerNameField = root.Q<TextField>("PlayerNameField");
            homeJoinCodeField = root.Q<TextField>("HomeJoinCodeField");
            joinCodeField = root.Q<TextField>("JoinCodeField");
            if (playerNameField != null) playerNameField.textEdition.placeholder = "Your name";
            if (homeJoinCodeField != null) homeJoinCodeField.textEdition.placeholder = "Room code to join...";
            if (joinCodeField != null) joinCodeField.textEdition.placeholder = "Room code to join...";
            roomCodeLabel = root.Q<Label>("RoomCodeLabel");
            playersHeaderLabel = root.Q<Label>("PlayersHeaderLabel");
            playersRowsContainer = root.Q<VisualElement>("PlayersRowsContainer");
            gameDropdown = root.Q<DropdownField>("GameDropdown");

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

            // Bind buttons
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
            root.Q<Button>("StartGameButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                if (gameManager != null && gameManager.HasScannedRoom) gameManager.BeginCountdown();
                else gameManager?.BeginRoomScanOnly();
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

            if (gameDropdown != null)
            {
                MiniGameDescriptor[] games = GameCatalog.GetGames();
                var choices = new List<string>(games.Length);
                for (int i = 0; i < games.Length; i++)
                {
                    MiniGameDescriptor d = games[i];
                    choices.Add(d.IsAvailable ? $"{d.DisplayName}  •  {d.RoundSeconds}s" : $"{d.DisplayName}  (Soon)");
                }
                gameDropdown.choices = choices;
                gameDropdown.index = 0;
                gameDropdown.RegisterValueChangedCallback(evt =>
                {
                    PlayClick();
                    int idx = gameDropdown.index;
                    if (idx >= 0 && idx < games.Length) gameManager?.SelectGame(games[idx].GameId);
                });
            }
        }

        private void Update()
        {
            if (gameManager == null) return;

            if (gameManager.CurrentState == MatchState.Aligning)
            {
                UpdateScanningUi();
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
            Show(backdrop, state == MatchState.Home || state == MatchState.Lobby || state == MatchState.Results);
            Show(homeScreen, state == MatchState.Home);
            Show(lobbyScreen, state == MatchState.Lobby);
            Show(scanScreen, state == MatchState.Aligning);
            Show(countdownScreen, state == MatchState.Countdown);
            Show(hudScreen, state == MatchState.Playing || state == MatchState.Fever);
            Show(resultsScreen, state == MatchState.Results);

            if (state != MatchState.Home) Show(joinCodePopup, false);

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

            if (screenName == "lobby")
            {
                PopulateSampleLobbyRows();
            }
            else if (screenName == "hud")
            {
                PopulateSampleHud();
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
