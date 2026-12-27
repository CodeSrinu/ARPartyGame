# RC Sprint — P0 Project Audit

Date: 27 Dec 2026
Status: Audit complete. **G0 is pending owner approval.** No gameplay was implemented.

## 1. Scope and repository state

- Claude's ZIP (`Assets/Downloads/Claude plans.zip`) was preserved untouched. Its six documents were extracted unchanged into `Docs/RC-Sprint/`.
- Branch: `main`, HEAD `86586cb`.
- Existing uncommitted work found before this audit and preserved:
  - `AGENTS.md`
  - `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset`
  - `ProjectSettings/ProjectSettings.asset` (adds preloaded assets)
  - `Assets/netcode-build-assets-temp/`
  - `Docs/DeepSeek-Workflow/`, `Docs/ERRORS.md`, `Docs/RC-Sprint-Research/`, `Skills/`, `Assets/Downloads/`
- Files added or changed by this audit only: `Docs/RC-Sprint/` (extracted plan documents and this audit) and `PROGRESS.md`. No code, scenes, packages, project settings, or assets were changed.
- A fresh working-tree check is at the end of `PROGRESS.md`.

## 2. Verified project baseline

| Item | Evidence | Finding |
|---|---|---|
| Unity | `ProjectSettings/ProjectVersion.txt:1-2` | `6000.7.1f1` revision `d6f3d73be958`. That exact Editor is installed at `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe`. |
| Render pipeline | `ProjectSettings/QualitySettings.asset:9-10,51,63-64,105,123-140` | URP is assigned through quality tiers: `Mobile` uses the URP asset for Android/iPhone, `PC` uses another URP asset for Standalone. `GraphicsSettings.asset` has no separate global override. |
| Input | `Packages/manifest.json`, `ProjectSettings/ProjectSettings.asset:926`, `PlatformSceneBuilder.cs:132-135` | Input System `6.7.0`; `activeInputHandler: 1` (new Input System only); scene uses `InputSystemUIInputModule`. |
| Physics 3D | `ProjectSettings/DynamicsManager.asset:7-22` | Gravity `(0,-9.81,0)`, default contact offset `0.01`, bounce threshold `2`, solver iterations `6`/`1`, auto-sync off. |
| Fixed timestep | `ProjectSettings/TimeManager.asset:6-9` | Fixed timestep `0.02` (50 Hz), max delta `0.333`, time scale `1`. |
| Orientation | `ProjectSettings/ProjectSettings.asset:12,63-67` | Default orientation is Portrait (`0`), but all four autorotation directions are enabled and OS autorotation is on. The app is **not portrait-locked**. `AGENTS.md` still requires portrait Game View QA. |
| Platforms | `ProjectSettings/ProjectSettings.asset:188-200,218,291,830-831` | Android and iPhone identifiers configured. Android min SDK 26, IL2CPP, ARM64. iOS target 16.0. Engineering notes say Android first. |
| Build scenes | `ProjectSettings/EditorBuildSettings.asset` | Only `Assets/_Game/Scenes/Platform.unity` is enabled. |
| Networking packages | `Packages/manifest.json` | Multiplayer Services `2.6.0`, Authentication, Cloud Save, Remote Config. No `com.unity.netcode.gameobjects` package despite stale NetCode settings files. |
| Test framework | `Packages/packages-lock.json:296-303`, `Library/PackageCache/com.unity.test-framework@952f6b43970a` | Built-in `com.unity.test-framework` `1.9.0` is present transitively (not a direct manifest entry). It is not yet referenced by any test assembly. |
| Existing assemblies | `Assets/*/*.asmdef` | Only `PlayerAuthentication`, `PlayerSave`, `LiveOps`. All `Assets/_Game` runtime/editor code currently compiles into `Assembly-CSharp` / `Assembly-CSharp-Editor`. |
| Tests | search under `Assets/` | No test files or test asmdefs exist. Test count is zero. |

### Health check — NOT RUN

Batch compile and existing test runs were **not run** because the project is open in Unity (`Unity.exe` PID 5192, title contains `ARPartyGame - Platform - Android - Unity 6.7 LTS (6000.7.1f1)`), and `Temp/UnityLockfile` exists. P0's own instructions allow `NOT RUN` with a reason and forbid opening a second Editor against an open project. Existing build artifacts in `Library/ScriptAssemblies/` are not evidence of a current compile and are not reported as one.

When the project is closed, run the commands in section 9. A pass requires exit code 0 and a test result XML with tests present and zero failures.

## 3. Inventory and reuse verdicts

