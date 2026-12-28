# Project error log

Search this file and Docs/ENGINEERING_NOTES.md before retrying a recurring failure. Add an entry after a verified fix. Keep unresolved investigations clearly labeled.

## Entry template

- Date and subsystem
- Symptom and exact error
- Reproduction steps and environment
- Attempts and evidence
- Root cause, or hypothesis if unconfirmed
- Fix and affected files
- Verification command or device test and observed result
- Prevention or regression test

## Existing history

Historical project issues and fixes are recorded in [Engineering Notes](ENGINEERING_NOTES.md). Review the relevant entry before changing AR depth, scan visuals, UI layout or Unity CLI capture behavior. Those entries are historical reports and have not been independently reproduced in this session.

## Open investigations

No new failures recorded by this workflow setup.

## 2026-12-27 â€” RC Sprint test assembly references

- Symptom: Unity reported duplicate references to UnityEngine.TestRunner and UnityEditor.TestRunner and refused assembly reload.
- Cause: the test asmdef combined explicit runner references with optionalUnityReferences set to TestAssemblies.
- Fix: use explicit runner references and nunit.framework.dll with overrideReferences, following the installed Test Framework sample.
- Verification: `unity recompile --format json` reported `compilationFailed: false` with 0 errors and 0 warnings. `unity command test run --mode editor` ran 13 EditMode tests: 13 passed, 0 failed (raw result lines saved in `Logs/p1-t1-editmode.json`). Editor console check after the run returned 0 errors.
- Prevention: check the installed Unity Test Framework asmdef examples before combining reference mechanisms.

## 2026-12-27 â€” P1-T2 PlayMode block impact test missed the block

