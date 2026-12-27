# RC Sprint: Roadmap and Tasks

Status: PROVISIONAL until Gate G0. IDs are stable; never renumber. Track status in `PROGRESS.md`. Paths follow `ARCHITECTURE.md` section 13.

Defaults for every task: "Done when" = all subtasks accepted. "Inspect" = the files made by its dependencies, plus anything listed.

## Phase order

| Phase | Goal | Exit gate |
|---|---|---|
| P0 Audit | replace assumptions with evidence | G0: owner approves audit and plan changes |
| **P1 Sandbox (minimum playable)** | one car, flat track, three blocks, no AR | G1: tests pass and it is fun to drive |
| P2 AR spike | is driving while aiming any good? | G2: go / no-go, orientation, car size |
| P3 Race, HUD, feedback | a complete solo race | G3 |
| P4 Real model, chase, cockpit | visuals and views | G4 |
| P5 Local multiplayer | host-authoritative race | G5 |
| P6 Hardening | performance, devices, release | G6 |

```mermaid
flowchart LR
  P0 --> T1[P1-T1]
  T1 --> T2[P1-T2] --> T3[P1-T3] --> T6[P1-T6]
  T1 --> T4[P1-T4] --> T6
  T1 --> T5[P1-T5] --> T6
  T6 --> P2 --> P3 --> P5 --> P6
  P2 --> P4 --> P6
```

P3 onward are outlines at subtask level. Re-expand each phase after the gate before it.

## Rules for every agent run

- One task per run. Touch only that task's files. Never two agents in one assembly at once.
- Compile after every subtask and run the smallest relevant test. Record the real result.
- Never report a check you did not run. Device checks stay `NEEDS-DEVICE` until a person runs them.
- Same failure twice with no new evidence: change the diagnostic approach.
- Record verified fixes in `Docs/ERRORS.md`. Label unconfirmed causes as hypotheses.
- No package, project-setting or existing-scene change without approval.

**After each task:** check it integrates with existing components, run its failure cases, review regressions.
**At each gate:** run all tests so far, list open issues, confirm Bubble Rain still launches and plays, state go or no-go.

---

## P0: Audit

### P0-T1 Project audit (read-only)
- **Objective:** confirm or kill A1-A12 and find what can be reused.
- **Depends on:** nothing.
- **Inspect:** `AGENTS.md`, `Docs/RC-Sprint-Research/`, `Docs/DeepSeek-Workflow/`, `Docs/ERRORS.md`, `Docs/ENGINEERING_NOTES.md`, `Skills/`, `ProjectSettings/`, `Packages/`, `Assets/`.
- **Creates:** `Docs/RC-Sprint/PROJECT_AUDIT.md`.
- **Responsibility, input to output:** repository in; evidence-backed audit and plan changes out.
- **Edge cases:** Editor already open (batch mode cannot take the project); wrong Editor version would upgrade the project; LFS files not pulled; dirty working tree.
- **P0-T1-S1 Baseline.** Do: record branch, `git status`, Editor and package versions, platforms, orientation, input handling, render pipeline. Accept: each value quoted with its file. Verify: spot-check three.
- **P0-T1-S2 Inventory.** Do: list AR, networking, UI tokens, safe area, game shell, Bubble Rain, any vehicle code or assets, model licence. Accept: every item has a path and a reuse or replace verdict. Verify: open two listed files.
- **P0-T1-S3 Health.** Do: batch compile; run existing EditMode and PlayMode tests. Accept: error and test counts, or "no tests exist", or NOT RUN with reason. Verify: logs exist; no unexpected diff.
- **P0-T1-S4 Verdicts.** Do: mark A1-A12, list plan changes by task ID. Accept: no verdict without evidence.
- **Risk:** the agent summarises docs and never opens code. Reject findings without paths.

## P1: Driving sandbox

### P1-T1 Assemblies and contracts
- **Objective:** freeze interfaces so later tasks can run in parallel.
- **Depends on:** G0.
- **Inspect:** existing asmdefs, naming, test layout.
- **Creates:** `RCCar.Sim`, `RCCar.Client`, `RCSprint` asmdefs; `DriveCommand.cs`, `VehicleState.cs`, `VehicleConfig.cs`, `IDriveInput.cs`, `SimUnits.cs`; EditMode tests.
- **Responsibility, input to output:** data, clamping and unit conversion only.
- **Edge cases:** NaN or infinite input, out-of-range axes, S <= 0.
- **P1-T1-S1 Assemblies.** Do: create asmdefs with one-way references (RCSprint to Client to Sim). Accept: compiles; `RCCar.Sim` references no project assembly. Verify: batch compile; read the asmdef.
- **P1-T1-S2 Contracts.** Do: implement the data types in `ARCHITECTURE.md` section 5. Accept: bad input clamped or zeroed; course to sim to course round-trips within 1e-4. Verify: EditMode tests.
- **Risk:** existing project conventions differ. Follow theirs and note it.