| Existing item | Path | Verdict for RC Sprint |
|---|---|---|
| Shared origin contract | `Assets/_Game/Core/AR/ISharedOriginProvider.cs` | **Reuse concept.** Defines shared origin pose and alignment state. RC course frame should be a separate `ICourseFrame`, not force physics onto an AR `Transform`. |
| Marker origin | `Assets/_Game/Core/AR/MarkerOriginProvider.cs` | **Do not reuse as-is.** Locks the first tracked-image pose once, stops searching, creates no anchor, has no averaging and no tracking-loss recovery. Use as reference for a new marker course frame in P5. |
| Simulated origin | `Assets/_Game/Core/AR/SimulatedOriginProvider.cs` | **Reuse for editor/non-AR fallback.** Places origin in front of the camera for testing. Not a race course frame. |
| Plane scanner | `Assets/_Game/Core/AR/RoomPlaneScanner.cs` | **Partial reuse/reference.** Detects horizontal/vertical planes, keeps local `MeshCollider`s and hides visuals on lock. It does not export a confirmed, versioned layout and is not shared with guests. Do not use scanned colliders as the RC course. |
| AR scene wiring | `Assets/_Game/Editor/PlatformSceneBuilder.cs:39-103`, `Platform.unity` | **Reference for P2.** ARSession, XROrigin, ARPlaneManager, ARTrackedImageManager, AR camera/occlusion are configured. There is no AR anchor, placement gesture, ghost preview or course confirmation flow. |
| Game shell | `GameManager.cs`, `IMiniGameController.cs`, `GameContext.cs`, `GameCatalog.cs` | **Do not integrate RC into gameplay yet.** `GameManager` handles one serialized mini-game, score/combo and a Fever phase. It has no race positions, finish times, placements or per-game scene flow. `GameCatalog` has no RC entry. Keep P1 in its own scene. |
| Session model | `PartySessionState.cs` | **Reuse later as the platform room model.** It is local-only and currently simulates at most host/guest entries. |
| Networking seam | `Core/Networking/IMultiplayerSessionBridge.cs` | **Extend later.** Interface plus `LocalMockSessionBridge` only; methods are room events and Bubble Rain broadcasts. No live transport, snapshots, layout or driving messages. |
| Feedback | `Core/Feedback/FeedbackService.cs` | **Reuse one-shots; extend later.** Click/pop/chime/buzzer clips and `Handheld.Vibrate()`. No continuous motor loop, pitch/load control, impact model or rate-limited haptics. |
| UI Toolkit | `Assets/_Game/UI/Toolkit/ARPartyUI.uxml`, `ARPartyTheme.uss`, `ARPartyPanelSettings.asset`, `Core/UI/ARPartyUIToolkitController.cs`, `Platform.unity` (`ARPartyUIToolkit` object) | **Reuse tokens and integration pattern.** Theme variables include the exact project palette (`ARPartyTheme.uss:15-35`). The current controller is hard-wired to Bubble Rain (`BubbleRainController`, fire button, score/combo HUD). RC needs its own UXML/USS/controller; do not add race logic to the Bubble Rain controller. |
| Legacy uGUI | `PlatformUIController.cs`, `PlatformSceneBuilder.cs` | **Do not extend.** Both uGUI and UI Toolkit exist in `Platform.unity`. All new RC UI uses UI Toolkit. |
| Safe area | `Core/UI/SafeAreaFitter.cs` | **Not reusable for UI Toolkit.** It is a `RectTransform`/uGUI component. RC UI Toolkit needs its own safe-area helper with top-left panel coordinate conversion. |
| Bubble Rain | `Games/BubbleRain/**` | **Leave untouched.** No vehicle or course placement logic to reuse. Its config ScriptableObject pattern is a reasonable naming/structure reference. |
| Vehicle code/assets | search under `Assets/` | **None.** No vehicle scripts, configs, prefabs, physics materials or 3D model files. No RC implementation exists to preserve or extend. |
| Car candidate | `Assets/Downloads/` | Only `Claude plans.zip` is present. The Alex Lenk pack is **not imported**. |

## 4. Claude plan assumption verdicts (A1–A12)

| ID | Assumption | Verdict | Evidence / correction |
|---|---|---|---|
| A1 | Unity 6.x | **CONFIRMED** | `ProjectVersion.txt`: `6000.7.1f1`; Unity 6 API names such as `Rigidbody.linearVelocity` apply. |
| A2 | AR Foundation + ARCore/ARKit installed | **CONFIRMED** | `manifest.json`: AR Foundation, ARCore, ARKit `6.7.1`; `PlatformSceneBuilder.cs:39-84`. |
| A3 | Input System active | **CONFIRMED** | `manifest.json` Input System `6.7.0`; `activeInputHandler: 1`; `InputSystemUIInputModule` in scene builder. |
| A4 | URP | **CONFIRMED** | `QualitySettings.asset:51,105` assigns URP assets for Mobile and PC tiers. |
| A5 | App is portrait-locked | **REFUTED** | Default orientation is portrait, but all autorotate flags are enabled (`ProjectSettings.asset:63-67`). Also `AGENTS.md` mandates portrait capture/side-by-side QA, which conflicts with the plan's landscape recommendation. |
| A6 | No reusable vehicle code | **CONFIRMED** | No Rigidbody/WheelCollider/vehicle code, configs or 3D models found under `Assets/`. |
| A7 | Platform already has networking | **REFUTED (for live networking)** | Only `IMultiplayerSessionBridge` + `LocalMockSessionBridge` exist. Multiplayer Services packages are installed but unused by a real bridge. No NGO package. |
| A8 | UI Toolkit with shared tokens | **CONFIRMED** | `ARPartyTheme.uss:15-35`, `ARPartyUI.uxml`, `ARPartyPanelSettings.asset`, `ARPartyUIToolkit` object in `Platform.unity`. Caveat: safe-area helper is uGUI-only. |
| A9 | Android first | **CONFIRMED** | Android has bundle ID, min SDK 26, IL2CPP/ARM64 config; engineering notes state Android first. iOS is configured but not the active target. |
| A10 | App shell registers games | **PARTIAL / CONFIRMED WITH CAVEAT** | `GameCatalog` is a static list and `GameManager` holds one serialized `IMiniGameController`; Bubble Rain UI is hard-wired. There is no dynamic registration or race-friendly shell flow. |
| A11 | Unity Test Framework installed | **CONFIRMED WITH CAVEAT** | Built-in `com.unity.test-framework` `1.9.0` is resolved in `packages-lock.json` and present in `Library/PackageCache`, but it is not a direct manifest dependency and no test assembly exists. Avoid a package change unless a test asmdef proves it necessary. |
| A12 | Bubble Rain has reusable AR placement | **REFUTED** | Bubble Rain uses origin + plane colliders for popping, not tap-to-place course preview/confirmation/anchor. Existing AR setup is reusable as reference only; placement is new work in P2. |