- Symptom: `StaticBlockDoesNotMoveWhenStruck` failed on tick 9 with `sphere entered static block on tick 9: (-0.25, 0.20, 0.89)`.
- Cause: the test spawned a 0.06 m sphere at y = 0.20, above the 0.07 m tall block, so it flew over the block instead of hitting it.
- Fix: spawn the sphere at `block.center.y` (the block's mid-height) so it strikes the block's front face. Affected file: `Assets/_Game/Core/RCCar/Tests/PlayMode/SimulationAndCourseTests.cs`.
- Verification: `unity command test run --mode playmode --async-tests true` plus `unity command test status --id ... --detail full`: 4/4 PlayMode tests passed (`Logs/p1-t2-playmode.json`). Console check showed 0 new errors from the simulation code.
- Prevention: align impact-test bodies vertically with the obstacle's centre, not an arbitrary height.

## 2026-12-27 â€” P1-T3 rate test disagreed because SetUp vehicle overlapped it

- Symptom: `SameRecordedInputsAtThirtyAndSixtyFramesPerSecondAgree` failed with position difference 0.597888 m against the 0.0001 m tolerance.
- Cause: the `HandlingTests` SetUp vehicle stayed at the start position while the 30 fps and 60 fps run vehicles were created there too, so the parked Rigidbody was struck and pushed differently in each run.
- Fix: destroy the SetUp vehicle before the two rate runs so the course is empty for both. Affected file: `Assets/_Game/Core/RCCar/Tests/PlayMode/HandlingTests.cs`.
- Verification: `unity command test run --mode playmode --async-tests true` plus `unity command test status --id ... --detail full`: 17/17 PlayMode tests passed, including the rate test (`Logs/p1-t3-playmode.json`).
- Prevention: when comparing two fresh runs, remove any shared fixture bodies first; keep test vehicles isolated.

## 2026-12-27 â€” Editor PlayMode runner logs Android Unity Remote error

- Symptom: during PlayMode runs the console logs `CommandInvokationFailure: Unity Remote requirements check failed` from `adb.exe forward tcp:7201 tcp:7201` with `adb.exe: no devices/emulators found`.
- Status: unresolved environment noise from the Editor's PlayMode test runner attempting the Unity Remote device check on an Editor with no phone attached; it does not come from RC code.
- Evidence: PlayMode tests still executed and passed (17/17, `Logs/p1-t3-playmode.json`); console entry seq 499. No project settings or packages were changed to suppress it.

## 2026-12-27 — UI Toolkit text caret invisible on dark theme

- Symptom: the player-name and room-code TextFields showed no caret and selection was invisible on the dark navy theme; `ITextSelection.cursorColor` read black.
- Attempts and evidence: reflection confirmed `ITextSelection.cursorColor`/`selectionColor` are public settable but **deprecated** (`CS0618`: use `--unity-cursor-color`); the USS custom property IS recognized by Unity 6000.7.
- Root cause: no caret/selection colour was defined anywhere; the runtime default cursor colour is black, invisible on `#121C31` inputs.
- Fix: set `--unity-cursor-color: #38BDF8` and `--unity-selection-color: rgba(56, 189, 248, 0.45)` in `.pill-input` (ARPartyTheme.uss); focus ring mirrored onto the `.pill-field` wrapper via a `.is-focused` class (FocusIn/FocusOut registered on the field, not the wrapper — a `picking-mode` wrapper never receives focus).
- Verification: script eval probe returned `cursorColor=RGBA(0.220, 0.741, 0.973, 1.000)` with `is-focused` applied; portrait captures `Temp/UIReview/p1-t4/platform_home_focus.png` and `platform_join_focus.png`.
- Prevention: style text caret/selection through the USS custom properties, not the deprecated C# API.

## 2026-12-27 — USS multi-shadow syntax warning

- Symptom: `ARPartyTheme.uss (line 137): warning: Expected end of value but found ','` for a two-layer `box-shadow` (focus ring + glow).
- Root cause: UI Toolkit USS does not support comma-separated multiple box-shadows (CSS feature); the whole declaration was dropped.
- Fix: collapse to a single `box-shadow: 0 0 16px rgba(56, 189, 248, 0.32)` (the wrapper border provides the ring).
- Verification: warning gone from console after recompile; focus style visible in `platform_home_focus.png`.
- Prevention: one box-shadow per selector in USS.

## 2026-12-27 — Orientation test failure exposed per-transition gaps

- Symptom: PlayMode `GameManagerAppliesGameOrientationOnStartAndRestoresPlatformOnExit` failed with "landscape blocked in lobby — Expected: False, But was: True" after `FinishScanAndEnterLobby`.
- Root cause: orientation was applied only in `BeginCountdown`/`BeginTestSandbox`/`ReturnTo*`; states entered through other paths (scan?lobby) never re-applied the portrait mask, and `ProjectSettings` ships all four autorotate flags on.
- Fix: centralize in `GameManager.SetState` ? `ApplyOrientationForState` (gameplay states use the selected game's allowed set, everything else restores platform portrait). One call site, no per-method duplicates.
- Second failure, same test: `Screen.orientation` assertion — the Editor Game View always reports its **physical** orientation (`Portrait`), never `AutoRotation`, even after `Screen.orientation = AutoRotation` is set.
- Fix: assert only the `Screen.autorotateTo*` flags in Editor tests; physical orientation/rotation behaviour needs a device.
- Verification: `Logs/p1-t4-playmode.json` — 24/24 passed incl. both orientation tests; `Logs/p1-t4-editmode.json` — 41/41.
- Prevention: apply policy in the state-machine chokepoint, not at individual transition sites; never assert `Screen.orientation` values in Editor tests.

## 2026-12-27 — Car prefab wheel reparenting failed on a Prefab instance

- Symptom: `Setting the parent of a transform which resides in a Prefab instance is not possible (GameObject: 'FL')` — four errors when building `RCSprint_Car.prefab`; the saved prefab ended with wheel nodes at localPosition zero.
- Root cause: children of a prefab instance (the Alex Lenk FBX model nodes) cannot be reparented, even inside `PrefabUtility.LoadPrefabContents`. The hub-wrapper approach is impossible without unpacking the model.
- Fix: keep the pack hierarchy untouched; `RCCarVisual` composes steering (Y) + roll (X) in a single quaternion per wheel. Wheel local positions restored from the original model values (`FL/FR` z=+2.289, `BL/BR` z=-1.339, x=±1.015, y=-0.376).
- Verification: editor probe confirms 0 colliders/0 rigidbodies on the visual prefab and correct wheel positions; PlayMode `SandboxBuildsFromResourcesAndDrivesWithInput` passes.
- Prevention: never reparent FBX model children; compose rotations in code or unpack the model first.

## 2026-12-27 — PlayMode sandbox tests crawled: Physics.Simulate ignored in auto mode

- Symptom: new sandbox PlayMode tests showed speed 0.015 m/s with full throttle; a direct eval probe showed 1.088 m/s.
- Root cause: the tests called `Physics.Simulate(dt)` without switching `Physics.simulationMode` to `Script` first; in PlayMode auto-simulation the engine also steps on its own, and the manual call does nothing useful. The probe explicitly set Script mode, the tests did not.
- Fix: `SetUp` stores and sets `Physics.simulationMode = SimulationMode.Script`, `TearDown` restores it (same pattern as `HandlingTests`).
- Verification: `Logs/p1-t5-playmode.json` — sandbox drive test passes (car accelerates past 0.6 m/s and travels +Z).
- Prevention: any test that calls `Physics.Simulate` must set Script mode and restore it in teardown.

## 2026-12-27 — Finish-line test: open-loop steering schedule caused out-of-bounds reset loop

- Symptom: the slalom test ended at z=0.69 with 9 resets; probe trace showed the car arcing to x=0.66 then being reset (solo bounds |x|<=0.7) repeatedly.
- Root cause: scheduled steer values ignored yaw momentum; a fixed "hold lane" steer of -0.05 could not arrest the rightward arc, and the car crossed the bounds edge.
- Fix: closed-loop P-D lane servo (proportional on lane error, damping on lateral velocity) plus releasing gas during lane changes so the car turns tighter.
- Prevention: in physics tests with steering, prefer feedback controllers over open-loop schedules; assert on physical observables (z position, finish flag), not on the input schedule.

## 2026-12-27 — Editor PlayMode stuck in play mode blocked all test runs

- Symptom: every `unity command test run` failed with "This cannot be used during play mode" / "Test tree is not available for PostbuildCleanup".
- Root cause: a previous PlayMode run left the Editor in Play Mode.
- Fix: `unity command editor.playmode stop`, then clear the console and rerun.
- Prevention: after a failed/cancelled async test run, check `unity status` and stop play mode before rerunning.

## Android build ignores runtime Screen.orientation (RC Sprint stays portrait)

- **Symptom:** on device the RC Sprint sandbox stayed in portrait and the HUD looked squeezed/overlapping.
- **Cause:** `ProjectSettings/ProjectSettings.asset` had `defaultScreenOrientation: 0` (`Portrait`), which makes
  Unity generate `android:screenOrientation="portrait"` in the APK manifest. The activity is locked, so
  `GameOrientationPolicy.Apply()` (`Screen.orientation = ScreenOrientation.LandscapeLeft`) had no effect.
- **Fix:** `PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation` (plus the per-direction
  `allowedAutorotateTo*` flags); verify with `aapt2 dump xmltree --file AndroidManifest.xml <apk> | grep screenOrientation`
  â†’ expect `13` (`fullUser`). Runtime `Screen.orientation` then drives the per-state rotation.
- **Also fixed at the same time:** `.rcs-top-bar` used a flex row with fixed 148 px corner blocks around the
  speed pill, so a narrow (portrait) panel made the pill overlap the camera button. The pill now lives on its
  own absolutely centred full-width layer (`.rcs-top-center`).

## Editor Game View size leaks into PlayMode tests and safe-area math

- **Symptom:** a PlayMode lobby test fails only after capturing a landscape screenshot; `Screen.width` is 2160
  while `Screen.safeArea` still reports the previous portrait rect, producing a huge side padding.
- **Cause:** the Game View size is Editor state. Changing it to 1920Ã—1080 for the HUD capture persists across
  test runs, and `Screen.safeArea` lags one resolution change.
- **Fix:** restore the Game View to "Mobile (1080:1920 Aspect)" (index 7 in `GameViewSizes`) before running
  tests, and call `ApplySandboxSafeArea(true)` to re-evaluate padding after a size change.

## 2026-12-28 â€” RC Sprint AR placement checkpoint

- **Assembly boundary:** `ARParty.Games.RCSprint` could not see `RoomPlaneScanner` or AR Foundation types. Fixed by adding `Assets/_Game/Core/AR/ARParty.Core.AR.asmdef` (`Unity.XR.ARFoundation`, `Unity.XR.ARSubsystems`, `Unity.XR.CoreUtils`) and referencing it plus AR Foundation from the RCSprint asmdef.
- **Bubble Rain cursor lock:** `FindClosestHitBubble` added `AimHitRadius * 0.75f` (~0.21 m) on top of the bubble's 0.17 m visual radius, so the crosshair locked ~0.38 m off-centre in empty space. Replaced with an exact visible-sphere test, removed stale aimed references on pop/clear, and reduced spawn density in `DefaultBubbleRainConfig.asset`.
- **Join validation:** `PartySessionState.TryJoinLocalRoom` previously accepted any 5-character code and fabricated a lobby. It now validates the code alphabet and requires a room registered by `HostLocalRoom` in this process; unknown/closed rooms are rejected with an explicit status message. This is still a local placeholder â€” there is no cross-device transport.
- **AR placement:** `RCSprintSandboxHost` now starts in floor-placement mode on AR-capable devices, anchors the course with `ARAnchorManager.AttachAnchor` (or a fallback transform), parents the course under the anchor, isolates it on layer 31 so the AR camera keeps the real background, and pauses safely on tracking loss. `CourseVisualBuilder` overlay mode draws start/finish markings, lanes and obstacles only.
- **Verification:** `unity recompile` â†’ 0 errors. EditMode: 47/47 passed. PlayMode: 34/34 passed (includes new join, bubble-aim and AR sandbox tests). Device checks for AR scanning quality, landscape rotation and real-floor placement remain NEEDS-DEVICE.

## 2026-12-28 â€” Place Car blocked / HUD polish checkpoint

- **Place Car button dead on phone:** the full-screen `RCCarControlsHost`/`.rc-controls-template` stayed above the placement overlay and kept `picking-mode: Position`; `RCCarControlsView.SetVisible(false)` only suspended input, it did not hide the visuals. Fixed by setting `picking-mode="Ignore"` on the host and template root, reordering the placement/menu overlays above the controls, and hiding the controls host with `Show(rcControlsHost, controlsVisible)` until placement succeeds.
- **Placement reliability:** removed the pre-placement `LockScan()` from `GameManager.BeginTestSandbox` so AR plane trackables stay alive for the placement reticle; `ConfirmPlacement` now rejects invalid/duplicate taps with a visible hint, logs anchor creation, wraps anchor/sandbox startup in try/catch, and never starts two sandboxes.
- **Placement preview:** replaced the opaque green disc with a pulsing outline footprint + ring + heading chevron (LineRenderer, transparent), hidden immediately during driving.
- **Scan/HUD polish:** softened the ARScanGrid shader/material (thin lines, low alpha, slower pulse); enlarged steering wheel/pedals; larger speed pill; top-right buttons moved into a compact pause menu (Reposition Course, Restart Car, Camera View) with Back kept top-left; camera row label follows the actual mode.
- **Start-page emblem:** `.emblem-wrap` is now a fixed relative stage with the emblem absolutely centred (removed the drop-shadow filter); verified with `Temp/UIReview/home_after.png`.
- **Verification:** `unity recompile` 0 errors; EditMode 47/47 passed; PlayMode 35/35 passed (new `RCSprintDrivingHudSeparatesMenuAndPlacementControls`); new dev APK build queued as `Builds/ARPartyGame_M5_Dev.apk`.

## 2026-12-28 â€” RC free-drive reliability checkpoint (phone findings)

- **Touch input never reached the motor:** the sandbox created its own `RCCarInputRouter` while the UI `RCCarControlsView` owned a separate router, so only keyboard drove the car. Fixed by having the controller bind `rcControlsView.Router` into `RCSprintSandboxHost.SetInputRouter` (before `Start` and again on resolve); the sandbox now shares the live touch router.
- **Car floated / sat at world origin:** `RCSprintSandbox` passed course-local `startPosition` as a WORLD position to `VehicleFactory`, so the car spawned at world (0,0,0) instead of under the AR anchor. Fixed by converting start pose through `Root.transform.TransformPoint/rotation` and computing the solo-bounds rect in world space (only used by the virtual race fallback).
- **Model height:** `RCCarVisual` now measures the model's lowest renderer bound and offsets the visual so tyres rest exactly on the physics ground/floor plane. Regression test asserts min renderer Y equals the anchor floor height.
- **Steering reversed:** fixed wheel drag sign (`wheelStartAngle + delta` in y-down panel coords) so clockwise drag gives positive wheel angle, which is positive yaw/steer-right in the motor. New EditMode test `ClockwiseWheelDragSteersRight`.
- **AR free-drive:** AR mode no longer creates/uses a chase camera or layer-mask trick; it renders directly through the tracked AR camera at the anchor pose. Race template (obstacles, finish, markings, solo bounds) is disabled only for AR free-drive and preserved for later milestones. A 6x6 m zero-friction invisible ground slab keeps the car supported.
- **Scan visuals persisted:** `ConfirmPlacement` now calls `RoomPlaneScanner.LockScan()` after anchoring, hiding planes/point cloud; `BeginPlacementTracking` re-enables only for placement/recalibrate.
- **Repeated enter/exit leak/errors:** sandbox host is now parented to the GameManager (destroyed with the platform scene, not the boot scene), host cleanup disables scanning and releases anchors; 10-cycle PlayMode test verifies no host/world/camera/audio-listener leaks.
- **Verification:** recompile 0 errors; EditMode 48/48; PlayMode 37/37; new dev APK `Builds/ARPartyGame_M6_Dev.apk`.

## 2026-12-28 â€” RC free-drive reliability follow-up (M7)

- **Held pedals dropped every frame:** `ARPartyUIToolkitController.Update` called `rcControlsView.SetVisible(true)` every frame, and `SetVisible` always called `Resume()`, which cleared held touch pointers. `Resume()` is now a no-op while already active; it only clears stale pointers when returning from a suspended state. Covered by EditMode `ResumeWhileAlreadyActiveKeepsHeldTouchAcrossFrames` (12 frames of held gas + steer) and PlayMode `RepeatedVisibleUpdatesPreserveHeldTouchUntilSuspended`.
- **Motor audio verification:** `RCSprint_MotorLoop` loads from `Resources` and plays through a 2D `AudioSource` (`spatialBlend == 0`) so it stays audible if the phone moves away from the car. PlayMode test `MotorAudioLoadsPlaysDuringAccelerationAndStaysAudible` asserts clip data, acceleration, playing state and non-zero volume.
- **Switching games:** added PlayMode `BubbleRainAndRCSprintSwitchBackAndForthWithoutErrors` â€” 3 full Bubble Rain â†” RC Sprint cycles with no residual host/world, camera or AudioListener leaks. `RCSprintSandboxHost` cleanup unbinds the simulation, stops input and disables plane tracking.
- **Floor placement / ARCore limitations:** placement rejects vertical planes and planes classified as Table/Couch/Seat/elevated; only horizontal-up surfaces near the lowest detected height are candidates. ARCore often reports `PlaneClassifications.None` on devices without classification support, so the user-confirmed preview is still the source of truth, and a table can briefly look like a floor if it is the only surface detected. Anchor drift uses ARCore tracking; drift is expected to self-correct as ARCore updates the anchor.
- **Landscape HUD verified:** captured `Temp/UIReview/sandbox_hud_landscape3.png` at 1918Ã—922 with height-matched panel scaling â€” 300 px logical steering wheel, readable speed pill, 106Ã—154 logical pedals, corner navigation menus inside panel safe area. Game View restored to portrait 1080Ã—1920 before tests (a leftover landscape Game View size made the lobby dropdown tap test fail due to stale layout; clearing it fixed the test).
- **Android logs:** inspected device `0015935AT001973` app PID logs read-only; no confirmed Unity exception in the captured window. Bluetooth GATT 133 warnings are unrelated system noise. Device validation of floor contact/touch remains pending.
- **Verification:** recompile 0 errors (0 warnings after test-only warning clean); EditMode 49/49; PlayMode 40/40. `Builds/ARPartyGame_M7_Dev.apk` built (203 MB, development APK, debuggable=true, screenOrientation=13, sha256 c09242a0117fa2d5...).


## Stationary RC car, depth crash mitigation, floor anchoring, lobby header (M8)

- **CONFIRMED root cause of the stationary RC car:** `ProjectSettings/DynamicsManager.asset` had `m_SimulationMode: 2` (`SimulationMode.Script`). `SimWorld.FixedUpdate` only advances `SimTick` and never calls `Physics.Simulate`, so in Script mode the Rigidbody never integrated. Steering, motor sound and UI input all worked while position stayed fixed. Fixed to `m_SimulationMode: 0` (`SimulationMode.FixedUpdate`) so Unity auto-simulates after FixedUpdate. Added PlayMode `HeldGasMovesArAnchoredCarWithAutoPhysicsAndVisualFollows`, which asserts the project setting is FixedUpdate, holds gas through real `SimWorld` ticks and checks >0.12 m displacement along the anchor forward, grounding, non-kinematic Rigidbody, visual following the body within 2 mm, and body height staying within 8 cm of the anchor floor.
- **ARCore depth crash:** the owner reported a SIGSEGV on thread `ms_depth` in `libarcore_c.so`; the retrieved device crash buffer only contained older unrelated entries, so the crash was NOT reproduced and is not claimed to explain the stationary car. Flat-floor free driving does not use depth, so `AROcclusionManager` is now disabled in `Platform.unity` and `PlatformSceneBuilder`, with all depth modes set to Disabled. `RoomPlaneScanner.DisableDepthProviders()` enforces the same state at runtime and `RefreshCapabilities()` no longer reports depth support. Plane detection and anchor placement continue via ARCore planes.
- **Floor placement and coordinate conversion:** added PlayMode assertions that the AR free-drive ground collider top equals the anchor Y (within 2 mm), the car spawns at the anchor world pose, its forward matches the rotated anchor forward, displacement follows the rotated anchor forward (45-degree anchor case), the visual follows the body, and the tyres remain within 3 cm of the floor height after settling. Wall/elevated-surface rejection remains covered by `FloorPlacementMathTests`; these transforms and contact checks are Editor tests and still require final phone verification on real floors.
- **Lobby header:** removed the Share text label and kept a 44x44 icon-only share button with a 20x20 icon; the Lobby title is absolutely centered in the header independent of side actions; room-code pill min-width/padding were tightened so the title and right-side actions no longer overlap on a 390-wide panel. Added PlayMode `LobbyTitleCentersOnScreenAndShareIconHasTouchTarget` and updated the share-copy test. Verified portrait screenshot `Temp/UIReview/lobby_after4.png`.
- **UI regression note:** USS changes made on disk while Play Mode is running may not reload until Play Mode is restarted or assets refresh; the initial lobby capture showed stale styles until Play Mode restarted.
- **Landscape HUD re-verified:** captured `Temp/UIReview/sandbox_hud_landscape4.png` (1920x1080) after the header changes; wheel 300 logical px, pedals 106x154, speed pill and corner buttons remain readable and inside safe area.
- **Verification:** `unity recompile` 0 errors; EditMode 49/49; PlayMode 42/42. New dev APK: `Builds/ARPartyGame_M8_Dev.apk` (M7 and all earlier APKs preserved).
- **Remaining phone-only checks:** install M8, hold gas and confirm the car drives away, rests on a real floor without float, survives anchor drift/tracking loss, motors remain audible, and repeated enter/exit works on device. Depth-crash fix needs device soak confirmation.

## RC Sprint â€” missing local controller type during Editor compilation

The host failed with CS0246 even though the controller source existed. The Editor compiler response file omitted the new source. Renaming the script to GuestDriveServer.cs with its original meta and refreshing caused Unity to include it in the RC Sprint assembly. No edits to generated compiler files. Verified via Logs/m9-compile.json and 48 passing PlayMode tests including the loopback client.