### P1-T2 Simulation world and static geometry
- **Objective:** an isolated, hand-stepped physics world.
- **Depends on:** P1-T1.
- **Creates:** `SimWorld.cs`, `StaticBox.cs` (Sim); `CourseDefinition.cs`, `CourseSimBuilder.cs` (RCSprint).
- **Responsibility:** `SimWorld` owns the scene, accumulator, substeps and disposal. `CourseDefinition` holds start, finish, blocks and bounds in course metres.
- **Input to output:** commands in; `VehicleState` per tick out.
- **Edge cases:** frame hitch, sim scenes leaking on reload, app pause.
- **P1-T2-S1 World.** Do: create a `LocalPhysicsMode.Physics3D` scene and step it. Accept: a test body falls; default-scene objects are not stepped by it; unload leaves no scene. Verify: PlayMode, 20 create/destroy cycles.
- **P1-T2-S2 Geometry.** Do: build ground and three boxes from `CourseDefinition`, scaled by S. Accept: collider positions match data within 1 mm course units. Verify: PlayMode.
- **Risk:** components in the sim scene relying on their own `FixedUpdate`. All stepping goes through `SimWorld`.

### P1-T3 Raycast vehicle
- **Objective:** a stable, controllable, tunable car.
- **Depends on:** P1-T2.
- **Creates:** `VehicleMotor.cs`, `WheelProbe.cs`, `VehicleRecovery.cs`, `RCCar_Default.asset`, PlayMode `HandlingTests`.
- **Input to output:** `DriveCommand` and config in; forces and `VehicleState` out.
- **Edge cases:** airborne wheels, ray starting inside a collider, throttle against a wall, landing on a block.
- **P1-T3-S1 Suspension.** Do: four probes, spring-damper, forces before each substep. Accept: after a small drop, under 0.01 m/s within 1 s, four wheels grounded, no visible jitter. Verify: PlayMode.
- **P1-T3-S2 Motor, brake, reverse.** Do: model in section 4. Accept: top speed within 5% of config; t90 within 10%; reverse only after 0.2 s stopped. Verify: PlayMode.
- **P1-T3-S3 Steering and grip.** Do: servo rate limit, speed-sensitive angle, lateral grip cap. Accept: turn radius, lock time and straight-line drift meet `TEST_PLAN.md`. Verify: PlayMode.
- **P1-T3-S4 Collision and recovery.** Do: chassis material, flip and bounds reset. Accept: 100 block impacts at varied angles with no tunnelling; reset within 2 s with zero velocity. Verify: PlayMode.
- **P1-T3-S5 Scale decision (D3).** Do: run handling tests at S = 1 and S = 10. Accept: results in course units agree within 5%, or the difference is explained; steadier value recorded. Verify: both result files.
- **Risk:** tuning before tests exist. Write each test first.

### P1-T4 Input
- **Objective:** keyboard for testing; two-thumb touch that never sticks.
- **Depends on:** P1-T1. Can run beside T2 and T3.
- **Inspect:** input handling setting, UI tokens, safe-area code.
- **Creates:** `KeyboardDriveInput.cs`, `TouchDriveInput.cs`, `PointerZoneManipulator.cs`, `DriveControls.uxml/.uss`.
- **Input to output:** device events to `DriveCommand`.
- **Edge cases:** third finger, finger leaving zone, system gesture, notification shade, incoming call, reused pointer IDs.
- **P1-T4-S1 Keyboard.** Do: WASD/arrows, space brake, R reset. Accept: releasing keys gives neutral next tick. Verify: EditMode with simulated devices.
- **P1-T4-S2 Touch.** Do: left zone horizontal steering drag; right zone vertical throttle/brake slider; track each by pointer ID with pointer capture; no `Button.clicked` for held controls. Accept: both thumbs for 30 s and 20 random-order releases leave nothing stuck. Verify: **NEEDS-DEVICE**. If UI Toolkit fails, hit-test with Input System EnhancedTouch and keep UI Toolkit for drawing.
- **P1-T4-S3 Safe neutral.** Do: neutral on pointer cancel, capture lost, focus loss, pause, disable. Accept: neutral within one tick in every case. Verify: EditMode for logic; device for interruptions.
- **Open:** D1 orientation. Use relative layout so both can be tried.