## 5. Review of the proposed vehicle physics

### 5.1 What is worth keeping

- Separation of simulation, input, race rules and presentation, enforced by one-way assembly references.
- `DriveCommand` as the single input contract for keyboard, touch, replay/tests and network.
- `VehicleConfig` as a ScriptableObject with documented units.
- `VehicleMotor.Apply(command, dt)` as a tick-agnostic simulation core that never calls `Simulate` itself.
- Course data as the single source for physics colliders and visuals.
- `VehicleView` separate from the physics root; resets snap instead of interpolating.
- Host authority, sequenced input, snapshots, interpolation, and car-to-car collision off for v1.
- Phased gates with automated, device and human checks kept distinct.

### 5.2 Corrections: remove or defer unnecessary complexity

| ID | Plan item | Finding | Recommended change |
|---|---|---|---|
| C1 | Custom `LocalPhysicsMode.Physics3D` scene plus hand-stepped `SimWorld` in P1 | The real requirement is that **AR anchor corrections never move the physics body**, not that physics must live in a second scene. A dedicated physics scene requires manual stepping, scene-local raycasts, custom pause/disposal, and no engine `FixedUpdate`/interpolation. None of the v1 goals need multiple physics worlds. Prediction replay is conditional in P5-T6. | Use the default physics scene in P1. Keep the simulation at its own virtual course origin, never parented to `CourseRoot`/an AR anchor. Map `VehicleState` to presentation through `ICourseFrame`. Keep `VehicleMotor` tick-agnostic; drive it from a small `FixedUpdate` host (and explicit `Step(dt)` in tests). Revisit a local physics scene only if P5 prediction replay or measured test isolation requires it. |
| C2 | Start at 10× simulation scale (`S = 10`) and test S=1 vs S=10 | Scaling multiplies gravity, speed, force, distances and every config conversion to avoid absolute engine thresholds. The project already runs real metres with gravity `-9.81`, fixed step `0.02`, contact offset `0.01`, solver 6/1, and a 1.2 m/s target. Unity 6 exposes per-collider contact offset and per-rigidbody settings; scaling should be a measured fallback, not the default architecture. | Start in real metres (`S = 1`), kg, seconds. Drop `SimUnits` and the S=10 acceptance test from P1. Use per-collider `contactOffset` (e.g. a few millimetres, tune from evidence), low-friction materials, solver tuning or CCD only if real-metre tests fail. Note `DynamicsManager.asset` bounce threshold is `2` while target top speed is `1.2 m/s`: impact restitution will be suppressed at normal speeds. Do not change the global threshold; treat low-speed impacts as mostly inelastic unless testing proves a need. |
| C3 | Four raycast wheels with spring-damper suspension in P1 | Four probes, spring/damper tuning and ground masks are suspension complexity for a flat course. The research explicitly defers suspension and allows constrained roll/pitch with visual-only lean. Airborne/landing edge cases are unnecessary in P1. | Start with one dynamic Rigidbody + one box chassis collider, low centre of mass, roll/pitch constrained (yaw + vertical motion remain dynamic) and visual-only body lean. Ground contact can be one short masked ray or analytic track plane for `grounded`; wheels stay visual. Keep suspension out until ramps are actually in scope. |
| C4 | Two physics substeps per 50 Hz tick by default | Project fixed step is already `0.02 s` and research says start there, profile, and only reduce if needed. At 1.2 m/s a 50 Hz tick travels 2.4 cm; two substeps doubles physics work before any tunneling evidence. | Default to one 50 Hz step per tick. Add substeps only if the thin-block impact test fails; raise CCD/solver only from recorded failures. |
| C5 | Four-wheel lateral grip via contact-velocity removal, unspecified yaw mechanics | The plan describes lateral grip caps but not clearly how steering generates yaw once raycast suspension is kept. It also risks fighting PhysX ground friction unless ground materials are specified. | Pick **one** planar tire model in P1-T3: (a) front/rear axle slip-angle forces with friction caps from study 02, or (b) bounded lateral grip plus yaw-rate servo from the study's alternative. Spike and choose one; do not combine. Keep the brushed-DC-style longitudinal model (`v_max`, `t90`, drag brake) if desired. Ground `PhysicsMaterial` friction must be near zero so contact friction does not double-count custom grip; verify with a coasting/deceleration test. |
| C6 | Automatic reset when flipped 1.5 s or out of bounds | Roll/pitch constraints remove flips. Silent teleports conflict with the research rule to reset only to a clear checkpoint/start and never silently move a shared car. | Explicit reset request is the primary path; zero velocities, commands and accumulators, and increment a reset counter so the view snaps. Solo out-of-bounds recovery is allowed to the validated start/last safe pose with a visible cue and stat count. In multiplayer the host owns any recovery. |
| C7 | `VehicleState` has no reset/teleport marker | `VehicleView` is required to snap on reset, but interpolation between old and new positions would otherwise animate across the course. | Add `ResetSequence` (or equivalent teleport counter) to `VehicleState`. The view compares it and snaps interpolation. |
| C8 | Reverse/brake semantics are not fully closed between architecture and studies | `DriveCommand` has `throttle [-1,1]`, `brake [0,1]` and a reset flag, while research proposed `throttle [0,1]`, `brake [0,1]` plus an explicit reverse/recovery request. The motor description needs one unambiguous mapping for throttle sign, brake, stop delay and reverse. | Freeze the command semantics in P1-T1 before code depends on them. Recommended: steer `[-1,1]`; throttle `[-1,1]` (positive forward; negative means brake while moving forward, then reverse after the stop delay); brake `[0,1]` adds braking; reset is latched by the input adapter. Validate/clamp all axes and non-finite values at construction. |

### 5.3 Additional missing design details

