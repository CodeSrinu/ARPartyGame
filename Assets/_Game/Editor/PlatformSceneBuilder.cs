using System.IO;
using ARParty.Core.AR;
using ARParty.Core.Feedback;
using ARParty.Core.GameFlow;
using ARParty.Core.UI;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;

namespace ARParty.EditorTools
{
    public static class PlatformSceneBuilder
    {
        public const string PlatformScenePath = "Assets/_Game/Scenes/Platform.unity";

        [MenuItem("ARParty/Build Platform Scene")]
        public static void BuildPlatformScene()
        {
            EnsureFolders();
            EnsureTmpEssentials();
            SimpleUiSprites.EnsureAll();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // AR Session & XR Origin (shared camera + marker origin root)
            var arSessionGo = new GameObject("AR Session");
            arSessionGo.AddComponent<ARSession>();
            arSessionGo.AddComponent<ARInputManager>();

            var xrOriginGo = new GameObject("XR Origin");
            var xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            var trackedImageManager = xrOriginGo.AddComponent<ARTrackedImageManager>();
            trackedImageManager.enabled = false;
            var planeManager = xrOriginGo.AddComponent<ARPlaneManager>();
            planeManager.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal | UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Vertical;
            planeManager.planePrefab = EnsureTrackedPlanePrefab();
            planeManager.enabled = false;

            var pointCloudManager = xrOriginGo.AddComponent<ARPointCloudManager>();
            pointCloudManager.pointCloudPrefab = EnsureFeaturePointCloudPrefab();
            pointCloudManager.enabled = false;

            var cameraOffsetGo = new GameObject("Camera Offset");
            cameraOffsetGo.transform.SetParent(xrOriginGo.transform, false);
            xrOrigin.CameraFloorOffsetObject = cameraOffsetGo;

            var arCameraGo = new GameObject("Main Camera");
            arCameraGo.tag = "MainCamera";
            arCameraGo.transform.SetParent(cameraOffsetGo.transform, false);
            arCameraGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var arCamera = arCameraGo.AddComponent<Camera>();
            arCamera.clearFlags = CameraClearFlags.SolidColor;
            arCamera.backgroundColor = PlatformPalette.Backdrop;
            arCamera.nearClipPlane = 0.05f;
            arCamera.farClipPlane = 50f;
            arCameraGo.AddComponent<AudioListener>();
            arCameraGo.AddComponent<ARCameraManager>();
            arCameraGo.AddComponent<ARCameraBackground>();
            var occlusion = arCameraGo.AddComponent<AROcclusionManager>();
            // ARCore depth is not needed for flat-floor plane placement and can crash natively
            // on some devices (libarcore_c.so ms_depth SIGSEGV). Keep all depth streams off.
            occlusion.requestedEnvironmentDepthMode = UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Disabled;
            occlusion.requestedHumanStencilMode = UnityEngine.XR.ARSubsystems.HumanSegmentationStencilMode.Disabled;
            occlusion.requestedHumanDepthMode = UnityEngine.XR.ARSubsystems.HumanSegmentationDepthMode.Disabled;
            occlusion.enabled = false;
            var poseDriver = arCameraGo.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            var posAction = new UnityEngine.InputSystem.InputAction("Position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            posAction.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotAction = new UnityEngine.InputSystem.InputAction("Rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rotAction.AddBinding("<HandheldARInputDevice>/deviceRotation");
            poseDriver.positionInput = new UnityEngine.InputSystem.InputActionProperty(posAction);
            poseDriver.rotationInput = new UnityEngine.InputSystem.InputActionProperty(rotAction);
            xrOrigin.Camera = arCamera;

            var sharedOriginGo = new GameObject("SharedOrigin");
            sharedOriginGo.transform.position = new Vector3(0f, 0f, 2.5f);

            // Core Platform Managers
            var platformRoot = new GameObject("Platform");

            var originProvidersGo = new GameObject("OriginProviders");
            originProvidersGo.transform.SetParent(platformRoot.transform, false);
            var markerOrigin = originProvidersGo.AddComponent<MarkerOriginProvider>();
            SetObjectRef(markerOrigin, "trackedImageManager", trackedImageManager);
            SetObjectRef(markerOrigin, "originTransform", sharedOriginGo.transform);

            var simulatedOrigin = originProvidersGo.AddComponent<SimulatedOriginProvider>();
            SetObjectRef(simulatedOrigin, "originTransform", sharedOriginGo.transform);

            var roomScanner = originProvidersGo.AddComponent<RoomPlaneScanner>();
            SetObjectRef(roomScanner, "planeManager", planeManager);
            SetObjectRef(roomScanner, "pointCloudManager", pointCloudManager);

            var feedbackGo = new GameObject("FeedbackService");
            feedbackGo.transform.SetParent(platformRoot.transform, false);
            var feedback = feedbackGo.AddComponent<FeedbackService>();
            var fbSo = new SerializedObject(feedback);
            fbSo.FindProperty("clickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/ui_click.wav");
            var fbPops = fbSo.FindProperty("popClips");
            fbPops.arraySize = 2;
            fbPops.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/bubble_pop_1.wav");
            fbPops.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/bubble_pop_2.wav");
            fbSo.FindProperty("groundSplashClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/ground_splash.wav");
            fbSo.FindProperty("chimeClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/golden_chime.wav");
            fbSo.FindProperty("buzzerClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/hazard_buzzer.wav");
            fbSo.ApplyModifiedPropertiesWithoutUndo();

            var gameManagerGo = new GameObject("GameManager");
            gameManagerGo.transform.SetParent(platformRoot.transform, false);
            var gameManager = gameManagerGo.AddComponent<GameManager>();
            // Use MarkerOriginProvider as primary, SimulatedOriginProvider as fallback for Editor play testing.
            SetObjectRef(gameManager, "originProviderBehaviour", markerOrigin);
            SetObjectRef(gameManager, "simulatedOriginFallback", simulatedOrigin);
            SetObjectRef(gameManager, "roomScanner", roomScanner);
            SetObjectRef(gameManager, "feedbackService", feedback);

            // Placeholder root where mini-games will attach in M1+
            var miniGamesRoot = new GameObject("MiniGames");
            miniGamesRoot.transform.SetParent(platformRoot.transform, false);

            // EventSystem (Input System package only -> InputSystemUIInputModule)
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            // Platform Canvas (responsive 1080x1920 mobile reference, match 0.5 works cleanly in landscape too)
            var canvasGo = new GameObject("PlatformCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var uiController = canvasGo.AddComponent<PlatformUIController>();

            var roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SimpleUiSprites.RoundedRectPath);
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SimpleUiSprites.CirclePath);
            var crosshairSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SimpleUiSprites.CrosshairPath);

            // Backdrop (shown behind Home, Lobby, Results)
            var backdrop = CreateFullStretchPanel(canvasGo.transform, "Backdrop", PlatformPalette.Navy, raycastTarget: false);

            // Safe area wrapper for notches / cutouts
            var safeArea = CreateFullStretchEmpty(canvasGo.transform, "SafeArea");
            safeArea.AddComponent<SafeAreaFitter>();

