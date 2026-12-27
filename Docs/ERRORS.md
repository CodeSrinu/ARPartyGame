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