- **Physics materials:** Define ground and obstacle materials explicitly. Default PhysX friction on the ground will add unmodelled drag and lateral resistance to the custom tire model. Blocks must be static colliders with no Rigidbody so impacts cannot push them.
- **Isolation from AR colliders:** In the sandbox scene there are no AR colliders. For later Platform integration, the virtual sim origin keeps physics away from AR plane colliders, and any layer/exclusion setup needs approval if it changes project settings. Do not make RC depend on `RoomPlaneScanner` colliders.
- **Course validation:** `CourseDefinition` needs validation tests: positive car/obstacle sizes, obstacles inside bounds with clearance, start grid and finish line not overlapping obstacles, no duplicate IDs. The plan lists data but no validation checks.
- **Test acceleration without a runtime local scene:** PlayMode tests for the default scene should use `Physics.simulationMode = Script` with explicit `Physics.Simulate(dt)` in try/finally/TearDown, restoring auto simulation afterwards. This keeps seconds of driving fast without making the production runtime own a physics scene. Verify API behavior in P1-T2.
- **Hitch/render-rate behavior:** With the engine fixed loop, the plan's "cap catch-up at 5 ticks" is only meaningful for manual stepping. Keep render interpolation and input latching; test identical recorded commands at 30 and 60 rendered fps as required by Stage 1.

## 6. Vehicle asset audit — Alex Lenk Stylized Vehicles Pack (FREE)

### 6.1 Verified listing and project facts

| Fact | Evidence |
|---|---|
| Listing URL: `https://assetstore.unity.com/packages/3d/vehicles/land/stylized-vehicles-pack-free-150318` | Unity Asset Store page fetched 27 Dec 2026. |
| Publisher: Alex Lenk; price: FREE | Listing page. |
| License: Standard Unity Asset Store EULA; License type: **Extension Asset** | Listing page. Owner must confirm the account holds the asset and that intended commercial distribution/modification is allowed. This audit is not legal advice. |
| Package size 768.7 KB; latest version 1.1, released 10 Sep 2019; original Unity 2018.4.2 | Listing page. Unity 6.7 import is unverified. |
| Five low-poly vehicles (~2,000–6,000 triangles each), one 32×32 texture for all models, separated doors/wheels/steering wheel, separate glass and headlight materials | Listing description. |
| Release notes say interiors were added for all vehicles and separate door/steering-wheel parts were added | Listing publish notes for v1.1. This indicates interior geometry exists, not that it is cockpit-camera quality. |

### 6.2 Not present and unverified

- **No imported files exist in the project.** `Assets/Downloads/` contains only the plans ZIP. Nothing was downloaded or imported during this audit.
- **Unverified until import inspection:** which of the five vehicles is suitable as the RC car; wheel mesh pivots/orientation; whether the steering wheel pivot is on the column; mesh scale and forward axis; actual material/shader setup in URP (source is Unity 2018.4-era); interior visibility from a driver eye point; glass from inside; dashboard/seat detail; door separation usefulness; texture appearance at mobile size; triangle/material counts as imported.
- **Cockpit quality is unverified.** Low-poly interiors, a single 32×32 texture and 2019 geometry make a convincing close cockpit view plausible but not guaranteed. Treat cockpit as go/no-go in P4-T1. AR and chase views do not depend on it.
- **License record is not yet created.** `MODEL_REPORT.md` and a saved copy of the license/purchase record are still required.

### 6.3 Integration requirements

- Replace the plan's D5 references to “Nissan/Versa Note” with this Alex Lenk pack. Do not add any branded real-world vehicle model.
- After approval, import into a dedicated third-party folder, preserve the original package untouched, and record source URL, license, Unity version, import settings and edits.
- Pick **one** vehicle first, scale it to the agreed target length in metres (size itself is decided in P2), orient it +Z forward/ground-centre origin, and keep it as a child of the physics-independent visual root.
- For the visual rig, remap only the wheel meshes to hub pivots, the steering wheel mesh to its column pivot, add a `CockpitMount` at a defined eye point and brake-light hooks. Keep collision a simple box on the physics root, never the detailed mesh.
- Check URP material conversion, transparent glass from outside/inside, shadow cost and texture filtering. Start budgets (30k triangles, 4 materials, 2048 textures) are proposals, not measurements; this pack is well below the triangle/texture ceilings by listing data, so material/shader count is the main thing to measure.

## 7. Other plan corrections

### Architecture and reuse

1. **Paths and names follow this project, not `Assets/ARPartyGame/`.** Use `Assets/_Game/Core/RCCar/...` for reusable vehicle code and `Assets/_Game/Games/RCSprint/...` for the game. See section 8 for the proposed tree.
2. **Existing scene flow is not race-ready.** `GameManager` assumes score/combo/Fever and one active mini-game; `ARPartyUIToolkitController` queries `BubbleRainController` and Bubble Rain HUD elements directly. P1 must be a new standalone scene. Integrating RC into `GameCatalog`/`GameManager`/Platform UI is P3 or later work and needs an explicit adapter, not edits inside Bubble Rain.
3. **UI tokens exist; safe area does not transfer.** Reuse `ARPartyTheme.uss` variables and `ARPartyPanelSettings.asset` (or a new PanelSettings derived from it). `SafeAreaFitter` only works for uGUI and cannot be attached to a UI Toolkit root.
4. **D1 orientation recommendation conflicts with `AGENTS.md`.** Superseded 27 Dec 2026 by the per-game orientation policy (now in `AGENTS.md`): platform shell is portrait only; Bubble Rain allows portrait + both landscapes; RC Sprint is landscape-only. Implemented in `ARParty.Core.GameFlow.GameOrientationPolicy`, applied by `GameManager.SetState` so only the autorotate mask changes — project orientation settings stay untouched. Portrait Game View QA remains mandatory for new screens; Bubble Rain/RC Sprint are additionally checked in landscape.
5. **Touch timing is inconsistent across the plan and requested order.** P1's G1 includes device latency and “fun to drive”, and P2's usability trial needs two-thumb touch; deferring all touch to P3 would leave P1/P2 untestable on a phone. Recommended: keep a **minimal touch control prototype** in P1-T4 (technical test controls only), and place the **final race HUD/design** in P3. Confirm this interpretation at G0.
6. **P2 assumes AR placement can reuse Bubble Rain (A12); it cannot.** P2 needs a new AR scene and explicit plane-raycast preview/confirm/anchor flow. Keep `ARAnchorManager`/anchor APIs verified against AR Foundation 6.7.1 when P2 starts.
7. **Chase/cockpit “AR session keeps running underneath” is unverified.** It needs a device check on ARCore/ARKit with passthrough off. Do not treat it as established. A very small cockpit near plane also needs depth/visual testing.

