# RC Sprint continuation after M9

**Next assignment: A only.** Start with the evidence already on disk. Preserve the user’s working drive, the current changes and any build in progress. This is a plan for small, independently verifiable sessions. Later phases are a backlog. The owner will do phone playtests and report what they see.

## What we are building

Friends drive miniature cars across a real floor. The host scans once, confirms a safe patch and runs all physics. A friend with a laptop or an unsupported phone can drive a second car through a browser. The short obstacle sprint comes after reliable free driving. Keep the car reusable for future games.

## Where the last session stopped

| Area | Evidence | Unverified or missing |
|---|---|---|
| Android | Owner confirmed M8 actually drove. M9 was requested once. See `Logs/m9-android-start.json` for the operation ID. Last observed compiling for Android ARM64. | Check current status. No M9 success, install or phone result was confirmed when this was written. |
| Editor | `Logs/m9-compile.json` had zero errors and three warnings. `Logs/m9-edit.json` had 52 passes, one JSON object per line. `Logs/m9-result.json` had 48 passes and zero skips. | This evidence applies to that revision. Two warnings concerned the static cube mesh, one concerned test reflection. Check actual warnings before changing anything. |
| Driving | One dynamic Rigidbody, planar motor, automatic FixedUpdate physics at 50 Hz. Multi-turn steering up to 720° each way, spring return, impact feedback. | Real wheel sensitivity, audio, contact feel, reset safety and repeated game switching on M9. |
| Room | At placement, the host freezes a floor polygon, nearby vertical plane segments and low raised patches into collision barriers. A fixed guard perimeter remains. Synthetic rotated-wall test passed. | This cannot detect every chair leg, moving object or drop. Plane edges are estimates. Check for missing walls and false invisible barriers. No depth, slopes or semantic recognition. |
| Views and UI | Tracked phone camera plus virtual chase and dashboard views. Portrait home and lobby plus landscape HUD captures in `Temp/UIReview/m9/verified-*.png`. | Virtual views show simplified geometry. The dashboard is a proxy. The driving capture did not show the car, so inspect framing in the running game. Check pause and placement on the actual phone. |
| Multiplayer | One host and one guest. A real local TCP test injected a loopback listener and exercised wrong PIN, valid join, occupied seat, host start, guest movement and cleanup. | The test bypassed normal invite setup, physical Wi-Fi and browser JavaScript. The ordinary five-character room code is still local to one process. No shared second AR view, platform-wide LAN room system or synced race results yet. |

Use current source and test logs over historical milestone names. Original research describes an earlier baseline. Do not restart the old architecture plan from phase one.

## Session rules

- Read `AGENTS.md`, `Docs/RC-Sprint-Research/01-vision-and-scope.md`, applicable studies and project skills. For spatial work use `Docs/AR-Spatial-Research/README.md`. Search `Docs/ERRORS.md` and `Docs/ENGINEERING_NOTES.md` for the symptom. Use `Docs/DeepSeek-Workflow/task-prompt.md` as the reporting format.
- Inspect the working tree including untracked files. Preserve prior edits and Unity metadata. Do not reset, clean, migrate packages or replace the vehicle/network stack as part of troubleshooting.
- Resolve ordinary engineering choices yourself. Avoid A/B/C questions. After two identical failures, collect new evidence before another attempt. If device evidence is missing, finish independent checks and report one exact reproduction step. Never invent a pass.
- Use the open Unity Editor and the installed Unity CLI. Never run a second Editor against this project. Avoid a second build while one is pending. Do not install, clear app data or trigger a new APK unless the owner requests it. Keep previous APKs. Use one build per agreed phone checkpoint.
- Keep Unity UI Toolkit and existing tokens. Shell stays portrait, RC Sprint landscape in both directions, Bubble Rain supports both. Preserve Share and Bubble Rain. A lost pointer, pause, rotation, exit or tracking loss must neutralize input. Normal steering release springs back.
- Runtime physics must keep stepping exactly once per tick. Tests using manual simulation must restore the previous mode even on failure. M7 had audio and steering but no displacement because automatic physics was off. Always assert actual displacement.
- For code changes, run targeted tests first, then recompile and run both suites before handoff. Check final asynchronous results. Keep the prior 100 cases accounted for, explain any change to counts, and record failures and skips. For UI changes follow the project's portrait and landscape capture checks. The owner verifies hardware.

## A — Confirm the M9 build and actual join path

### A1. Resolve build state before changing files

1. Read the ID in `Logs/m9-android-start.json`. Check `unity command build status --id <id> --format json` with that actual ID. If Unity is occupied, inspect the tail of `Logs/Editor.log` and output timestamps. A CLI timeout alone does not mean build failure.
2. If active, leave it running. Do read-only review and record the current stage. If failed, capture the first actionable error and separate it from follow-on errors. If complete, confirm Unity success and `Builds/ARPartyGame_M9_Dev.apk` exists and is nonempty. Record path, size and time. Do not silently substitute M8.
3. Check `git status --short`. Confirm the new server source, controller resource, room geometry and their metadata are present. Make a short baseline note in `Docs/RC-Sprint/PROGRESS.md` after checking.