### P1-T5 View, sandbox scene, telemetry
- **Objective:** see and measure the car.
- **Depends on:** P1-T1 (use a fake state source until T3 lands).
- **Creates:** `ICourseFrame.cs`, `FlatCourseFrame.cs`, `VehicleView.cs`, `FollowCamera.cs`, `TelemetryOverlay`, `RCSprint_Sandbox.unity`, primitive placeholder car.
- **Input to output:** `VehicleState` to visuals.
- **Edge cases:** a reset must snap, not interpolate across the room; 120 Hz screens.
- **P1-T5-S1 View.** Do: interpolate states, animate wheels. Accept: no stutter at display rate; reset snaps. Verify: Play Mode, then **NEEDS-DEVICE**.
- **P1-T5-S2 Scene.** Do: new scene only, with track, lines, three blocks from data, follow camera. Accept: drivable; no existing scene changed. Verify: `git status`; play.
- **P1-T5-S3 Telemetry.** Do: toggleable speed (course m/s), steer angle, grounded wheels, slip, tick, frame time. Accept: values match test readings. Verify: Play Mode.

### P1-T6 Tuning and Gate G1
- **Objective:** make it feel good and prove it.
- **Depends on:** P1-T3, T4, T5.
- **Modifies:** `RCCar_Default.asset`; creates `TUNING_LOG.md`.
- **P1-T6-S1 Automated pass.** Do: run all tests. Accept: zero failures. Verify: result XML.
- **P1-T6-S2 Latency.** Do: film thumb and screen at 240 fps, count frames from touch to first motion, 10 times. Accept: median 100 ms or less. Verify: **NEEDS-DEVICE**.
- **P1-T6-S3 Feel session.** Do: run the feel checklist; change one parameter at a time and log it. Accept: owner sign-off. Verify: **NEEDS-DEVICE**, human.
- **Gate rule:** do not start P2 with a car you dislike. AR will not fix it.

## P2: AR spike (go / no-go)

Biggest product risk: two thumbs on the controls while aiming a phone at a 30 cm car. Test it before building on top.

### P2-T1 Placement and anchor
- **Objective:** put the course on a real floor.
- **Depends on:** G1.
- **Inspect:** Bubble Rain's AR setup; installed AR Foundation anchor API.
- **Creates:** `RCSprint.AR` assembly, `PlaneAnchorCourseFrame.cs`, placement UI, AR sandbox scene.
- **Input to output:** plane hit to course pose through `ICourseFrame`.
- **Edge cases:** plain or dark floor gives no planes; table edge; room smaller than course.
- **P2-T1-S1 Preview.** Do: plane raycast with a full-size ghost course. Accept: follows the floor. Verify: **NEEDS-DEVICE**.
- **P2-T1-S2 Confirm.** Do: rotate, confirm, anchor, hide planes. Accept: sim positions unchanged when the anchor updates. Verify: log both.
- **P2-T1-S3 Drift.** Do: tape the real start point, walk around for 2 minutes. Accept: offset 5 cm or less. Verify: **NEEDS-DEVICE**, measured.

### P2-T2 Tracking loss and fallback
- **Objective:** no failure leaves a car driving blind.
- **Depends on:** P2-T1.
- **Creates:** `ARSessionGuard.cs`.
- **Edge cases:** camera covered, app backgrounded, permission denied, unsupported device.
- **P2-T2-S1 Loss.** Do: pause and neutralise; resume with countdown. Accept: car state identical before and after. Verify: **NEEDS-DEVICE**.
- **P2-T2-S2 Fallback.** Do: availability check, then flat frame and follow camera. Accept: playable with camera permission denied. Verify: **NEEDS-DEVICE**.

### P2-T3 Usability test and decision
- **Objective:** decide D1, car size and track length from evidence.
- **Depends on:** P2-T2.
- **Creates:** `AR_USABILITY.md`.
- **P2-T3-S1 Trials.** Do: 3 or more people, 5 runs each in portrait and landscape; record completion, time, losing sight of the car, discomfort. Accept: data for every run. Verify: human.
- **P2-T3-S2 Decision.** Do: choose orientation, size, length, and whether AR stays the primary view. Accept: written reason. If aiming ruins driving, make virtual chase primary and AR optional.

## P3: Race, HUD, feedback

