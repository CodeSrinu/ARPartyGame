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
            float steer = RCCarControlsView.SteerFromWheelAngle(fullAngle);
            Assert.That(steer, Is.EqualTo(120f / 720f).Within(0.001f), "A partial turn retains steering range.");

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

        [Test]
        public void ContinuousCircularWheelDragAccumulatesAcrossFullTurnsWithoutJumps()
        {
            Vector2 center = new Vector2(100f, 100f);
            const float radius = 60f;
            float wheelAngle = 0f;
            float previousPointerAngle = -90f; // 12 o'clock

            // 28 x 15 degrees clockwise = 420 degrees, crossing 0/360 and +/-180 boundaries.
            for (int step = 1; step <= 28; step++)
            {
                float pointerDegrees = -90f + step * 15f;
                Vector2 pointer = center + new Vector2(
                    Mathf.Cos(pointerDegrees * Mathf.Deg2Rad),
                    Mathf.Sin(pointerDegrees * Mathf.Deg2Rad)) * radius;

                float before = wheelAngle;
                wheelAngle = RCCarControlsView.AccumulateWheelDrag(
                    wheelAngle, previousPointerAngle, pointer, center, out float nextAngle);
                previousPointerAngle = nextAngle;

                Assert.That(wheelAngle - before, Is.EqualTo(15f).Within(0.05f),
                    "Each circular drag step must add a continuous 15 degrees at step " + step);
                float expectedSteer = Mathf.Clamp(wheelAngle / RCCarControlsView.MaxWheelDegrees, -1f, 1f);
                Assert.That(RCCarControlsView.SteerFromWheelAngle(wheelAngle),
                    Is.EqualTo(expectedSteer).Within(0.0001f),
                    "Vehicle steer saturates at physical lock without changing wheel rotation at step " + step);
                Assert.That(RCCarControlsView.SteerFromWheelAngle(wheelAngle), Is.GreaterThanOrEqualTo(-1f));
                Assert.That(RCCarControlsView.SteerFromWheelAngle(wheelAngle), Is.LessThanOrEqualTo(1f));
            }

            Assert.That(wheelAngle, Is.EqualTo(420f).Within(0.25f),
                "More than one full turn must accumulate instead of wrapping or clamping the wheel.");
            Assert.That(RCCarControlsView.SteerFromWheelAngle(720f), Is.EqualTo(1f),
                "Past full lock the car stays at full right steering.");

            // Reverse direction counter-clockwise in 30-degree steps: wheel angle falls
            // continuously and steering starts easing off once below full-lock travel.
            for (int step = 1; step <= 11; step++)
            {
                float pointerDegrees = 330f - step * 30f;
                Vector2 pointer = center + new Vector2(
                    Mathf.Cos(pointerDegrees * Mathf.Deg2Rad),
                    Mathf.Sin(pointerDegrees * Mathf.Deg2Rad)) * radius;
                float before = wheelAngle;
                wheelAngle = RCCarControlsView.AccumulateWheelDrag(
                    wheelAngle, previousPointerAngle, pointer, center, out float nextAngle);
                previousPointerAngle = nextAngle;
                Assert.That(before - wheelAngle, Is.EqualTo(30f).Within(0.1f),
                    "Reversing circular direction must subtract rotation smoothly at step " + step);
            }

            Assert.That(wheelAngle, Is.EqualTo(90f).Within(0.3f));
            Assert.That(RCCarControlsView.SteerFromWheelAngle(wheelAngle),
                Is.EqualTo(90f/720f).Within(0.005f), "Steer eases off after reversing below full lock.");
        }

        [Test]
        public void WheelDeadZoneIgnoresHubMovementAndSteerHelpersAreSafe()
        {
            Vector2 center = new Vector2(100f, 100f);
            float next;
            float unchanged = RCCarControlsView.AccumulateWheelDrag(
                55f, -90f, center + new Vector2(2f, 1f), center, out next);
            Assert.That(unchanged, Is.EqualTo(55f), "Movement within the hub dead zone must not jump the angle.");
            Assert.That(next, Is.EqualTo(-90f), "Hub movement must not update the previous pointer angle.");

            Assert.That(RCCarControlsView.SteerFromWheelAngle(float.NaN), Is.EqualTo(0f));
            Assert.That(RCCarControlsView.SteerFromWheelAngle(float.PositiveInfinity), Is.EqualTo(0f));
            Assert.That(RCCarControlsView.SteerFromWheelAngle(-999f), Is.EqualTo(-1f));
            Assert.That(RCCarControlsView.SteerFromWheelAngle(999f), Is.EqualTo(1f));

            float springing = RCCarControlsView.StepReturnToCenter(240f, 0.1f);
            Assert.That(springing, Is.EqualTo(96f).Within(0.01f),
                "Release spring returns partway toward center each frame.");
            Assert.That(RCCarControlsView.StepReturnToCenter(springing, 2f), Is.EqualTo(0f),
                "Return-to-center settles exactly at zero without overshoot.");
            Assert.That(RCCarControlsView.StepReturnToCenter(144f, 0f), Is.EqualTo(144f),
                "Zero delta time must not move the wheel.");
        }

        [Test]
        public void WheelReleaseCancelAndFocusLossNeutralizeSteeringButKeepGas()
        {
            var source = new FakeKeyboardSource();
            TemplateContainer instance = Resources.Load<VisualTreeAsset>("RCCarControls").Instantiate();
            using var view = new RCCarControlsView(instance, source);
            view.SetVisible(true);

            Assert.That(view.Router.TryBeginSteer(301), Is.True);
            Assert.That(view.Router.TrySetSteer(301, 0.8f), Is.True);
            Assert.That(view.Router.TryBeginPedal(302, DriveControl.Gas), Is.True);
            DriveCommand active = view.Sample(1);
            Assert.That(active.Steer, Is.EqualTo(0.8f).Within(0.0001f));
            Assert.That(active.Throttle, Is.EqualTo(1f), "Gas and steering stay independent.");

            // Lifting the steering finger returns steering to neutral while gas remains held.
            Assert.That(view.Router.ReleasePointer(301), Is.True);
            DriveCommand steerReleased = view.Sample(2);
            Assert.That(steerReleased.Steer, Is.EqualTo(0f));
            Assert.That(steerReleased.Throttle, Is.EqualTo(1f), "Releasing steering must not drop gas.");

            // Cancellation (capture loss / pointer cancel) path behaves the same as release.
            Assert.That(view.Router.TryBeginSteer(303), Is.True);
            Assert.That(view.Router.TrySetSteer(303, -0.7f), Is.True);
            Assert.That(view.Router.ReleasePointer(303), Is.True);
            DriveCommand cancelled = view.Sample(3);
            Assert.That(cancelled.Steer, Is.EqualTo(0f));
            Assert.That(cancelled.Throttle, Is.EqualTo(1f));

            // Focus loss and pause suspend every held pointer immediately.
            Assert.That(view.Router.TryBeginSteer(304), Is.True);
            Assert.That(view.Router.TrySetSteer(304, 0.5f), Is.True);
            view.OnApplicationFocus(false);
            AssertNeutral(view.Sample(4), "focus loss");
            view.OnApplicationFocus(true);
            Assert.That(view.Sample(5).Steer, Is.EqualTo(0f), "Stale steering must not resume after focus regain.");

            Assert.That(view.Router.TryBeginSteer(305), Is.True);
            Assert.That(view.Router.TrySetSteer(305, 0.5f), Is.True);
            view.OnApplicationPause(true);
            AssertNeutral(view.Sample(6), "pause");
            view.OnApplicationPause(false);
            Assert.That(view.Sample(7).Steer, Is.EqualTo(0f), "Stale steering must not resume after pause.");
        }
    }
}