### Networking

8. **No live multiplayer exists.** `A7` is false. Multiplayer Services `2.6.0` and transport-related packages are installed, but only a mock interface is implemented.
9. **Do not add NGO 3.x.** Engineering notes record that NGO 3.3.1 pulled Entities/Burst and caused multi-hour Android IL2CPP builds; that package is not in the manifest. The plan's own warning about Netcode 3.x is consistent with keeping the lightweight seam.
10. **Plan's raw-IP join does not match the platform's room-code flow.** P5 needs D9 decided: room-code session service/Relay vs direct LAN/IP fallback. Prefer extending the existing `IMultiplayerSessionBridge` seam with a transport-independent driving-message interface, plus a real session bridge, so session/room UI is not duplicated. LocalMock remains for solo tests.
11. **Snapshot rate differs from research without evidence.** Architecture says 30 Hz; research starts at 15–20 Hz. Make it configurable and start near 20 Hz unless measurement justifies 30 Hz.
12. **P5-T5 shared origin must handle real marker failure modes.** Existing `MarkerOriginProvider` has no anchor, averaging, realign or tracking-loss behavior. Plan a new `MarkerCourseFrame`; do not modify the Bubble Rain provider in place.

### Scope and sequencing

13. **Race format is not decided.** The plan's out-and-back slalom recommendation is reasonable but conflicts with the brief's simple straight race; do not bake it into P1. Keep the 3 m slalom lane as a test range and leave D6 to the owner at P3.
14. **D5 is stale.** Replace the Nissan/Versa Note references and missing-information entry with the Alex Lenk pack and its pending verification.
15. **For real metres, `SimUnits` is not needed in P1.** If scaling is ever required as a measured fallback, add conversions behind one type then; do not carry unused scale machinery in contracts and tests.

## 8. Recommended updated architecture and task plan

### 8.1 Folder/assembly layout

```text
Assets/_Game/Core/RCCar/
  Sim/       ARParty.RCCar.Sim.asmdef     contracts, config, VehicleMotor (no project refs)
  Client/    ARParty.RCCar.Client.asmdef  input, view, feedback (refs Sim)
  Tests/
    EditMode/ ARParty.RCCar.Sim.EditModeTests.asmdef
    PlayMode/ ARParty.RCCar.Sim.PlayModeTests.asmdef
Assets/_Game/Games/RCSprint/
  Runtime/   ARParty.Games.RCSprint.asmdef   course, race, HUD (refs Client, Sim)
  AR/        RCSprint.AR.asmdef              Phase 2
  Net/       RCSprint.Net.asmdef             Phase 5
  Config/    RCCar_Default.asset
  Scenes/    RCSprint_Sandbox.unity
Docs/RC-Sprint/
```

- `ARParty.RCCar.Sim` references no project assembly and no AR, UI or netcode package.
- `ARParty.RCCar.Client` references `ARParty.RCCar.Sim` and Input System (not AR/netcode).
- `ARParty.Games.RCSprint` references `ARParty.RCCar.Client` and `ARParty.RCCar.Sim`.
- Leave all existing `Assets/_Game` code and `Platform.unity` untouched in P1. Existing predefined `Assembly-CSharp` can reference the new asmdefs later because they are auto-referenced by default.

### 8.2 Updated dependency graph

```mermaid
flowchart LR
  P0 --> G0 --> P1T1[P1-T1 Contracts]
  P1T1 --> P1T2[P1-T2 Simulation host + geometry]
  P1T2 --> P1T3[P1-T3 Planar vehicle]
  P1T1 --> P1T4[P1-T4 Input prototype]
  P1T1 --> P1T5[P1-T5 View + sandbox]
  P1T3 --> P1T6[P1-T6 Tuning + G1]
  P1T4 --> P1T6
  P1T5 --> P1T6
  P1T6 --> G1 --> P2[P2 AR spike] --> G2 --> P3[P3 Race + final HUD + feedback] --> G3
  G3 --> P4[P4 Model + chase/cockpit] --> G4 --> P5[P5 Local multiplayer] --> G5 --> P6[P6 Hardening] --> G6
  P2 -. shared-origin input .-> P5
  P0 -. optional early model inspection only .-> P4
```

- P4 starts after G3 per the requested order. P4-T1 (inspection/license) may be done early after G0 only if the owner wants to retire cockpit/asset risk; it must not touch P1 files or scene.
- P5 formally depends on G3 and G4 (requested order) and consumes P2's AR frame findings for P5-T5. Non-AR networking can be developed in its own scene independently of AR.
- Gates are unchanged in meaning; G0 now needs owner approval of this audit's changes.

### 8.3 Updated tasks and acceptance checks

All original task IDs are kept. Changes from Claude's `TASKS.md` are marked **Δ**.