### A2. Exercise the actual guest path on the laptop

1. Once Unity is available, open the Platform scene in Play Mode. Host a room, complete the available scan flow, select RC Sprint and tap **Invite driver on Wi-Fi** on a trusted LAN. Use a browser on the laptop to open the displayed HTTP address with its port. Avoid public networks and port forwarding. Confirm a wrong PIN fails and the six-digit invite PIN works. Try a second independent browser session while the first is connected.
2. Verify the lobby reports a connected driver. Host presses **Start Game**. Confirm both cars appear. Use touch buttons or WASD/arrows for the browser guest. Test simultaneous movement with independent inputs and car-to-car contact. On one laptop, avoid keyboard focus confusing the host with guest input. Use browser pointer controls and a scripted host input if necessary. Record the method.
3. Test pause/resume, lost browser focus, disconnect, rejoin, return to lobby, leave room and host again. Verify no stale car, stuck throttle, duplicate listener or port conflict. Current intended timeouts are neutral at 300 ms and seat expiry at 3 seconds after the last accepted input. A blurred browser may keep sending neutral input, so close the tab or stop traffic to test expiry.
4. If a failure appears, isolate the first broken link. Check address selection, listener binding, page load, PIN/seat admission, host start, clear guest spawn, motor displacement, snapshot delivery, then browser drawing. Add a failing regression before a small fix. Never disable firewall protections to make the test pass.

**Pass condition** — Real browser loads, the guest joins through the UI, controls only its own car, both cars move, and reconnect works. Keep Android LAN marked pending until tested. If the browser cannot be exercised, report exactly which part the loopback test covers.

### A3. Owner phone test card

Use the Nothing phone as host. Use a laptop or Poco C65 as browser guest on the same private Wi-Fi. No AR support or Unity installation is needed on the guest. The browser PIN is separate from **Join Room**.

| Check | Expected behavior |
|---|---|
| Launch and place | Host room, scan a clear patch including wall bases, select RC Sprint, invite guest, start, aim at floor, place once. No wall spawn, floating tyres, scan mesh or stuck overlay. |
| Controls and feedback | Hold gas for two seconds. Make partial left/right turns, then a full turn and release. Brake, reverse, restart. Confirm actual movement, gradual steering, centering and audible feedback. |
| Boundaries | Drive slowly at a scanned wall, then approach at speed and diagonally. Try a floor edge and visible low step. Check for tunneling, repeated impact sound, early stops or through-wall travel. Stay stationary while testing. |
| Cameras and lifecycle | Cycle AR, chase, cockpit and back while moving. Test both landscape directions, pause, tracking loss, reposition, then RC → Bubble Rain → RC three times. Check view, audio, inputs and anchor cleanup. |
| Guest | Connect from the displayed URL, join with the PIN, drive both cars, collide, disconnect and rejoin. Compare the browser map with the host. Record device, symptom and approximate time. |

**End A** — Return one short report with build state, laptop evidence, any fix, outstanding phone checks and the next highest-priority issue. No other milestone automatically starts.

## B — Make the scanned room dependable

**B1. Diagnose placement.** Trace `Core/AR/RoomPlaneScanner.cs` → `Games/RCSprint/Runtime/RCSprintSandboxHost.cs` → `RoomArena.cs`. Record the selected plane, tracking quality, anchor versus fallback, floor outline, nearby wall heights and why a spawn was rejected. Keep debug geometry off by default. Test horizontal tables, vertical walls, merged or lost planes, insufficient clearance and floor reacquisition.

**B2. Fix containment.** Distinguish scanned borders, real vertical planes, low obstacles and fallback walls in diagnostics. Inspect arbitrary limits before widening anything. Check corners, thin obstacles, rotated anchors, high-speed hits, reversing off a wall, both cars and a blocked reset. Keep the snapshot fixed during play. Pause and offer repositioning after significant tracking drift. Verify no duplicate contact with raw plane meshes.

**B3. Cover blind spots.** If the host repeatedly misses a real obstacle, provide a simple manual exclusion area or boundary adjustment. Treat unseen regions as unknown. Keep depth disabled by default because of the reported native crash. Only trial depth separately after checking support, confidence, stability, frame cost and a working plane-only fallback. Defer slopes until a controlled ramp test justifies changes to the planar motor.

**Pass condition** — Repeated tests on at least two floor types show stable placement and consistent stops at mapped surfaces. Document misses, early stops and recovery. A synthetic collision pass alone cannot close this phase.

## C — Refine handling, HUD and cameras

