using System;
using ARParty.RCCar.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace ARParty.RCCar.Client
{
    /// <summary>
    /// UI Toolkit controller for the RC Sprint steering wheel and pedals.
    /// Held controls use pointer down/up/cancel/capture events only (never Button.clicked).
    /// The wheel maps pointer angle to steer with a spring return to center on release.
    /// Every pointer is tracked by ID and captured; any cancel, capture loss, focus loss,
    /// pause, disable, view switch or rotation suspends input so the next tick is neutral.
    /// </summary>
    public sealed class RCCarControlsView : IDriveInput, IDisposable
    {
        private const int NoPointer = RCCarInputRouter.NoPointer;
        /// <summary>Wheel travel (degrees) that maps to full vehicle steering lock.</summary>
        public const float MaxWheelDegrees = 720f;
        private const float ReturnToCenterPerSecond = 2f; // full travel per second on release
        private const float MinPointerRadiusPixels = 6f;

        private readonly VisualElement root;
        private readonly VisualElement controlsRoot;
        private readonly VisualElement steerWheel;
        private readonly VisualElement steerKnob;
        private readonly VisualElement gasControl;
        private readonly VisualElement brakeControl;
        private readonly RCCarInputRouter router;

        private int steerPointerId = NoPointer;
        private int gasPointerId = NoPointer;
        private int brakePointerId = NoPointer;

        // Unbounded accumulated wheel rotation in degrees. Continuous circular dragging keeps
        // adding/subtracting rotation across 0/360 and +/-180 without jumps; the vehicle steer
        // input derived from it saturates at the physical lock.
        private float wheelAngle;
        private float lastPointerAngle;    // previous pointer angle for incremental deltas
        private bool hasPointerAngle;

        private bool visible;
        private bool enabled = true;
        private bool applicationFocused = true;
        private bool paused;
        private bool disposed;

        private Rect lastSafeArea;
        private int lastScreenWidth;
        private int lastScreenHeight;
        private uint pollTick;

        public RCCarInputRouter Router => router;
        public bool IsInteractive => visible && enabled && applicationFocused && !paused && !disposed;
        /// <summary>Current visual wheel rotation in degrees (accumulated, unbounded).</summary>
        public float WheelAngle => wheelAngle;
        /// <summary>Steering input derived from the wheel angle and clamped to [-1, 1].</summary>
        public float SteerInput => SteerFromWheelAngle(wheelAngle);

        public RCCarControlsView(VisualElement root, IKeyboardDriveSource keyboardSource = null)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            router = new RCCarInputRouter(keyboardSource ?? new InputSystemKeyboardDriveSource());

            controlsRoot = root.Q<VisualElement>("RCCarControlsRoot") ?? root;
            steerWheel = Require(root, "SteerWheel");
            steerKnob = root.Q<VisualElement>("SteerWheelKnob");
            gasControl = Require(root, "GasButton");
            brakeControl = Require(root, "BrakeButton");

            steerWheel.RegisterCallback<PointerDownEvent>(OnSteerPointerDown);
            steerWheel.RegisterCallback<PointerMoveEvent>(OnSteerPointerMove);
            steerWheel.RegisterCallback<PointerUpEvent>(OnSteerPointerUp);
            steerWheel.RegisterCallback<PointerCancelEvent>(OnSteerPointerCancel);
            steerWheel.RegisterCallback<PointerCaptureOutEvent>(OnSteerCaptureOut);

            gasControl.RegisterCallback<PointerDownEvent>(OnGasPointerDown);
            gasControl.RegisterCallback<PointerUpEvent>(OnGasPointerUp);
            gasControl.RegisterCallback<PointerCancelEvent>(OnGasPointerCancel);
            gasControl.RegisterCallback<PointerCaptureOutEvent>(OnGasCaptureOut);

            brakeControl.RegisterCallback<PointerDownEvent>(OnBrakePointerDown);
            brakeControl.RegisterCallback<PointerUpEvent>(OnBrakePointerUp);
            brakeControl.RegisterCallback<PointerCancelEvent>(OnBrakePointerCancel);
            brakeControl.RegisterCallback<PointerCaptureOutEvent>(OnBrakeCaptureOut);

            controlsRoot.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);

            router.Suspend();
            ApplySafeArea(true);
            RefreshVisuals(DriveCommand.Neutral(0));
        }

        private static VisualElement Require(VisualElement root, string name)
        {
            VisualElement element = root.Q<VisualElement>(name);
            if (element == null) throw new InvalidOperationException($"RCCarControls requires UXML element '{name}'.");
            return element;
        }

        public void SetVisible(bool isVisible)
        {
            if (disposed) return;
            if (visible == isVisible)
            {
                UpdateInteractiveState();
                return;
            }

            visible = isVisible;
            if (!visible)
            {
                SuspendAll();
            }
            else
            {
                UpdateInteractiveState();
                ApplySafeArea(true);
            }
        }

        public void SetEnabled(bool isEnabled)
        {
            if (disposed) return;
            if (enabled == isEnabled)
            {
                UpdateInteractiveState();
                return;
            }

            enabled = isEnabled;
            if (!enabled) SuspendAll();
            else UpdateInteractiveState();
        }

        public void OnApplicationFocus(bool hasFocus)
        {
            if (disposed) return;
            applicationFocused = hasFocus;
            if (!hasFocus) SuspendAll();
            else UpdateInteractiveState();
        }

        public void OnApplicationPause(bool isPaused)
        {
            if (disposed) return;
            paused = isPaused;
            if (paused) SuspendAll();
            else UpdateInteractiveState();
        }

        /// <summary>Call once per frame while the view is active: keyboard, spring return, safe area.</summary>
        public void Poll()
        {
            if (disposed) return;

            // Rotation changes the panel size; drop every stale pointer first so the very
            // next sampled command is neutral, then continue with fresh touches only.
            if (TryDetectRotation())
            {
                SuspendAll();
                UpdateInteractiveState();
            }

            ApplySafeArea(false);
            if (!IsInteractive)
            {
                wheelAngle = 0f;
                RefreshVisuals(DriveCommand.Neutral(pollTick));
                return;
            }

            // Spring the wheel back to center when no steering pointer is active. Cap the
            // delta after a frame hitch so the return stays visibly smooth instead of snapping.
            if (steerPointerId == NoPointer)
            {
                wheelAngle = StepReturnToCenter(wheelAngle, Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
                router.ReturningSteer = SteerFromWheelAngle(wheelAngle);
            }

            pollTick++;
            RefreshVisuals(router.Sample(pollTick));
        }

        public DriveCommand Sample(uint tick)
        {
            if (disposed) return DriveCommand.Neutral(tick);
            return router.Sample(tick);
        }

        private void UpdateInteractiveState()
        {
            if (disposed) return;
            if (IsInteractive)
            {
                router.Resume();
            }
            else
            {
                SuspendAll();
            }
        }

        private void SuspendAll()
        {
            wheelAngle = 0f;
            ReleaseAllCaptures();
            hasPointerAngle = false;
            router.Suspend();
            ClearTouchClasses();
        }

        private void ReleaseAllCaptures()
        {
            if (steerPointerId != NoPointer)
            {
                int id = steerPointerId;
                steerPointerId = NoPointer;
                if (steerWheel.HasPointerCapture(id)) steerWheel.ReleasePointer(id);
            }

            if (gasPointerId != NoPointer)
            {
                int id = gasPointerId;
                gasPointerId = NoPointer;
                if (gasControl.HasPointerCapture(id)) gasControl.ReleasePointer(id);
            }

            if (brakePointerId != NoPointer)
            {
                int id = brakePointerId;
                brakePointerId = NoPointer;
                if (brakeControl.HasPointerCapture(id)) brakeControl.ReleasePointer(id);
            }

            router.ReleaseAllPointers();
        }

        private void ClearTouchClasses()
        {
            steerWheel.RemoveFromClassList("is-active");
            gasControl.RemoveFromClassList("is-held");
            brakeControl.RemoveFromClassList("is-held");
        }

        private void RefreshVisuals(DriveCommand command)
        {
            if (disposed) return;

            bool steering = Mathf.Abs(command.Steer) > 0.01f || steerPointerId != NoPointer;
            steerWheel.EnableInClassList("is-active", steering);

            // Rotate the whole wheel: spokes + knob orbit the center.
            steerWheel.style.rotate = new StyleRotate(new Rotate(new Angle(wheelAngle, AngleUnit.Degree)));

            gasControl.EnableInClassList("is-held", command.Throttle > 0.01f);
            brakeControl.EnableInClassList("is-held", command.Brake > 0.01f);
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            ApplySafeArea(true);
        }

        private bool TryDetectRotation()
        {
            if (controlsRoot == null) return false;
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            bool changed = screenWidth != lastScreenWidth || screenHeight != lastScreenHeight;
            if (changed)
            {
                lastScreenWidth = screenWidth;
                lastScreenHeight = screenHeight;
                lastSafeArea = default;
            }

            return changed;
        }

        private void ApplySafeArea(bool force)
        {
            if (controlsRoot == null) return;
            Rect safeArea = Screen.safeArea;
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            if (!force && safeArea == lastSafeArea && screenWidth == lastScreenWidth && screenHeight == lastScreenHeight)
                return;

            lastSafeArea = safeArea;
            lastScreenWidth = screenWidth;
            lastScreenHeight = screenHeight;
            SafeAreaPadding padding = SafeAreaLayout.Calculate(safeArea, screenWidth, screenHeight,
                controlsRoot.resolvedStyle.width, controlsRoot.resolvedStyle.height);
            controlsRoot.style.paddingLeft = Mathf.Max(20f, padding.Left);
            controlsRoot.style.paddingTop = Mathf.Max(12f, padding.Top);
            controlsRoot.style.paddingRight = Mathf.Max(20f, padding.Right);
            controlsRoot.style.paddingBottom = Mathf.Max(18f, padding.Bottom);
        }

        // ------------------------------ Steering wheel ------------------------------

        private void OnSteerPointerDown(PointerDownEvent evt)
        {
            if (!IsInteractive || steerPointerId != NoPointer) return;
            int pointerId = evt.pointerId;
            if (!router.TryBeginSteer(pointerId)) return;

            steerPointerId = pointerId;
            steerWheel.CapturePointer(pointerId);

            // Start an incremental drag from wherever the finger lands. The wheel keeps its
            // current rotation (like grabbing a real wheel) and never jumps to the pointer angle.
            Vector2 center = WheelCenter();
            lastPointerAngle = AngleFromCenter(evt.position, center);
            hasPointerAngle = true;
            wheelAngle = Mathf.Clamp(wheelAngle, -MaxWheelDegrees, MaxWheelDegrees);
            ApplyWheelToRouter();
            evt.StopPropagation();
        }

        private void OnSteerPointerMove(PointerMoveEvent evt)
        {
            if (!IsInteractive || steerPointerId != evt.pointerId) return;

            if (hasPointerAngle)
            {
                wheelAngle = AccumulateWheelDrag(wheelAngle, lastPointerAngle, evt.position,
                    WheelCenter(), out float nextPointerAngle);
                lastPointerAngle = nextPointerAngle;
            }

            wheelAngle = Mathf.Clamp(wheelAngle, -MaxWheelDegrees, MaxWheelDegrees);
            ApplyWheelToRouter();
            RefreshVisuals(router.Sample(pollTick));
            evt.StopPropagation();
        }

        private void OnSteerPointerUp(PointerUpEvent evt)
        {
            ReleaseSteerPointer(evt.pointerId, true);
        }

        private void OnSteerPointerCancel(PointerCancelEvent evt)
        {
            if (steerPointerId == evt.pointerId) wheelAngle = 0f;
            ReleaseSteerPointer(evt.pointerId, true);
        }

        private void OnSteerCaptureOut(PointerCaptureOutEvent evt)
        {
            if (steerPointerId == evt.pointerId) wheelAngle = 0f;
            ReleaseSteerPointer(evt.pointerId, false);
        }

        private Vector2 WheelCenter()
        {
            Rect bound = steerWheel.worldBound;
            return bound.center;
        }

        /// <summary>
        /// Panel coordinates are y-down, so a clockwise finger drag increases atan2's angle.
        /// Positive wheel angle means steer-right, matching the motor's positive yaw convention.
        /// Returns the unbounded accumulated wheel angle for one drag segment (no clamp); use
        /// <see cref="SteerFromWheelAngle"/> to derive the clamped vehicle steer input.
        /// </summary>
        public static float ComputeWheelAngle(float wheelStartAngle, float pointerStartAngle,
            Vector2 pointerPosition, Vector2 center)
        {
            Vector2 local = pointerPosition - center;
            float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(pointerStartAngle, angle);
            return wheelStartAngle + delta;
        }

        /// <summary>
        /// Accumulate one pointer-move delta onto the wheel angle. Using the shortest signed
        /// angle delta (Mathf.DeltaAngle) keeps circular dragging continuous across 0/360 and
        /// +/-180, so several full turns add up smoothly. Moves within a tiny dead zone around
        /// the hub are ignored because atan2 is unstable there.
        /// </summary>
        public static float AccumulateWheelDrag(float wheelAngle, float previousPointerAngle,
            Vector2 pointerPosition, Vector2 center, out float nextPointerAngle)
        {
            Vector2 local = pointerPosition - center;
            if (local.sqrMagnitude < MinPointerRadiusPixels * MinPointerRadiusPixels)
            {
                nextPointerAngle = previousPointerAngle;
                return wheelAngle;
            }

            nextPointerAngle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(previousPointerAngle, nextPointerAngle);
            return wheelAngle + delta;
        }

        /// <summary>Map the accumulated wheel rotation to vehicle steer, saturating at full lock.</summary>
        public static float SteerFromWheelAngle(float wheelAngle)
        {
            if (float.IsNaN(wheelAngle) || float.IsInfinity(wheelAngle)) return 0f;
            return Mathf.Clamp(wheelAngle / MaxWheelDegrees, -1f, 1f);
        }

        /// <summary>Smoothly spring the wheel back toward center for a frame delta.</summary>
        public static float StepReturnToCenter(float wheelAngle, float deltaSeconds)
        {
            if (!(deltaSeconds > 0f)) return wheelAngle;
            return Mathf.MoveTowards(wheelAngle, 0f,
                ReturnToCenterPerSecond * MaxWheelDegrees * deltaSeconds);
        }

        private static float AngleFromCenter(Vector3 panelPosition, Vector2 center)
        {
            Vector2 local = (Vector2)panelPosition - center;
            return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        }

        private void ApplyWheelToRouter()
        {
            float steer = SteerFromWheelAngle(wheelAngle);
            router.TrySetSteer(steerPointerId, steer);
        }

        private void ReleaseSteerPointer(int pointerId, bool releaseCapture)
        {
            if (steerPointerId != pointerId) return;
            steerPointerId = NoPointer;
            hasPointerAngle = false;
            router.ReleasePointer(pointerId);
            router.ReturningSteer = SteerFromWheelAngle(wheelAngle);
            if (releaseCapture && steerWheel.HasPointerCapture(pointerId)) steerWheel.ReleasePointer(pointerId);
            steerWheel.RemoveFromClassList("is-active");
            // wheelAngle springs back to 0 in Poll(); steer is neutral from the next tick.
        }

        // ------------------------------- Pedals -------------------------------

        private void OnGasPointerDown(PointerDownEvent evt) => OnPedalPointerDown(DriveControl.Gas, gasControl, evt);
        private void OnGasPointerUp(PointerUpEvent evt) => ReleasePedalPointer(DriveControl.Gas, gasControl, evt.pointerId, true);
        private void OnGasPointerCancel(PointerCancelEvent evt) => ReleasePedalPointer(DriveControl.Gas, gasControl, evt.pointerId, true);
        private void OnGasCaptureOut(PointerCaptureOutEvent evt) => ReleasePedalPointer(DriveControl.Gas, gasControl, evt.pointerId, false);

        private void OnBrakePointerDown(PointerDownEvent evt) => OnPedalPointerDown(DriveControl.Brake, brakeControl, evt);
        private void OnBrakePointerUp(PointerUpEvent evt) => ReleasePedalPointer(DriveControl.Brake, brakeControl, evt.pointerId, true);
        private void OnBrakePointerCancel(PointerCancelEvent evt) => ReleasePedalPointer(DriveControl.Brake, brakeControl, evt.pointerId, true);
        private void OnBrakeCaptureOut(PointerCaptureOutEvent evt) => ReleasePedalPointer(DriveControl.Brake, brakeControl, evt.pointerId, false);

        private void OnPedalPointerDown(DriveControl pedal, VisualElement control, PointerDownEvent evt)
        {
            if (!IsInteractive) return;
            if (GetPedalPointer(pedal) != NoPointer) return;

            int pointerId = evt.pointerId;
            if (!router.TryBeginPedal(pointerId, pedal)) return;

            SetPedalPointer(pedal, pointerId);
            control.CapturePointer(pointerId);
            control.AddToClassList("is-held");
            evt.StopPropagation();
        }

        private void ReleasePedalPointer(DriveControl pedal, VisualElement control, int pointerId, bool releaseCapture)
        {
            if (GetPedalPointer(pedal) != pointerId) return;
            SetPedalPointer(pedal, NoPointer);
            router.ReleasePointer(pointerId);
            if (releaseCapture && control.HasPointerCapture(pointerId)) control.ReleasePointer(pointerId);
            control.RemoveFromClassList("is-held");
        }

        private int GetPedalPointer(DriveControl pedal)
        {
            return pedal == DriveControl.Gas ? gasPointerId : brakePointerId;
        }

        private void SetPedalPointer(DriveControl pedal, int pointerId)
        {
            if (pedal == DriveControl.Gas) gasPointerId = pointerId;
            else brakePointerId = pointerId;
        }

        public void Dispose()
        {
            if (disposed) return;
            SuspendAll();
            controlsRoot.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            disposed = true;
        }
    }
}