| Task | Revised scope / dependency | Required acceptance checks |
|---|---|---|
| **P0-T1** Audit | This document. | Baseline, inventory, health-check status, A1–A12 verdicts and plan corrections recorded; G0 pending. |
| **P1-T1** Contracts | **Δ** Corrected paths; real metres (no `SimUnits`); `DriveCommand`, `VehicleState` with `ResetSequence`, validated `VehicleConfig`, `IDriveInput`; asmdefs `Sim`, `Client`, `RCSprint`, EditMode test asmdef. | EditMode: finite/clamped axes, NaN/Infinity neutral, reset flag preserved, invalid config rejected/clamped per contract, neutral command factory; compile zero errors; `ARParty.RCCar.Sim` has no project references; no scene/asset/package/settings edits. |
| **P1-T2** Simulation host + course geometry | **Δ** Default physics scene + virtual sim origin; top-level 50 Hz host; `CourseDefinition` with start, finish, bounds, three staggered obstacles; static box colliders + ground; no local `PhysicsScene`; no `RCSprint_Sandbox` scene edits outside new scene. | Course validation: rejects non-positive sizes, blocks outside bounds, blocks overlapping start/finish, missing clearance. Generated collider poses match data within 1 mm. Blocks have no Rigidbody and cannot be pushed. Ground has explicit low-friction material. PlayMode stepping via `Physics.simulationMode = Script` restores mode in teardown; 20 scene/test iterations leave no test objects. |
| **P1-T3** Planar vehicle physics | **Δ** One dynamic Rigidbody + box chassis, yaw + vertical motion, roll/pitch constrained, low CoM; no suspension probes/WheelCollider; brushed-DC longitudinal model; choose one lateral model (axle slip-angle or lateral grip + yaw-rate servo); explicit reset; out-of-bounds solo reset with cue; **no S=10 test**. | Top speed within 5% of config; t90 within 10%; 0→90% of 1.2 m/s target evaluated separately; full brake from top speed ≤ 0.25 m; low-speed turn radius ≤ 0.45 m; lock-to-lock ≈ 0.15 s; straight-line drift ≤ 5 cm over 3 m; at rest after spawn within 1 s; coasting decel matches drag-brake config (no hidden PhysX friction); reverse only after stop delay, including standstill and forward-to-reverse; 100 seeded impacts against the thinnest supported block at max speed, including head-on, glancing corner and diagonal, with zero pass-through and static block poses unchanged; initial-overlap case does not launch car out of bounds; same recorded inputs at 30 and 60 rendered fps agree within declared tolerance; reset zeroes velocities/commands and increments `ResetSequence` within 2 s. |
| **P1-T4** Input prototype | **Δ** Keyboard + minimal UI Toolkit touch prototype in Client; minimal controls stay in P1 for device latency/G1/P2; final race HUD is P3. UI Toolkit UXML/USS/controller; reuse theme tokens; track pointer IDs/capture; no `Button.clicked` for held input. | Keyboard release gives neutral next tick. Multi-touch steering + throttle for 30 s and 20 random release orders leave no stuck control (device). Neutral within one tick on pointer cancel, capture loss, focus loss, pause, disable, view switch. Test layout in portrait safe area; if touch layout is not final, it is clearly a dev prototype. | 
| **P1-T5** View, sandbox scene, telemetry | **Δ** New `Assets/_Game/Games/RCSprint/Scenes/RCSprint_Sandbox.unity`; primitive placeholder car visual separate from physics; `FlatCourseFrame`; follow camera; dev-only telemetry (UI Toolkit or editor-only). | New scene only; no existing scene changed. View interpolates states, snaps on reset counter, wheels spin from travel distance. Telemetry speed/steer/grounded/tick/frame time match test readings. No player-facing dev jargon; no edits to Platform/Bubble Rain. |
| **P1-T6** Tuning + G1 | **Δ** Includes touch prototype tests, animation/feel, no hidden auto-reset; human sign-off. | Automated suite zero failures; touch-to-visible motion median ≤ 100 ms on device; G1 feel checklist passed by owner; tuning changes logged in `TUNING_LOG.md`; one-parameter-at-a-time; P1 tests recorded in `PROGRESS.md`. |
| **P2-T1** AR placement/anchor | Unchanged in intent; new AR scene; verify AR Foundation 6.7.1 APIs; do not reuse Bubble Rain as placement. | Plane preview follows floor; rotate/confirm/anchor; sim state unchanged when anchor updates; 2-minute drift ≤ 5 cm at measured points; hide planes after lock. Device evidence required. |
| **P2-T2** Tracking loss/fallback | Unchanged; on tracking loss neutralise input and brake/pause race clock rather than globally pausing physics; fallback flat frame + chase. | Car state preserved or safely stopped, input neutral, resume countdown; permission-denied/unsupported device playable; device evidence. |
| **P2-T3** Usability/orientation decision | **Δ** Portrait is baseline per AGENTS; landscape trial only with owner approval and mockups. Decide size, track length, whether AR is primary. | ≥3 people × 5 runs recorded per tested orientation; lost-sight, completion, discomfort, lap data; written decision; no project orientation change without approval. |
| **P3-T1** Race logic | **Δ** `RaceController`, `FinishDetector`, `RaceStats`; D6 race format owner decision; front-bumper crossing after ordered checkpoints; reset mid-race handling. | Illegal transitions rejected; ignore throttle before Racing; reverse crossing and out-of-width crossing rejected; checkpoint order enforced; sub-tick finish time; one contact counted once per cooldown; clean run ≥ 8 s if slalom/out-and-back chosen; scripted replay tests. |
| **P3-T2** Final HUD | **Δ** Race HUD in UI Toolkit; tokens from `ARPartyTheme.uss`; new UI Toolkit safe-area helper; portrait mockup + Game View capture. | UXML structure/USS styling/C# named queries; no inline styles; no hard-coded palette values; nothing under notch/gesture bar; 750×1334 or 1080×2280 camera+overlay capture inspected side-by-side with approved mockup; thumb zones clear. |
| **P3-T3** Feedback | Motor loop, brake lights, wheel animation, impacts/haptics rate-limited; no continuous haptics. | Loop click-free and silent on pause; pitch/load follows smoothed state; brake lights match flags; one pulse per meaningful impact, none resting against block; device listening/haptic check. |
| **P4-T1** Model intake | **Δ** Alex Lenk pack; license/claim record; choose one vehicle; early cockpit go/no-go; import report. | `MODEL_REPORT.md` records source URL, license/EULA, account claim, Unity import version, counts, materials, textures, hierarchy, pivots, scale, cockpit screenshots/notes; cockpit go/no-go documented; originals preserved. |
| **P4-T2** Visual rig | Corrected paths; `RCCar_Visual.prefab`; wheels, steering wheel, `CockpitMount`, brake lights; physics unchanged. | All P1 handling tests unchanged; wheels align/roll correctly; steering wheel angle matches actual steer; cockpit mount sees forward without clipping; if not, fix model/pivot first, do not silently change physics config. |
| **P4-T3** Camera director | **Δ** Chase first, cockpit only if P4-T1 passes; AR session retention verified, not assumed; switching releases touches and preserves state. | 50 switches while driving with no stuck input, sim hitch or link loss (device); 3-minute comfort check; chase/cockpit render virtual environment; frame budget maintained. If cockpit fails, AR+chase ships and cockpit is recorded as deferred. |
| **P5-T1** Session/join | **Δ** D7–D9; extend Core/Networking seam; room code/Sessions or direct LAN/IP decided; no NGO 3.x; non-AR scene first. | One-page decision record; 10/10 two-phone joins; version mismatch/wrong address/full room rejected cleanly; spawn ownership correct. |
| **P5-T2** Commands/snapshots | **Δ** Host authoritative; unreliable redundant commands; configurable snapshot rate (start 20 Hz, measure 30 Hz); carry neutral after silence. | Sequence wrap/reorder/duplicate/late/5% loss covered by EditMode/simulator; silent client car neutral/braking after 250 ms; remote car smooth at 100 ms RTT/2% loss; bandwidth logged. |
| **P5-T3** Race sync/failures | Host tick countdown, results, disconnects; host leaving ends round cleanly. | Visible start within 50 ms across two phones at 240 fps; identical host/client results; client leave and host background/leave return to lobby with no hang. |
| **P5-T4** Bad network/latency | RTT 50/100/200 ms, loss 1/5/10%, jitter; measure own-car delay; prediction decision. | Matrix logged with no crash/permanent divergence; touch-to-motion measured; explicit prediction go/no-go against agreed tolerance (start 150 ms). |
| **P5-T5** Shared AR origin | **Δ** New marker frame, averaged + anchored, realign; depends on P2 findings and G2. | Course appears on both phones; known-point error ≤ 5 cm within 2 m of marker; rescan fixes forced drift; device evidence. |
| **P5-T6** Prediction (conditional) | Only if P5-T4 requires it; climb ladder one rung at a time. | Tolerance met at 100 ms RTT/2% loss without visible snapping; full matrix rerun. |
| **P6-T1** Performance/thermal | Profile weakest target phone (D10), sim budget, soak. | Target 60 fps / never below 30 on named baseline device, sim ≤ 2 ms/frame; 10-minute soak no crash, no sustained drop, stable memory; device evidence. |
| **P6-T2** Release | Device matrix incl. non-AR phone; paperwork. | Smoke list passes on ≥3 phones; licences/EULA record, permission strings and `Docs/ERRORS.md` complete. |

