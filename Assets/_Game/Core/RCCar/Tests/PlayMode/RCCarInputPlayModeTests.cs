using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ARParty.Games.RCSprint;
using ARParty.RCCar.Client;
using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ARParty.RCCar.Tests
{
    public sealed class RCCarInputPlayModeTests
    {
        private sealed class FakeKeyboardSource : IKeyboardDriveSource
        {
            private readonly HashSet<Key> pressed = new HashSet<Key>();
            public void Press(params Key[] keys) { for (int i = 0; i < keys.Length; i++) pressed.Add(keys[i]); }
            public void ReleaseAll() => pressed.Clear();
            public bool IsPressed(Key key) => pressed.Contains(key);
        }

        private VisualTreeAsset controlsAsset;
        private SimulationMode previousSimulationMode;

        [SetUp]
        public void SetUp()
        {
            previousSimulationMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            controlsAsset = Resources.Load<VisualTreeAsset>("RCCarControls");
            Assert.That(controlsAsset, Is.Not.Null, "RCCarControls.uxml must load from Resources.");
        }

        [TearDown]
        public void TearDown()
        {
            Physics.simulationMode = previousSimulationMode;
        }

        [Test]
        public void ControlsTemplateExposesWheelAndPedals()
        {
            TemplateContainer instance = controlsAsset.Instantiate();
            Assert.That(instance.Q<VisualElement>("SteerWheel"), Is.Not.Null, "Steering wheel must exist.");
            Assert.That(instance.Q<VisualElement>("SteerWheelKnob"), Is.Not.Null);
            Assert.That(instance.Q<VisualElement>("GasButton"), Is.Not.Null);
            Assert.That(instance.Q<VisualElement>("BrakeButton"), Is.Not.Null);

            // Player-facing controls must not carry dev-prototype wording.
            foreach (Label label in instance.Query<Label>().ToList())
            {
                Assert.That(label.text, Is.Not.Contains("DEV PROTOTYPE"),
                    "Dev prototype labels must not appear in player-facing controls.");
                Assert.That(label.text, Is.Not.Contains("TEST"),
                    "TEST wording must not appear in player-facing controls.");
            }
        }

        [Test]
        public void RepeatedVisibleUpdatesPreserveHeldTouchUntilSuspended()
        {
            using var view = new RCCarControlsView(controlsAsset.Instantiate(), new FakeKeyboardSource());
            view.SetVisible(true);
            Assert.That(view.Router.TryBeginPedal(71, DriveControl.Gas), Is.True);
            Assert.That(view.Router.TryBeginSteer(72), Is.True);
            Assert.That(view.Router.TrySetSteer(72, 0.6f), Is.True);
            for (int i = 0; i < 5; i++)
            {
                view.SetVisible(true);
                view.Poll();
                Assert.That(view.Sample((uint)i).Throttle, Is.EqualTo(1f));
                Assert.That(view.Sample((uint)i).Steer, Is.EqualTo(0.6f).Within(0.001f));
            }
            view.SetVisible(false);
            Assert.That(view.Sample(6).Throttle, Is.Zero);
            view.SetVisible(true);
            Assert.That(view.Sample(7).Throttle, Is.Zero);
        }

        [Test]
        public void ControlsViewLifecycleSuspendsAndResumesSafelyOnTheNextTick()
        {
            var source = new FakeKeyboardSource();
            TemplateContainer instance = controlsAsset.Instantiate();
            using var view = new RCCarControlsView(instance, source);

            source.Press(Key.D, Key.W);
            Assert.That(view.Sample(1).Throttle, Is.EqualTo(0f), "Hidden view starts neutral.");

            view.SetVisible(true);
            Assert.That(view.Sample(2).Throttle, Is.EqualTo(1f));
            Assert.That(view.Sample(2).Steer, Is.EqualTo(1f));
            Assert.That(view.Router.TryBeginSteer(50), Is.True);
            Assert.That(view.Router.TrySetSteer(50, 0.3f), Is.True);
            Assert.That(view.Router.TryBeginPedal(51, DriveControl.Gas), Is.True);

            source.ReleaseAll();
            DriveCommand released = view.Sample(3);
            Assert.That(released.Steer, Is.EqualTo(0.3f).Within(0.0001f), "Touch steer still held.");
            Assert.That(released.Throttle, Is.EqualTo(1f), "Touch gas still held.");
            Assert.That(view.Router.ReleasePointer(50), Is.True);
            Assert.That(view.Router.ReleasePointer(51), Is.True);
            Assert.That(view.Sample(4).Throttle, Is.EqualTo(0f));

            source.Press(Key.W);
            view.OnApplicationFocus(false);
            AssertNeutral(view.Sample(5), "focus loss");
            view.OnApplicationFocus(true);
            Assert.That(view.Sample(6).Throttle, Is.EqualTo(1f));

            view.OnApplicationPause(true);
            AssertNeutral(view.Sample(7), "pause");
            view.OnApplicationPause(false);
            Assert.That(view.Sample(8).Throttle, Is.EqualTo(1f));

            view.SetEnabled(false);
            AssertNeutral(view.Sample(9), "disable");
            view.SetEnabled(true);
            Assert.That(view.Sample(10).Throttle, Is.EqualTo(1f));

            view.SetVisible(false);
            AssertNeutral(view.Sample(11), "view switch");
            view.SetVisible(true);
            Assert.That(view.Sample(12).Throttle, Is.EqualTo(1f));

            view.Dispose();
            AssertNeutral(view.Sample(13), "dispose");
        }

        [Test]
        public void OrientationPolicyMapsGamesAndPlatformDefault()
        {
            Type policy = FindType("ARParty.Core.GameFlow.GameOrientationPolicy");
            Type flagsType = FindType("ARParty.Core.GameFlow.DeviceOrientationFlags");
            MethodInfo get = policy.GetMethod("GetAllowed");
            Assert.That(get, Is.Not.Null);

            object PlatformDefault = Enum.Parse(flagsType, "Portrait");
            object full = get.Invoke(null, new object[] { "bubble_rain" });
            Assert.That(full.ToString(), Is.EqualTo("Portrait, LandscapeLeft, LandscapeRight"),
                "Bubble Rain supports portrait and both landscape directions.");
            object rc = get.Invoke(null, new object[] { "rc_sprint" });
            Assert.That(rc.ToString(), Is.EqualTo("LandscapeLeft, LandscapeRight"),
                "RC Sprint is landscape only.");
            object platform = get.Invoke(null, new object[] { "treasure_hunt" });
            Assert.That(platform.ToString(), Is.EqualTo("Portrait"),
                "Unknown/future games fall back to the portrait platform default.");
            object none = get.Invoke(null, new object[] { null });
            Assert.That(none.ToString(), Is.EqualTo("Portrait"));
        }

        [Test]
        public void GameManagerAppliesGameOrientationOnStartAndRestoresPlatformOnExit()
        {
            Type gameManagerType = FindType("ARParty.Core.GameFlow.GameManager");
            Type policy = FindType("ARParty.Core.GameFlow.GameOrientationPolicy");

            var go = new GameObject("RCSprint_OrientationRoutingTest");
            try
            {
                Component manager = go.AddComponent(gameManagerType);
                Invoke(manager, "BeginRoomScanOnly");
                Invoke(manager, "FinishScanAndEnterLobby");

                // Platform screens stay portrait-locked. (Screen.orientation itself always
                // reports the Editor Game View's physical orientation, so only the
                // autorotate flags are asserted here; device behaviour needs a device.)
                Assert.That(Screen.autorotateToPortrait, Is.True, "portrait allowed in lobby");
                Assert.That(Screen.autorotateToLandscapeLeft, Is.False, "landscape blocked in lobby");

                Invoke(manager, "SelectGame", "rc_sprint");
                Invoke(manager, "StartSelectedGame");
                Assert.That(go.GetComponent(gameManagerType).GetType().GetProperty("CurrentState").GetValue(manager).ToString(), Is.EqualTo("Sandbox"));
                Assert.That(Screen.autorotateToLandscapeLeft, Is.True, "RC Sprint allows landscape");
                Assert.That(Screen.autorotateToLandscapeRight, Is.True);
                Assert.That(Screen.autorotateToPortrait, Is.False, "RC Sprint blocks portrait");

                Invoke(manager, "ReturnToLobby");
                Assert.That(Screen.autorotateToPortrait, Is.True, "lobby restores portrait");
                Assert.That(Screen.autorotateToLandscapeLeft, Is.False, "lobby blocks landscape again");

                Invoke(manager, "SelectGame", "bubble_rain");
                Invoke(manager, "StartSelectedGame");
                Assert.That(Screen.autorotateToPortrait, Is.True, "Bubble Rain keeps portrait");
                Assert.That(Screen.autorotateToLandscapeLeft, Is.True, "Bubble Rain allows landscape");
                Assert.That(Screen.autorotateToLandscapeRight, Is.True);

                Invoke(manager, "ReturnToHome");
                Assert.That(Screen.autorotateToPortrait, Is.True, "home restores portrait");
                Assert.That(Screen.autorotateToLandscapeLeft, Is.False, "home blocks landscape");
                Assert.That(Screen.autorotateToLandscapeRight, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SandboxBuildsFromResourcesAndDrivesWithInput()
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            Assert.That(course, Is.Not.Null, "Course asset must load from Resources.");
            Assert.That(config, Is.Not.Null, "Vehicle config must load from Resources.");
            Assert.That(carPrefab, Is.Not.Null, "Car prefab must load from Resources.");

            // Validate the car prefab hierarchy used by RCCarVisual.
            foreach (string wheel in new[] { "FL", "FR", "BL", "BR" })
            {
                Assert.That(carPrefab.transform.Find(wheel), Is.Not.Null, "Wheel node " + wheel + " must exist.");
            }

            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            using var sandbox = new RCSprintSandbox(
                course, config, carPrefab,
                Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                Resources.Load<Material>("RCSprint/RCSprint_Line"),
                Resources.Load<Material>("RCSprint/RCSprint_Block"),
                Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                router, Vector3.zero, Quaternion.identity,
                Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop"));

            Assert.That(sandbox.Root, Is.Not.Null);
            Assert.That(sandbox.Motor, Is.Not.Null);
            Assert.That(sandbox.ChaseCamera, Is.Not.Null);

            try
            {
                // Full throttle for 1.2 s: the car must accelerate and travel +Z
                // (the first block sits at z=0.9, so 60 ticks stop safely short of it).
                keyboard.Press(Key.W);
                float maxSpeedSeen = 0f;
                float maxZ = 0f;
                for (uint tick = 1; tick <= 60; tick++)
                {
                    sandbox.SimTick(tick, SimWorld.TickSeconds);
                    Physics.Simulate(SimWorld.TickSeconds);
                    if (sandbox.SpeedMetresPerSecond > maxSpeedSeen) maxSpeedSeen = sandbox.SpeedMetresPerSecond;
                    if (sandbox.Motor.Body.position.z > maxZ) maxZ = sandbox.Motor.Body.position.z;
                }

                Assert.That(maxSpeedSeen, Is.GreaterThan(0.6f),
                    "The car must reach driving speed under throttle.");
                Assert.That(maxZ, Is.GreaterThan(0.3f),
                    "The car must travel down the track (+Z).");

                // Release everything: next tick is neutral.
                keyboard.ReleaseAll();
                DriveCommand neutral = sandbox.Input.Sample(101);
                AssertNeutral(neutral, "release");

                // Reset returns the car to the start pose.
                sandbox.ResetCar();
                Assert.That(sandbox.Motor.Body.position,
                    Is.EqualTo(course.startPosition).Within(0.001f), "Reset restores the start pose.");
                Assert.That(sandbox.Finished, Is.False, "Reset clears the finished flag.");
            }
            finally
            {
                sandbox.DisposeImmediate();
            }
        }

        [Test]
        public void SandboxDetectsFinishLineCrossing()
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            using var sandbox = new RCSprintSandbox(
                course, config, carPrefab,
                Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                Resources.Load<Material>("RCSprint/RCSprint_Line"),
                Resources.Load<Material>("RCSprint/RCSprint_Block"),
                Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                router, Vector3.zero, Quaternion.identity, null);

            try
            {
                bool finishedFired = false;
                sandbox.OnFinished += () => finishedFired = true;

                // Look-ahead slalom driver: aim for the lane opposite the next block
                // ahead, brake while changing lanes, full gas once lined up. Blocks sit
                // 1.2 m apart (z = 0.9 / 2.1 / 3.3) with lanes at +/-0.32 m, which the
                // measured 0.49 m turning radius clears with margin on a 1.4 m track.
                Assert.That(router.TryBeginSteer(1), Is.True);

                // Closest lateral gap recorded per block, computed from the chassis box
                // so the test proves the car physically cleared each obstacle.
                float halfWidth = config.chassisSizeMetres.x * 0.5f;
                float halfLength = config.chassisSizeMetres.z * 0.5f;
                var closestGap = new float[course.blocks.Length];
                for (int i = 0; i < closestGap.Length; i++) closestGap[i] = float.MaxValue;

                for (uint tick = 1; tick <= 2400 && !sandbox.Finished; tick++)
                {
                    Rigidbody body = sandbox.Motor.Body;
                    Vector3 pos = body.position;

                    float targetX = 0f;
                    for (int i = 0; i < course.blocks.Length; i++)
                    {
                        if (course.blocks[i].center.z > pos.z - 0.10f)
                        {
                            targetX = course.blocks[i].center.x < 0f ? 0.32f : -0.32f;
                            break;
                        }
                    }

                    float error = targetX - pos.x;
                    float steer = Mathf.Clamp(error * 3.2f - body.linearVelocity.x * 2.4f, -0.8f, 0.8f);
                    router.TrySetSteer(1, steer);

                    // Brake from the gas pedal while a lane change is still needed.
                    if (Mathf.Abs(error) > 0.10f && sandbox.SpeedMetresPerSecond > 0.8f)
                    {
                        router.ReleasePointer(2);
                        router.TryBeginPedal(3, DriveControl.Brake);
                    }
                    else
                    {
                        router.ReleasePointer(3);
                        router.TryBeginPedal(2, DriveControl.Gas);
                    }

                    sandbox.SimTick(tick, SimWorld.TickSeconds);
                    Physics.Simulate(SimWorld.TickSeconds);

                    // Track clearance while the chassis footprint overlaps the block's Z band.
                    Vector3 now = sandbox.Motor.Body.position;
                    for (int i = 0; i < course.blocks.Length; i++)
                    {
                        CourseBlock block = course.blocks[i];
                        float blockMinZ = block.center.z - block.size.z * 0.5f;
                        float blockMaxZ = block.center.z + block.size.z * 0.5f;
                        if (now.z + halfLength < blockMinZ || now.z - halfLength > blockMaxZ) continue;

                        float blockMinX = block.center.x - block.size.x * 0.5f;
                        float blockMaxX = block.center.x + block.size.x * 0.5f;
                        float gap = Mathf.Max(blockMinX - (now.x + halfWidth), (now.x - halfWidth) - blockMaxX);
                        closestGap[i] = Mathf.Min(closestGap[i], gap);
                    }
                }

                for (int i = 0; i < course.blocks.Length; i++)
                {
                    Assert.That(closestGap[i], Is.GreaterThan(0.05f),
                        "Car must clear block '" + course.blocks[i].id + "' by at least 5 cm; measured gap=" +
                        closestGap[i].ToString("F3") + " m");
                }

                Assert.That(sandbox.Finished, Is.True, "Car should clear the slalom and cross the finish. z=" +
                    sandbox.Motor.Body.position.z.ToString("F2") + " x=" + sandbox.Motor.Body.position.x.ToString("F2"));
                Assert.That(sandbox.Motor.ResetSequence, Is.EqualTo(0u), "Car must not leave the track.");
                Assert.That(finishedFired, Is.True, "OnFinished event must fire.");
            }
            finally
            {
                sandbox.DisposeImmediate();
            }
        }

        [Test]
        public void SandboxFinishesOnStraightLane()
        {
            // Same playable course, blocks removed: isolates straight-line driving and
            // finish detection from the slalom. This is a clone for this test only; the
            // shipped course asset is never modified.
            CourseDefinition shipped = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            CourseDefinition openCourse = ScriptableObject.CreateInstance<CourseDefinition>();
            openCourse.boundsMin = shipped.boundsMin;
            openCourse.boundsMax = shipped.boundsMax;
            openCourse.startPosition = shipped.startPosition;
            openCourse.startHeadingDegrees = shipped.startHeadingDegrees;
            openCourse.finishZMetres = shipped.finishZMetres;
            openCourse.finishWidthMetres = shipped.finishWidthMetres;
            openCourse.minimumClearanceMetres = shipped.minimumClearanceMetres;
            openCourse.blocks = new CourseBlock[0];

            VehicleConfig config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            GameObject carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            var router = new RCCarInputRouter(new FakeKeyboardSource());
            using var sandbox = new RCSprintSandbox(
                openCourse, config, carPrefab,
                Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                Resources.Load<Material>("RCSprint/RCSprint_Line"),
                Resources.Load<Material>("RCSprint/RCSprint_Block"),
                Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                router, Vector3.zero, Quaternion.identity, null);

            try
            {
                bool finishedFired = false;
                sandbox.OnFinished += () => finishedFired = true;

                Assert.That(router.TryBeginSteer(1), Is.True);
                Assert.That(router.TryBeginPedal(2, DriveControl.Gas), Is.True);

                for (uint tick = 1; tick <= 600 && !sandbox.Finished; tick++)
                {
                    Assert.That(router.TrySetSteer(1, 0f), Is.True);
                    sandbox.SimTick(tick, SimWorld.TickSeconds);
                    Physics.Simulate(SimWorld.TickSeconds);
                }

                Assert.That(sandbox.Finished, Is.True, "Straight lane run must cross the finish line. z=" +
                    sandbox.Motor.Body.position.z.ToString("F2"));
                Assert.That(sandbox.Motor.Body.position.x, Is.EqualTo(0f).Within(0.05f),
                    "Straight lane run must not drift sideways.");
                Assert.That(finishedFired, Is.True, "OnFinished event must fire on a straight finish run.");
            }
            finally
            {
                sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(openCourse);
            }
        }

        private static void AssertNeutral(DriveCommand command, string context)
        {
            Assert.That(command.Steer, Is.EqualTo(0f), context + " steer");
            Assert.That(command.Throttle, Is.EqualTo(0f), context + " throttle");
            Assert.That(command.Brake, Is.EqualTo(0f), context + " brake");
        }

        [UnityTest]
        public IEnumerator LobbyDropdownOpensSelectsAndUpdatesIconAndName()
        {
            yield return LoadPlatformSceneForTest();

            var root = GetLobbyRoot();
            var select = root.Q<Button>("GameSelectButton");
            var list = root.Q<VisualElement>("GameListPopup");
            var name = root.Q<Label>("GameNameLabel");
            var icon = root.Q<VisualElement>("GameIcon");
            Assert.That(select, Is.Not.Null, "GameSelectButton must exist in the shipped lobby UXML.");
            Assert.That(list, Is.Not.Null, "GameListPopup must exist in the shipped lobby UXML.");
            Assert.That(name, Is.Not.Null, "GameNameLabel must exist in the shipped lobby UXML.");
            Assert.That(icon, Is.Not.Null, "GameIcon must exist in the shipped lobby UXML.");

            // Deterministic host lobby so the dropdown is enabled (guests are locked out).
            yield return EnterHostLobby();
            Assert.That(select.enabledSelf, Is.True, "Host must be able to open the game dropdown.");
            yield return null;

            // Open the list with a real tap.
            SimulateTap(select);

            Assert.That(list.ClassListContains("hidden"), Is.False, "Game list must open on tap.");
            Assert.That(select.ClassListContains("is-open"), Is.True, "Open state class must be set.");

            // Layout contract: the expanded list starts below the selector it belongs to,
            // so it can never cover the selected-game control.
            yield return null;
            Rect selectBounds = select.worldBound;
            Rect listBounds = list.worldBound;
            Assert.That(listBounds.yMin, Is.GreaterThanOrEqualTo(selectBounds.yMax - 0.5f),
                $"Expanded list (top {listBounds.yMin:F1}) must sit below the selector (bottom {selectBounds.yMax:F1}).");
            Assert.That(listBounds.height, Is.GreaterThan(20f), "Expanded list must have real height.");

            // Selecting a game closes the list and updates the icon and the name.
            var rcChoice = root.Q<Button>("GameChoice1");
            Assert.That(rcChoice, Is.Not.Null);
            SimulateTap(rcChoice);

            Assert.That(list.ClassListContains("hidden"), Is.True, "Game list must close after selection.");
            Assert.That(name.text, Is.EqualTo("RC Sprint"), "Name label must update immediately.");
            Assert.That(icon.ClassListContains("is-rcsprint"), Is.True, "Icon must switch to the RC car.");

            // Tapping the selector again opens it, and a tap on an unrelated element closes it.
            SimulateTap(select);
            Assert.That(list.ClassListContains("hidden"), Is.False, "Selector must re-open the list.");
            SimulateTap(root.Q<Label>("PlayersHeaderLabel"));
            Assert.That(list.ClassListContains("hidden"), Is.True, "A tap outside the dropdown must close it.");

            // Switch back to Bubble Rain to leave clean state.
            SimulateTap(select);
            yield return null; // the list is laid out on the next frame after it is shown
            var bubbleChoice = root.Q<Button>("GameChoice0");
            SimulateTap(bubbleChoice);
            Assert.That(name.text, Is.EqualTo("Bubble Rain"));
            Assert.That(icon.ClassListContains("is-rcsprint"), Is.False, "Icon must switch back to bubbles.");
        }

        [UnityTest]
        public IEnumerator RoomCodeButtonCopiesCodeToClipboard()
        {
            yield return LoadPlatformSceneForTest();

            var root = GetLobbyRoot();
            var roomButton = root.Q<Button>("RoomCodeButton");
            var codeLabel = root.Q<Label>("RoomCodeLabel");
            Assert.That(roomButton, Is.Not.Null, "RoomCodeButton must exist in the shipped lobby UXML.");
            Assert.That(codeLabel, Is.Not.Null, "RoomCodeLabel must exist in the shipped lobby UXML.");

            // Deterministic host lobby so a room code exists.
            yield return EnterHostLobby();

            string roomCode = codeLabel.text;
            Assert.That(roomCode, Is.Not.EqualTo("-----"), "Room code must be present in the lobby.");
            Assert.That(roomCode.Length, Is.EqualTo(5), "Room code is 5 characters.");

            // The OS clipboard is not reliable inside the Editor test runner, so the controller's
            // clipboard boundary is replaced with a recording fake. The production implementation
            // (SystemClipboard over JNI on Android, GUIUtility elsewhere) is covered separately.
            RecordingClipboard fakeClipboard = InjectClipboard();

            SimulateTap(roomButton);

            Assert.That(fakeClipboard.LastSetText, Is.EqualTo(roomCode), "Clipboard must receive the room code.");
            Assert.That(roomButton.ClassListContains("is-copied"), Is.True, "Copied state class must be set.");
            Assert.That(codeLabel.text, Is.EqualTo("Copied"), "Brief copied feedback must be shown.");
        }

        [UnityTest]
        public IEnumerator ShareButtonSendsRoomCodeInviteAndCopiesWhenUnsupported()
        {
            yield return LoadPlatformSceneForTest();

            var root = GetLobbyRoot();
            var shareButton = root.Q<Button>("ShareRoomCodeButton");
            Assert.That(shareButton, Is.Not.Null, "ShareRoomCodeButton must exist beside the copy button in the lobby.");

            yield return EnterHostLobby();
            RecordingClipboard fakeClipboard = InjectClipboard();

            // A supported share sheet receives the invitation; nothing is silently swallowed.
            RecordingShare fakeShare = InjectShareService(true);
            Assert.That(shareButton.enabledSelf, Is.True, "Share button must be enabled inside a room.");
            Assert.That(shareButton.worldBound.xMax, Is.LessThanOrEqualTo(Screen.width + 0.5f),
                "Share button must be on screen. bounds=" + shareButton.worldBound + " screen=" + Screen.width + "x" + Screen.height);
            bool probeClicked = false;
            shareButton.RegisterCallback<ClickEvent>(_ => probeClicked = true);
            SimulateTap(shareButton);

            string code = GetRoomCode();
            Assert.That(probeClicked, Is.True, "Tap on the share pill must raise a click on the button.");
            Assert.That(fakeShare.CallCount, Is.EqualTo(1), "One tap must open the share sheet once.");
            Assert.That(fakeShare.Title, Is.EqualTo("AR Party"));
            Assert.That(fakeShare.Message, Does.Contain(code), "Share text must carry the room code.");
            Assert.That(fakeShare.Message, Does.Not.Contain("://"),
                "Code-only sharing: no link is sent while deep-link registration is deferred.");

            // Without a share sheet the invite still lands on the clipboard (no dead button).
            // The controller must not pretend to open a share sheet it does not have.
            RecordingShare unsupported = InjectShareService(false);
            Assert.That(unsupported.IsSupported, Is.False);
            SimulateTap(shareButton);
            Assert.That(unsupported.CallCount, Is.EqualTo(0), "No share attempt when the platform has no share sheet.");
            Assert.That(fakeClipboard.LastSetText, Does.Contain(code), "Fallback copy must carry the invitation.");
            Assert.That(fakeClipboard.LastSetText, Does.Not.Contain("://"),
                "Fallback copy is code-only as well.");
            Assert.That(shareButton.ClassListContains("is-copied"), Is.True,
                "The fallback must show copied feedback on the share button.");
            Assert.That(root.Q<Label>("ShareRoomCodeLabel"), Is.Null,
                "Share must be icon-only (no text label).");
        }

        [UnityTest]
        public IEnumerator LobbyTitleCentersOnScreenAndShareIconHasTouchTarget()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();
            yield return null;

            var root = GetLobbyRoot();
            var title = root.Q<Label>(className: "lobby-title");
            var share = root.Q<Button>("ShareRoomCodeButton");
            var shareIcon = share?.Q<VisualElement>(className: "share-icon");
            Assert.That(title, Is.Not.Null, "Lobby title label must exist.");
            Assert.That(share, Is.Not.Null);
            Assert.That(shareIcon, Is.Not.Null, "Share icon must exist.");

            float panelCenter = title.panel.visualTree.worldBound.center.x;
            Assert.That(title.worldBound.center.x, Is.EqualTo(panelCenter).Within(1f),
                "Lobby title must be centered relative to the screen, not shifted by the right-side pills. " +
                "title=" + title.worldBound + " panel=" + title.panel.visualTree.worldBound);
            Assert.That(share.Query<Label>().ToList().Count, Is.EqualTo(0),
                "Share button must not render text.");
            Assert.That(share.worldBound.width, Is.GreaterThanOrEqualTo(40f), "Share touch target width");
            Assert.That(share.worldBound.height, Is.GreaterThanOrEqualTo(40f), "Share touch target height");
            Assert.That(shareIcon.worldBound.width, Is.GreaterThanOrEqualTo(18f), "Share icon visible size");
            Assert.That(shareIcon.worldBound.height, Is.GreaterThanOrEqualTo(18f), "Share icon visible height");
        }

        [UnityTest]
        public IEnumerator HeldGasMovesArAnchoredCarWithAutoPhysicsAndVisualFollows()
        {
            Assert.That(previousSimulationMode, Is.EqualTo(SimulationMode.FixedUpdate),
                "Project physics must auto-simulate in FixedUpdate; Script mode leaves the RC car stationary.");
            Physics.simulationMode = SimulationMode.FixedUpdate;

            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            var anchorGo = new GameObject("AutoPhysicsAnchor");
            anchorGo.transform.SetPositionAndRotation(new Vector3(2f, 0.45f, 1f), Quaternion.Euler(0f, 37f, 0f));
            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            var simGo = new GameObject("AutoPhysicsSimWorld");
            var sim = simGo.AddComponent<SimWorld>();
            RCSprintSandbox sandbox = null;
            try
            {
                sandbox = new RCSprintSandbox(
                    course, config, carPrefab,
                    Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                    Resources.Load<Material>("RCSprint/RCSprint_Line"),
                    Resources.Load<Material>("RCSprint/RCSprint_Block"),
                    Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                    router, Vector3.zero, Quaternion.identity, null,
                    anchorGo.transform, arMode: true);
                sandbox.BindTo(sim);

                Vector3 startPosition = sandbox.Motor.Body.position;
                keyboard.Press(Key.W);
                float startTime = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - startTime < 1.6f)
                {
                    yield return null;
                    sandbox.UpdatePresentation(Time.deltaTime);
                }
                sandbox.UpdatePresentation(Time.deltaTime);

                Vector3 displacement = sandbox.Motor.Body.position - startPosition;
                Vector3 flatDisplacement = new Vector3(displacement.x, 0f, displacement.z);
                Assert.That(sim.Tick, Is.GreaterThan(30), "FixedUpdate must step the simulation in real time.");
                Assert.That(flatDisplacement.magnitude, Is.GreaterThan(0.12f),
                    "Held gas must move the car; bodyPos=" + sandbox.Motor.Body.position);
                Assert.That(Vector3.Dot(flatDisplacement.normalized, anchorGo.transform.forward),
                    Is.GreaterThan(0.95f), "Car must drive along the anchored floor forward direction.");
                Assert.That(sandbox.Motor.GetState().Grounded, Is.True, "Car must be grounded while driving.");

                Transform visual = sandbox.Root.transform.Find("RCSprint_CarVisual");
                Assert.That(visual, Is.Not.Null);
                Assert.That(visual.position.x, Is.EqualTo(sandbox.Motor.Body.position.x).Within(0.002f),
                    "Visual car must follow the physics body in X.");
                Assert.That(visual.position.z, Is.EqualTo(sandbox.Motor.Body.position.z).Within(0.002f),
                    "Visual car must follow the physics body in Z.");
                Assert.That(sandbox.Motor.Body.position.y - anchorGo.transform.position.y,
                    Is.LessThan(0.08f), "Car physics body must stay on the anchored floor, not float away.");
                Assert.That(sandbox.Motor.Body.isKinematic, Is.False, "Driven car must be a dynamic Rigidbody.");
            }
            finally
            {
                if (sandbox != null) sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(simGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
            }
        }

        [Test]
        public void ShareInviteDeepLinkRoundTripsTheRoomCode()
        {
            Type invite = FindType("ARParty.Core.UI.ShareInvite");
            MethodInfo buildLink = invite.GetMethod("BuildJoinLink", BindingFlags.Public | BindingFlags.Static);
            MethodInfo parse = invite.GetMethod("TryParseRoomCode", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildLink, Is.Not.Null);
            Assert.That(parse, Is.Not.Null);

            string link = (string)buildLink.Invoke(null, new object[] { "abcde" });
            Assert.That(link, Is.EqualTo("arpartygame://join?code=ABCDE"), "Deep link shape is stable.");

            object[] args = { link, null };
            Assert.That((bool)parse.Invoke(null, args), Is.True, "Own link must parse.");
            Assert.That(args[1], Is.EqualTo("ABCDE"), "Parsed code must match.");

            object[] bad = { "https://example.com/join?code=ABCDE", null };
            Assert.That((bool)parse.Invoke(null, bad), Is.False, "Foreign URLs must be rejected.");
            object[] junk = { "arpartygame://join", null };
            Assert.That((bool)parse.Invoke(null, junk), Is.False, "A link without a code must be rejected.");
        }

        [Test]
        public void JoinRejectsUnknownCodesAndAcceptsLiveHostedRoom()
        {
            Type sessionType = FindType("ARParty.Core.GameFlow.PartySessionState");
            object host = Activator.CreateInstance(sessionType);
            try
            {
                Invoke(host, "HostLocalRoom");
                string code = (string)sessionType.GetProperty("RoomCode").GetValue(host);
                Assert.That(code.Length, Is.EqualTo(5), "Host room code is 5 characters.");

                object guest = Activator.CreateInstance(sessionType);
                Assert.That((bool)Invoke(guest, "TryJoinLocalRoom", code), Is.True,
                    "A live room hosted on this device must be joinable.");
                Assert.That((bool)sessionType.GetProperty("IsInRoom").GetValue(guest), Is.True);
                Assert.That((bool)sessionType.GetProperty("IsHost").GetValue(guest), Is.False);

                object stranger = Activator.CreateInstance(sessionType);
                string unknown = code == "AAAAA" ? "BBBBB" : "AAAAA";
                Assert.That((bool)Invoke(stranger, "TryJoinLocalRoom", unknown), Is.False,
                    "An arbitrary valid-looking code with no host must be rejected.");
                Assert.That((bool)sessionType.GetProperty("IsInRoom").GetValue(stranger), Is.False,
                    "Failed join must not create a fake room.");
                string status = (string)sessionType.GetProperty("StatusMessage").GetValue(stranger);
                Assert.That(status, Does.Contain("not found"), "Failure must give clear feedback.");

                Assert.That((bool)Invoke(stranger, "TryJoinLocalRoom", "ZZ"), Is.False, "Short codes are rejected.");
                Assert.That((bool)Invoke(stranger, "TryJoinLocalRoom", "IIIII"), Is.False,
                    "Codes with forbidden characters are rejected.");

                Invoke(host, "LeaveRoom");
                object late = Activator.CreateInstance(sessionType);
                Assert.That((bool)Invoke(late, "TryJoinLocalRoom", code), Is.False,
                    "A room that was closed is no longer available.");
            }
            finally
            {
                try { Invoke(host, "LeaveRoom"); } catch { }
            }
        }

        [Test]
        public void BubbleAimIgnoresEmptySpaceAroundBubbleAndStalePoppedReferences()
        {
            Type controllerType = FindType("ARParty.Games.BubbleRain.BubbleRainController");
            Type entityType = FindType("ARParty.Games.BubbleRain.BubbleEntity");
            var controllerGo = new GameObject("BubbleRain_AimTest");
            var bubbleGo = new GameObject("Bubble_AimTest");
            try
            {
                Component controller = controllerGo.AddComponent(controllerType);
                bubbleGo.transform.position = new Vector3(0f, 0f, 1f);
                bubbleGo.transform.localScale = Vector3.one * 0.34f;
                Component bubble = bubbleGo.AddComponent(entityType);

                FieldInfo listField = controllerType.GetField("activeBubbles",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(listField, Is.Not.Null);
                var activeList = (IList)listField.GetValue(controller);
                activeList.Add(bubble);

                MethodInfo find = controllerType.GetMethod("FindClosestHitBubble",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(find, Is.Not.Null);

                Ray centerRay = new Ray(Vector3.zero, Vector3.forward);
                Assert.That(find.Invoke(controller, new object[] { centerRay, 0f }), Is.SameAs(bubble),
                    "A ray through the bubble centre must hit the visible sphere.");

                // Bubble radius is 0.17 m. A ray 0.30 m off-axis has no visible bubble under
                // the crosshair and must not lock (the old additive assist radius did lock).
                Ray offAxisRay = new Ray(new Vector3(0.30f, 0f, 0f), Vector3.forward);
                Assert.That(find.Invoke(controller, new object[] { offAxisRay, 0f }), Is.Null,
                    "Empty space near a bubble must not trigger cursor lock.");

                // A stale aimed-bubble reference must not keep the cursor in the aimed state.
                FieldInfo aimedField = controllerType.GetField("aimedBubble",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                aimedField.SetValue(controller, bubble);
                PropertyInfo aiming = controllerType.GetProperty("IsAimingAtBubble");
                Assert.That((bool)aiming.GetValue(controller), Is.True);

                entityType.GetMethod("MarkPopped").Invoke(bubble, null);
                Assert.That((bool)aiming.GetValue(controller), Is.False,
                    "A popped/destroyed bubble must not keep the crosshair locked.");
                Assert.That(find.Invoke(controller, new object[] { centerRay, 0f }), Is.Null,
                    "Popped bubbles are skipped by hit detection.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerGo);
                UnityEngine.Object.DestroyImmediate(bubbleGo);
            }
        }

        [Test]
        public void ARFreeDriveUsesArCameraGroundOnlyCourseAndSitsOnFloor()
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            var anchorGo = new GameObject("TestAnchor");
            anchorGo.transform.SetPositionAndRotation(new Vector3(1.5f, 0.4f, 2.5f), Quaternion.Euler(0f, 45f, 0f));

            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            RCSprintSandbox sandbox = null;
            try
            {
                sandbox = new RCSprintSandbox(
                    course, config, carPrefab,
                    Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                    Resources.Load<Material>("RCSprint/RCSprint_Line"),
                    Resources.Load<Material>("RCSprint/RCSprint_Block"),
                    Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                    router, Vector3.zero, Quaternion.identity,
                    Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop"),
                    anchorGo.transform, arMode: true);

                Assert.That(sandbox.IsARMode, Is.True);
                Assert.That(sandbox.Root.transform.parent, Is.SameAs(anchorGo.transform),
                    "Course root must be parented to the AR anchor.");
                Assert.That(sandbox.Root.transform.localPosition, Is.EqualTo(Vector3.zero));
                Assert.That(sandbox.ChaseCamera, Is.Null,
                    "AR free-drive must start on the tracked AR camera without creating a virtual camera.");
                Assert.That(sandbox.SupportsCameraSwitch, Is.True,
                    "Camera button can switch from the tracked AR view to clearly labelled virtual views.");
                Assert.That(sandbox.View, Is.EqualTo(RCSprintSandbox.CameraView.AR));
                var groundObject = sandbox.Root.transform.Find("RCCar_FreeDriveGround/Ground");
                Assert.That(groundObject, Is.Not.Null,
                    "AR free-drive keeps a bounded invisible ground slab.");
                var groundCollider = groundObject.GetComponent<BoxCollider>();
                Assert.That(groundCollider, Is.Not.Null);
                Assert.That(groundCollider.bounds.max.y, Is.EqualTo(anchorGo.transform.position.y).Within(0.002f),
                    "Ground slab top must coincide with the anchored floor height.");
                Assert.That(sandbox.Motor.Body.position, Is.EqualTo(anchorGo.transform.position).Within(0.001f),
                    "Car must spawn at the anchor position in world coordinates.");
                Assert.That(Vector3.Dot(sandbox.Motor.Body.transform.forward, anchorGo.transform.forward),
                    Is.EqualTo(1f).Within(0.001f),
                    "Car forward must match the rotated anchor floor forward.");
                Assert.That(sandbox.Root.transform.Find("RCSprint_CourseVisuals"), Is.Null,
                    "Race visuals (obstacles, finish line, track) are disabled for free driving.");

                // The visual model's lowest point must rest on the anchor floor height.
                float minY = float.MaxValue;
                foreach (Renderer r in sandbox.Root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                }
                Assert.That(minY, Is.EqualTo(anchorGo.transform.position.y).Within(0.02f),
                    "Car wheels must sit on the selected floor, not float or sink. minY=" + minY.ToString("F3"));

                // Free-drive ground is supported and the existing motor drives the car on it.
                keyboard.Press(Key.W);
                for (uint tick = 1; tick <= 60; tick++)
                {
                    sandbox.SimTick(tick, SimWorld.TickSeconds);
                    Physics.Simulate(SimWorld.TickSeconds);
                }
                sandbox.UpdatePresentation(SimWorld.TickSeconds * 3f);
                Vector3 local = sandbox.Root.transform.InverseTransformPoint(sandbox.Motor.Body.position);
                Assert.That(local.z, Is.GreaterThan(0.20f), "Car must accelerate on the AR ground slab. z=" + local.z.ToString("F2"));

                // World-space direction must follow the rotated anchor, not world Z.
                Vector3 worldStep = sandbox.Motor.Body.position - anchorGo.transform.position;
                Vector3 flatStep = new Vector3(worldStep.x, 0f, worldStep.z);
                Assert.That(Vector3.Dot(flatStep.normalized, anchorGo.transform.forward), Is.GreaterThan(0.95f),
                    "Displacement must follow the rotated anchor forward direction.");

                // The visual replica must follow the body and keep tyres on the floor.
                Transform visual = sandbox.Root.transform.Find("RCSprint_CarVisual");
                Assert.That(visual, Is.Not.Null);
                Assert.That(visual.position.x, Is.EqualTo(sandbox.Motor.Body.position.x).Within(0.002f));
                Assert.That(visual.position.z, Is.EqualTo(sandbox.Motor.Body.position.z).Within(0.002f));
                float settledMinY = float.MaxValue;
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.bounds.min.y < settledMinY) settledMinY = r.bounds.min.y;
                }
                Assert.That(settledMinY, Is.EqualTo(anchorGo.transform.position.y).Within(0.03f),
                    "Tyres must remain on the floor after settling; minY=" + settledMinY.ToString("F3"));
            }
            finally
            {
                if (sandbox != null) sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(anchorGo);
            }
        }

        [Test]
        public void ARFreeDriveSandboxCanBeCreatedAndDisposedTenTimes()
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            int baselineCameras = UnityEngine.Object.FindObjectsByType<Camera>().Length;

            for (int i = 0; i < 10; i++)
            {
                var anchorGo = new GameObject("TestAnchor_" + i);
                anchorGo.transform.position = new Vector3(0f, 0.4f, i * 0.1f);
                RCSprintSandbox sandbox = null;
                try
                {
                    sandbox = new RCSprintSandbox(
                        course, config, carPrefab,
                        Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                        Resources.Load<Material>("RCSprint/RCSprint_Line"),
                        Resources.Load<Material>("RCSprint/RCSprint_Block"),
                        Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                        Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                        Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                        new RCCarInputRouter(new FakeKeyboardSource()),
                        Vector3.zero, Quaternion.identity,
                        Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop"),
                        anchorGo.transform, arMode: true);
                    Assert.That(sandbox.Motor, Is.Not.Null);
                }
                finally
                {
                    if (sandbox != null) sandbox.DisposeImmediate();
                    UnityEngine.Object.DestroyImmediate(anchorGo);
                }
            }

            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length,
                Is.EqualTo(baselineCameras), "AR free-drive must not leave cameras behind across cycles.");
            Assert.That(GameObject.Find("RCSprint_SandboxWorld"), Is.Null);
        }

        [Test]
        public void ARFreeDriveCameraSwitchingUsesLabelledVirtualViewsWithoutDisturbingDriving()
        {
            var anchorGo = new GameObject("CameraSwitchAnchor");
            anchorGo.transform.SetPositionAndRotation(new Vector3(1.5f, 0.4f, 2.5f), Quaternion.Euler(0f, 45f, 0f));
            int baselineCameras = UnityEngine.Object.FindObjectsByType<Camera>().Length;
            var keyboard = new FakeKeyboardSource();
            RCSprintSandbox sandbox = null;
            try
            {
                sandbox = CreateARSandboxForTest(anchorGo.transform, new RCCarInputRouter(keyboard));
                Assert.That(sandbox.View, Is.EqualTo(RCSprintSandbox.CameraView.AR));
                Assert.That(sandbox.ChaseCamera, Is.Null, "Tracked AR view starts without a virtual camera.");
                Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length, Is.EqualTo(baselineCameras));

                // Camera labels distinguish virtual approximations from the real AR feed.
                Assert.That(RCSprintSandboxHost.CameraLabelFor(RCSprintSandbox.CameraView.AR, true), Is.EqualTo("AR"));
                Assert.That(RCSprintSandboxHost.CameraLabelFor(RCSprintSandbox.CameraView.Chase, true),
                    Is.EqualTo("VIRTUAL · CHASE"));
                Assert.That(RCSprintSandboxHost.CameraLabelFor(RCSprintSandbox.CameraView.Cockpit, true),
                    Is.EqualTo("VIRTUAL · COCKPIT"));
                Assert.That(RCSprintSandboxHost.CameraLabelFor(RCSprintSandbox.CameraView.Chase, false),
                    Is.EqualTo("CHASE"));
                Assert.That(RCSprintSandboxHost.CameraLabelFor(RCSprintSandbox.CameraView.Cockpit, false),
                    Is.EqualTo("COCKPIT"));

                Vector3 anchorPosition = anchorGo.transform.position;
                Quaternion anchorRotation = anchorGo.transform.rotation;

                keyboard.Press(Key.W);
                for (uint tick = 1; tick <= 30; tick++) StepSandbox(sandbox, tick);
                sandbox.UpdatePresentation(SimWorld.TickSeconds * 3f);
                Assert.That(sandbox.SpeedMetresPerSecond, Is.GreaterThan(0.05f), "Car moves before switching view.");

                Rigidbody body = sandbox.Motor.Body;
                Vector3 positionBefore = body.position;
                Quaternion rotationBefore = body.rotation;
                Vector3 velocityBefore = body.linearVelocity;

                // AR -> virtual chase.
                Assert.That(sandbox.CycleCamera(), Is.EqualTo(RCSprintSandbox.CameraView.Chase));
                Assert.That(sandbox.ChaseCamera, Is.Not.Null, "Virtual chase camera is created lazily on switch.");
                Assert.That(sandbox.ChaseCamera.enabled, Is.True);
                Assert.That(sandbox.IsVirtualViewActive, Is.True);
                Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length,
                    Is.EqualTo(baselineCameras + 1), "Only one virtual camera is created.");
                Assert.That(body.position, Is.EqualTo(positionBefore), "Switch must not move the car.");
                Assert.That(Quaternion.Angle(body.rotation, rotationBefore), Is.LessThan(0.001f));
                Assert.That(body.linearVelocity, Is.EqualTo(velocityBefore), "Switch must not change physics velocity.");
                Assert.That(sandbox.Input.Sample(31).Throttle, Is.EqualTo(1f), "Held gas survives camera switch.");
                Assert.That(anchorGo.transform.position, Is.EqualTo(anchorPosition), "AR anchor must stay put.");
                Assert.That(Quaternion.Angle(anchorGo.transform.rotation, anchorRotation), Is.LessThan(0.001f));

                float chaseDistance = Vector3.Distance(sandbox.ChaseCamera.transform.position, body.position);
                Assert.That(chaseDistance, Is.GreaterThan(0.35f), "Chase camera sits behind and above the car.");
                Assert.That(sandbox.ChaseCamera.depth, Is.GreaterThan(0f), "Virtual camera renders over the AR camera.");
                Assert.That(sandbox.ChaseCamera.backgroundColor.r, Is.LessThan(0.1f),
                    "Virtual view uses the clearly virtual navy background.");

                for (uint tick = 31; tick <= 60; tick++) StepSandbox(sandbox, tick);
                sandbox.UpdatePresentation(SimWorld.TickSeconds * 3f);
                Vector3 positionMid = body.position;
                Assert.That(Vector3.Distance(positionMid, positionBefore), Is.GreaterThan(0.05f),
                    "Car keeps driving while virtual chase view is active.");

                // Chase -> virtual roof approximation (same camera object, no extra allocation).
                Camera chaseCamera = sandbox.ChaseCamera;
                Assert.That(sandbox.CycleCamera(), Is.EqualTo(RCSprintSandbox.CameraView.Cockpit));
                Assert.That(sandbox.ChaseCamera, Is.SameAs(chaseCamera));
                Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length, Is.EqualTo(baselineCameras + 1));
                sandbox.UpdatePresentation(SimWorld.TickSeconds * 3f);
                float roofDistance = Vector3.Distance(sandbox.ChaseCamera.transform.position, body.position);
                Assert.That(roofDistance, Is.LessThan(chaseDistance + 0.05f),
                    "Cockpit view is the closer virtual onboard approximation.");

                for (uint tick = 61; tick <= 75; tick++) StepSandbox(sandbox, tick);
                Vector3 positionBeforeReturn = body.position;

                // Cockpit -> tracked AR view.
                Assert.That(sandbox.CycleCamera(), Is.EqualTo(RCSprintSandbox.CameraView.AR));
                Assert.That(sandbox.IsVirtualViewActive, Is.False);
                Assert.That(sandbox.ChaseCamera.enabled, Is.False, "Tracked AR camera is used again.");
                Assert.That(sandbox.Input.Sample(76).Throttle, Is.EqualTo(1f));
                for (uint tick = 76; tick <= 100; tick++) StepSandbox(sandbox, tick);
                Assert.That(Vector3.Distance(body.position, positionBeforeReturn), Is.GreaterThan(0.02f),
                    "Car keeps driving after returning to the tracked AR view.");
                Assert.That(anchorGo.transform.position, Is.EqualTo(anchorPosition));
                Assert.That(Quaternion.Angle(anchorGo.transform.rotation, anchorRotation), Is.LessThan(0.001f));
            }
            finally
            {
                if (sandbox != null) sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(anchorGo);
            }

            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length,
                Is.EqualTo(baselineCameras), "Virtual camera must be cleaned up with the sandbox.");
        }

        [Test]
        public void ARFreeDriveCollisionFeedbackUsesContactsRateLimitsAndAllowsReversing()
        {
            var anchorGo = new GameObject("CollisionTestAnchor");
            anchorGo.transform.SetPositionAndRotation(new Vector3(0f, 0.4f, 0f), Quaternion.identity);
            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            RCSprintSandbox sandbox = null;
            GameObject obstacle = null;
            try
            {
                sandbox = CreateARSandboxForTest(anchorGo.transform, router);

                // Temporary invisible test obstacle: a real static collider, not a real-world detection.
                obstacle = new GameObject("TempTestObstacle");
                obstacle.transform.SetParent(anchorGo.transform, false);
                obstacle.transform.localPosition = new Vector3(0f, 0.25f, 0.8f);
                var obstacleBox = obstacle.AddComponent<BoxCollider>();
                obstacleBox.size = new Vector3(0.6f, 0.5f, 0.08f);
                Physics.SyncTransforms();

                int impactEvents = 0;
                float lastEventSpeed = 0f;
                sandbox.OnImpact += speed =>
                {
                    impactEvents++;
                    lastEventSpeed = speed;
                };

                int lastCount = 0;
                int lastImpactTick = -1000;
                bool rateLimitViolated = false;
                keyboard.Press(Key.W);
                for (uint tick = 1; tick <= 180; tick++)
                {
                    StepSandbox(sandbox, tick);
                    if (sandbox.ObstacleImpactCount != lastCount)
                    {
                        if (lastImpactTick >= 0 && (int)tick - lastImpactTick < 15) rateLimitViolated = true;
                        lastImpactTick = (int)tick;
                        lastCount = sandbox.ObstacleImpactCount;
                    }
                }

                Assert.That(sandbox.ObstacleImpactCount, Is.GreaterThanOrEqualTo(1),
                    "Driving into a real collider must raise contact-based collision feedback.");
                Assert.That(impactEvents, Is.EqualTo(sandbox.ObstacleImpactCount));
                Assert.That(sandbox.LastImpactSpeed, Is.GreaterThanOrEqualTo(VehicleImpactSensor.DefaultMinimumImpactSpeed));
                Assert.That(lastEventSpeed, Is.EqualTo(sandbox.LastImpactSpeed).Within(0.0001f));
                Assert.That(sandbox.LastImpactWasBoundary, Is.False, "Temporary obstacle is not the virtual boundary.");
                Assert.That(sandbox.LastImpactSummary, Does.StartWith("obstacle:"));
                Assert.That(sandbox.LastImpactSummary, Does.Contain("TempTestObstacle"));
                Assert.That(sandbox.LastImpactSummary, Does.Contain("speed="));
                Assert.That(sandbox.BoundaryImpactCount, Is.EqualTo(0));
                Assert.That(rateLimitViolated, Is.False, "Repeated contact impacts must be rate-limited (~0.3 s).");
                Assert.That(impactEvents, Is.LessThanOrEqualTo(1 + 180 / 15),
                    "Sustained pushing must not spam impact feedback every tick.");

                Assert.That(sandbox.HasImpactAudioClip, Is.True);
                Assert.That(sandbox.ImpactAudioSource, Is.Not.Null);
                Assert.That(sandbox.ImpactAudioSource.clip, Is.Not.Null);
                Assert.That(sandbox.ImpactAudioSource.clip.length, Is.InRange(0.08f, 0.3f),
                    "Impact sound is a short thump, not a loop.");
                Assert.That(sandbox.ImpactAudioPlayCount, Is.EqualTo(sandbox.ObstacleImpactCount),
                    "Each rate-limited collision plays the impact sound once.");

                Rigidbody body = sandbox.Motor.Body;
                Vector3 blockedLocal = sandbox.Root.transform.InverseTransformPoint(body.position);
                Assert.That(blockedLocal.z, Is.LessThan(0.76f), "Car must be stopped by the obstacle face, not tunnel through.");
                Assert.That(blockedLocal.z, Is.GreaterThan(0.3f), "Car actually reached the obstacle.");

                // Releasing gas and holding brake at rest must reverse away from the obstacle.
                keyboard.ReleaseAll();
                keyboard.Press(Key.S);
                for (uint tick = 181; tick <= 182; tick++) StepSandbox(sandbox, tick);
                Assert.That(sandbox.LastCommand.Brake, Is.GreaterThan(0f), "Brake pedal command stays intact.");
                bool reversedAway = false;
                for (uint tick = 183; tick <= 340; tick++)
                {
                    StepSandbox(sandbox, tick);
                    Vector3 local = sandbox.Root.transform.InverseTransformPoint(body.position);
                    if (local.z < blockedLocal.z - 0.15f)
                    {
                        reversedAway = true;
                        break;
                    }
                }

                Assert.That(reversedAway, Is.True,
                    "Holding brake at rest must engage reverse so the car can back away from an obstacle.");
            }
            finally
            {
                keyboard.ReleaseAll();
                if (sandbox != null) sandbox.DisposeImmediate();
                if (obstacle != null) UnityEngine.Object.DestroyImmediate(obstacle);
                UnityEngine.Object.DestroyImmediate(anchorGo);
            }
        }

        [Test]
        public void ScannedFloorContainsCarAndWallStopsItBeforeEdge()
        {
            var room = new RoomArena();
            room.SetFloor(new List<Vector2>{ new(-1,-1),new(-1,1),new(1,1),new(1,-1) });
            room.AddWall(new List<Vector2>{new(-1,.65f),new(1,.65f)},0,1.2f);
            room.AddWall(new List<Vector2>{new(-1,.2f),new(1,.2f)},.65f,1.2f);
            Assert.That(room.Lines.Count,Is.EqualTo(5));
            Assert.That(room.Fits(Vector2.zero),Is.True);
            Assert.That(room.Fits(new Vector2(.95f,0)),Is.False);
            Assert.That(room.Fits(new Vector2(0,.61f)),Is.False);
            var anchor = new GameObject("RotatedFloor");
            anchor.transform.SetPositionAndRotation(new Vector3(3,.4f,-1),Quaternion.Euler(0,57,0));
            var keyboard = new FakeKeyboardSource();
            var sandbox = CreateARSandboxForTest(anchor.transform,new RCCarInputRouter(keyboard));
            try
            {
                room.Build(sandbox.Root.transform);
                Physics.SyncTransforms();
                keyboard.Press(Key.W);
                for(uint tick=1;tick<=100;tick++) StepSandbox(sandbox,tick);
                var z = anchor.transform.InverseTransformPoint(sandbox.Motor.Body.position).z;
                Assert.That(z, Is.InRange(.43f,.56f));
                Assert.That(sandbox.ObstacleImpactCount,Is.GreaterThan(0));
                sandbox.CycleCamera();
                sandbox.CycleCamera();
                Assert.That(sandbox.ChaseCamera.transform.Find("Dash").gameObject.activeSelf,Is.True);
                sandbox.CycleCamera();
                Assert.That(sandbox.Root.transform.Find("Virtual arena").gameObject.activeSelf,Is.False);
            }
            finally { sandbox.DisposeImmediate(); UnityEngine.Object.DestroyImmediate(anchor); }
        }

        [Test]
        public void ARFreeDriveVirtualBoundaryIsInvisibleAndContainsCar()
        {
            var anchorGo = new GameObject("BoundaryTestAnchor");
            anchorGo.transform.SetPositionAndRotation(new Vector3(0f, 0.4f, 0f), Quaternion.identity);
            var keyboard = new FakeKeyboardSource();
            RCSprintSandbox sandbox = null;
            try
            {
                sandbox = CreateARSandboxForTest(anchorGo.transform, new RCCarInputRouter(keyboard));

                Transform boundary = sandbox.Root.transform.Find("RCCar_FreeDriveGround/VirtualBoundary");
                Assert.That(boundary, Is.Not.Null, "AR free-drive builds a conservative virtual boundary around the placed car.");
                BoxCollider[] walls = boundary.GetComponentsInChildren<BoxCollider>(true);
                Assert.That(walls.Length, Is.EqualTo(4), "Boundary is a simple four-sided collider frame.");
                foreach (BoxCollider wall in walls)
                {
                    Assert.That(wall.gameObject.name, Does.StartWith("VirtualBoundary_"));
                    Assert.That(wall.GetComponent<VirtualBoundaryMarker>(), Is.Not.Null,
                        "Boundary colliders are explicitly marked as gameplay-only virtual walls.");
                    Assert.That(wall.isTrigger, Is.False, "Boundary physically contains the car.");
                    Assert.That(wall.GetComponent<Renderer>(), Is.Null, "Virtual boundary must be invisible while driving.");
                }
                Assert.That(boundary.GetComponentsInChildren<Renderer>(true).Length, Is.Zero);
                Assert.That(sandbox.Root.GetComponentsInChildren<Renderer>(true).Length, Is.Not.Zero,
                    "The car visual still renders; only the boundary is invisible.");

                int boundaryEvents = 0;
                sandbox.OnBoundaryImpact += _ => boundaryEvents++;
                int lastCount = 0;
                int lastImpactTick = -1000;
                bool rateLimitViolated = false;
                float maxLocalZ = float.MinValue;
                keyboard.Press(Key.W);
                for (uint tick = 1; tick <= 360; tick++)
                {
                    StepSandbox(sandbox, tick);
                    Vector3 local = sandbox.Root.transform.InverseTransformPoint(sandbox.Motor.Body.position);
                    if (local.z > maxLocalZ) maxLocalZ = local.z;
                    if (sandbox.BoundaryImpactCount != lastCount)
                    {
                        if (lastImpactTick >= 0 && (int)tick - lastImpactTick < 15) rateLimitViolated = true;
                        lastImpactTick = (int)tick;
                        lastCount = sandbox.BoundaryImpactCount;
                    }
                }

                Vector3 finalLocal = sandbox.Root.transform.InverseTransformPoint(sandbox.Motor.Body.position);
                Assert.That(sandbox.BoundaryImpactCount, Is.GreaterThanOrEqualTo(1),
                    "Car reaches and collides with the virtual boundary.");
                Assert.That(boundaryEvents, Is.EqualTo(sandbox.BoundaryImpactCount));
                Assert.That(sandbox.ObstacleImpactCount, Is.EqualTo(0), "Boundary feedback is reported separately from obstacles.");
                Assert.That(sandbox.LastImpactWasBoundary, Is.True);
                Assert.That(sandbox.LastImpactSummary, Does.StartWith("virtual-boundary:"));
                Assert.That(sandbox.LastImpactSummary, Does.Contain("VirtualBoundary_"));
                Assert.That(rateLimitViolated, Is.False, "Repeated boundary contact is rate-limited.");
                Assert.That(sandbox.ImpactAudioPlayCount,
                    Is.EqualTo(sandbox.ObstacleImpactCount + sandbox.BoundaryImpactCount));
                Assert.That(maxLocalZ, Is.LessThan(3.35f), "Car must not pass through or tunnel out of the virtual boundary.");
                Assert.That(finalLocal.z, Is.LessThan(3.3f));
                Assert.That(finalLocal.z, Is.GreaterThan(2.5f), "Car actually drove to the boundary instead of stopping early.");
                Assert.That(Mathf.Abs(finalLocal.x), Is.LessThan(3f));
                Assert.That(finalLocal.y, Is.GreaterThan(-0.2f), "Car stays on the floor slab, not falling off the edge.");
            }
            finally
            {
                keyboard.ReleaseAll();
                if (sandbox != null) sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(anchorGo);
            }
        }

        private static RCSprintSandbox CreateARSandboxForTest(Transform anchorParent, RCCarInputRouter router)
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            return new RCSprintSandbox(
                course, config, carPrefab,
                Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                Resources.Load<Material>("RCSprint/RCSprint_Line"),
                Resources.Load<Material>("RCSprint/RCSprint_Block"),
                Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                router, Vector3.zero, Quaternion.identity,
                Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop"),
                anchorParent, arMode: true);
        }

        private static void StepSandbox(RCSprintSandbox sandbox, uint tick)
        {
            sandbox.SimTick(tick, SimWorld.TickSeconds);
            Physics.Simulate(SimWorld.TickSeconds);
        }

        [UnityTest]
        public IEnumerator LocalClientJoinsAndDrivesWhenHostStarts()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var controller = GetLobbyController();
            var manager = controller.GetType().GetField("gameManager",F).GetValue(controller);
            Invoke(manager,"FinishScanAndEnterLobby");
            Assert.That((bool)Invoke(manager,"SelectGame","rc_sprint"),Is.True);
            var html=Resources.Load<TextAsset>("RCSprint/Controller");
            Assert.That(html,Is.Not.Null);
            using var link = new LocalDriveLink(System.Net.IPAddress.Loopback,html.text,"123456",0);
            manager.GetType().GetProperty("GuestLink").SetValue(manager,link);
            string id=Guid.NewGuid().ToString("N");
            string Request(string code,string owner)
            {
                using var tcp=new System.Net.Sockets.TcpClient();
                tcp.ReceiveTimeout=2000;
                tcp.Connect(System.Net.IPAddress.Loopback,new Uri(link.Address).Port);
                using var stream=tcp.GetStream();
                var msg=System.Text.Encoding.ASCII.GetBytes($"POST /drive/{code}/{owner}/0/1 HTTP/1.1\r\nHost: localhost\r\nContent-Length: 0\r\n\r\n");
                stream.Write(msg,0,msg.Length);
                using var reader=new System.IO.StreamReader(stream);
                return reader.ReadToEnd();
            }
            Assert.That(Request("000000",id),Does.Contain("403 Forbidden"));
            Assert.That(Request("123456",id),Does.Contain("200 OK"));
            Assert.That(Request("123456",Guid.NewGuid().ToString("N")),Does.Contain("403 Forbidden"));
            Assert.That((bool)Invoke(manager,"StartSelectedGame"),Is.True);
            Physics.simulationMode=SimulationMode.FixedUpdate;
            yield return null;
            yield return null;
            for(int i=0;i<5;i++){Request("123456",id);yield return new WaitForFixedUpdate();}
            var host=UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>();
            var guest=host.Sandbox.Root.transform.Find("GuestCar");
            Assert.That(guest,Is.Not.Null);
            Vector3 before=guest.position;
            for(int i=0;i<16;i++){Request("123456",id);yield return new WaitForFixedUpdate();}
            Assert.That(Vector3.Distance(before,guest.position),Is.GreaterThan(.02f));
            Assert.That(Request("123456",id),Does.Contain("\"cars\":[["));
            Invoke(manager,"ReturnToLobby");
            yield return null;
            Assert.That(guest==null,Is.True);
            manager.GetType().GetProperty("GuestLink").SetValue(manager,null);
        }

        [UnityTest]
        public IEnumerator RCSprintDrivingHudSeparatesMenuAndPlacementControls()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();

            object controller = GetLobbyController();
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object gameManager = controller.GetType().GetField("gameManager", F).GetValue(controller);

            Invoke(gameManager, "FinishScanAndEnterLobby");
            Assert.That((bool)Invoke(gameManager, "SelectGame", "rc_sprint"), Is.True);
            Assert.That((bool)Invoke(gameManager, "StartSelectedGame"), Is.True);
            yield return null;
            yield return null;
            yield return null;

            VisualElement root = GetLobbyRoot();
            var placeOverlay = root.Q<VisualElement>("SandboxPlaceOverlay");
            var menuOverlay = root.Q<VisualElement>("SandboxMenuOverlay");
            var controlsHost = root.Q<VisualElement>("RCCarControlsHost");
            var speedLayer = root.Q<VisualElement>("SandboxSpeedLayer");
            var topRight = root.Q<VisualElement>("SandboxTopRight");
            var menuButton = root.Q<Button>("SandboxMenuButton");
            var topCameraButton = root.Q<Button>("SandboxTopCameraButton");
            var cameraButton = root.Q<Button>("SandboxCameraButton");
            var cameraLabel = root.Q<Label>("SandboxCameraLabel");
            var resumeButton = root.Q<Button>("SandboxMenuResumeButton");
            var virtualCameraBanner = root.Q<VisualElement>("SandboxVirtualCameraBanner");

            Assert.That(placeOverlay, Is.Not.Null);
            Assert.That(menuOverlay, Is.Not.Null);
            Assert.That(controlsHost, Is.Not.Null);
            Assert.That(speedLayer, Is.Not.Null);
            Assert.That(topRight, Is.Not.Null);
            Assert.That(menuButton, Is.Not.Null);
            Assert.That(topCameraButton, Is.Not.Null);
            Assert.That(cameraButton, Is.Not.Null);
            Assert.That(cameraLabel, Is.Not.Null);
            Assert.That(resumeButton, Is.Not.Null);
            Assert.That(virtualCameraBanner, Is.Not.Null);
            Assert.That(virtualCameraBanner.ClassListContains("hidden"), Is.True,
                "Virtual camera identification badge stays hidden in the virtual fallback.");

            // Editor fallback is driving immediately: placement and pause overlays hidden,
            // driving HUD and controls visible. Full-screen wrappers must never block taps.
            Assert.That(placeOverlay.ClassListContains("hidden"), Is.True, "Placement overlay hidden while driving.");
            Assert.That(menuOverlay.ClassListContains("hidden"), Is.True, "Menu overlay starts closed.");
            Assert.That(controlsHost.ClassListContains("hidden"), Is.False, "Driving controls visible while driving.");
            Assert.That(speedLayer.ClassListContains("hidden"), Is.False, "Speed pill visible while driving.");
            Assert.That(topRight.ClassListContains("hidden"), Is.False, "Menu button visible while driving.");
            Assert.That(controlsHost.pickingMode, Is.EqualTo(PickingMode.Ignore),
                "Full-screen controls host must not intercept pointer input meant for other UI.");

            string topBefore = cameraLabel.text;
            SimulateTap(topCameraButton);
            yield return null;
            Assert.That(cameraLabel.text, Is.Not.EqualTo(topBefore),
                "Camera icon button beside the burger menu switches camera view.");
            Assert.That(cameraLabel.text, Does.Contain("COCKPIT"),
                "In the virtual fallback the camera button cycles chase to roof.");

            SimulateTap(menuButton);
            yield return null;
            Assert.That(menuOverlay.ClassListContains("hidden"), Is.False, "Pause menu opens from the menu button.");
            Assert.That(controlsHost.ClassListContains("hidden"), Is.True, "Driving controls hide while paused.");

            string before = cameraLabel.text;
            SimulateTap(cameraButton);
            yield return null;
            Assert.That(cameraLabel.text, Is.Not.EqualTo(before), "Camera row toggles the chase/roof label.");

            SimulateTap(resumeButton);
            yield return null;
            Assert.That(menuOverlay.ClassListContains("hidden"), Is.True, "Resume closes the pause menu.");
            Assert.That(controlsHost.ClassListContains("hidden"), Is.False, "Controls return after resume.");

            // Placement cannot run in the virtual fallback and must never duplicate-start.
            var host = UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>();
            Assert.That(host, Is.Not.Null);
            Assert.That(host.ConfirmPlacement(), Is.False, "Placement is rejected outside AR placement mode.");

            // Touch pedals/steering live in the UI controls view; the sandbox must share that
            // router or phone touches never reach the motor.
            object controlsView = controller.GetType().GetField("rcControlsView", F).GetValue(controller);
            Assert.That(controlsView, Is.Not.Null);
            object viewRouter = controlsView.GetType().GetProperty("Router").GetValue(controlsView);
            Assert.That(host.Sandbox, Is.Not.Null);
            Assert.That(ReferenceEquals(host.Sandbox.Input, viewRouter), Is.True,
                "Sandbox input must be the same router the touch controls drive.");
        }

        [UnityTest]
        public IEnumerator SteeringWheelPointerDragAccumulatesFullTurnsReversesAndSpringsBack()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();

            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object controller = GetLobbyController();
            object gameManager = controller.GetType().GetField("gameManager", F).GetValue(controller);
            Invoke(gameManager, "FinishScanAndEnterLobby");
            Assert.That((bool)Invoke(gameManager, "SelectGame", "rc_sprint"), Is.True);
            Assert.That((bool)Invoke(gameManager, "StartSelectedGame"), Is.True);
            yield return null;
            yield return null;
            yield return null;

            VisualElement root = GetLobbyRoot();
            VisualElement wheel = root.Q<VisualElement>("SteerWheel");
            Assert.That(wheel, Is.Not.Null, "Steering wheel must exist in the live RC Sprint HUD.");
            Assert.That(wheel.worldBound.width, Is.GreaterThan(40f), "Steering wheel must be laid out for drag.");
            Assert.That(wheel.worldBound.height, Is.GreaterThan(40f));

            var view = (RCCarControlsView)controller.GetType().GetField("rcControlsView", F).GetValue(controller);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.IsInteractive, Is.True, "Controls are live while driving in the virtual fallback.");

            Vector2 center = wheel.worldBound.center;
            float radius = Mathf.Min(wheel.worldBound.width, wheel.worldBound.height) * 0.32f;
            // Start at 12 o'clock on the wheel rather than its centre.
            Vector2 start = center + new Vector2(0f, -radius);
            SendWheelPointerEvent(wheel, EventType.MouseDown, start);
            Assert.That(view.Router.HasActiveTouch, Is.True, "Pointer down grabs the steering wheel.");
            Assert.That(view.Sample(1).Steer, Is.EqualTo(0f).Within(0.0001f),
                "Grabbing the wheel must not jump the steering angle.");

            // Drag two full clockwise turns (24 x 30 degrees). Steering saturates at 720 degrees
            // of wheel travel while the visible/accumulated wheel angle keeps increasing.
            uint tick = 2;
            float previousWheel = view.WheelAngle;
            for (int step = 1; step <= 24; step++)
            {
                float deg = -90f + step * 30f;
                Vector2 point = center + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * radius;
                SendWheelPointerEvent(wheel, EventType.MouseDrag, point);
                Assert.That(view.WheelAngle - previousWheel, Is.EqualTo(30f).Within(0.15f),
                    "Wheel rotation must update continuously at step " + step + " across 0/360.");
                previousWheel = view.WheelAngle;
                float expectedSteer = Mathf.Clamp(view.WheelAngle / RCCarControlsView.MaxWheelDegrees, -1f, 1f);
                DriveCommand command = view.Sample(tick++);
                Assert.That(command.Steer, Is.EqualTo(expectedSteer).Within(0.001f));
                Assert.That(command.Steer, Is.InRange(-1f, 1f), "Vehicle steering respects physical limits.");
                if (step >= 24)
                {
                    Assert.That(command.Steer, Is.EqualTo(1f).Within(0.001f),
                        "Full right lock is reached after 720 degrees and stays clamped at step " + step);
                }
            }

            Assert.That(view.WheelAngle, Is.EqualTo(720f).Within(0.5f),
                "Continuous circular dragging must accumulate two full turns without jumps.");
            Assert.That(view.Sample(tick++).Steer, Is.EqualTo(1f).Within(0.001f));

            // Reverse direction 22 x 30 degrees counter-clockwise: wheel angle falls to ~60
            // degrees and steering eases off smoothly below full lock.
            for (int step = 1; step <= 22; step++)
            {
                float deg = 630f - step * 30f;
                Vector2 point = center + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * radius;
                SendWheelPointerEvent(wheel, EventType.MouseDrag, point);
                Assert.That(previousWheel - view.WheelAngle, Is.EqualTo(30f).Within(0.15f),
                    "Reversing rotation direction must reduce the wheel angle smoothly at step " + step);
                previousWheel = view.WheelAngle;
            }

            Assert.That(view.WheelAngle, Is.EqualTo(60f).Within(0.5f));
            Assert.That(view.Sample(tick++).Steer, Is.EqualTo(60f / 720f).Within(0.01f),
                "Steering eases back proportionally once the wheel returns inside lock travel.");

            // Lifting the finger neutralizes steering immediately, then the wheel springs back.
            SendWheelPointerEvent(wheel, EventType.MouseUp, center + new Vector2(radius * 0.5f, radius * 0.866f));
            Assert.That(view.Router.HasActiveTouch, Is.False, "Pointer up releases the steering wheel.");
            Assert.That(view.Sample(tick++).Steer, Is.EqualTo(60f / 720f).Within(0.001f),
                "Release starts the spring from the held angle.");
            Assert.That(Mathf.Abs(view.WheelAngle), Is.GreaterThan(1f),
                "Wheel rotation eases back over time instead of snapping instantly on pointer up.");

            int frames = 0;
            while (Mathf.Abs(view.WheelAngle) > 0.01f && frames < 180)
            {
                frames++;
                yield return null;
            }

            Assert.That(view.Sample(tick++).Steer,Is.EqualTo(0f).Within(.001f));
            Assert.That(Mathf.Abs(view.WheelAngle), Is.LessThan(0.01f),
                "Released wheel must spring back to center. angle=" + view.WheelAngle);
        }

        [UnityTest]
        public IEnumerator RCSprintEnterDriveExitTenCyclesLeavesNoResidualObjects()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();

            object controller = GetLobbyController();
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object gameManager = controller.GetType().GetField("gameManager", F).GetValue(controller);
            Invoke(gameManager, "FinishScanAndEnterLobby");
            int baselineCameras = UnityEngine.Object.FindObjectsByType<Camera>().Length;
            int baselineListeners = UnityEngine.Object.FindObjectsByType<AudioListener>().Length;

            for (int cycle = 0; cycle < 10; cycle++)
            {
                Assert.That((bool)Invoke(gameManager, "SelectGame", "rc_sprint"), Is.True, "cycle " + cycle);
                Assert.That((bool)Invoke(gameManager, "StartSelectedGame"), Is.True, "cycle " + cycle);
                yield return null;
                yield return null;

                object state = gameManager.GetType().GetProperty("CurrentState").GetValue(gameManager);
                Assert.That(state.ToString(), Is.EqualTo("Sandbox"), "cycle " + cycle);
                var host = UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>();
                Assert.That(host, Is.Not.Null, "Host must exist inside the sandbox. cycle " + cycle);
                Assert.That(host.Sandbox, Is.Not.Null, "Sandbox world must start. cycle " + cycle);

                Invoke(gameManager, "ReturnToLobby");
                for (int wait = 0; wait < 10; wait++)
                {
                    yield return null;
                    if (UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>() == null &&
                        GameObject.Find("RCSprint_SandboxWorld") == null)
                    {
                        break;
                    }
                }

                state = gameManager.GetType().GetProperty("CurrentState").GetValue(gameManager);
                Assert.That(state.ToString(), Is.EqualTo("Lobby"), "cycle " + cycle);
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>(), Is.Null,
                    "Host must be destroyed after exiting. cycle " + cycle);
                Assert.That(GameObject.Find("RCSprint_SandboxWorld"), Is.Null,
                    "Sandbox world must be destroyed after exiting. cycle " + cycle);
            }

            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length,
                Is.EqualTo(baselineCameras), "No cameras may leak across enter/exit cycles.");
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioListener>().Length,
                Is.EqualTo(baselineListeners), "No audio listeners may leak across enter/exit cycles.");
        }

        [UnityTest]
        public IEnumerator MotorAudioLoadsPlaysDuringAccelerationAndStaysAudible()
        {
            var course = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            var config = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            var carPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");
            var clip = Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop");
            Assert.That(clip, Is.Not.Null, "Motor loop clip must load from Resources.");
            Assert.That(clip.length, Is.GreaterThan(0.1f), "Motor loop clip must have audio data.");

            var listenerGo = new GameObject("TestAudioListener");
            listenerGo.AddComponent<AudioListener>();
            var anchorGo = new GameObject("AudioTestAnchor");
            anchorGo.transform.position = new Vector3(0f, 0.4f, 0f);
            var keyboard = new FakeKeyboardSource();
            var router = new RCCarInputRouter(keyboard);
            RCSprintSandbox sandbox = null;
            try
            {
                sandbox = new RCSprintSandbox(
                    course, config, carPrefab,
                    Resources.Load<Material>("RCSprint/RCSprint_Ground"),
                    Resources.Load<Material>("RCSprint/RCSprint_Line"),
                    Resources.Load<Material>("RCSprint/RCSprint_Block"),
                    Resources.Load<Material>("RCSprint/RCSprint_Wall"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarBody"),
                    Resources.Load<Material>("RCSprint/RCSprint_CarGlass"),
                    router, Vector3.zero, Quaternion.identity, clip,
                    anchorGo.transform, arMode: true);

                AudioSource source = sandbox.MotorAudioSource;
                Assert.That(source, Is.Not.Null, "Sandbox must own a motor audio source.");
                Assert.That(source.clip, Is.SameAs(clip));
                Assert.That(source.spatialBlend, Is.EqualTo(0f),
                    "Motor audio must stay 2D/audible when the phone moves away from the car.");

                keyboard.Press(Key.W);
                for (uint tick = 1; tick <= 30; tick++)
                {
                    sandbox.SimTick(tick, SimWorld.TickSeconds);
                    Physics.Simulate(SimWorld.TickSeconds);
                    sandbox.UpdatePresentation(0.1f);
                }

                Assert.That(sandbox.SpeedMetresPerSecond, Is.GreaterThan(0.1f), "Car must be accelerating.");
                Assert.That(source.isPlaying, Is.True, "Motor loop must play while accelerating.");
                Assert.That(source.volume, Is.GreaterThan(0.05f), "Motor loop must be audible while accelerating.");
                yield return null;
            }
            finally
            {
                if (sandbox != null) sandbox.DisposeImmediate();
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(listenerGo);
            }
        }

        [UnityTest]
        public IEnumerator BubbleRainAndRCSprintSwitchBackAndForthWithoutErrors()
        {
            yield return LoadPlatformSceneForTest();
            yield return EnterHostLobby();

            object controller = GetLobbyController();
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object gameManager = controller.GetType().GetField("gameManager", F).GetValue(controller);
            Invoke(gameManager, "FinishScanAndEnterLobby");
            int baselineCameras = UnityEngine.Object.FindObjectsByType<Camera>().Length;
            int baselineListeners = UnityEngine.Object.FindObjectsByType<AudioListener>().Length;

            MethodInfo beginActiveRound = gameManager.GetType().GetMethod("BeginActiveRound", F);
            Assert.That(beginActiveRound, Is.Not.Null);

            for (int cycle = 0; cycle < 3; cycle++)
            {
                Assert.That((bool)Invoke(gameManager, "SelectGame", "bubble_rain"), Is.True);
                Assert.That((bool)Invoke(gameManager, "StartSelectedGame"), Is.True);
                yield return null;
                beginActiveRound.Invoke(gameManager, null);
                yield return null;
                yield return null;
                Assert.That(gameManager.GetType().GetProperty("CurrentState").GetValue(gameManager).ToString(),
                    Is.EqualTo("Playing"), "Bubble Rain cycle " + cycle);

                Invoke(gameManager, "ReturnToLobby");
                yield return null;
                yield return null;

                Assert.That((bool)Invoke(gameManager, "SelectGame", "rc_sprint"), Is.True);
                Assert.That((bool)Invoke(gameManager, "StartSelectedGame"), Is.True);
                yield return null;
                yield return null;
                Assert.That(gameManager.GetType().GetProperty("CurrentState").GetValue(gameManager).ToString(),
                    Is.EqualTo("Sandbox"), "RC Sprint cycle " + cycle);
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>(), Is.Not.Null);

                Invoke(gameManager, "ReturnToLobby");
                for (int wait = 0; wait < 10; wait++)
                {
                    yield return null;
                    if (UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>() == null &&
                        GameObject.Find("RCSprint_SandboxWorld") == null)
                    {
                        break;
                    }
                }
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RCSprintSandboxHost>(), Is.Null,
                    "RC host cleaned up after switch cycle " + cycle);
                Assert.That(GameObject.Find("RCSprint_SandboxWorld"), Is.Null,
                    "Sandbox world cleaned up after switch cycle " + cycle);
            }

            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length, Is.EqualTo(baselineCameras),
                "Switching games must not leak cameras.");
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioListener>().Length, Is.EqualTo(baselineListeners),
                "Switching games must not leak audio listeners.");
        }

        // Runtime proxies implement the platform assembly's interfaces without referencing it.
        public class RecordingClipboard : DispatchProxy
        {
            public string LastSetText;
            public string Text = string.Empty;

            protected override object Invoke(MethodInfo method, object[] args)
            {
                switch (method.Name)
                {
                    case "SetText":
                        LastSetText = args[0] as string;
                        Text = LastSetText ?? string.Empty;
                        return null;
                    case "GetText":
                        return Text;
                    default:
                        return null;
                }
            }
        }

        public class RecordingShare : DispatchProxy
        {
            public bool IsSupported = true;
            public string Title;
            public string Message;
            public int CallCount;

            protected override object Invoke(MethodInfo method, object[] args)
            {
                switch (method.Name)
                {
                    case "get_IsSupported":
                        return IsSupported;
                    case "Share":
                        CallCount++;
                        Title = args[0] as string;
                        Message = args[1] as string;
                        return IsSupported;
                    default:
                        return null;
                }
            }
        }

        private static RecordingClipboard InjectClipboard()
        {
            var fake = CreateProxy<RecordingClipboard>("ARParty.Core.UI.IClipboard");
            SetControllerField("clipboard", fake);
            return fake;
        }

        private static RecordingShare InjectShareService(bool supported)
        {
            var fake = CreateProxy<RecordingShare>("ARParty.Core.UI.IShareService");
            fake.IsSupported = supported;
            SetControllerField("shareService", fake);
            return fake;
        }

        private static T CreateProxy<T>(string interfaceName) where T : DispatchProxy, new()
        {
            Type interfaceType = FindType(interfaceName);
            MethodInfo create = typeof(DispatchProxy)
                .GetMethod("Create", BindingFlags.Public | BindingFlags.Static)
                .MakeGenericMethod(interfaceType, typeof(T));
            return (T)create.Invoke(null, null);
        }

        private static void SetControllerField(string fieldName, object value)
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object controller = GetLobbyController();
            FieldInfo field = controller.GetType().GetField(fieldName, F);
            Assert.That(field, Is.Not.Null, $"Controller must expose the '{fieldName}' seam.");
            field.SetValue(controller, value);
            if (fieldName == "clipboard")
            {
                // Keep the default share service pointed at the injected clipboard too.
                FieldInfo share = controller.GetType().GetField("shareService", F);
                if (share != null && share.GetValue(controller) != null)
                {
                    share.SetValue(controller, Activator.CreateInstance(
                        FindType("ARParty.Core.UI.SystemShareService"), value));
                }
            }
        }

        private static object GetLobbyController()
        {
            GameObject docGo = GameObject.Find("ARPartyUIToolkit");
            Assert.That(docGo, Is.Not.Null);
            return docGo.GetComponents<MonoBehaviour>()
                .FirstOrDefault(b => b != null && b.GetType().Name == "ARPartyUIToolkitController");
        }

        private static string GetRoomCode()
        {
            VisualElement root = GetLobbyRoot();
            return root.Q<Label>("RoomCodeLabel").text;
        }

        /// <summary>Sends a real UI Toolkit pointer down/drag/up at a panel position, as a finger does.</summary>
        private static void SendWheelPointerEvent(VisualElement element, EventType eventType, Vector2 position)
        {
            var source = new Event
            {
                type = eventType,
                mousePosition = position,
                button = 0,
                clickCount = eventType == EventType.MouseDown ? 1 : 0
            };

            if (eventType == EventType.MouseDown)
            {
                using (PointerDownEvent down = PointerDownEvent.GetPooled(source))
                {
                    element.SendEvent(down);
                }
            }
            else if (eventType == EventType.MouseDrag)
            {
                using (PointerMoveEvent move = PointerMoveEvent.GetPooled(source))
                {
                    element.SendEvent(move);
                }
            }
            else if (eventType == EventType.MouseUp)
            {
                using (PointerUpEvent up = PointerUpEvent.GetPooled(source))
                {
                    element.SendEvent(up);
                }
            }
        }

        /// <summary>Real UI Toolkit tap: pointer down + up inside the element, as a finger does.</summary>
        private static void SimulateTap(VisualElement element)
        {
            Rect bound = element.worldBound;
            Assert.That(bound.width, Is.GreaterThan(0f), $"Tapped element '{element.name}' ({element.GetType().Name}) must be laid out.");
            Vector2 position = bound.center;

            var downEvent = new Event
            {
                type = EventType.MouseDown,
                mousePosition = position,
                button = 0,
                clickCount = 1
            };
            using (PointerDownEvent down = PointerDownEvent.GetPooled(downEvent))
            {
                element.SendEvent(down);
            }

            var upEvent = new Event
            {
                type = EventType.MouseUp,
                mousePosition = position,
                button = 0,
                clickCount = 1
            };
            using (PointerUpEvent up = PointerUpEvent.GetPooled(upEvent))
            {
                element.SendEvent(up);
            }
        }

        // ---- Platform scene harness for lobby integration tests -------------------
        // The Unity Test Framework always creates a fresh empty bootstrap scene
        // (NewSceneMode.Single) before PlayMode tests, so the Platform scene is never
        // present automatically. Load it additively per test and unload only that copy.

        private const string PlatformSceneName = "Platform";

        private Scene loadedPlatformScene;
        private Scene bootstrapScene;
        private Scene previousActiveScene;
        private bool platformSceneLoaded;
        private bool clipboardCaptured;
        private string previousClipboard;

        private IEnumerator LoadPlatformSceneForTest()
        {
            previousActiveScene = SceneManager.GetActiveScene();
            bootstrapScene = SceneManager.GetActiveScene();
            clipboardCaptured = true;
            previousClipboard = GUIUtility.systemCopyBuffer;

            AsyncOperation load = SceneManager.LoadSceneAsync(PlatformSceneName, LoadSceneMode.Additive);
            Assert.That(load, Is.Not.Null, "Platform scene must be loadable (check Build Settings).");
            while (!load.isDone) yield return null;

            loadedPlatformScene = SceneManager.GetSceneByName(PlatformSceneName);
            Assert.That(loadedPlatformScene.IsValid(), Is.True, "Platform scene must be valid after additive load.");
            Assert.That(loadedPlatformScene.isLoaded, Is.True, "Platform scene must finish loading.");
            platformSceneLoaded = true;

            // The runner's bootstrap scene must survive untouched.
            Assert.That(bootstrapScene.IsValid(), Is.True, "Bootstrap scene must remain valid.");
            Assert.That(bootstrapScene.isLoaded, Is.True, "Bootstrap scene must remain loaded.");
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(bootstrapScene),
                "Additive load must not steal the active scene from the bootstrap scene.");

            // Let Awake/OnEnable/Start of the scene's UI controller run.
            yield return null;
            yield return null;

            Assert.That(GameObject.Find("ARPartyUIToolkit"), Is.Not.Null,
                "Platform scene must contain the ARPartyUIToolkit UI document.");
        }

        private static VisualElement GetLobbyRoot()
        {
            GameObject docGo = GameObject.Find("ARPartyUIToolkit");
            Assert.That(docGo, Is.Not.Null, "ARPartyUIToolkit must exist in the loaded Platform scene.");
            var document = docGo.GetComponent<UIDocument>();
            Assert.That(document, Is.Not.Null, "ARPartyUIToolkit must carry a UIDocument.");
            VisualElement root = document.rootVisualElement;
            Assert.That(root, Is.Not.Null, "UI document root must be available.");
            return root;
        }

        /// <summary>
        /// Puts the session into a deterministic host lobby without AR scanning:
        /// hosting the local room marks IsHost (which unlocks the game dropdown) and
        /// gives the clipboard test a real 5-character room code. The lobby screen is
        /// actually shown and laid out so taps land on real bounds.
        /// </summary>
        private static IEnumerator EnterHostLobby()
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            GameObject docGo = GameObject.Find("ARPartyUIToolkit");
            Assert.That(docGo, Is.Not.Null);

            MonoBehaviour controller = docGo.GetComponents<MonoBehaviour>()
                .FirstOrDefault(b => b != null && b.GetType().Name == "ARPartyUIToolkitController");
            Assert.That(controller, Is.Not.Null, "Lobby controller must be attached to the UI document.");

            object gameManager = controller.GetType().GetField("gameManager", F).GetValue(controller);
            Assert.That(gameManager, Is.Not.Null, "Controller must resolve the GameManager.");

            object session = gameManager.GetType().GetProperty("Session", F).GetValue(gameManager);
            Assert.That(session, Is.Not.Null, "GameManager must expose a Session.");

            session.GetType().GetMethod("HostLocalRoom", F).Invoke(session, null);

            bool isHost = (bool)session.GetType().GetProperty("IsHost", F).GetValue(session);
            Assert.That(isHost, Is.True, "HostLocalRoom must make the local player the host.");

            // Show the lobby screen so the shipped layout is real (not display:none).
            gameManager.GetType().GetMethod("EnterLobby", F).Invoke(gameManager, new object[] { "Player 1" });
            yield return null;
            yield return null;

            var lobby = GetLobbyRoot().Q<VisualElement>("LobbyScreen");
            Assert.That(lobby != null && !lobby.ClassListContains("hidden"), Is.True, "Lobby screen must be visible.");
            Assert.That(lobby.worldBound.width, Is.GreaterThan(0f), "Lobby screen must be laid out.");
        }

        [UnityTearDown]
        public IEnumerator LobbySceneTearDown()
        {
            if (platformSceneLoaded)
            {
                platformSceneLoaded = false;
                if (loadedPlatformScene.IsValid() && loadedPlatformScene.isLoaded)
                {
                    AsyncOperation unload = SceneManager.UnloadSceneAsync(loadedPlatformScene);
                    if (unload != null)
                    {
                        while (!unload.isDone) yield return null;
                    }
                }
            }

            if (clipboardCaptured)
            {
                clipboardCaptured = false;
                GUIUtility.systemCopyBuffer = previousClipboard ?? string.Empty;
            }

            // Restore the runner's active scene if the load or a test changed it.
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded &&
                SceneManager.GetActiveScene() != previousActiveScene)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }
        }

        private static Type FindType(string fullName)        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName);
                if (type != null) return type;
            }

            Assert.Fail("Type not found: " + fullName);
            return null;
        }

        private static object Invoke(object target, string method, params object[] args)
        {
            Type type = target.GetType();
            MethodInfo info = type.GetMethod(method, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            Assert.That(info, Is.Not.Null, "Missing method " + method + " on " + type.FullName);
            return info.Invoke(target, args);
        }

        [Test]
        public void GameCatalogKeepsFutureGamesButLobbyListShowsOnlyPlayableEntries()
        {
            Type catalog = FindType("ARParty.Core.GameFlow.GameCatalog");
            MethodInfo getGames = catalog.GetMethod("GetGames", BindingFlags.Public | BindingFlags.Static);
            MethodInfo getLobby = catalog.GetMethod("GetLobbyGames", BindingFlags.Public | BindingFlags.Static);
            Assert.That(getGames, Is.Not.Null);
            Assert.That(getLobby, Is.Not.Null);

            Array all = (Array)getGames.Invoke(null, null);
            Array lobby = (Array)getLobby.Invoke(null, null);
            Assert.That(all.Length, Is.EqualTo(5), "Future definitions remain in the catalogue.");
            Assert.That(lobby.Length, Is.EqualTo(2), "Lobby hides Coming Soon games.");

            var lobbyIds = new List<string>();
            foreach (object descriptor in lobby)
            {
                Type descriptorType = descriptor.GetType();
                lobbyIds.Add((string)descriptorType.GetField("GameId").GetValue(descriptor));
                if ((string)descriptorType.GetField("GameId").GetValue(descriptor) == "rc_sprint")
                {
                    Assert.That((bool)descriptorType.GetField("IsTestOnly").GetValue(descriptor), Is.False,
                        "RC Sprint is presented as a normal game.");
                    Assert.That((bool)descriptorType.GetField("IsAvailable").GetValue(descriptor), Is.True);
                }
            }

            CollectionAssert.AreEquivalent(new[] { "bubble_rain", "rc_sprint" }, lobbyIds);
        }

        [Test]
        public void SessionSelectionUpdatesStateRejectsComingSoonAndBlocksGuests()
        {
            Type sessionType = FindType("ARParty.Core.GameFlow.PartySessionState");
            object session = Activator.CreateInstance(sessionType);
            MethodInfo select = sessionType.GetMethod("SelectGame");
            Assert.That(select, Is.Not.Null);

            Assert.That((bool)select.Invoke(session, new object[] { "rc_sprint" }), Is.True);
            Assert.That((string)sessionType.GetProperty("SelectedGameId").GetValue(session), Is.EqualTo("rc_sprint"));

            Assert.That((bool)select.Invoke(session, new object[] { "treasure_hunt" }), Is.False);
            Assert.That((string)sessionType.GetProperty("SelectedGameId").GetValue(session), Is.EqualTo("rc_sprint"));

            Invoke(session, "HostLocalRoom");
            Assert.That((bool)sessionType.GetProperty("IsHost").GetValue(session), Is.True);
            Assert.That((bool)select.Invoke(session, new object[] { "bubble_rain" }), Is.True);
            Assert.That((string)sessionType.GetProperty("SelectedGameId").GetValue(session), Is.EqualTo("bubble_rain"));

            object guest = Activator.CreateInstance(sessionType);
            string hostedCode = (string)sessionType.GetProperty("RoomCode").GetValue(session);
            Assert.That((bool)Invoke(guest, "TryJoinLocalRoom", hostedCode), Is.True,
                "Guest must join the live hosted room code.");
            Assert.That((bool)sessionType.GetProperty("IsHost").GetValue(guest), Is.False);
            Assert.That((bool)select.Invoke(guest, new object[] { "rc_sprint" }), Is.False);
            Assert.That((string)sessionType.GetProperty("SelectedGameId").GetValue(guest), Is.EqualTo("bubble_rain"));
            Invoke(session, "LeaveRoom");
        }

        [Test]
        public void GameManagerRoutesSelectedGameAndGuestCannotStart()
        {
            Type gameManagerType = FindType("ARParty.Core.GameFlow.GameManager");
            Type matchStateType = FindType("ARParty.Core.GameFlow.MatchState");

            var go = new GameObject("RCSprint_PlatformRoutingTest");
            try
            {
                Component manager = go.AddComponent(gameManagerType);
                Invoke(manager, "BeginRoomScanOnly");
                Invoke(manager, "FinishScanAndEnterLobby");

                object state = gameManagerType.GetProperty("CurrentState").GetValue(manager);
                Assert.That(state.ToString(), Is.EqualTo("Lobby"));

                Assert.That((bool)Invoke(manager, "SelectGame", "rc_sprint"), Is.True);
                Assert.That((bool)Invoke(manager, "StartSelectedGame"), Is.True);
                Assert.That(gameManagerType.GetProperty("CurrentState").GetValue(manager).ToString(), Is.EqualTo("Sandbox"));

                Invoke(manager, "ReturnToLobby");
                Assert.That(gameManagerType.GetProperty("CurrentState").GetValue(manager).ToString(), Is.EqualTo("Lobby"));

                Assert.That((bool)Invoke(manager, "SelectGame", "bubble_rain"), Is.True);
                Assert.That((bool)Invoke(manager, "StartSelectedGame"), Is.True);
                Assert.That(gameManagerType.GetProperty("CurrentState").GetValue(manager).ToString(), Is.EqualTo("Countdown"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            var guestGo = new GameObject("RCSprint_PlatformGuestRoutingTest");
            try
            {
                Component guestManager = guestGo.AddComponent(gameManagerType);
                object session = gameManagerType.GetProperty("Session").GetValue(guestManager);
                Invoke(session, "TryJoinLocalRoom", "ABCDE");
                Assert.That((bool)Invoke(guestManager, "StartSelectedGame"), Is.False, "Guests must not start a match.");
                Assert.That(gameManagerType.GetProperty("CurrentState").GetValue(guestManager).ToString(), Is.EqualTo("Home"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(guestGo);
            }
        }
    }
}