**C1. Tune from playtest feedback.** Compare short steering drags, circular travel, reversal, spring return, braking and reverse from rest. Check the motor's steering limit separately from the UI wheel rotation. Adjust one parameter at a time. Keep tick-rate, held-input and slalom regressions passing. Scale impact feedback by speed with a cooldown so scraping never spams effects.

**C2. Check each viewpoint.** Preserve tracked-camera projection in AR. Inspect chase framing and cockpit clipping. Verify view switching preserves pose, speed and audio. Check car scale against a measured floor reference. Improve the interior only after the camera works correctly. A true moving in-car view of the real room needs scene reconstruction.

**C3. Review phone UI.** Verify placement and pause overlays use landscape scaling, large touch targets and safe areas. Check the camera shortcut, hamburger menu and centered titles. Keep the middle of the screen clear. Restore portrait on exit.

**Pass condition** — The owner completes an uninterrupted drive, can steer precisely, brake, recover, switch views and exit without losing control.

## D — Make local multiplayer reusable

**D1. Stabilize the existing two-player flow.** Review private network selection on Android, port conflicts, guest seat ownership, stale inputs, backgrounding and host shutdown. Give clear feedback if there is no safe second spawn. Send neutral controls on disconnect. Measure response time and state update rate before replacing the current HTTP polling. Use trusted LAN only for this prototype.

**D2. Integrate real sessions.** Inspect `Core/Networking`, `PartySessionState` and `GameManager`. Separate discovery and membership from the RC simulation. Define room creation, discovery or direct endpoint, join rejection, roster, ready, host-only start, leave and rematch. A room code needs a reachable host lookup. Keep browser guests available. Choose a native transport only after checking installed packages and browser compatibility. No paid service required for direct LAN play.

**D3. Add shared AR later.** Host owns the frozen map, physics, time and results. Guests send bounded sequenced commands. Send one versioned map and timestamped car snapshots in course coordinates. For a second AR phone, align with a shared marker, check heading and distance at both ends, and handle lost tracking. A non-AR guest keeps the virtual view.

**Pass condition** — Demonstrate two independent clients or a host and guest with real session discovery, rejection of unknown/full rooms, synchronized start, fair contacts, disconnection and rematch. Record jitter and delays. Keep shared AR pending until two supported devices have been tested.

## E — Restore the actual sprint as a separate mode

**E1. Course.** Preserve free drive. Reuse `CourseDefinition`, `CourseSimBuilder` and `CourseVisualBuilder`. Fit two starts, staggered virtual blocks and finish inside the confirmed clear area. Validate the whole car footprint, steering radius and braking room. If too small, shorten the layout or offer free drive. Never shrink the car or hide a real hazard to force a course.

**E2. Race.** Host owns countdown, false-start prevention, ordered finish crossing, ties, resets, disconnect handling, results and rematch. Show the same course to the browser guest. Avoid a virtual floor covering the camera feed.

**Pass condition** — Two cars can complete the same course. Verify a clean run, wall hit, early input, wrong-way crossing, close finish and rematch. Both players see the same winner.

## F — Performance and release

Record cold and repeat build durations by Unity stage, preserve incremental caches and compare a development-only faster IL2CPP configuration before touching release settings. Profile a sustained drive for frame drops, heat, memory growth, tracking drift and network stalls. Keep customization, power-ups, furniture traversal and the airplane game outside the first playable sprint.

## Quick source map

All paths here are relative to `Assets/_Game/`.

| Concern | Where to start |
|---|---|
| Lobby and session | `Core/GameFlow/GameManager.cs`, `Core/GameFlow/PartySessionState.cs`, `Core/UI/ARPartyUIToolkitController.cs`, `UI/Toolkit/` |
| Placement and barriers | `Core/AR/RoomPlaneScanner.cs`, `Games/RCSprint/Runtime/RoomArena.cs`, `RCSprintSandboxHost.cs` |
| Simulation and cameras | `Core/RCCar/Sim/`, `Core/RCCar/Client/`, `Games/RCSprint/Runtime/RCSprintSandbox.cs`, `RCCarVisual.cs` |
| Guest connection | `Games/RCSprint/Runtime/GuestDriveServer.cs` defines `LocalDriveLink`. Browser page is `Games/RCSprint/Resources/RCSprint/Controller.txt`. |
| Regression tests | `Core/RCCar/Tests/PlayMode/RCCarInputPlayModeTests.cs`, `Core/RCCar/Tests/EditMode/`, `Games/RCSprint/Tests/EditMode/` |

At every handoff append evidence to `Docs/RC-Sprint/PROGRESS.md`. Put confirmed recurring problems and fixes in `Docs/ERRORS.md`. Finish with tested behavior, unresolved symptoms, changed files, evidence paths and the single next task. Keep the next session small enough to resume without pasting this conversation.
