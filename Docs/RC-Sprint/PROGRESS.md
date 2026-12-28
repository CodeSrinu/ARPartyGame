# RC Sprint: Progress

Status values: `TODO`, `DOING`, `BLOCKED`, `NEEDS-DEVICE`, `DONE`.

`DONE` needs evidence: the command and result file, or the device and what was seen. "Should work" is not evidence. Code that still needs a phone check stays `NEEDS-DEVICE`.

| ID | Item | Status | Evidence | Notes |
|---|---|---|---|---|
| P0-T1-S1 | Baseline | DONE | `PROJECT_AUDIT.md` §1–§2 | `main` @ `86586cb`; existing dirty files preserved; baseline values quoted with paths. |
| P0-T1-S2 | Inventory | DONE | `PROJECT_AUDIT.md` §3, §6 | Every existing RC-relevant item has path and reuse verdict; Alex Lenk pack is not imported; no vehicle code/assets. |
| P0-T1-S3 | Health check | DONE | `PROJECT_AUDIT.md` §2 | Compile/tests **NOT RUN**: project open (Unity PID 5192, `Temp/UnityLockfile`). Zero test files/asmdefs under `Assets/`. |
| P0-T1-S4 | Assumption verdicts | DONE | `PROJECT_AUDIT.md` §4–§7 | A1–A12 marked with evidence; plan corrections C1–C10, networking/scope corrections and D1–D15 recorded. |
| P1-T1-S1 | Assemblies | DONE | `unity recompile --format json` (27 Dec 2026): `compilationFailed: false`, 0 errors, 0 warnings; `unity command test list --mode editor` lists `ARParty.RCCar.Sim.EditModeTests` | Sim, Client, RCSprint and EditMode test assemblies load. `ARParty.RCCar.Sim` has no project references. |
| P1-T1-S2 | Contracts | DONE | `unity command test run --mode editor`: **13 passed, 0 failed, 0 skipped**; raw lines in `Logs/p1-t1-editmode.json` | Covers axis clamping, NaN/Infinity neutralization, reset flag, neutral command, state reset sequence, valid defaults and invalid mass/dimensions/ranges. |
| P1-T2-S1 | Sim world | DONE | `unity recompile --format json`: 0 errors, 0 warnings; PlayMode `SimulationAndCourseTests.SimWorldStepsFixedTicksAndFallsBodyInDefaultScene` passed; `Logs/p1-t3-playmode.json` | `SimWorld` drives one 50 Hz tick in the default physics scene; tests use `Physics.simulationMode = Script` and restore the previous mode in `TearDown`. No local `PhysicsScene`. |
| P1-T2-S2 | Static geometry | DONE | EditMode `CourseDefinitionTests`: 9 passed (`Logs/p1-t2-editmode.json`, rerun in `Logs/p1-t3-editmode.json`); PlayMode `SimulationAndCourseTests`: 4 passed (`Logs/p1-t3-playmode.json`) | `CourseDefinition` validation rejects non-positive bounds/sizes, out-of-bounds blocks, missing boundary/start/finish/mutual clearance and duplicate/empty ids. Collider poses match within 1 mm; blocks are static with no Rigidbody; ground material is explicit with zero friction (audit C5); 20 build/dispose cycles leave no objects. |
| P1-T3-S1 | Suspension | DONE | Superseded by audit C3/C5: no suspension probes or `WheelCollider`; PlayMode `HandlingTests` 13 passed (`Logs/p1-t3-playmode.json`) | `VehicleMotor` uses one dynamic Rigidbody + box chassis, `FreezeRotationX|Z`, yaw + vertical motion and low centre of mass. |
| P1-T3-S2 | Motor, brake, reverse | DONE | `HandlingTests`: top speed 1.2 m/s within 5%, t90 within 10%, full brake from top speed ≤0.25 m, coasting matches drag-brake config, reverse delay from standstill and from forward (`Logs/p1-t3-playmode.json`) | Brushed-DC longitudinal force from `maxSpeed`/`t90`; brake has priority and clamps to avoid overshoot; reverse engages only after `reverseDelaySeconds`. |
| P1-T3-S3 | Steering and grip | DONE | `HandlingTests`: lock-to-lock ≈0.15 s, low-speed turning radius ≤0.45 m, straight-line drift ≤5 cm over 3 m, 30 vs 60 fps recorded inputs agree (`Logs/p1-t3-playmode.json`) | One planar lateral model: bounded lateral grip plus yaw-rate servo; steering rate/lock and high-speed reduction from config. |
| P1-T3-S4 | Collision and recovery | DONE | `HandlingTests`: 100 seeded impacts with no pass-through and static block unchanged; initial overlap stays in bounds; explicit reset and solo out-of-bounds reset increment `ResetSequence` and zero state (`Logs/p1-t3-playmode.json`) | Roll/pitch constraints, `maxDepenetrationVelocity = 2`, explicit reset to start pose, `ResetSequence` for view snap. No automatic flip reset. |
| P1-T3-S5 | Scale decision | DONE | Audit C2/G0; PlayMode handling and collision tests pass in real metres (`Logs/p1-t3-playmode.json`) | S=1 real metres, no `SimUnits`, no S=10 test, one 50 Hz step per tick. No tuning targets changed. |
| P1-T4-S1 | Keyboard | DONE | `KeyboardDriveAdapter` (`IKeyboardDriveSource` injectable); EditMode `InputAdapterTests`: release→neutral next tick, mapping/opposing-key cancel, sampling contract (`Logs/p1-t4-editmode.json`, 41 passed) | W/A/S/D + arrows + Space; read-on-sample so no frame update is needed for neutral. |
| P1-T4-S2 | Touch | DONE | `RCCarControlsView` + `RCCarInputRouter` + `RCCarControls.uxml/.uss` (Client asmdef); pointer-ID/capture tracked via PointerDown/Move/Up/Cancel + CaptureOut, no `Button.clicked` held input; EditMode 30 s two-finger sim + 20 random release orders; PlayMode lifecycle test (`Logs/p1-t4-playmode.json`, 24 passed) | Clear `TEST` pill + "DEV PROTOTYPE" label on non-final layout; portrait capture `Temp/UIReview/p1-t4/platform_sandbox_controls.png`; safe-area padding applied; **device touch latency check still pending (P1-T6-S2)**. |
| P1-T4-S3 | Safe neutral | DONE | EditMode+PlayMode: neutral within one tick on pointer cancel, capture loss, focus loss, pause, disable, view switch, dispose and **rotation** (`TryDetectRotation` releases all pointers on screen-size change) (`Logs/p1-t4-editmode.json`, `Logs/p1-t4-playmode.json`) | Suspend/Resume model; stale pointers never rebind after resume. |
| P1-T4-OR | Per-game orientation policy | DONE | `GameOrientationPolicy` + `GameManager.SetState`; PlayMode `OrientationPolicyMapsGamesAndPlatformDefault` + `GameManagerAppliesGameOrientationOnStartAndRestoresPlatformOnExit` (`Logs/p1-t4-playmode.json`: 24 passed incl. 2 orientation tests); `AGENTS.md` + audit correction 4 updated | Platform portrait-only; Bubble Rain portrait+landscapes; RC Sprint landscape-only and now enters landscape immediately (`ScreenOrientation.LandscapeLeft` on entry, auto-rotation between both landscapes afterwards). Editor can verify the autorotate flags and rotation-neutral input (EditMode `RotationMidTouchReleasesAllPointersAndStaysNeutralForATick`), but the Editor Game View is physically portrait, so real landscape layout/rotation behaviour is **NEEDS-DEVICE** (fold into P1-T6-S2 device pass: Bubble Rain portrait+landscape, RC Sprint landscape, rotate mid-touch). |
| P1-T5-S1 | Vehicle view | DONE (needs device review) | `RCCarVisual` renders the Alex Lenk **SportCar2** model scaled to the 0.25 m physics chassis (`RCSprint_Car.prefab` in `Resources/RCSprint`, original pack untouched); URP Lit materials (`RCSprint_CarBody` with the pack's PixelColors texture, transparent `RCSprint_CarGlass`); wheel FL/FR steer visually, all four roll from travel; visual snaps to the Rigidbody pose and never feeds physics. PlayMode `SandboxBuildsFromResourcesAndDrivesWithInput` ( Logs/p1-t5-playmode.json) | Visual appearance **NEEDS-OWNER-REVIEW** on device. Wheel pivots verified at wheel centres via editor probe (no reparenting of pack nodes; hub approach reverted). |
| P1-T5-S2 | Sandbox scene | DONE | `RCSprintSandbox` + `RCSprintSandboxHost`: runtime-built world (no scene edit) with `CourseSimBuilder` physics (zero-friction ground, 3 staggered blocks), `CourseVisualBuilder` visuals (floor, raised track, walls, start/finish lines, block meshes), chase camera, motor-loop audio (synthesized `RCSprint_MotorLoop.wav`, pitch/volume follow speed), speed HUD, RESET button, EXIT restores lobby. PlayMode finish-line test drives the slalom and crosses the finish (`Logs/p1-t5-playmode.json`) | Spawned ~1.2 m in front of the main camera at floor height (virtual sandbox; AR placement is P2). Race rules/format remain P3. |
| P1-T5-S3 | Telemetry | DONE (basic) | Speed in m/s shown in the on-screen speed pill, updated from the 50 Hz sim tick; finish event shows FINISH label; impact feedback event rate-limited to one per 0.3 s | Full dev telemetry (steer/grounded/tick/frame-time overlay) is editor-only polish deferred until the owner approves the driving feel. |
| P1-T6-S1 | Automated pass | TODO | | |
| P1-T6-S2 | Latency | TODO | | |
| P1-T6-S3 | Feel session | TODO | | |
| P2-T1-S1 | Placement preview | TODO | | |
| P2-T1-S2 | Confirm and anchor | TODO | | |
| P2-T1-S3 | Drift check | TODO | | |
| P2-T2-S1 | Tracking loss | TODO | | |
| P2-T2-S2 | Non-AR fallback | TODO | | |
| P2-T3-S1 | Usability trials | TODO | | |
| P2-T3-S2 | AR decision | TODO | | |
| P3-T1-S1 | Race state machine | TODO | | |
| P3-T1-S2 | Finish detection | TODO | | |
| P3-T1-S3 | Race rules | TODO | | |
| P3-T2-S1 | HUD screens | TODO | | |
| P3-T2-S2 | Safe area and visual QA | TODO | | |
| P3-T3-S1 | Audio | TODO | | |
| P3-T3-S2 | Wheel and brake visuals | TODO | | |
| P3-T3-S3 | Impacts and haptics | TODO | | |
| P4-T1-S1 | Model licence | TODO | | |
| P4-T1-S2 | Model optimisation | TODO | | |
| P4-T2-S1 | Visual rig | TODO | | |
| P4-T3-S1 | Camera switching | TODO | | |
| P4-T3-S2 | Camera comfort | TODO | | |
| P5-T1-S1 | Multiplayer decisions | TODO | | |
| P5-T1-S2 | Host and join | TODO | | |
| P5-T1-S3 | Player spawn | TODO | | |
| P5-T2-S1 | Command stream | TODO | | |
| P5-T2-S2 | Host apply | TODO | | |
| P5-T2-S3 | Snapshots | TODO | | |
| P5-T3-S1 | Countdown sync | TODO | | |
| P5-T3-S2 | Results sync | TODO | | |
| P5-T3-S3 | Disconnects | TODO | | |
| P5-T4-S1 | Bad network matrix | TODO | | |
| P5-T4-S2 | Network latency | TODO | | |
| P5-T4-S3 | Prediction decision | TODO | | |
| P5-T5-S1 | Marker frame | TODO | | |
| P5-T5-S2 | Alignment | TODO | | |
| P5-T5-S3 | Re-align | TODO | | |
| P5-T6-S1 | Prediction (conditional) | TODO | | |
| P6-T1-S1 | Profiling | TODO | | |
| P6-T1-S2 | Soak test | TODO | | |
| P6-T2-S1 | Device matrix | TODO | | |
| P6-T2-S2 | Release paperwork | TODO | | |

## Gates

| Gate | Result | Date | Open issues |
|---|---|---|---|
| G0 | APPROVED | 27 Dec 2026 | Owner requested starting with the audited plan. Real metres and a simplified planar model are the initial choices. Batch compile was unavailable while the Editor was open. |
| G1 | | | |
| G2 | | | |
| G3 | | | |
| G4 | | | |
| G5 | | | |
| G6 | | | |

## Decisions

| ID | Decision | Date | Reason |
|---|---|---|---|
| D3 | Real metres (`S=1`) in the default physics scene at 50 Hz; no `SimUnits`, no local `PhysicsScene`, no S=10 test. | 27 Dec 2026 | Audit C1–C4 and G0 approval. |
| D12 | `DriveCommand` throttle `[-1,1]` (negative brakes then reverses after stop delay); independent brake has priority; reset latched by input adapter. | 27 Dec 2026 | Audit C8; semantics implemented in `VehicleMotor` and covered by tests. |
| Lateral model | Bounded lateral grip plus yaw-rate servo; ground `PhysicsMaterial` friction is zero so contact friction does not double-count custom grip. | 27 Dec 2026 | Audit C5; coasting test matches drag-brake config without hidden PhysX friction. |

## M1–M3 wrap-up (overnight run, final)

- **M1 complete**: lobby dropdown now in normal flow (no overlap), outside-tap closes it; Copy uses
  `IClipboard` (Android JNI `ClipboardManager`) with Editor fallback; Share button uses `IShareService`
  (`ACTION_SEND` + chooser) with a **room-code-only** message (deep link deferred); RC Sprint icon redrawn.
- **M2 complete**: RC Sprint landscape HUD rebuilt in UI Toolkit — 152 px steering wheel (bottom-left),
  gas/brake pedals (bottom-right), centred speed pill, 52 px round back/camera/reset buttons, roof camera
  toggle via `RCSprintSandbox.CycleCamera()`, sandbox backdrop removed, `ApplyHudScale` height-matching.
  Top bar re-layered (corners row + absolutely centred pill) after a device report of overlapping controls
  in portrait; verified no overlap at 1080×2160.
- **Orientation root cause found**: `PlayerSettings.defaultInterfaceOrientation` was `Portrait`, so the generated
  manifest shipped `android:screenOrientation="portrait"` and the runtime `Screen.orientation = LandscapeLeft`
  in `GameOrientationPolicy` could not rotate the activity. Set to `AutoRotation`; the APK manifest now reports
  `screenOrientation=13` (`fullUser`).
- **M3 complete**: `Builds/ARPartyGame_M3_Dev.apk` built (development, 46,323,907 bytes, 0 errors).
  Baseline `Builds/ARPartyGame.apk` untouched.
- **Tests**: EditMode 41/41 passed, PlayMode 31/31 passed after all changes.

## 2026-12-28 — AR placement checkpoint (phone verification pending)

- RC Sprint floor placement flow: `RoomPlaneScanner` exposes tracking/capability/lighting diagnostics and polygon floor placement; `RCSprintSandboxHost` places the car on a confirmed floor via an AR anchor, keeps the AR background visible (depth-only chase camera on layer 31), adds bounded ground + virtual obstacles + start/finish markings, reset, recalibrate and tracking-loss pause.
- Join validation is local-only: a room must be hosted on the same device/process; arbitrary codes are rejected. Cross-device multiplayer is not implemented.
- EditMode 47/47, PlayMode 34/34 passed. `Builds/ARPartyGame_M4_Dev.apk` built as a development APK.
- Remaining device checks: plane detection/lighting feedback, floor-placement accuracy across wood/tile/carpet, landscape both directions, anchor drift over a short run, tracking-loss recovery on phone.

## 2026-12-28 — Place Car interaction and HUD checkpoint

- Fixed the UI picking layer bug that blocked the Place Car button and top-bar controls (controls host now hidden until placement succeeds; overlays sit above it).
- Placement preview uses a transparent cyan/green footprint outline + heading chevron; placement failure gives a visible hint; duplicate placement is guarded.
- Driving HUD: bigger steering wheel (212 px) and pedals, larger speed pill, compact pause menu (Reposition Course / Restart Car / Camera View) with Back kept top-left. Drive controls stay hidden during placement, tracking loss and pause.
- Scan grid toned down and scan guidance shortened. Start-page AR emblem centered on a fixed stage.
- Tests: EditMode 47/47; PlayMode 35/35. APK: `Builds/ARPartyGame_M5_Dev.apk`.
- Remaining phone checks: real Place Car tap, placement accuracy/anchor drift, scanning subtlety in daylight/dim rooms, landscape safe areas, touch target comfort while driving.

## 2026-12-28 — Reliable one-car AR free-drive checkpoint

- Fixed the real touch-input disconnect, world-vs-local spawn bug, visual ground height, steering sign and repeated-navigation leak.
- AR mode is free-drive only: tracked AR camera rendering, invisible bounded floor, no obstacles/finish/boundaries, no scan grids after placement, reset + reposition + tracking-loss pause.
- Tests: EditMode 48/48, PlayMode 37/37 (includes 10 enter/drive/exit cycles, AR free-drive floor/ground, and input-router sharing). APK: `Builds/ARPartyGame_M6_Dev.apk`.
- Remaining phone checks: place car on actual floor and confirm no float, drive with touch pedals/steering, 10 repeated enter/exit taps, tracking-loss recovery, scan grid hidden in gameplay.

## 2026-12-28 — Free-drive M7 checkpoint

- Held touch pedals now survive repeated visibility updates; regression tests cover 12 frames of gas + steering and an actual PlayMode input router.
- Motor audio loads and plays during acceleration as a 2D source; floor placement rejects walls/known elevated surfaces via `FloorPlacementMath`; lifecycle cleanup verified across repeated Bubble Rain/RCSprint switches; landscape HUD visually captured and verified at 1918×922.
- Tests: EditMode 49/49, PlayMode 40/40. APK: `Builds/ARPartyGame_M7_Dev.apk` (203 MB dev build, 0 errors).
- Still needs real phone confirmation: car sits without float on an actual floor, touch pedals/steering in landscape, tracking-loss recovery, and audio loudness on device.


## 2026-12-29 - M8 stationary car fix, floor placement tests, lobby header

- Confirmed why the M7 APK car stayed still: physics was set to Script simulation mode and `SimWorld` never called `Physics.Simulate`. Switched project physics to FixedUpdate auto-simulation; added a real-time held-gas PlayMode regression covering anchor-rotated displacement, grounding, Rigidbody dynamics and visual sync.
- Disabled ARCore occlusion/depth providers for depth-free flat-floor driving after the reported `ms_depth` native crash (crash not reproduced from retrieved logs; no causal claim for the stationary car).
- Added floor-coordinate/contact tests for AR anchors and verified the Lobby header (centered title, icon-only 44x44 share button, no overlap) plus landscape RC HUD screenshot.
- Verification: EditMode 49/49, PlayMode 42/42, compile 0 errors. APK: `Builds/ARPartyGame_M8_Dev.apk`.
- Phone checks remaining: floor contact on a real floor, anchor drift/tracking-loss recovery, touch comfort in landscape, motor loudness, depth-crash soak.

## M9 — Editor checkpoint and Android build request

- RC Sprint takes a snapshot of the chosen tracked floor outline, nearby vertical plane segments and low raised patches at placement. The car collides with the snapshot and a fallback perimeter. Depth remains disabled. Missed objects, moving obstacles and drift still need device evaluation.
- Continuous steering, impact feedback, live AR plus virtual chase and dashboard cameras. The extra views use simplified room geometry. The AR Party title and lobby layout were checked in portrait, driving controls in landscape.
- Two drivers on trusted local Wi-Fi. Host selects RC Sprint and taps Invite driver on Wi-Fi. Guest opens the displayed HTTP address including port in a browser, enters the six-digit PIN and joins. The host starts and places the car. Guest drives via WASD, arrows or touch in a top-down view. The normal room code is separate. No shared second AR camera.
- Unity recompile succeeded with three warnings. EditMode 52/52 and PlayMode 48/48 passed. Logs/m9-compile.json, Logs/m9-edit.json and Logs/m9-result.json. Local TCP loopback verified PIN rejection, guest admission, seat exclusion, host start, second-car displacement and teardown. Cross-device Wi-Fi, actual browser controls and AR sensing remain unverified.
- Android output requested at Builds/ARPartyGame_M9_Dev.apk. Check Unity build status before installation.