### P3-T1 Race logic
- **Objective:** fair start, finish and result.
- **Depends on:** G2.
- **Creates:** `RaceController.cs`, `FinishDetector.cs`, `RaceStats.cs`, tests.
- **Input to output:** `VehicleState` and course to race state, times, penalties.
- **Edge cases:** reversing over the line, clipping a post, reset mid-race, pause in countdown, one contact counted twice.
- **P3-T1-S1 State machine.** Do: section 7; ignore throttle until Racing. Accept: illegal transitions rejected. Verify: EditMode.
- **P3-T1-S2 Finish.** Do: direction, width, checkpoints, sub-tick time. Accept: all edge cases correct. Verify: EditMode with scripted states.
- **P3-T1-S3 Rules (D6).** Do: choose slalom, out-and-back or laps; penalty per hit with cooldown. Accept: a clean run lasts at least 8 s. Verify: replay test and play.

### P3-T2 HUD
- **Objective:** countdown, timer, results, reset.
- **Depends on:** P3-T1.
- **Inspect:** `AGENTS.md` UI workflow and design tokens.
- **Creates:** `RaceHud.uxml/.uss/.cs`.
- **Edge cases:** notches; screen safe area has a bottom-left origin but the panel has top-left; long times; double-tap reset.
- **P3-T2-S1 Screens.** Do: structure in UXML, style in USS tokens, binding in C#. Accept: no hard-coded colours or sizes outside tokens. Verify: review.
- **P3-T2-S2 Safe area and visual QA.** Do: apply safe area to root. Accept: nothing under notch or gesture bar; thumb zones clear. Verify: screenshots per `AGENTS.md`; **NEEDS-DEVICE**.

### P3-T3 Driving feedback
- **Objective:** make speed and impact readable.
- **Depends on:** G2.
- **Creates:** `MotorAudio.cs`, `BrakeLights.cs`, `ImpactFeedback.cs`.
- **Edge cases:** scraping a wall, muted phone, no haptics, pause.
- **P3-T3-S1 Audio.** Do: pitch and load per section 10; licensed or self-made loop. Accept: no loop click; silent when paused. Verify: device listening.
- **P3-T3-S2 Visuals.** Do: wheel spin, brake lights. Accept: matches state flags. Verify: Play Mode.
- **P3-T3-S3 Impacts.** Do: effect and haptic above a speed threshold, with cooldown. Accept: one pulse per hit, none while resting on a block. Verify: **NEEDS-DEVICE**.
- **Gate G3:** a new player finishes a race without being told how.

## P4: Car model and camera views

### P4-T1 Model intake
- **Objective:** a legal, mobile-weight model.
- **Depends on:** G2.
- **Inspect:** source, licence, hierarchy, triangles, materials, textures.
- **Creates:** `MODEL_REPORT.md`, optimised FBX (original kept unchanged outside `Assets/`).
- **Edge cases:** merged wheels, wrong pivots, non-uniform scale, lost textures, editorial-only licence.
- **P4-T1-S1 Licence (D5).** Do: record source and terms. Accept: intended use clearly allowed, or model rejected. Verify: owner.
- **P4-T1-S2 Optimise.** Do: separate wheels and steering wheel, set pivots, apply transforms, reduce. Accept: section 9 budgets, textures intact. Verify: Unity stats.

### P4-T2 Visual rig
- **Objective:** swap the placeholder without touching physics.
- **Depends on:** P4-T1.
- **Creates:** `RCCar_Visual.prefab`.
- **P4-T2-S1 Rig.** Do: bind wheels, steering wheel, cockpit mount, brake lights. Accept: physics test results unchanged; wheels line up. If they do not, rescale the model first; change config only on purpose and rerun G1 tests. Verify: PlayMode and visual check.

### P4-T3 Camera director
- **Objective:** safe switching between AR, chase and cockpit.
- **Depends on:** P4-T2.
- **Creates:** `CameraDirector.cs`, virtual environment prefab.
- **P4-T3-S1 Switch.** Do: section 8. Accept: 50 switches while driving with no stuck input, sim hitch or tracking failure. Verify: **NEEDS-DEVICE**.
- **P4-T3-S2 Comfort.** Do: damp chase camera, limit cockpit shake. Accept: 3 minutes without discomfort. Verify: human.
- **Gate G4:** frame budget still met with the real model.

## P5: Local multiplayer

Build and debug in the non-AR scene first. Never debug netcode and AR alignment together.

### P5-T1 Session and join
- **Objective:** two or more phones in one session.
- **Depends on:** G3.
- **Inspect:** existing networking (A7).
- **Creates:** `RCSprint.Net` assembly, `SessionController.cs`, join UI.
- **Edge cases:** wrong IP, version mismatch, mobile data on, hotspot, full room.
- **P5-T1-S1 Decisions (D7-D9).** Do: choose netcode, player count, car collision. Accept: one-page record. Verify: owner.
- **P5-T1-S2 Host and join.** Do: IP entry and protocol version check. Accept: 10 of 10 joins succeed. Verify: **NEEDS-DEVICE**, two phones.
- **P5-T1-S3 Spawn.** Do: one car per player at grid slots. Accept: ownership correct. Verify: multiple Editor players if available.