## 9. Exact verification steps

Use this only after P1 code exists and the project is closed in every other Editor instance. The exact Editor executable is:

`C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe`

From `C:\Redundant Projects\AR Game\ARPartyGame`:

```powershell
# 1. Confirm no Editor is using the project
Get-Process Unity -ErrorAction SilentlyContinue
Test-Path Temp/UnityLockfile

# 2. Batch compile/open check
& 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe' `
  -batchmode -quit -projectPath 'C:\Redundant Projects\AR Game\ARPartyGame' `
  -logFile 'Logs\p1-compile.log'
$LASTEXITCODE

# 3. EditMode tests (do NOT pass -quit with -runTests)
& 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe' `
  -batchmode -projectPath 'C:\Redundant Projects\AR Game\ARPartyGame' `
  -runTests -testPlatform EditMode `
  -testAssembly 'ARParty.RCCar.Sim.EditModeTests' `
  -testResults 'Logs\p1-editmode.xml' -logFile 'Logs\p1-editmode.log'
$LASTEXITCODE

# 4. PlayMode tests (after P1-T2/T3 add them)
& 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe' `
  -batchmode -projectPath 'C:\Redundant Projects\AR Game\ARPartyGame' `
  -runTests -testPlatform PlayMode `
  -testResults 'Logs\p1-playmode.xml' -logFile 'Logs\p1-playmode.log'
$LASTEXITCODE

