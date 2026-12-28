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

        // Platform seams: tests replace these with recording fakes; production uses the real APIs.
        private IClipboard clipboard = new SystemClipboard();
        private IShareService shareService;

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
        private Label joinErrorLabel;
        private Button editNameButton;
        private Button roomCodeButton;
        private Label roomCodeLabel;
        private Button shareRoomCodeButton;
        private Label playersHeaderLabel;
        private VisualElement playersRowsContainer;
        private Button gameSelectButton;
        private VisualElement gameIcon;
        private Label gameNameLabel;
        private VisualElement gameListPopup;
        private readonly List<Button> gameChoiceButtons = new List<Button>();
        private Label gamePermissionHint;
        private Button startGameButton, inviteDriver;
        private bool guestShown;
        private Button sandboxExitButton;
        private Button sandboxResetButton;
        private Button sandboxCameraButton;
        private Button sandboxTopCameraButton;
        private Button sandboxMenuButton;
        private Button sandboxRepositionButton;
        private Button sandboxMenuResumeButton;
        private Button sandboxPlaceButton;
        private VisualElement sandboxTopRight;
        private VisualElement sandboxSpeedLayer;
        private VisualElement sandboxPlaceOverlay;
        private Label sandboxPlaceHint;
        private VisualElement sandboxMenuOverlay;
        private Label sandboxCameraLabel;
        private VisualElement sandboxTrackingBanner;
        private Label sandboxTrackingLabel;
        private VisualElement sandboxVirtualCameraBanner;
        private Label sandboxVirtualCameraLabel;
        private Label sandboxSpeedLabel;
        private Label sandboxFinishedLabel;
        private bool sandboxMenuOpen;

        private Label scanStatusLabel;
        private Label scanFloorChip;
        private Label scanWallChip;
        private Label scanElevatedChip;
        private VisualElement scanFloorMeterFill;
        private Label scanTrackingLabel;
        private Label scanCapabilityLabel;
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
        private float portraitPanelMatch = -1f;
        private PanelSettings panelSettings;
        private readonly StringBuilder sb = new StringBuilder(128);

        private void Awake()
        {
            uiDocument = GetComponent<UIDocument>();
            panelSettings = uiDocument != null ? uiDocument.panelSettings : null;
            if (panelSettings != null) portraitPanelMatch = panelSettings.match;
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (roomScanner == null) roomScanner = FindAnyObjectByType<RoomPlaneScanner>();
            if (bubbleShooter == null) bubbleShooter = FindAnyObjectByType<BubbleRainController>();
            if (shareService == null) shareService = new SystemShareService(clipboard);
        }

        /// <summary>Test seam: swap the clipboard implementation (never called by production code).</summary>
        internal void SetClipboard(IClipboard value)
        {
            clipboard = value ?? new SystemClipboard();
            shareService = new SystemShareService(clipboard);
        }

        /// <summary>Test seam: swap the share implementation.</summary>
        internal void SetShareService(IShareService value)
        {
            shareService = value;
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

            Application.deepLinkActivated += HandleDeepLink;
        }

        private void Start()
        {
            // Cold start from a share link (arpartygame://join?code=XXXXX).
            if (!string.IsNullOrEmpty(Application.absoluteURL)) HandleDeepLink(Application.absoluteURL);
        }

        /// <summary>Handles arpartygame://join?code=XXXXX without requiring any web service.</summary>
        private void HandleDeepLink(string url)
        {
            if (!ShareInvite.TryParseRoomCode(url, out string code)) return;
            if (homeJoinCodeField != null) homeJoinCodeField.value = code;
            if (joinCodeField != null) joinCodeField.value = code;
            if (gameManager == null) return;

            if (gameManager.CurrentState == MatchState.Home)
            {
                OpenJoinPopup(code);
            }
            else
            {
                TryJoinWithCode(code);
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
            Application.deepLinkActivated -= HandleDeepLink;
            ApplyHudScale(false);
        }

        /// <summary>
        /// The panel matches width by default (correct for the portrait platform shell). The RC
        /// Sprint HUD is landscape, where matching width would scale every control by the long
        /// edge and make it huge — so gameplay in landscape matches height instead.
        /// </summary>
        private void ApplyHudScale(bool landscapeGameplay)
        {
            if (panelSettings == null) return;
            if (portraitPanelMatch < 0f) portraitPanelMatch = panelSettings.match;
            float target = landscapeGameplay ? 1f : portraitPanelMatch;
            if (!Mathf.Approximately(panelSettings.match, target)) panelSettings.match = target;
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
            joinErrorLabel = root.Q<Label>("JoinErrorLabel");
            editNameButton = root.Q<Button>("EditNameButton");
            ConfigureTextInput(playerNameField, "Your name");
            ConfigureTextInput(homeJoinCodeField, "Room code to join...");
            ConfigureTextInput(joinCodeField, "Room code to join...");

            roomCodeButton = root.Q<Button>("RoomCodeButton");
            roomCodeLabel = root.Q<Label>("RoomCodeLabel");
            shareRoomCodeButton = root.Q<Button>("ShareRoomCodeButton");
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
            inviteDriver = root.Q<Button>("InviteDriver");
            inviteDriver?.RegisterCallback<ClickEvent>(_ => { gameManager.ToggleGuest(); RefreshLobby(); });
            startGameButton = root.Q<Button>("StartGameButton");
            sandboxExitButton = root.Q<Button>("SandboxExitButton");
            sandboxResetButton = root.Q<Button>("SandboxResetButton");
            sandboxCameraButton = root.Q<Button>("SandboxCameraButton");
            sandboxTopCameraButton = root.Q<Button>("SandboxTopCameraButton");
            sandboxMenuButton = root.Q<Button>("SandboxMenuButton");
            sandboxRepositionButton = root.Q<Button>("SandboxRepositionButton");
            sandboxMenuResumeButton = root.Q<Button>("SandboxMenuResumeButton");
            sandboxPlaceButton = root.Q<Button>("SandboxPlaceButton");
            sandboxTopRight = root.Q<VisualElement>("SandboxTopRight");
            sandboxSpeedLayer = root.Q<VisualElement>("SandboxSpeedLayer");
            sandboxPlaceOverlay = root.Q<VisualElement>("SandboxPlaceOverlay");
            sandboxPlaceHint = root.Q<Label>("SandboxPlaceHint");
            sandboxMenuOverlay = root.Q<VisualElement>("SandboxMenuOverlay");
            sandboxCameraLabel = root.Q<Label>("SandboxCameraLabel");
            sandboxTrackingBanner = root.Q<VisualElement>("SandboxTrackingBanner");
            sandboxTrackingLabel = root.Q<Label>("SandboxTrackingLabel");
            sandboxVirtualCameraBanner = root.Q<VisualElement>("SandboxVirtualCameraBanner");
            sandboxVirtualCameraLabel = root.Q<Label>("SandboxVirtualCameraLabel");
            sandboxSpeedLabel = root.Q<Label>("SandboxSpeedLabel");
            sandboxFinishedLabel = root.Q<Label>("SandboxFinishedLabel");

            scanStatusLabel = root.Q<Label>("ScanStatusLabel");
            scanFloorChip = root.Q<Label>("ScanFloorChip");
            scanWallChip = root.Q<Label>("ScanWallChip");
            scanElevatedChip = root.Q<Label>("ScanElevatedChip");
            scanFloorMeterFill = root.Q<VisualElement>("ScanFloorMeterFill");
            scanTrackingLabel = root.Q<Label>("ScanTrackingLabel");
            scanCapabilityLabel = root.Q<Label>("ScanCapabilityLabel");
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

            shareRoomCodeButton?.RegisterCallback<ClickEvent>(_ =>
            {
                ShareRoomCode();
            });

            // Any tap outside the open dropdown (and outside its selector) closes it.
            root.RegisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);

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
                ResolveSandboxHost()?.ResetCar();
                Show(sandboxFinishedLabel, false);
                SetSandboxMenuOpen(false);
            });

            sandboxCameraButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                ResolveSandboxHost()?.CycleCamera();
                UpdateSandboxCameraLabel();
            });

            sandboxTopCameraButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                ResolveSandboxHost()?.CycleCamera();
                UpdateSandboxCameraLabel();
            });

            sandboxMenuButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                SetSandboxMenuOpen(!sandboxMenuOpen);
            });

            sandboxMenuResumeButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                SetSandboxMenuOpen(false);
            });

            sandboxRepositionButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                SetSandboxMenuOpen(false);
                ResolveSandboxHost()?.Recalibrate();
                Show(sandboxFinishedLabel, false);
            });

            sandboxPlaceButton?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                ARParty.Games.RCSprint.RCSprintSandboxHost host = ResolveSandboxHost();
                if (host != null)
                {
                    host.ConfirmPlacement();
                    UpdateSandboxPlacementHint(host);
                }
            });

            root.Q<Button>("JoinRoomButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                string inlineCode = homeJoinCodeField != null ? homeJoinCodeField.value : "";
                if (!string.IsNullOrWhiteSpace(inlineCode))
                {
                    TryJoinWithCode(inlineCode);
                    return;
                }
                OpenJoinPopup(null);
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
                DismissKeyboard();
                Show(joinCodePopup, false);
                ClearJoinError();
            });
            root.Q<Button>("JoinConfirmButton")?.RegisterCallback<ClickEvent>(_ =>
            {
                PlayClick();
                string code = joinCodeField != null ? joinCodeField.value : "";
                TryJoinWithCode(code);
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
                    TryJoinWithCode(joinCodeField.value);
                }
                else if (field == playerNameField)
                {
                    SavePlayerName();
                    field.Blur();
                }

                evt.StopPropagation();
            });
        }

        private ARParty.Games.RCSprint.RCSprintSandboxHost ResolveSandboxHost()
        {
            if (sandboxHost == null)
            {
                sandboxHost = FindAnyObjectByType<ARParty.Games.RCSprint.RCSprintSandboxHost>();
            }
            if (sandboxHost != null && rcControlsView != null)
            {
                sandboxHost.SetInputRouter(rcControlsView.Router);
            }
            return sandboxHost;
        }

        private void SetSandboxMenuOpen(bool open)
        {
            sandboxMenuOpen = open;
            Show(sandboxMenuOverlay, open);
        }

        private void UpdateSandboxCameraLabel()
        {
            ARParty.Games.RCSprint.RCSprintSandboxHost host = ResolveSandboxHost();
            string view = host != null ? host.CameraViewLabel : "AR";
            if (sandboxCameraLabel != null)
            {
                sandboxCameraLabel.text = "CAMERA VIEW · " + view;
            }
            if (sandboxTopCameraButton != null)
            {
                sandboxTopCameraButton.tooltip = "Camera · " + view;
            }

            bool showVirtualBadge = host != null && host.IsARMode && !host.IsPlacing &&
                                    !host.IsTrackingLost && host.Sandbox != null &&
                                    host.Sandbox.IsVirtualViewActive;
            if (sandboxVirtualCameraBanner != null)
            {
                Show(sandboxVirtualCameraBanner, showVirtualBadge);
            }
            if (sandboxVirtualCameraLabel != null)
            {
                sandboxVirtualCameraLabel.text = view;
            }
        }

        private void UpdateSandboxPlacementHint(ARParty.Games.RCSprint.RCSprintSandboxHost host)
        {
            if (sandboxPlaceHint != null && host != null)
            {
                sandboxPlaceHint.text = host.PlacementHint;
            }
        }

        private void OpenJoinPopup(string presetCode)
        {
            ClearJoinError();
            Show(joinCodePopup, true);
            if (joinCodeField != null)
            {
                joinCodeField.value = string.IsNullOrEmpty(presetCode)
                    ? ""
                    : presetCode.Trim().ToUpperInvariant();
                joinCodeField.Focus();
            }
        }

        /// <summary>
        /// Joins only when a real, available session matches the code. Failures keep the
        /// popup open and show the reason instead of entering a fake lobby.
        /// </summary>
        private bool TryJoinWithCode(string rawCode)
        {
            if (gameManager == null) return false;
            SavePlayerName();

            string code = rawCode != null ? rawCode.Trim().ToUpperInvariant() : "";
            if (code.Length == 0)
            {
                ShowJoinError("Enter a room code");
                return false;
            }

            if (!gameManager.JoinParty(code))
            {
                ShowJoinError(gameManager.Session.StatusMessage);
                if (joinCodePopup != null && joinCodePopup.ClassListContains("hidden"))
                {
                    OpenJoinPopup(code);
                    ShowJoinError(gameManager.Session.StatusMessage);
                }
                joinCodeField?.Focus();
                return false;
            }

            DismissKeyboard();
            ClearJoinError();
            Show(joinCodePopup, false);
            gameManager.EnterLobby(GetPlayerName());
            return true;
        }

        private void ShowJoinError(string message)
        {
            if (joinErrorLabel == null) return;
            joinErrorLabel.text = string.IsNullOrEmpty(message) ? "Could not join that room" : message;
            Show(joinErrorLabel, true);
        }

        private void ClearJoinError()
        {
            if (joinErrorLabel == null) return;
            joinErrorLabel.text = "";
            Show(joinErrorLabel, false);
        }

        /// <summary>Dismisses the mobile soft keyboard by releasing focus from every text field.</summary>
        private void DismissKeyboard()
        {
            playerNameField?.Blur();
            homeJoinCodeField?.Blur();
            joinCodeField?.Blur();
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

        private void OnRootPointerDown(PointerDownEvent evt)
        {
            if (!gameListOpen) return;
            var target = evt.target as VisualElement;
            if (target == null) return;
            if (IsSelfOrDescendant(gameSelectButton, target) || IsSelfOrDescendant(gameListPopup, target)) return;
            SetGameListOpen(false);
        }

        private static bool IsSelfOrDescendant(VisualElement ancestor, VisualElement element)
        {
            if (ancestor == null || element == null) return false;
            for (VisualElement node = element; node != null; node = node.parent)
            {
                if (ReferenceEquals(node, ancestor)) return true;
            }
            return false;
        }

        private void CopyRoomCodeToClipboard()
        {
            if (gameManager == null) return;
            PartySessionState session = gameManager.Session;
            if (!session.IsInRoom) return;

            PlayClick();
            string code = session.RoomCode;
            clipboard.SetText(code);
            ShowCopiedFeedback();
        }

        private void ShareRoomCode()
        {
            if (gameManager == null) return;
            PartySessionState session = gameManager.Session;
            if (!session.IsInRoom) return;

            PlayClick();
            string code = session.RoomCode;
            string message = ShareInvite.BuildShareMessage(code);
            if (shareService == null) shareService = new SystemShareService(clipboard);

            // On devices (or Editor) without a share sheet the invite still lands on the clipboard.
            bool shared = shareService != null && shareService.IsSupported && shareService.Share("AR Party", message);
            if (!shared)
            {
                clipboard.SetText(message);
                ShowCopiedFeedback();
            }
        }

        private void ShowCopiedFeedback()
        {
            if (roomCodeLabel != null) roomCodeLabel.text = "Copied";
            roomCodeButton?.AddToClassList("is-copied");
            shareRoomCodeButton?.AddToClassList("is-copied");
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
            // The template root spans the full screen; it must never intercept taps meant
            // for the top bar, placement panel or pause menu.
            instance.pickingMode = PickingMode.Ignore;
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

            if (gameManager.CurrentState == MatchState.Lobby && guestShown != gameManager.GuestPresent) RefreshLobby();
            // Restore the room code after the brief "Copied" feedback.
            if (copiedFeedbackUntil > 0f && Time.unscaledTime >= copiedFeedbackUntil)
            {
                copiedFeedbackUntil = 0f;
                roomCodeButton?.RemoveFromClassList("is-copied");
                shareRoomCodeButton?.RemoveFromClassList("is-copied");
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

                ResolveSandboxHost();

                if (sandboxHost != null)
                {
                    bool placing = sandboxHost.IsPlacing;
                    bool arMode = sandboxHost.IsARMode;
                    bool trackingLost = sandboxHost.IsTrackingLost;

                    if (placing && sandboxMenuOpen) SetSandboxMenuOpen(false);
                    bool menuOpen = sandboxMenuOpen && !placing && !trackingLost;
                    bool controlsVisible = !placing && !trackingLost && !menuOpen;
                    sandboxHost.MenuPaused = menuOpen;

                    Show(sandboxPlaceOverlay, placing);
                    Show(sandboxTrackingBanner, arMode && trackingLost && !placing);
                    Show(sandboxTopRight, !placing);
                    Show(sandboxSpeedLayer, !placing && !trackingLost);
                    Show(sandboxMenuOverlay, menuOpen);
                    Show(sandboxRepositionButton, arMode);
                    Show(sandboxCameraButton, sandboxHost.SupportsCameraSwitch);
                    Show(sandboxTopCameraButton, sandboxHost.SupportsCameraSwitch);
                    Show(rcControlsHost, controlsVisible);

                    if (sandboxTrackingLabel != null) sandboxTrackingLabel.text = sandboxHost.TrackingMessage;
                    if (sandboxPlaceHint != null) sandboxPlaceHint.text = sandboxHost.PlacementHint;
                    if (sandboxPlaceButton != null) sandboxPlaceButton.SetEnabled(true);
                    UpdateSandboxCameraLabel();

                    rcControlsView?.SetVisible(controlsVisible);
                    rcControlsView?.Poll();

                    if (sandboxSpeedLabel != null)
                    {
                        sandboxSpeedLabel.text = sandboxHost.SpeedMetresPerSecond.ToString("0.0");
                    }

                    Show(sandboxFinishedLabel, sandboxHost.Finished && !placing);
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
            // Sandbox is live 3D gameplay: the platform backdrop must stay hidden or it
            // paints over the race world.
            Show(backdrop, state == MatchState.Home || state == MatchState.Lobby || state == MatchState.Results);
            Show(homeScreen, state == MatchState.Home);
            Show(lobbyScreen, state == MatchState.Lobby);
            Show(scanScreen, state == MatchState.Aligning);
            Show(countdownScreen, state == MatchState.Countdown);
            Show(hudScreen, state == MatchState.Playing || state == MatchState.Fever);
            Show(resultsScreen, state == MatchState.Results);
            Show(sandboxScreen, state == MatchState.Sandbox);

            if (state != MatchState.Home) Show(joinCodePopup, false);

            bool inSandbox = state == MatchState.Sandbox;
            ApplyHudScale(inSandbox);
            rcControlsView?.SetVisible(inSandbox);
            sandboxMenuOpen = false;
            if (!inSandbox) rcControlsView?.SetVisible(false);
            Show(rcControlsHost, false);
            Show(sandboxMenuOverlay, false);
            if (inSandbox)
            {
                ApplySandboxSafeArea(true);
                sandboxHost = null;
                ResolveSandboxHost();
                UpdateSandboxCameraLabel();
                Show(sandboxFinishedLabel, false);
                Show(sandboxPlaceOverlay, false);
                Show(sandboxTrackingBanner, false);
                Show(sandboxVirtualCameraBanner, false);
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
            const float minScanSeconds = 4f;
            const float targetFloorArea = 1.2f;

            scanElapsedSeconds += Time.unscaledDeltaTime;
            int floors = roomScanner != null ? roomScanner.FloorCount : 0;
            int walls = roomScanner != null ? roomScanner.WallCount : 0;
            int elevated = roomScanner != null ? roomScanner.ElevatedCount : 0;
            float area = roomScanner != null ? roomScanner.FloorAreaSquareMetres : 0f;
            bool tracking = roomScanner == null || roomScanner.IsTracking;
            bool meetsMinimum = floors > 0 && area >= 0.45f && scanElapsedSeconds >= minScanSeconds;
            bool allowClick = meetsMinimum || Application.isEditor;

            if (scanFloorChip != null)
            {
                scanFloorChip.text = $"FLOOR {floors}";
                scanFloorChip.EnableInClassList("is-detected", floors > 0);
            }
            if (scanWallChip != null)
            {
                scanWallChip.text = $"WALLS {walls}";
                scanWallChip.EnableInClassList("is-detected", walls > 0);
            }
            if (scanElevatedChip != null)
            {
                scanElevatedChip.text = $"TABLES {elevated}";
                scanElevatedChip.EnableInClassList("is-detected", elevated > 0);
            }
            if (scanFloorMeterFill != null)
            {
                float pct = Mathf.Clamp01(area / targetFloorArea) * 100f;
                scanFloorMeterFill.style.width = Length.Percent(pct);
            }
            if (scanTrackingLabel != null && roomScanner != null)
            {
                scanTrackingLabel.text = roomScanner.TrackingStatusMessage;
                scanTrackingLabel.EnableInClassList("is-warning",
                    !roomScanner.IsTracking || roomScanner.IsLowLight);
            }
            if (scanCapabilityLabel != null && roomScanner != null)
            {
                scanCapabilityLabel.text = roomScanner.CapabilitySummary;
            }

            if (doneScanningButton != null)
            {
                doneScanningButton.SetEnabled(allowClick);
                doneScanningButton.text = meetsMinimum
                    ? "DONE SCANNING"
                    : (Application.isEditor ? "SKIP SCAN (TEST)" : "SCANNING...");
            }

            if (scanStatusLabel != null)
            {
                if (Application.isEditor)
                {
                    scanStatusLabel.text = "No AR camera in Editor — real scan runs on phone";
                }
                else if (roomScanner != null && !tracking && scanElapsedSeconds > 1.5f)
                {
                    scanStatusLabel.text = roomScanner.TrackingStatusMessage;
                }
                else if (meetsMinimum)
                {
                    scanStatusLabel.text = $"Ready — {floors} floor · {area:0.0} m²";
                }
                else
                {
                    int secsLeft = Mathf.CeilToInt(Mathf.Max(0f, minScanSeconds - scanElapsedSeconds));
                    scanStatusLabel.text = floors == 0
                        ? (secsLeft > 0 ? $"Sweep slowly over the floor · {secsLeft}s" : "Sweep slowly over the floor")
                        : (area < 0.45f
                            ? "Floor found — keep sweeping"
                            : (secsLeft > 0 ? $"Mapping room · {secsLeft}s" : "Keep sweeping to map more floor"));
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
            bool sandboxPreview = screenName == "sandbox";
            ApplyHudScale(sandboxPreview);
            if (sandboxPreview) ApplySandboxSafeArea(true);
            Show(sandboxScreen, sandboxPreview);
            Show(sandboxMenuOverlay, false);
            Show(sandboxPlaceOverlay, false);
            Show(sandboxTrackingBanner, false);
            Show(sandboxTopRight, sandboxPreview);
            Show(sandboxSpeedLayer, sandboxPreview);
            Show(rcControlsHost, sandboxPreview);
            rcControlsView?.SetVisible(sandboxPreview);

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
            guestShown = gameManager.GuestPresent;
            if (inviteDriver != null)
            {
                Show(inviteDriver,session.IsHost && session.SelectedGameId == GameCatalog.RCSprintId);
                inviteDriver.text = guestShown ? "Driver connected · Disconnect" : gameManager.GuestStatus;
            }
            if (playersHeaderLabel != null) playersHeaderLabel.text = $"Players · {session.Players.Count + (guestShown ? 1 : 0)}";

            if (playersRowsContainer != null)
            {
                playersRowsContainer.Clear();
                for (int i = 0; i < session.Players.Count; i++)
                {
                    PlayerEntry p = session.Players[i];
                    playersRowsContainer.Add(CreatePlayerRow(p.DisplayName, p.IsHost, p.IsAligned));
                }
                if (guestShown) playersRowsContainer.Add(CreatePlayerRow("Wi-Fi driver",false,true));
            }

            bool canControlLobby = session.IsHost;
            SyncGameUi(session);
            bool inRoom = session.IsInRoom;
            roomCodeButton?.SetEnabled(inRoom);
            shareRoomCodeButton?.SetEnabled(inRoom);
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