### P5-T2 Commands and snapshots
- **Objective:** host-authoritative driving.
- **Depends on:** P5-T1.
- **Creates:** `CommandStream.cs`, `SnapshotStream.cs`, `InterpolationBuffer.cs`, `NetworkDriveInput.cs`.
- **Edge cases:** reorder, duplicate, late, burst loss, one side paused.
- **P5-T2-S1 Commands.** Do: quantised, redundant, unreliable. Accept: isolated 5% loss leaves no gap in the host log. Verify: EditMode and simulator.
- **P5-T2-S2 Host apply.** Do: per-player buffer, neutral after 250 ms silence. Accept: killing a client stops its car. Verify: **NEEDS-DEVICE**.
- **P5-T2-S3 Snapshots.** Do: 30 Hz, interpolated. Accept: remote car smooth at 100 ms RTT with 2% loss. Verify: simulator and device.

### P5-T3 Race sync and failures
- **Objective:** same race on every phone.
- **Depends on:** P5-T2.
- **P5-T3-S1 Countdown.** Do: start on a server tick. Accept: visible starts within 50 ms. Verify: film both screens at 240 fps.
- **P5-T3-S2 Results.** Do: host computes, clients display. Accept: identical everywhere. Verify: **NEEDS-DEVICE**.
- **P5-T3-S3 Failures.** Do: client leaves; host leaves or is backgrounded. Accept: clean return to lobby, no hang. Verify: **NEEDS-DEVICE**.

### P5-T4 Bad network and latency
- **Objective:** know the real experience before adding prediction.
- **Depends on:** P5-T3.
- **P5-T4-S1 Matrix.** Do: RTT 50/100/200 ms, loss 1/5/10%, jitter. Accept: results logged; no crash or permanent divergence. Verify: network simulator.
- **P5-T4-S2 Latency.** Do: 240 fps measurement of client touch to motion. Accept: number recorded. Verify: **NEEDS-DEVICE**.
- **P5-T4-S3 Prediction decision.** Do: compare with tolerance (start at 150 ms). Accept: written go or no-go for T6.

### P5-T5 Shared AR origin
- **Objective:** all phones see the car in the same physical place.
- **Depends on:** P5-T3, G2.
- **Creates:** `MarkerCourseFrame.cs`, printable marker.
- **Edge cases:** glossy print, marker moved, partial view, printer rescaling.
- **P5-T5-S1 Marker frame.** Do: detect, average several frames, anchor; measure the printed size. Accept: course appears on each phone. Verify: **NEEDS-DEVICE**, two phones.
- **P5-T5-S2 Alignment.** Do: compare a known point across phones. Accept: 5 cm or less within 2 m of the marker. Verify: measured.
- **P5-T5-S3 Re-align.** Do: add rescan. Accept: fixes forced drift without restart. Verify: device.

### P5-T6 Own-car prediction (only if T4 requires it)
- **Objective:** meet the latency tolerance.
- **Depends on:** P5-T4.
- **P5-T6-S1 Smallest step first.** Do: climb the ladder in section 12 one rung at a time. Accept: tolerance met with no visible snapping at 100 ms RTT and 2% loss. Verify: rerun matrix.
- **Risk:** largest schedule risk here. Shipping a party game without it is acceptable.
- **Gate G5:** full race on two or more phones, AR and non-AR.

## P6: Hardening

### P6-T1 Performance and thermal
- **Objective:** hold frame rate on the weakest target phone.
- **Depends on:** P4, P5.
- **P6-T1-S1 Profile.** Do: development build with Profiler. Accept: 60 fps target, never below 30; sim 2 ms or less per frame. Verify: capture attached.
- **P6-T1-S2 Soak.** Do: 10-minute session. Accept: no crash, no sustained drop, memory stable. Verify: **NEEDS-DEVICE**.

### P6-T2 Release check
- **Objective:** nothing missing at ship.
- **Depends on:** P6-T1.
- **P6-T2-S1 Devices.** Do: 3 or more phones including one without AR. Accept: smoke list passes on each. Verify: **NEEDS-DEVICE**.
- **P6-T2-S2 Paperwork.** Do: asset licences, permission strings, `Docs/ERRORS.md`. Accept: complete. Verify: owner review.