            // --- HOME PANEL (Minimal UX: Name + Join/Host Room right up front, zero clutter) ---
            var homePanel = CreateFullStretchEmpty(safeArea.transform, "HomePanel");
            var homeTop = CreateFixedRow(homePanel.transform, "HomeTopBar", 88f, 16f);
            AnchorTopCenter(homeTop.GetComponent<RectTransform>(), new Vector2(0f, -36f), new Vector2(920f, 88f));
            var homeTopH = homeTop.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            homeTopH.childControlWidth = true;
            homeTopH.childForceExpandWidth = false;
            var brandLogo = CreateText(homeTop.transform, "BrandLogo", "AR PARTY<color=#F97316>.</color>", 50f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 80f);
            AddLayoutElement(brandLogo.gameObject, preferredHeight: 80f, minHeight: 80f, flexibleWidth: 1f);

            var homeCenter = new GameObject("HomeRoot", typeof(RectTransform));
            homeCenter.transform.SetParent(homePanel.transform, false);
            var homeRootRt = homeCenter.GetComponent<RectTransform>();
            homeRootRt.anchorMin = new Vector2(0.5f, 0.5f);
            homeRootRt.anchorMax = new Vector2(0.5f, 0.5f);
            homeRootRt.pivot = new Vector2(0.5f, 0.5f);
            homeRootRt.sizeDelta = new Vector2(960f, 1260f);
            homeRootRt.anchoredPosition = new Vector2(0f, 20f);

            // Must have childControlHeight = true so LayoutElement.preferredHeight / minHeight are respected (zero overlap!)
            var homeV = homeCenter.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            homeV.padding = new RectOffset(36, 36, 16, 16);
            homeV.spacing = 28f;
            homeV.childAlignment = TextAnchor.MiddleCenter;
            homeV.childControlWidth = true;
            homeV.childControlHeight = true;
            homeV.childForceExpandWidth = true;
            homeV.childForceExpandHeight = false;

