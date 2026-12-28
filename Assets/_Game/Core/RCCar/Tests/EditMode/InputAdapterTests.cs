using System.Collections.Generic;
using ARParty.RCCar.Client;
using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ARParty.RCCar.Tests
{
    public sealed class InputAdapterTests
    {
        private sealed class FakeKeyboardSource : IKeyboardDriveSource
        {
            private readonly HashSet<Key> pressed = new HashSet<Key>();

            public void Press(params Key[] keys)
            {
                for (int i = 0; i < keys.Length; i++) pressed.Add(keys[i]);
            }

            public void Release(params Key[] keys)
            {
                for (int i = 0; i < keys.Length; i++) pressed.Remove(keys[i]);
            }

            public void ReleaseAll() => pressed.Clear();

            public bool IsPressed(Key key) => pressed.Contains(key);
        }

        [Test]
        public void KeyboardReleaseGivesNeutralOnNextTick()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);

            source.Press(Key.D, Key.W);
            DriveCommand active = router.Sample(10);
            Assert.That(active.Tick, Is.EqualTo(10u));
            Assert.That(active.Steer, Is.EqualTo(1f));
            Assert.That(active.Throttle, Is.EqualTo(1f));
            Assert.That(active.Brake, Is.EqualTo(0f));

            source.ReleaseAll();
            DriveCommand next = router.Sample(11);
            Assert.That(next.Tick, Is.EqualTo(11u));
            Assert.That(next.Steer, Is.EqualTo(0f));
            Assert.That(next.Throttle, Is.EqualTo(0f));
            Assert.That(next.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void KeyboardMapsSteerThrottleBrakeAndCancelsOpposingKeys()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);

            source.Press(Key.A);
            Assert.That(router.Sample(1).Steer, Is.EqualTo(-1f));
            source.Press(Key.LeftArrow);
            Assert.That(router.Sample(2).Steer, Is.EqualTo(-1f));

            source.Press(Key.D);
            Assert.That(router.Sample(3).Steer, Is.EqualTo(0f), "Opposing left/right keys should cancel to neutral.");
            source.ReleaseAll();

            source.Press(Key.UpArrow);
            source.Press(Key.Space);
            DriveCommand command = router.Sample(4);
            Assert.That(command.Throttle, Is.EqualTo(1f));
            Assert.That(command.Brake, Is.EqualTo(1f));
            source.ReleaseAll();

            source.Press(Key.S);
            Assert.That(router.Sample(5).Brake, Is.EqualTo(1f));
            source.Release(Key.S);
            source.Press(Key.DownArrow);
            Assert.That(router.Sample(6).Brake, Is.EqualTo(1f));
        }

        [Test]
        public void KeyboardDriveAdapterImplementsSamplingContract()
        {
            var source = new FakeKeyboardSource();
            var adapter = new KeyboardDriveAdapter(source);
            source.Press(Key.D, Key.W);
            DriveCommand command = adapter.Sample(42);
            Assert.That(command.Tick, Is.EqualTo(42u));
            Assert.That(command.Steer, Is.EqualTo(1f));
            Assert.That(command.Throttle, Is.EqualTo(1f));
            Assert.That(command.ResetRequested, Is.False);
        }

        [Test]
        public void TouchSteerAndGasUseSeparatePointersAndReleaseIndependently()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);

            Assert.That(router.TryBeginSteer(1), Is.True);
            Assert.That(router.TrySetSteer(1, 0.75f), Is.True);
            Assert.That(router.TryBeginPedal(2, DriveControl.Gas), Is.True);
            Assert.That(router.TrySetSteer(2, 0f), Is.False, "Pointer 2 belongs to the gas pedal.");
            Assert.That(router.TryBeginPedal(1, DriveControl.Brake), Is.False, "Pointer 1 belongs to steering.");

            DriveCommand active = router.Sample(5);
            Assert.That(active.Steer, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(active.Throttle, Is.EqualTo(1f));
            Assert.That(active.Brake, Is.EqualTo(0f));

            Assert.That(router.ReleasePointer(2), Is.True);
            DriveCommand steeringOnly = router.Sample(6);
            Assert.That(steeringOnly.Steer, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(steeringOnly.Throttle, Is.EqualTo(0f));

            Assert.That(router.ReleasePointer(1), Is.True);
            DriveCommand neutral = router.Sample(7);
            Assert.That(neutral.Steer, Is.EqualTo(0f));
            Assert.That(neutral.Throttle, Is.EqualTo(0f));
            Assert.That(neutral.Brake, Is.EqualTo(0f));
            Assert.That(router.ReleasePointer(1), Is.False, "Releasing an unknown pointer is a no-op.");
        }

        [Test]
        public void PointerCancelOrCaptureLossReleasesOnlyThatControl()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);
            Assert.That(router.TryBeginSteer(3), Is.True);
            Assert.That(router.TrySetSteer(3, 0.4f), Is.True);
            Assert.That(router.TryBeginPedal(4, DriveControl.Gas), Is.True);

            // Pointer cancellation / capture loss is reported as ReleasePointer for that ID.
            Assert.That(router.ReleasePointer(4), Is.True);
            DriveCommand afterGasLoss = router.Sample(8);
            Assert.That(afterGasLoss.Throttle, Is.EqualTo(0f));
            Assert.That(router.HasActiveTouch, Is.True);

            Assert.That(router.ReleasePointer(3), Is.True);
            DriveCommand afterSteerCancel = router.Sample(9);
            Assert.That(afterSteerCancel.Steer, Is.EqualTo(0f));
            Assert.That(router.HasActiveTouch, Is.False);
        }

        [Test]
        public void TwentyRandomReleaseOrdersLeaveNoStuckControl()
        {
            var source = new FakeKeyboardSource();
            var random = new System.Random(20261227);
            for (int run = 0; run < 20; run++)
            {
                var router = new RCCarInputRouter(source);
                int steerId = 100 + run * 3;
                int gasId = steerId + 1;
                int brakeId = steerId + 2;
                Assert.That(router.TryBeginSteer(steerId), Is.True);
                Assert.That(router.TrySetSteer(steerId, -0.5f), Is.True);
                Assert.That(router.TryBeginPedal(gasId, DriveControl.Gas), Is.True);
                Assert.That(router.TryBeginPedal(brakeId, DriveControl.Brake), Is.True);
                Assert.That(router.Sample(1).Throttle, Is.EqualTo(1f));
                Assert.That(router.Sample(1).Brake, Is.EqualTo(1f));

                var ids = new List<int> { steerId, gasId, brakeId };
                while (ids.Count > 0)
                {
                    int pick = random.Next(ids.Count);
                    Assert.That(router.ReleasePointer(ids[pick]), Is.True);
                    ids.RemoveAt(pick);
                }

                DriveCommand neutral = router.Sample(2);
                Assert.That(neutral.Steer, Is.EqualTo(0f), "Run " + run);
                Assert.That(neutral.Throttle, Is.EqualTo(0f), "Run " + run);
                Assert.That(neutral.Brake, Is.EqualTo(0f), "Run " + run);
                Assert.That(router.HasActiveTouch, Is.False, "Run " + run);

                // The same pointer IDs can be reused cleanly after release.
                Assert.That(router.TryBeginSteer(steerId), Is.True);
                Assert.That(router.TrySetSteer(steerId, 0.25f), Is.True);
                Assert.That(router.Sample(3).Steer, Is.EqualTo(0.25f).Within(0.0001f));
                router.ReleaseAllPointers();
            }
        }

        [Test]
        public void ThirtySecondsOfTwoFingerInputLeavesNoStuckControl()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);
            const float dt = SimWorld.TickSeconds;
            const int ticks = (int)(30f / dt);

            Assert.That(router.TryBeginSteer(401), Is.True);
            Assert.That(router.TryBeginPedal(402, DriveControl.Gas), Is.True);
            for (int tick = 0; tick < ticks; tick++)
            {
                float steer = (float)System.Math.Sin(tick * 0.05) * 0.9f;
                Assert.That(router.TrySetSteer(401, steer), Is.True);
                DriveCommand command = router.Sample((uint)(tick + 1));
                Assert.That(command.Throttle, Is.EqualTo(1f), "Gas stayed held at tick " + tick);
                Assert.That(command.Brake, Is.EqualTo(0f), "Brake never engaged at tick " + tick);
            }

            Assert.That(router.ReleasePointer(401), Is.True);
            Assert.That(router.Sample((uint)(ticks + 1)).Steer, Is.EqualTo(0f), "Steer neutral one tick after release.");
            Assert.That(router.Sample((uint)(ticks + 1)).Throttle, Is.EqualTo(1f), "Gas unaffected by steer release.");

            Assert.That(router.ReleasePointer(402), Is.True);
            DriveCommand neutral = router.Sample((uint)(ticks + 2));
            Assert.That(neutral.Steer, Is.EqualTo(0f));
            Assert.That(neutral.Throttle, Is.EqualTo(0f));
            Assert.That(neutral.Brake, Is.EqualTo(0f));
            Assert.That(router.HasActiveTouch, Is.False);
        }

        [Test]
        public void SuspendNeutralizesImmediatelyAndResumeIgnoresStalePointers()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);
            source.Press(Key.W);
            Assert.That(router.TryBeginSteer(10), Is.True);
            Assert.That(router.TrySetSteer(10, 0.6f), Is.True);
            Assert.That(router.TryBeginPedal(11, DriveControl.Gas), Is.True);
            Assert.That(router.Sample(1).Throttle, Is.EqualTo(1f));

            router.Suspend();
            DriveCommand suspended = router.Sample(2);
            Assert.That(suspended.Steer, Is.EqualTo(0f));
            Assert.That(suspended.Throttle, Is.EqualTo(0f));
            Assert.That(suspended.Brake, Is.EqualTo(0f));
            Assert.That(router.HasActiveTouch, Is.False);
            Assert.That(router.ReleasePointer(10), Is.False);
            Assert.That(router.TryBeginSteer(12), Is.False, "Suspended input rejects new pointers.");

            router.Resume();
            DriveCommand resumed = router.Sample(3);
            Assert.That(resumed.Steer, Is.EqualTo(0f), "Old steering pointer must not come back after resume.");
            Assert.That(resumed.Throttle, Is.EqualTo(1f), "Keyboard works again after resume.");
            Assert.That(router.TryBeginSteer(10), Is.True, "Pointer ID can start fresh after resume.");
        }

        [Test]
        public void SetSteerSanitizesNonFiniteAndClampsRange()
        {
            var router = new RCCarInputRouter(new FakeKeyboardSource());
            Assert.That(router.TryBeginSteer(1), Is.True);

            Assert.That(router.TrySetSteer(1, float.NaN), Is.True);
            Assert.That(router.Sample(1).Steer, Is.EqualTo(0f));
            Assert.That(router.TrySetSteer(1, float.PositiveInfinity), Is.True);
            Assert.That(router.Sample(2).Steer, Is.EqualTo(0f));
            Assert.That(router.TrySetSteer(1, 5f), Is.True);
            Assert.That(router.Sample(3).Steer, Is.EqualTo(1f));
            Assert.That(router.TrySetSteer(1, -5f), Is.True);
            Assert.That(router.Sample(4).Steer, Is.EqualTo(-1f));
        }

        [Test]
        public void RotationMidTouchReleasesAllPointersAndStaysNeutralForATick()
        {
            var source = new FakeKeyboardSource();
            TemplateContainer instance = Resources.Load<VisualTreeAsset>("RCCarControls").Instantiate();
            using var view = new RCCarControlsView(instance, source);
            view.SetVisible(true);

            Assert.That(view.Router.TryBeginSteer(60), Is.True);
            Assert.That(view.Router.TrySetSteer(60, 0.8f), Is.True);
            Assert.That(view.Router.TryBeginPedal(61, DriveControl.Gas), Is.True);
            Assert.That(view.Sample(1).Throttle, Is.EqualTo(1f));

            // Rotation is reported as a screen-size change between two Poll calls.
            // Simulate it by resetting the cached size, then Poll must neutralize first.
            typeof(RCCarControlsView).GetField("lastScreenWidth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(view, -1);
            view.Poll();
            AssertNeutral(view.Sample(2), "rotation");
            Assert.That(view.Router.HasActiveTouch, Is.False, "Stale pointers are dropped on rotation.");
            Assert.That(view.Router.TryBeginSteer(62), Is.True, "Fresh touches work after rotation.");
            Assert.That(view.Sample(3).Steer, Is.EqualTo(0f).Within(0.0001f));
        }

        private static void AssertNeutral(DriveCommand command, string context)
        {
            Assert.That(command.Steer, Is.EqualTo(0f), context + " steer");
            Assert.That(command.Throttle, Is.EqualTo(0f), context + " throttle");
            Assert.That(command.Brake, Is.EqualTo(0f), context + " brake");
        }

        [Test]
        public void SafeAreaLayoutConvertsPortraitNotchAndHomeBarInsets()
        {
            SafeAreaPadding padding = SafeAreaLayout.Calculate(new Rect(0f, 68f, 390f, 748f), 390f, 844f, 390f, 844f);
            Assert.That(padding.Left, Is.EqualTo(0f).Within(0.01f));
            Assert.That(padding.Right, Is.EqualTo(0f).Within(0.01f));
            Assert.That(padding.Top, Is.EqualTo(28f).Within(0.01f));
            Assert.That(padding.Bottom, Is.EqualTo(68f).Within(0.01f));

            SafeAreaPadding full = SafeAreaLayout.Calculate(new Rect(0f, 0f, 390f, 844f), 390f, 844f, 390f, 844f);
            Assert.That(full.Left + full.Right + full.Top + full.Bottom, Is.EqualTo(0f).Within(0.001f));

            SafeAreaPadding invalid = SafeAreaLayout.Calculate(new Rect(0f, 0f, 0f, 0f), 390f, 844f, 390f, 844f);
            Assert.That(invalid.Left + invalid.Right + invalid.Top + invalid.Bottom, Is.EqualTo(0f));
        }

        [Test]
        public void ClockwiseWheelDragSteersRight()
        {
            Vector2 center = new Vector2(100f, 100f);
            Vector2 top = new Vector2(100f, 40f);       // 12 o'clock
            Vector2 right = new Vector2(160f, 100f);    // 3 o'clock, dragged clockwise

            float angle = RCCarControlsView.ComputeWheelAngle(0f, -90f, right, center);
            Assert.That(angle, Is.GreaterThan(0f), "Clockwise drag must produce positive (right) steer.");
            Assert.That(angle, Is.EqualTo(90f).Within(0.01f), "A quarter turn clockwise is a 90 degree wheel angle.");

            // A full 120-degree clockwise drag reaches full right lock.
            Vector2 fullRight = center + new Vector2(Mathf.Cos(30f * Mathf.Deg2Rad), Mathf.Sin(30f * Mathf.Deg2Rad)) * 60f;
            float fullAngle = RCCarControlsView.ComputeWheelAngle(0f, -90f, fullRight, center);
            float steer = Mathf.Clamp(fullAngle / 120f, -1f, 1f);
            Assert.That(steer, Is.EqualTo(1f).Within(0.001f), "Full clockwise drag reaches full right lock.");

            float counter = RCCarControlsView.ComputeWheelAngle(0f, -90f, new Vector2(40f, 100f), center);
            Assert.That(counter, Is.LessThan(0f), "Counter-clockwise drag steers left.");
        }

        [Test]
        public void ResumeWhileAlreadyActiveKeepsHeldTouchAcrossFrames()
        {
            var source = new FakeKeyboardSource();
            var router = new RCCarInputRouter(source);
            router.Resume();

            Assert.That(router.TryBeginSteer(901), Is.True);
            Assert.That(router.TrySetSteer(901, 0.6f), Is.True);
            Assert.That(router.TryBeginPedal(902, DriveControl.Gas), Is.True);

            // The UI re-applies SetVisible(true) every frame, which calls Resume(); it must
            // be a no-op when already active so held pedals are not silently dropped.
            for (uint frame = 1; frame <= 12; frame++)
            {
                router.Resume();
                DriveCommand command = router.Sample(frame);
                Assert.That(command.Throttle, Is.EqualTo(1f), "Gas held at frame " + frame);
                Assert.That(command.Steer, Is.EqualTo(0.6f).Within(0.001f), "Steer held at frame " + frame);
            }

            router.Suspend();
            Assert.That(router.Sample(20).Throttle, Is.EqualTo(0f));
            router.Resume();
            Assert.That(router.Sample(21).Throttle, Is.EqualTo(0f),
                "Real suspend/resume transition still clears stale held pointers.");
        }
    }
}
