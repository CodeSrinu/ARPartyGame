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
            EnterHostLobby();
            Assert.That(select.enabledSelf, Is.True, "Host must be able to open the game dropdown.");

            // Open the list with a click event.
            using (var down = PointerDownEvent.GetPooled(default(PointerDownEvent)))
            {
                down.target = select;
                select.SendEvent(down);
            }
            using (var up = PointerUpEvent.GetPooled(default(PointerUpEvent)))
            {
                up.target = select;
                select.SendEvent(up);
            }

            Assert.That(list.ClassListContains("hidden"), Is.False, "Game list must open on click.");
            Assert.That(select.ClassListContains("is-open"), Is.True, "Open state class must be set.");

            // Select RC Sprint.
            var rcChoice = root.Q<Button>("GameChoice1");
            Assert.That(rcChoice, Is.Not.Null);
            using (var down = PointerDownEvent.GetPooled(default(PointerDownEvent)))
            {
                down.target = rcChoice;
                rcChoice.SendEvent(down);
            }
            using (var up = PointerUpEvent.GetPooled(default(PointerUpEvent)))
            {
                up.target = rcChoice;
                rcChoice.SendEvent(up);
            }

            Assert.That(list.ClassListContains("hidden"), Is.True, "Game list must close after selection.");
            Assert.That(name.text, Is.EqualTo("RC Sprint"), "Name label must update immediately.");
            Assert.That(icon.ClassListContains("is-rcsprint"), Is.True, "Icon must switch to the RC car.");

            // Switch back to Bubble Rain to leave clean state.
            using (var d2 = PointerDownEvent.GetPooled(default(PointerDownEvent))) { d2.target = select; select.SendEvent(d2); }
            using (var u2 = PointerUpEvent.GetPooled(default(PointerUpEvent))) { u2.target = select; select.SendEvent(u2); }
            var bubbleChoice = root.Q<Button>("GameChoice0");
            using (var d3 = PointerDownEvent.GetPooled(default(PointerDownEvent))) { d3.target = bubbleChoice; bubbleChoice.SendEvent(d3); }
            using (var u3 = PointerUpEvent.GetPooled(default(PointerUpEvent))) { u3.target = bubbleChoice; bubbleChoice.SendEvent(u3); }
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
            EnterHostLobby();

            string roomCode = codeLabel.text;
            Assert.That(roomCode, Is.Not.EqualTo("-----"), "Room code must be present in the lobby.");
            Assert.That(roomCode.Length, Is.EqualTo(5), "Room code is 5 characters.");

            // Click the copy button.
            using (var down = PointerDownEvent.GetPooled(default(PointerDownEvent))) { down.target = roomButton; roomButton.SendEvent(down); }
            using (var up = PointerUpEvent.GetPooled(default(PointerUpEvent))) { up.target = roomButton; roomButton.SendEvent(up); }

            Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo(roomCode), "Clipboard must contain the room code.");
            Assert.That(roomButton.ClassListContains("is-copied"), Is.True, "Copied state class must be set.");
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
        /// gives the clipboard test a real 5-character room code.
        /// </summary>
        private static void EnterHostLobby()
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

            // Push the session change into the UI without changing match state.
            controller.GetType().GetMethod("RefreshLobby", F).Invoke(controller, null);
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
            Assert.That((bool)Invoke(guest, "TryJoinLocalRoom", "ABCDE"), Is.True);
            Assert.That((bool)sessionType.GetProperty("IsHost").GetValue(guest), Is.False);
            Assert.That((bool)select.Invoke(guest, new object[] { "rc_sprint" }), Is.False);
            Assert.That((string)sessionType.GetProperty("SelectedGameId").GetValue(guest), Is.EqualTo("bubble_rain"));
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