# 5. Inspect results, not just the log
Get-Content 'Logs\p1-editmode.xml' | Select-String '<test-run|<test-case'
Select-String -Path 'Logs\p1-compile.log','Logs\p1-editmode.log' -Pattern 'error CS|Scripts have compiler errors|Exception'
git status --porcelain=v1
```

Pass rules: compile exit code 0 and no compiler errors; test XML exists, has a non-zero `total`/test-case count, `failed="0"`, and no skipped/unrun tests counted as passes. Device and human checks remain `NEEDS-DEVICE` / owner-run until actually performed. If the project is open, use the project's live Unity workflow only with owner approval and do not start a second batch Editor.

## 10. First implementation task proposal — P1-T1 (contracts only)

**Precondition:** G0 approved in `PROGRESS.md`; project closed for batch verification.

**Goal:** freeze the data contracts and assembly boundaries so P1-T2/T3/T4/T5 can proceed in parallel without later churn.

**Create only:**

```text
Assets/_Game/Core/RCCar/Sim/ARParty.RCCar.Sim.asmdef
Assets/_Game/Core/RCCar/Sim/DriveCommand.cs
Assets/_Game/Core/RCCar/Sim/VehicleState.cs
Assets/_Game/Core/RCCar/Sim/VehicleConfig.cs
Assets/_Game/Core/RCCar/Sim/IDriveInput.cs
Assets/_Game/Core/RCCar/Client/ARParty.RCCar.Client.asmdef
Assets/_Game/Games/RCSprint/Runtime/ARParty.Games.RCSprint.asmdef
Assets/_Game/Core/RCCar/Tests/EditMode/ARParty.RCCar.Sim.EditModeTests.asmdef
Assets/_Game/Core/RCCar/Tests/EditMode/DriveContractTests.cs
Assets/_Game/Core/RCCar/Tests/EditMode/VehicleConfigTests.cs
```

**Contract requirements:**

- `DriveCommand`: tick, steer `[-1,1]`, throttle `[-1,1]`, brake `[0,1]`, reset request. Provide a neutral command and sanitize/clamp non-finite values. Document the throttle/brake/reverse mapping in XML docs/tooltips so P1-T3 cannot reinterpret it.
- `VehicleState`: tick, course-metre position/rotation, linear/angular velocity, steering angle in radians, grounded/braking/reversing flags, and `ResetSequence` so presentation can snap on reset. No Unity UI/AR types.
- `VehicleConfig : ScriptableObject`: documented units; start fields needed by the planar model: mass, chassis box dimensions/centre, centre of mass, `vMax` (m/s), `t90` (s), drag brake, brake capability, reverse delay, steering lock/rate and speed sensitivity, lateral grip parameters, friction coefficient. No suspension fields in P1. Runtime validation with explicit rejection or clamping tests.
- `IDriveInput` returning `DriveCommand` for a tick. No input adapter implementation in this task.
- Asmdef references: `ARParty.RCCar.Sim` → none; `ARParty.RCCar.Client` → `ARParty.RCCar.Sim`; `ARParty.Games.RCSprint` → `ARParty.RCCar.Client`, `ARParty.RCCar.Sim`; test asmdef → `ARParty.RCCar.Sim` + test runner assemblies, Editor platform only.

**Out of scope:** physics bodies, vehicle motor, scenes, cameras, UXML/USS, input adapters, networking, packages, project settings, existing scenes, `SimUnits`/scaling, and local physics scene. No gameplay file outside the listed paths.

**Acceptance:**

1. Batch compile zero errors.
2. EditMode test XML has non-zero tests, zero failures: axis bounds, NaN/+Infinity/−Infinity neutralization, reset flag preserved, neutral command, config validation for non-finite/non-positive/zero-length values.
3. `ARParty.RCCar.Sim.asmdef` has no project references and no AR/UI/netcode package references.
4. `Platform.unity` and Bubble Rain files are unchanged; `git status` shows only the listed new files plus the audit/progress docs.
5. Final report lists exact changed files, commands run, result counts, and any checks not run.

## 11. Unresolved decisions

| ID | Decision | Audit recommendation | Decide by |
|---|---|---|---|
| D1 | Portrait vs landscape | Keep portrait default; AGENTS portrait QA applies. Landscape only as an approved experiment. | G0 / P2-T3 |
| D2 | Android-first vs iOS now | Android first; keep iOS configuration intact. | G0 |
| D3 | Simulation scale | Start real metres (`S=1`); no `SimUnits`; revisit only as a measured fallback after real-metre tests fail. | G0 |
| D4 | Shared origin method | Printed image marker first; existing provider is reference only. | P5-T5 |
| D5 | Vehicle model/license | Alex Lenk Stylized Vehicles Pack (FREE), one vehicle, Extension Asset EULA; verify account claim and cockpit quality. | G0 / P4-T1 |
| D6 | Race format | Owner decision at P3; do not bake out-and-back/laps into P1. | P3-T1 |
| D7 | Car-to-car collision in v1 | Off. | P5-T1 |
| D8 | Player count | 2 first, then 4 if device budget allows. | P5-T1 |
| D9 | Network transport/join | Extend Core/Networking seam; choose room-code Sessions/Relay vs direct LAN/IP; no NGO 3.x. | P5-T1 |
| D10 | Weakest target phone | Name a real test phone; ideally before P6-T1 and for P1 latency. | G1 or P6 |
| D11 | Touch prototype timing and layout | Keep minimal touch prototype in P1; final HUD in P3; choose slider vs gas/brake buttons from device tests. | G0 |
| D12 | Reverse/brake command mapping | Adopt the recommended throttle `[-1,1]` + brake `[0,1]` semantics in P1-T1, or change them before freezing. | P1-T1 |
| D13 | Cockpit fallback | If the pack's interior/pivots/visibility fail, ship AR + chase and defer cockpit; do not force cockpit by changing physics. | P4-T1 |
| D14 | Snapshot rate | Start configurable near 20 Hz; raise to 30 Hz only if measurement calls for it. | P5-T2 |
| D15 | Early vehicle inspection | Optional non-runtime inspection after G0 if cockpit risk needs retiring early; otherwise P4-T1. | G0 |