            // Platform AR spatial cube emblem (transparent glowing cyan-purple PNG matching approved Home v3 mockup)
            const string emblemPath = "Assets/_Game/UI/ar_cube_emblem.png";
            var emblemImporter = AssetImporter.GetAtPath(emblemPath) as TextureImporter;
            if (emblemImporter != null && emblemImporter.textureType != TextureImporterType.Sprite)
            {
                emblemImporter.textureType = TextureImporterType.Sprite;
                emblemImporter.alphaIsTransparency = true;
                emblemImporter.SaveAndReimport();
            }
            var emblemSprite = AssetDatabase.LoadAssetAtPath<Sprite>(emblemPath);
            var emblemGo = new GameObject("PlatformEmblem", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            emblemGo.transform.SetParent(homeCenter.transform, false);
            var emblemImg = emblemGo.GetComponent<UnityEngine.UI.Image>();
            emblemImg.sprite = emblemSprite;
            emblemImg.preserveAspect = true;
            emblemImg.raycastTarget = false;
            var emblemLe = emblemGo.AddComponent<UnityEngine.UI.LayoutElement>();
            emblemLe.minHeight = 280f;
            emblemLe.preferredHeight = 280f;
            emblemLe.flexibleHeight = 0f;

            var subtitleTxt = CreateText(homeCenter.transform, "Subtitle", "Play Together in AR!", 46f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 64f);
            var subLe = subtitleTxt.GetComponent<UnityEngine.UI.LayoutElement>();
            subLe.minHeight = 64f;
            subLe.preferredHeight = 64f;
            subLe.flexibleHeight = 0f;

            var nameInput = CreateRoundedInputField(homeCenter.transform, "PlayerNameInput", roundedSprite, "Enter your name...", "Player 1", 888f, 96f);
            nameInput.GetComponent<UnityEngine.UI.Image>().color = PlatformPalette.Slate;
            var nameLe = nameInput.GetComponent<UnityEngine.UI.LayoutElement>();
            nameLe.minHeight = 96f;
            nameLe.preferredHeight = 96f;
            nameLe.flexibleHeight = 0f;

            // Side-by-side Join Room (blue) & Host Room (purple) tiles — crisp icons, NO '>' symbols
            const string joinIconPath = "Assets/_Game/UI/icon_join_users.png";
            var joinIconImporter = AssetImporter.GetAtPath(joinIconPath) as TextureImporter;
            if (joinIconImporter != null && joinIconImporter.textureType != TextureImporterType.Sprite)
            {
                joinIconImporter.textureType = TextureImporterType.Sprite;
                joinIconImporter.alphaIsTransparency = true;
                joinIconImporter.SaveAndReimport();
            }
            var joinIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(joinIconPath);

            var tilesRow = CreateFixedRow(homeCenter.transform, "TilesRow", 290f, 24f);
            var tilesH = tilesRow.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            tilesH.childControlWidth = true;
            tilesH.childForceExpandWidth = true;
            tilesH.childControlHeight = true;
            tilesH.childForceExpandHeight = true;

            var joinRoomBtnGo = new GameObject("JoinRoomButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            joinRoomBtnGo.transform.SetParent(tilesRow.transform, false);
            var joinTileImg = joinRoomBtnGo.GetComponent<UnityEngine.UI.Image>();
            joinTileImg.sprite = roundedSprite;
            joinTileImg.type = UnityEngine.UI.Image.Type.Sliced;
            joinTileImg.color = PlatformPalette.JoinBlue;
            var joinRoomBtn = joinRoomBtnGo.GetComponent<UnityEngine.UI.Button>();
            joinRoomBtn.targetGraphic = joinTileImg;
            AddLayoutElement(joinRoomBtnGo, preferredHeight: 290f, minHeight: 290f, flexibleWidth: 1f);
            var joinV = joinRoomBtnGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            joinV.padding = new RectOffset(24, 24, 40, 40);
            joinV.spacing = 14f;
            joinV.childAlignment = TextAnchor.MiddleCenter;
            joinV.childControlWidth = true;
            joinV.childControlHeight = true;
            joinV.childForceExpandWidth = true;
            joinV.childForceExpandHeight = false;

            var joinIconGo = new GameObject("JoinIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.LayoutElement));
            joinIconGo.transform.SetParent(joinRoomBtnGo.transform, false);
            var jImg = joinIconGo.GetComponent<UnityEngine.UI.Image>();
            jImg.sprite = joinIconSprite;
            jImg.preserveAspect = true;
            jImg.raycastTarget = false;
            var jiLe = joinIconGo.GetComponent<UnityEngine.UI.LayoutElement>();
            jiLe.minHeight = 96f;
            jiLe.preferredHeight = 96f;
            jiLe.flexibleHeight = 0f;
            CreateText(joinRoomBtnGo.transform, "JoinLabel", "Join Room", 42f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 54f);

            var hostRoomBtnGo = new GameObject("HostRoomButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            hostRoomBtnGo.transform.SetParent(tilesRow.transform, false);
            var hostTileImg = hostRoomBtnGo.GetComponent<UnityEngine.UI.Image>();
            hostTileImg.sprite = roundedSprite;
            hostTileImg.type = UnityEngine.UI.Image.Type.Sliced;
            hostTileImg.color = PlatformPalette.HostPurple;
            var hostRoomBtn = hostRoomBtnGo.GetComponent<UnityEngine.UI.Button>();
            hostRoomBtn.targetGraphic = hostTileImg;
            AddLayoutElement(hostRoomBtnGo, preferredHeight: 290f, minHeight: 290f, flexibleWidth: 1f);
            var hostV = hostRoomBtnGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            hostV.padding = new RectOffset(24, 24, 40, 40);
            hostV.spacing = 14f;
            hostV.childAlignment = TextAnchor.MiddleCenter;
            hostV.childControlWidth = true;
            hostV.childControlHeight = true;
            hostV.childForceExpandWidth = true;
            hostV.childForceExpandHeight = false;

            var hostPlus = CreateText(hostRoomBtnGo.transform, "HostIcon", "+", 96f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 96f);
            var hpLe = hostPlus.GetComponent<UnityEngine.UI.LayoutElement>();
            hpLe.minHeight = 96f;
            hpLe.preferredHeight = 96f;
            hpLe.flexibleHeight = 0f;
            CreateText(hostRoomBtnGo.transform, "HostLabel", "Host Room", 42f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 54f);

            // Purple-bordered SOLO QUICK SCAN pill with small "TEST" badge rectangle (marks dev/testing-only button)
            var quickScanBtnGo = new GameObject("QuickScanButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            quickScanBtnGo.transform.SetParent(homeCenter.transform, false);
            var qsOuterImg = quickScanBtnGo.GetComponent<UnityEngine.UI.Image>();
            qsOuterImg.sprite = roundedSprite;
            qsOuterImg.type = UnityEngine.UI.Image.Type.Sliced;
            qsOuterImg.color = PlatformPalette.HostPurple;
            var quickScanBtn = quickScanBtnGo.GetComponent<UnityEngine.UI.Button>();
            quickScanBtn.targetGraphic = qsOuterImg;
            var qsLe = quickScanBtnGo.GetComponent<UnityEngine.UI.LayoutElement>();
            qsLe.minHeight = 90f;
            qsLe.preferredHeight = 90f;
            qsLe.flexibleHeight = 0f;
            var qsInner = CreateRoundedCard(quickScanBtnGo.transform, "InnerBg", roundedSprite, Vector2.zero, PlatformPalette.Navy);
            StretchToParentWithPadding(qsInner.GetComponent<RectTransform>(), 4f, 4f);
            var qsLabel = CreateText(quickScanBtnGo.transform, "Label", "SOLO QUICK SCAN", 28f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 90f);
            StretchToParent(qsLabel.rectTransform);
            var testBadge = CreateRoundedCard(quickScanBtnGo.transform, "TestBadge", roundedSprite, new Vector2(88f, 34f), PlatformPalette.FireOrange);
            AnchorTopRight(testBadge.GetComponent<RectTransform>(), new Vector2(-18f, -28f), new Vector2(88f, 34f));
            var testBadgeText = CreateText(testBadge.transform, "TestBadgeText", "TEST", 16f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 34f);
            StretchToParent(testBadgeText.rectTransform);

            // Clean Join Room Code Popup (hidden until player taps "Join Room")
            var joinCodePopup = CreateFullStretchPanel(homePanel.transform, "JoinCodePopup", new Color32(7, 11, 22, 210), raycastTarget: true);
            var popupCard = CreateRoundedCard(joinCodePopup.transform, "JoinPopupCard", roundedSprite, new Vector2(820f, 420f), PlatformPalette.Slate);
            var popV = popupCard.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            popV.padding = new RectOffset(40, 40, 36, 36);
            popV.spacing = 24f;
            popV.childAlignment = TextAnchor.MiddleCenter;
            popV.childControlWidth = true;
            popV.childControlHeight = true;
            popV.childForceExpandWidth = true;
            popV.childForceExpandHeight = false;
            var popTitle = CreateText(popupCard.transform, "PopupTitle", "JOIN ROOM", 38f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 52f);
            popTitle.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
            var joinCodeInput = CreateRoundedInputField(popupCard.transform, "JoinCodeInput", roundedSprite, "Enter room code...", "", 740f, 92f);
            joinCodeInput.characterLimit = PartySessionState.RoomCodeLength;
            joinCodeInput.GetComponent<UnityEngine.UI.Image>().color = PlatformPalette.Navy;
            var pjcLe = joinCodeInput.GetComponent<UnityEngine.UI.LayoutElement>();
            pjcLe.minHeight = 92f;
            pjcLe.preferredHeight = 92f;
            pjcLe.flexibleHeight = 0f;
            var popBtns = CreateFixedRow(popupCard.transform, "PopupButtons", 86f, 20f);
            var popBtnsH = popBtns.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            popBtnsH.childControlWidth = true;
            popBtnsH.childForceExpandWidth = true;
            var joinPopupCancelBtn = CreateRoundedButton(popBtns.transform, "JoinPopupCancelButton", roundedSprite, "CANCEL", PlatformPalette.Navy, PlatformPalette.TextSecondary, 340f, 86f, 26f);
            var joinPopupConfirmBtn = CreateRoundedButton(popBtns.transform, "JoinPopupConfirmButton", roundedSprite, "JOIN", PlatformPalette.JoinBlue, PlatformPalette.White, 340f, 86f, 28f);
            joinCodePopup.SetActive(false);

            UnityEngine.UI.Button enterLobbyBtn = null;

            var studioFooter = CreateText(homePanel.transform, "StudioFooter", "REDUNDANT STUDIOS", 24f, PlatformPalette.TextSecondary, FontStyles.Bold, TextAlignmentOptions.Center, 40f);
            AnchorBottomCenter(studioFooter.rectTransform, new Vector2(0f, 48f), new Vector2(600f, 40f));

            // --- LOBBY PANEL (Reference layout: AR PARTY header, Join/Host side-by-side tiles, Players strip, Bottom Lobby/Games tabs) ---
            var lobbyPanel = CreateFullStretchEmpty(safeArea.transform, "LobbyPanel");
            var lobbyCard = new GameObject("LobbyRoot", typeof(RectTransform));
            lobbyCard.transform.SetParent(lobbyPanel.transform, false);
            var lobbyRt = lobbyCard.GetComponent<RectTransform>();
            lobbyRt.anchorMin = new Vector2(0.5f, 0f);
            lobbyRt.anchorMax = new Vector2(0.5f, 1f);
            lobbyRt.pivot = new Vector2(0.5f, 0.5f);
            lobbyRt.sizeDelta = new Vector2(960f, 0f);
            lobbyRt.anchoredPosition = Vector2.zero;

            var lobbyV = lobbyCard.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            lobbyV.padding = new RectOffset(28, 28, 36, 48);
            lobbyV.spacing = 24f;
            lobbyV.childAlignment = TextAnchor.UpperCenter;
            lobbyV.childControlWidth = true;
            lobbyV.childControlHeight = true;
            lobbyV.childForceExpandWidth = true;
            lobbyV.childForceExpandHeight = false;

            // Top bar: < LEAVE | AR PARTY | Room Code (matches approved Lobby v4 mockup)
            var lobbyHeader = CreateFixedRow(lobbyCard.transform, "LobbyHeader", 84f, 16f);
            var lobbyHeaderH = lobbyHeader.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            lobbyHeaderH.childControlWidth = true;
            lobbyHeaderH.childForceExpandWidth = false;
            lobbyHeaderH.childControlHeight = true;
            lobbyHeaderH.childForceExpandHeight = true;
            var lobbyBackBtn = CreateRoundedButton(lobbyHeader.transform, "LobbyBackButton", roundedSprite, "< LEAVE", new Color(0, 0, 0, 0), PlatformPalette.TextSecondary, 180f, 84f, 24f);
            lobbyBackBtn.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 0f;
            var lobbyTitle = CreateText(lobbyHeader.transform, "LobbyTitle", "LOBBY", 44f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 84f);
            AddLayoutElement(lobbyTitle.gameObject, preferredHeight: 84f, minHeight: 84f, flexibleWidth: 1f);
            var roomCodeBadge = CreateRoundedCard(lobbyHeader.transform, "RoomCodeBadge", roundedSprite, new Vector2(180f, 70f), PlatformPalette.Slate);
            AddLayoutElement(roomCodeBadge, preferredWidth: 180f, minWidth: 180f, preferredHeight: 70f, minHeight: 70f, flexibleWidth: 0f);
            var roomCodeText = CreateText(roomCodeBadge.transform, "RoomCodeText", "-----", 28f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 70f);
            StretchToParent(roomCodeText.rectTransform);

            // --- LOBBY ROOM CONTENT (Exact v4 mockup: Players card, GAME dropdown card, breathable space) ---
            var lobbyTabContent = new GameObject("LobbyTabContent", typeof(RectTransform));
            lobbyTabContent.transform.SetParent(lobbyCard.transform, false);
            var lobbyTabV = lobbyTabContent.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            lobbyTabV.spacing = 28f;
            lobbyTabV.childAlignment = TextAnchor.UpperCenter;
            lobbyTabV.childControlWidth = true;
            lobbyTabV.childControlHeight = true;
            lobbyTabV.childForceExpandWidth = true;
            lobbyTabV.childForceExpandHeight = false;
            AddLayoutElement(lobbyTabContent, preferredHeight: 800f, minHeight: 560f, flexibleWidth: 1f);
            lobbyTabContent.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 1f;

            TMP_Text lobbyStatusText = null;

            // Players card (visible inside joined/hosted room)
            var playersBox = CreateRoundedCard(lobbyTabContent.transform, "PlayersBox", roundedSprite, new Vector2(904f, 340f), PlatformPalette.Slate);
            AddLayoutElement(playersBox, preferredHeight: 340f, minHeight: 260f, flexibleWidth: 1f);
            playersBox.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
            var playersHeader = CreateText(playersBox.transform, "PlayersHeader", "<color=#22C55E>●</color>  Players · 0", 30f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Left, 44f);
            AnchorTopLeft(playersHeader.rectTransform, new Vector2(36f, -26f), new Vector2(460f, 44f));
            var divider = CreateFullStretchPanel(playersBox.transform, "HeaderDivider", new Color32(148, 163, 184, 48), raycastTarget: false);
            var divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.anchoredPosition = new Vector2(0f, -84f);
            divRt.sizeDelta = new Vector2(-72f, 2f);
            var playerListText = CreateText(playersBox.transform, "PlayerListText", "", 28f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.TopLeft, 220f);
            AnchorTopLeft(playerListText.rectTransform, new Vector2(36f, -104f), new Vector2(832f, 210f));
            playerListText.lineSpacing = 28f;
            playersBox.SetActive(false);

            // Full-width GAME selector dropdown card (matches approved Lobby v4 mockup)
            var dropdownGo = new GameObject("GameSelectorDropdown", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(TMP_Dropdown), typeof(UnityEngine.UI.LayoutElement));
            dropdownGo.transform.SetParent(lobbyTabContent.transform, false);
            var ddImg = dropdownGo.GetComponent<UnityEngine.UI.Image>();
            ddImg.sprite = roundedSprite;
            ddImg.type = UnityEngine.UI.Image.Type.Sliced;
            ddImg.color = PlatformPalette.Slate;
            AddLayoutElement(dropdownGo, preferredHeight: 132f, minHeight: 132f, flexibleWidth: 1f);
            dropdownGo.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;

            var gsLabel = CreateText(dropdownGo.transform, "GameLabel", "GAME", 22f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Left, 30f);
            AnchorTopLeft(gsLabel.rectTransform, new Vector2(36f, -22f), new Vector2(200f, 30f));

            var ddCaption = CreateText(dropdownGo.transform, "Label", "Bubble Rain  •  90s", 32f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Left, 48f);
            AnchorTopLeft(ddCaption.rectTransform, new Vector2(36f, -58f), new Vector2(760f, 48f));
            var ddArrow = CreateText(dropdownGo.transform, "Arrow", "v", 28f, PlatformPalette.TextSecondary, FontStyles.Bold, TextAlignmentOptions.Center, 132f);
            AnchorTopRight(ddArrow.rectTransform, new Vector2(-24f, 0f), new Vector2(48f, 132f));

            // Build standard TMP_Dropdown template hierarchy cleanly
            var templateGo = new GameObject("Template", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.ScrollRect));
            templateGo.transform.SetParent(dropdownGo.transform, false);
            var tRt = templateGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(1f, 0f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -8f);
            tRt.sizeDelta = new Vector2(0f, 340f);
            var tImg = templateGo.GetComponent<UnityEngine.UI.Image>();
            tImg.sprite = roundedSprite;
            tImg.type = UnityEngine.UI.Image.Type.Sliced;
            tImg.color = PlatformPalette.NavBar;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Mask), typeof(UnityEngine.UI.Image));
            viewportGo.transform.SetParent(templateGo.transform, false);
            StretchToParent(viewportGo.GetComponent<RectTransform>());
            viewportGo.GetComponent<UnityEngine.UI.Image>().color = Color.white;
            viewportGo.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = new Vector2(0f, 76f);

            var itemGo = new GameObject("Item", typeof(RectTransform), typeof(UnityEngine.UI.Toggle));
            itemGo.transform.SetParent(contentGo.transform, false);
            var itemRt = itemGo.GetComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.sizeDelta = new Vector2(0f, 76f);
            var itemBg = CreateFullStretchPanel(itemGo.transform, "Item Background", PlatformPalette.Slate, raycastTarget: true);
            var itemLabel = CreateText(itemGo.transform, "Item Label", "Option", 26f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Left, 76f);
            StretchToParentWithPadding(itemLabel.rectTransform, 28f, 8f);
            var toggle = itemGo.GetComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = itemBg.GetComponent<UnityEngine.UI.Image>();

            var scroll = templateGo.GetComponent<UnityEngine.UI.ScrollRect>();
            scroll.content = cRt;
            scroll.viewport = viewportGo.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.vertical = true;
            templateGo.SetActive(false);

            var gameDropdown = dropdownGo.GetComponent<TMP_Dropdown>();
            gameDropdown.targetGraphic = ddImg;
            gameDropdown.template = tRt;
            gameDropdown.captionText = ddCaption;
            gameDropdown.itemText = itemLabel;
            gameDropdown.ClearOptions();
            MiniGameDescriptor[] catalogGames = GameCatalog.GetGames();
            var ddOptions = new System.Collections.Generic.List<TMP_Dropdown.OptionData>(catalogGames.Length);
            for (int i = 0; i < catalogGames.Length; i++)
            {
                MiniGameDescriptor desc = catalogGames[i];
                string label = desc.IsAvailable
                    ? $"{desc.DisplayName}  •  {desc.RoundSeconds}s"
                    : $"{desc.DisplayName}  (Soon)";
                ddOptions.Add(new TMP_Dropdown.OptionData(label));
            }
            gameDropdown.AddOptions(ddOptions);
            gameDropdown.value = 0;
            gameDropdown.RefreshShownValue();

            // Compact centered RESCAN ROOM pill above full-width orange START GAME CTA (matches Lobby v4 mockup)
            var rescanRow = CreateFixedRow(lobbyCard.transform, "RescanRow", 76f, 0f);
            var rescanRowH = rescanRow.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rescanRowH.childAlignment = TextAnchor.MiddleCenter;
            rescanRowH.childControlWidth = false;
            rescanRowH.childForceExpandWidth = false;
            var rescanRoomBtnGo = new GameObject("RescanRoomButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            rescanRoomBtnGo.transform.SetParent(rescanRow.transform, false);
            rescanRoomBtnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 72f);
            var rrOuterImg = rescanRoomBtnGo.GetComponent<UnityEngine.UI.Image>();
            rrOuterImg.sprite = roundedSprite;
            rrOuterImg.type = UnityEngine.UI.Image.Type.Sliced;
            rrOuterImg.color = new Color32(56, 189, 248, 120);
            var rescanRoomBtn = rescanRoomBtnGo.GetComponent<UnityEngine.UI.Button>();
            rescanRoomBtn.targetGraphic = rrOuterImg;
            var rrLe = rescanRoomBtnGo.GetComponent<UnityEngine.UI.LayoutElement>();
            rrLe.minWidth = 360f;
            rrLe.preferredWidth = 360f;
            rrLe.minHeight = 72f;
            rrLe.preferredHeight = 72f;
            var rrInner = CreateRoundedCard(rescanRoomBtnGo.transform, "InnerBg", roundedSprite, Vector2.zero, PlatformPalette.Slate);
            StretchToParentWithPadding(rrInner.GetComponent<RectTransform>(), 3f, 3f);
            var rrLabel = CreateText(rescanRoomBtnGo.transform, "Label", "RESCAN ROOM", 24f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 72f);
            StretchToParent(rrLabel.rectTransform);

            var startMatchBtn = CreateRoundedButton(lobbyCard.transform, "StartMatchButton", roundedSprite, "START GAME", PlatformPalette.FireOrange, PlatformPalette.White, 904f, 108f, 34f);
            startMatchBtn.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;

            // Unused references kept null (bottom tab bar & grid removed per user UX feedback)
            GameObject gamesTabContent = null;
            GameObject socialTabContent = null;
            UnityEngine.UI.Button lobbyTabBtn = null;
            TMP_Text lobbyTabLabel = null;
            UnityEngine.UI.Button gamesTabBtn = null;
            TMP_Text gamesTabLabel = null;
            UnityEngine.UI.Button socialTabBtn = null;
            TMP_Text socialTabLabel = null;
            var cardBindings = new GameCardBinding[0];

            // --- ALIGNING / ROOM SCAN PANEL (Clean minimal AR overlay — does NOT block the camera!) ---
            var aligningPanel = CreateFullStretchEmpty(safeArea.transform, "AligningPanel");

            var scanTopPill = CreateRoundedCard(aligningPanel.transform, "ScanTopPill", roundedSprite, new Vector2(860f, 128f), PlatformPalette.HudPill);
            AnchorTopCenter(scanTopPill.GetComponent<RectTransform>(), new Vector2(0f, -44f), new Vector2(860f, 128f));
            var scanTopV = scanTopPill.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            scanTopV.padding = new RectOffset(28, 28, 16, 16);
            scanTopV.spacing = 6f;
            scanTopV.childAlignment = TextAnchor.MiddleCenter;
            scanTopV.childControlWidth = true;
            scanTopV.childControlHeight = true;
            scanTopV.childForceExpandWidth = true;
            scanTopV.childForceExpandHeight = false;
            var scanTitle = CreateText(scanTopPill.transform, "AlignTitle", "SCAN ROOM", 34f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 44f);
            scanTitle.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
            var alignmentStatusText = CreateText(scanTopPill.transform, "AlignmentStatusText", "Move slowly over floor & walls", 24f, PlatformPalette.White, FontStyles.Normal, TextAlignmentOptions.Center, 36f);
            alignmentStatusText.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;

            var scanBottom = new GameObject("ScanBottomControls", typeof(RectTransform));
            scanBottom.transform.SetParent(aligningPanel.transform, false);
            AnchorBottomCenter(scanBottom.GetComponent<RectTransform>(), new Vector2(0f, 52f), new Vector2(840f, 200f));
            var scanBottomV = scanBottom.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            scanBottomV.spacing = 16f;
            scanBottomV.childAlignment = TextAnchor.LowerCenter;
            scanBottomV.childControlWidth = true;
            scanBottomV.childControlHeight = true;
            scanBottomV.childForceExpandWidth = true;
            scanBottomV.childForceExpandHeight = false;
            var simulateAlignBtn = CreateRoundedButton(scanBottom.transform, "SimulateAlignButton", roundedSprite, "DONE SCANNING", PlatformPalette.JoinBlue, PlatformPalette.White, 840f, 100f, 32f);
            simulateAlignBtn.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
            var alignBackBtn = CreateRoundedButton(scanBottom.transform, "AlignBackButton", roundedSprite, "BACK", PlatformPalette.HudPill, PlatformPalette.White, 840f, 76f, 26f);
            alignBackBtn.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;

            // --- COUNTDOWN PANEL ---
            var countdownPanel = CreateFullStretchEmpty(safeArea.transform, "CountdownPanel");
            var countdownText = CreateText(countdownPanel.transform, "CountdownText", "3", 180f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 240f);
            CenterFixed(countdownText.rectTransform, new Vector2(460f, 240f));

            // --- GAME HUD PANEL (Matches reference: Score pill top-left, Time pill + bar top-right, Center crosshair, Orange circular Fire button) ---
            var gameHudPanel = CreateFullStretchEmpty(safeArea.transform, "GameHudPanel");

            // Top-left: Score pill (gold star + Score label + big number) + Combo pill
            var scorePill = CreateRoundedCard(gameHudPanel.transform, "ScorePill", roundedSprite, new Vector2(236f, 104f), PlatformPalette.HudPill);
            AnchorTopLeft(scorePill.GetComponent<RectTransform>(), new Vector2(28f, -28f), new Vector2(236f, 104f));
            var scoreStar = CreateText(scorePill.transform, "ScoreStar", "★", 46f, PlatformPalette.GoldStar, FontStyles.Bold, TextAlignmentOptions.Center, 64f);
            AnchorTopLeft(scoreStar.rectTransform, new Vector2(14f, -20f), new Vector2(60f, 64f));
            var scoreLabel = CreateText(scorePill.transform, "ScoreLabel", "Score", 20f, PlatformPalette.TextSecondary, FontStyles.Bold, TextAlignmentOptions.Left, 28f);
            AnchorTopLeft(scoreLabel.rectTransform, new Vector2(82f, -14f), new Vector2(140f, 28f));
            var hudScoreText = CreateText(scorePill.transform, "ScoreText", "0", 42f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Left, 50f);
            AnchorTopLeft(hudScoreText.rectTransform, new Vector2(82f, -40f), new Vector2(144f, 50f));

            var comboPill = CreateRoundedCard(gameHudPanel.transform, "ComboPill", roundedSprite, new Vector2(114f, 66f), PlatformPalette.FireOrange);
            AnchorTopLeft(comboPill.GetComponent<RectTransform>(), new Vector2(28f, -144f), new Vector2(114f, 66f));
            var hudComboText = CreateText(comboPill.transform, "ComboText", "x2", 30f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 66f);
            StretchToParent(hudComboText.rectTransform);
            comboPill.SetActive(false);

            // Top-center: compact EXIT pill
            var hudExitBtn = CreateRoundedButton(gameHudPanel.transform, "HudExitButton", roundedSprite, "EXIT", PlatformPalette.HudPill, PlatformPalette.White, 120f, 64f, 22f);
            AnchorTopCenter(hudExitBtn.GetComponent<RectTransform>(), new Vector2(0f, -38f), new Vector2(120f, 64f));

            // Top-right: Time pill + horizontal progress bar
            var timerPill = CreateRoundedCard(gameHudPanel.transform, "TimerPill", roundedSprite, new Vector2(236f, 114f), PlatformPalette.HudPill);
            AnchorTopRight(timerPill.GetComponent<RectTransform>(), new Vector2(-28f, -28f), new Vector2(236f, 114f));
            var timeLabel = CreateText(timerPill.transform, "TimeLabel", "Time", 20f, PlatformPalette.TextSecondary, FontStyles.Bold, TextAlignmentOptions.Center, 28f);
            AnchorTopCenter(timeLabel.rectTransform, new Vector2(0f, -12f), new Vector2(200f, 28f));
            var hudTimerText = CreateText(timerPill.transform, "TimerText", "90s", 40f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 46f);
            AnchorTopCenter(hudTimerText.rectTransform, new Vector2(0f, -36f), new Vector2(200f, 46f));

            var timerBarBg = CreateRoundedCard(timerPill.transform, "TimerBarBg", roundedSprite, new Vector2(188f, 16f), PlatformPalette.Slate);
            AnchorBottomCenter(timerBarBg.GetComponent<RectTransform>(), new Vector2(0f, 14f), new Vector2(188f, 16f));
            var timerFillGo = new GameObject("TimerBarFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            timerFillGo.transform.SetParent(timerBarBg.transform, false);
            var timerFillImg = timerFillGo.GetComponent<UnityEngine.UI.Image>();
            timerFillImg.sprite = roundedSprite;
            timerFillImg.type = UnityEngine.UI.Image.Type.Filled;
            timerFillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            timerFillImg.fillOrigin = 0;
            timerFillImg.fillAmount = 1f;
            timerFillImg.color = PlatformPalette.GoldStar;
            timerFillImg.raycastTarget = false;
            StretchToParent(timerFillGo.GetComponent<RectTransform>());

            // Center: crisp white crosshair
            var reticle = new GameObject("Reticle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            reticle.transform.SetParent(gameHudPanel.transform, false);
            var reticleImg = reticle.GetComponent<UnityEngine.UI.Image>();
            reticleImg.sprite = crosshairSprite;
            reticleImg.color = new Color(1f, 1f, 1f, 0.92f);
            reticleImg.raycastTarget = false;
            CenterFixed(reticle.GetComponent<RectTransform>(), new Vector2(104f, 104f));

            // Bottom-left: BUBBLE RAIN badge + optional WIDE power-up badge above it
            var phasePill = CreateRoundedCard(gameHudPanel.transform, "PhasePill", roundedSprite, new Vector2(250f, 64f), PlatformPalette.HudPill);
            AnchorBottomLeft(phasePill.GetComponent<RectTransform>(), new Vector2(36f, 44f), new Vector2(250f, 64f));
            var phaseBadge = CreateText(phasePill.transform, "PhaseBadgeText", "BUBBLE RAIN", 24f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 64f);
            StretchToParent(phaseBadge.rectTransform);

            var powerUpBadge = CreateRoundedCard(gameHudPanel.transform, "PowerUpBadge", roundedSprite, new Vector2(150f, 88f), PlatformPalette.HudPill);
            AnchorBottomLeft(powerUpBadge.GetComponent<RectTransform>(), new Vector2(36f, 120f), new Vector2(150f, 88f));
            var puTitle = CreateText(powerUpBadge.transform, "PUTitle", "WIDE", 20f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 28f);
            AnchorTopCenter(puTitle.rectTransform, new Vector2(0f, -10f), new Vector2(130f, 28f));
            var powerUpTimerText = CreateText(powerUpBadge.transform, "PUTimer", "5s", 34f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 42f);
            AnchorBottomCenter(powerUpTimerText.rectTransform, new Vector2(0f, 8f), new Vector2(130f, 42f));
            powerUpBadge.SetActive(false);

            // Bottom-right: bright orange circular FIRE button
            var fireBtnGo = new GameObject("FireButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            fireBtnGo.transform.SetParent(gameHudPanel.transform, false);
            AnchorBottomRight(fireBtnGo.GetComponent<RectTransform>(), new Vector2(-44f, 44f), new Vector2(216f, 216f));
            var fireImg = fireBtnGo.GetComponent<UnityEngine.UI.Image>();
            fireImg.sprite = circleSprite;
            fireImg.preserveAspect = true;
            fireImg.color = PlatformPalette.FireOrange;
            var fireBtn = fireBtnGo.GetComponent<UnityEngine.UI.Button>();
            fireBtn.targetGraphic = fireImg;
            var fireLabel = CreateText(fireBtnGo.transform, "FireLabel", "FIRE", 44f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 72f);
            StretchToParent(fireLabel.rectTransform);

            // --- RESULTS PANEL ---
            var resultsPanel = CreateFullStretchEmpty(safeArea.transform, "ResultsPanel");
            var resultsCard = CreateRoundedCard(resultsPanel.transform, "ResultsCard", roundedSprite, new Vector2(880f, 720f), PlatformPalette.Slate);
            AddVerticalLayout(resultsCard, 40, 22f, TextAnchor.MiddleCenter);
            CreateText(resultsCard.transform, "ResultsEyebrow", "ROUND COMPLETE", 24f, PlatformPalette.Cyan, FontStyles.Bold, TextAlignmentOptions.Center, 36f);
            var resultsTitleText = CreateText(resultsCard.transform, "ResultsTitleText", "Player 1 — 0 PTS", 46f, PlatformPalette.White, FontStyles.Bold, TextAlignmentOptions.Center, 68f);
            var resultsScoresText = CreateText(resultsCard.transform, "ResultsScoresText", "1. Player 1 — 0 pts", 30f, PlatformPalette.TextSecondary, FontStyles.Normal, TextAlignmentOptions.Center, 160f);
            var rematchBtn = CreateRoundedButton(resultsCard.transform, "RematchButton", roundedSprite, "REMATCH", PlatformPalette.Cyan, PlatformPalette.Navy, 720f, 96f, 32f);
            var resultsLobbyBtn = CreateRoundedButton(resultsCard.transform, "ResultsLobbyButton", roundedSprite, "BACK TO LOBBY", PlatformPalette.Navy, PlatformPalette.White, 720f, 84f, 26f);

            // Wire UI controller references via SerializedObject so everything persists cleanly in the scene asset.
            var so = new SerializedObject(uiController);
            so.FindProperty("gameManager").objectReferenceValue = gameManager;
            so.FindProperty("backdropPanel").objectReferenceValue = backdrop;
            so.FindProperty("homePanel").objectReferenceValue = homePanel;
            so.FindProperty("lobbyPanel").objectReferenceValue = lobbyPanel;
            so.FindProperty("aligningPanel").objectReferenceValue = aligningPanel;
            so.FindProperty("countdownPanel").objectReferenceValue = countdownPanel;
            so.FindProperty("gameHudPanel").objectReferenceValue = gameHudPanel;
            so.FindProperty("resultsPanel").objectReferenceValue = resultsPanel;

            so.FindProperty("playerNameInput").objectReferenceValue = nameInput;
            so.FindProperty("enterLobbyButton").objectReferenceValue = enterLobbyBtn;
            so.FindProperty("quickScanButton").objectReferenceValue = quickScanBtn;
            so.FindProperty("joinCodePopup").objectReferenceValue = joinCodePopup;
            so.FindProperty("joinPopupConfirmButton").objectReferenceValue = joinPopupConfirmBtn;
            so.FindProperty("joinPopupCancelButton").objectReferenceValue = joinPopupCancelBtn;
            so.FindProperty("lobbyTabContent").objectReferenceValue = lobbyTabContent;
            so.FindProperty("gamesTabContent").objectReferenceValue = gamesTabContent;
            so.FindProperty("socialTabContent").objectReferenceValue = socialTabContent;
            so.FindProperty("lobbyTabButton").objectReferenceValue = lobbyTabBtn;
            so.FindProperty("gamesTabButton").objectReferenceValue = gamesTabBtn;
            so.FindProperty("socialTabButton").objectReferenceValue = socialTabBtn;
            so.FindProperty("lobbyTabLabel").objectReferenceValue = lobbyTabLabel;
            so.FindProperty("gamesTabLabel").objectReferenceValue = gamesTabLabel;
            so.FindProperty("socialTabLabel").objectReferenceValue = socialTabLabel;
            so.FindProperty("hostRoomButton").objectReferenceValue = hostRoomBtn;
            so.FindProperty("joinCodeInput").objectReferenceValue = joinCodeInput;
            so.FindProperty("joinRoomButton").objectReferenceValue = joinRoomBtn;
            so.FindProperty("roomCodeText").objectReferenceValue = roomCodeText;
            so.FindProperty("lobbyStatusText").objectReferenceValue = lobbyStatusText;
            so.FindProperty("playersBox").objectReferenceValue = playersBox;
            so.FindProperty("playersHeaderText").objectReferenceValue = playersHeader;
            so.FindProperty("playerListText").objectReferenceValue = playerListText;
            so.FindProperty("gameSelectorDropdown").objectReferenceValue = gameDropdown;
            so.FindProperty("startMatchButton").objectReferenceValue = startMatchBtn;
            so.FindProperty("rescanRoomButton").objectReferenceValue = rescanRoomBtn;
            so.FindProperty("lobbyBackButton").objectReferenceValue = lobbyBackBtn;

            so.FindProperty("alignmentStatusText").objectReferenceValue = alignmentStatusText;
            so.FindProperty("simulateAlignButton").objectReferenceValue = simulateAlignBtn;
            so.FindProperty("alignBackButton").objectReferenceValue = alignBackBtn;

            so.FindProperty("countdownText").objectReferenceValue = countdownText;
            so.FindProperty("hudTimerText").objectReferenceValue = hudTimerText;
            so.FindProperty("hudTimerFillImage").objectReferenceValue = timerFillImg;
            so.FindProperty("hudScoreText").objectReferenceValue = hudScoreText;
            so.FindProperty("hudComboPill").objectReferenceValue = comboPill;
            so.FindProperty("hudComboText").objectReferenceValue = hudComboText;
            so.FindProperty("hudPhaseBadgeText").objectReferenceValue = phaseBadge;
            so.FindProperty("hudExitButton").objectReferenceValue = hudExitBtn;
            so.FindProperty("powerUpBadge").objectReferenceValue = powerUpBadge;
            so.FindProperty("powerUpTimerText").objectReferenceValue = powerUpTimerText;
            so.FindProperty("fireButton").objectReferenceValue = fireBtn;
            so.FindProperty("fireButtonImage").objectReferenceValue = fireImg;
            so.FindProperty("fireButtonLabel").objectReferenceValue = fireLabel;
            so.FindProperty("reticleImage").objectReferenceValue = reticleImg;

            so.FindProperty("resultsTitleText").objectReferenceValue = resultsTitleText;
            so.FindProperty("resultsScoresText").objectReferenceValue = resultsScoresText;
            so.FindProperty("rematchButton").objectReferenceValue = rematchBtn;
            so.FindProperty("resultsLobbyButton").objectReferenceValue = resultsLobbyBtn;

            var cardsProp = so.FindProperty("gameCards");
            cardsProp.arraySize = cardBindings.Length;
            for (int i = 0; i < cardBindings.Length; i++)
            {
                var elem = cardsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("GameId").stringValue = cardBindings[i].GameId;
                elem.FindPropertyRelative("Button").objectReferenceValue = cardBindings[i].Button;
                elem.FindPropertyRelative("Background").objectReferenceValue = cardBindings[i].Background;
                elem.FindPropertyRelative("TitleText").objectReferenceValue = cardBindings[i].TitleText;
                elem.FindPropertyRelative("StatusText").objectReferenceValue = cardBindings[i].StatusText;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            // Set initial panel visibility for immediate clarity in Edit Mode
            backdrop.SetActive(true);
            homePanel.SetActive(true);
            lobbyPanel.SetActive(false);
            aligningPanel.SetActive(false);
            countdownPanel.SetActive(false);
            gameHudPanel.SetActive(false);
            resultsPanel.SetActive(false);

            EditorSceneManager.SaveScene(scene, PlatformScenePath);

            // Put Platform.unity at build index 0
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(PlatformScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PlatformSceneBuilder] Saved " + PlatformScenePath);
        }

        private static GameObject EnsureTrackedPlanePrefab()
        {
            const string matPath = "Assets/_Game/Core/AR/ARScanGrid.mat";
            const string lineMatPath = "Assets/_Game/Core/AR/ARScanBorder.mat";
            const string prefabPath = "Assets/_Game/Core/AR/ARTrackedPlane.prefab";

            var gridShader = Shader.Find("ARParty/ARScanGrid");
            var gridMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (gridMat == null)
            {
                gridMat = new Material(gridShader != null ? gridShader : Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(gridMat, matPath);
            }
            else if (gridShader != null)
            {
                gridMat.shader = gridShader;
            }
            EditorUtility.SetDirty(gridMat);

            var lineShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>(lineMatPath);
            if (lineMat == null)
            {
                lineMat = new Material(lineShader);
                lineMat.color = new Color32(56, 189, 248, 255);
                if (lineMat.HasProperty("_BaseColor")) lineMat.SetColor("_BaseColor", new Color32(56, 189, 248, 255));
                AssetDatabase.CreateAsset(lineMat, lineMatPath);
            }

            var go = new GameObject("ARTrackedPlane");
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = gridMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = false;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.016f;
            lr.endWidth = 0.016f;
            lr.startColor = new Color32(56, 189, 248, 255);
            lr.endColor = new Color32(168, 85, 247, 255);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.AddComponent<ARPlaneMeshVisualizer>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject EnsureFeaturePointCloudPrefab()
        {
            const string dotMatPath = "Assets/_Game/Core/AR/ARFeatureDot.mat";
            const string prefabPath = "Assets/_Game/Core/AR/ARFeaturePointCloud.prefab";

            var dotShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var dotMat = AssetDatabase.LoadAssetAtPath<Material>(dotMatPath);
            if (dotMat == null)
            {
                dotMat = new Material(dotShader);
                var cyan = new Color32(56, 224, 255, 235);
                dotMat.color = cyan;
                if (dotMat.HasProperty("_BaseColor")) dotMat.SetColor("_BaseColor", cyan);
                AssetDatabase.CreateAsset(dotMat, dotMatPath);
            }

            var go = new GameObject("ARFeaturePointCloud");
            go.AddComponent<ARPointCloud>();
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startSize = 0.032f;
            main.startColor = new Color(0.22f, 0.88f, 1.0f, 0.92f);
            main.maxParticles = 512;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = dotMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;

            go.AddComponent<ARPointCloudParticleVisualizer>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/_Game",
                "Assets/_Game/Scenes",
                "Assets/_Game/Games",
                "Assets/_Game/Games/BubbleRain",
                "Assets/_Game/Games/BubbleRain/Scripts",
                "Assets/_Game/Games/BubbleRain/Prefabs",
                "Assets/_Game/Games/BubbleRain/Data",
                "Assets/_Game/Games/TreasureHunt"
            };

            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
            }
        }

        private static void EnsureTmpEssentials()
        {
            if (!Directory.Exists("Assets/TextMesh Pro"))
            {
                TMP_PackageResourceImporter.ImportResources(importEssentials: true, importExamples: false, interactive: false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void SetObjectRef(Object target, string propertyName, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameObject CreateFullStretchEmpty(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StretchToParent(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject CreateFullStretchPanel(Transform parent, string name, Color color, bool raycastTarget)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            StretchToParent(go.GetComponent<RectTransform>());
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static GameObject CreateCard(Transform parent, string name, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            CenterFixed(go.GetComponent<RectTransform>(), size);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static GameObject CreateRow(Transform parent, string name, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = 1f;
            return go;
        }

        private static void AddVerticalLayout(GameObject go, int padding, float spacing, TextAnchor alignment)
        {
            var v = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.spacing = spacing;
            v.childAlignment = alignment;
            v.childControlWidth = true;
            v.childControlHeight = false;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
        }

        private static GameObject CreateFixedRow(Transform parent, string name, float height, float spacing)
        {
            var go = CreateRow(parent, name, height, spacing);
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            return go;
        }

        private static GameObject CreateRoundedCard(Transform parent, string name, Sprite sprite, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            CenterFixed(go.GetComponent<RectTransform>(), size);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static UnityEngine.UI.Button CreateRoundedButton(Transform parent, string name, Sprite sprite, string label, Color bgColor, Color textColor, float width, float height, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;
            le.minHeight = height;
            le.preferredHeight = height;

            var tmp = CreateText(go.transform, "Label", label, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center, height);
            StretchToParent(tmp.rectTransform);
            return btn;
        }

        private static TMP_InputField CreateRoundedInputField(Transform parent, string name, Sprite sprite, string placeholder, string initialText, float width, float height)
        {
            var input = CreateInputField(parent, name, placeholder, initialText, width, height);
            var img = input.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = PlatformPalette.Navy;
            var le = input.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            return input;
        }

        private static void AddLayoutElement(GameObject go, float preferredHeight = -1f, float minHeight = -1f, float preferredWidth = -1f, float minWidth = -1f, float flexibleWidth = -1f)
        {
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null) le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            if (preferredHeight >= 0f) le.preferredHeight = preferredHeight;
            if (minHeight >= 0f) le.minHeight = minHeight;
            if (preferredWidth >= 0f) le.preferredWidth = preferredWidth;
            if (minWidth >= 0f) le.minWidth = minWidth;
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
        }

        private static void AddFlexLayout(GameObject go, float flexibleWidth)
        {
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null) le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.flexibleWidth = flexibleWidth;
        }

        private static TMP_FontAsset GetDefaultFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static TMP_Text CreateText(Transform parent, string name, string text, float fontSize, Color color, FontStyles style, TextAlignmentOptions align, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = GetDefaultFont();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            go.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = height;
            return tmp;
        }

        private static UnityEngine.UI.Button CreateButton(Transform parent, string name, string label, Color bgColor, Color textColor, float width, float height, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            UnityEngine.UI.ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.96f, 1f, 1f);
            colors.pressedColor = new Color(0.76f, 0.82f, 0.9f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            btn.colors = colors;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var tmp = CreateText(go.transform, "Label", label, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center, height);
            StretchToParent(tmp.rectTransform);
            return btn;
        }

        private static TMP_InputField CreateInputField(Transform parent, string name, string placeholder, string initialText, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(TMP_InputField), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = PlatformPalette.HudPill;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var textArea = new GameObject("Text Area", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
            textArea.transform.SetParent(go.transform, false);
            StretchToParentWithPadding(textArea.GetComponent<RectTransform>(), 22f, 12f);

            var ph = CreateText(textArea.transform, "Placeholder", placeholder, 28f, PlatformPalette.TextSecondary, FontStyles.Italic, TextAlignmentOptions.Left, height);
            StretchToParent(ph.rectTransform);

            var txt = CreateText(textArea.transform, "Text", initialText, 30f, PlatformPalette.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Left, height);
            StretchToParent(txt.rectTransform);

            var input = go.GetComponent<TMP_InputField>();
            input.textViewport = textArea.GetComponent<RectTransform>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.text = initialText;
            input.targetGraphic = img;
            return input;
        }

        private static void StretchToParent(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchToParentWithPadding(RectTransform rt, float horizontal, float vertical)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(horizontal, vertical);
            rt.offsetMax = new Vector2(-horizontal, -vertical);
        }

        private static void CenterFixed(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
        }

        private static void AnchorTopCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AnchorTopRight(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static TMP_Text CreateOutlinedText(Transform parent, string name, string text, float fontSize, Color color, FontStyles style, TextAlignmentOptions align, float height)
        {
            var tmp = CreateText(parent, name, text, fontSize, color, style, align, height);
            tmp.outlineWidth = 0.2f;
            tmp.outlineColor = new Color32(10, 16, 36, 255);
            return tmp;
        }

        private static UnityEngine.UI.Button CreateArcadeButton(Transform parent, string name, Sprite sprite, string label, Color textColor, float width, float height, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            UnityEngine.UI.ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.95f, 0.97f, 1f, 1f);
            colors.pressedColor = new Color(0.78f, 0.84f, 0.92f, 1f);
            btn.colors = colors;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var tmp = CreateOutlinedText(go.transform, "Label", label, fontSize, textColor, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, height);
            StretchToParent(tmp.rectTransform);
            return btn;
        }

        private static UnityEngine.UI.Button CreateArcadeIconButton(Transform parent, string name, Sprite sprite, string label, float width, float height, float fontSize)
        {
            return CreateArcadeButton(parent, name, sprite, label, Color.white, width, height, fontSize);
        }

        private static TMP_InputField CreateArcadeInputField(Transform parent, string name, Sprite bgSprite, string placeholder, string initialText, float width, float height)
        {
            var input = CreateInputField(parent, name, placeholder, initialText, width, height);
            var img = input.GetComponent<UnityEngine.UI.Image>();
            img.sprite = bgSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = Color.white;
            return input;
        }

        private static GameObject CreateSpritePanel(Transform parent, string name, Sprite sprite, Vector2 size, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            CenterFixed(go.GetComponent<RectTransform>(), size);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = false;
            return go;
        }

        private static UnityEngine.UI.Image CreateIcon(Transform parent, string name, Sprite sprite, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            go.GetComponent<RectTransform>().sizeDelta = size;
            return img;
        }

        private static void AnchorTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AnchorMiddleLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AnchorBottomCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AnchorBottomRight(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AnchorBottomLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
