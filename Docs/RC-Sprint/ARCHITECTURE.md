# RC Sprint: Architecture

Version 0.1, 27 Dec 2026. **Status: PROVISIONAL.**

Written from the task brief only. No project files, code, scenes, packages or `Docs/` content were available. Every path and reuse decision is a proposal until `P0-T1` checks it. Nothing has been built or tested.

## 1. Design rules

1. The vehicle simulation knows nothing about AR, UI, cameras, car models, race rules or networking.
2. Physics runs in its own coordinate frame. AR only decides where that frame is drawn.
3. Keyboard, touch, network and replay all produce the same `DriveCommand`.
4. Course geometry has one source of truth. Colliders and visuals are both built from it.
5. Only the host decides car state and race results.
6. Feel is measured first, then judged by a person. Agents cannot sign off feel or device behaviour.

## 2. Components

```mermaid
flowchart LR
  subgraph IN[Input adapters]
    KB[Keyboard]
    TC[Touch]
    RM[Remote player]
    RP[Replay and tests]
  end
  subgraph SIM[RCCar.Sim: own PhysicsScene, scaled units]
    SW[SimWorld, owns the tick]
    VM[VehicleMotor: suspension, tyres, motor, servo]
    GEO[Static boxes]
  end
  subgraph GAME[RCSprint]
    CD[CourseDefinition]
    RACE[RaceController]
    HUD[UI Toolkit HUD]
  end
  subgraph VIEW[Presentation: real metres under CourseRoot]
    VV[VehicleView]
    FX[Audio, lights, haptics]
    CAM[CameraDirector]
  end
  FR[ICourseFrame: Flat, PlaneAnchor, Marker] --> VIEW
  KB & TC & RM & RP -->|DriveCommand| SW
  SW --> VM
  CD --> GEO
  CD --> VIEW
  CD --> RACE
  SW -->|VehicleState| RACE
  SW -->|VehicleState| VV
  VV --> FX
  VV --> CAM
  RACE --> HUD
```

## 3. Coordinate frames and scale

| Frame | Units | Used by |
|---|---|---|
| Course | real metres; origin at start-line centre, +Z down-track | course data, network, stats |
| Sim | course x S, in a dedicated local PhysicsScene | rigidbodies and colliders only |
| World | AR session or virtual room | visuals: `CourseRoot.TransformPoint(simPos / S)` |

**Why the Rigidbody is never a child of an AR anchor.** Tracking corrections move anchors. Moving a body's parent teleports the body. With separate frames, a correction moves pixels only.

**Why a sim scale S.** Engine thresholds such as contact offset and bounce threshold are absolute, and a 30 cm car sits close to them. Scaling keeps real-time behaviour only if every length, speed, acceleration **and gravity** is multiplied by S. Time, angles and friction coefficients do not change. Forget gravity and the car looks like a floaty full-size car seen from far away.

- S is undecided. Start at 10; `P1-T3-S5` compares 1 and 10.
- Apply gravity per body (`useGravity = false`, acceleration 9.81 x S). Do not change global gravity; it would affect other games.
- All conversion goes through one `SimUnits` class. No literal scale factors elsewhere.
- Unity does not step a local physics scene. `SimWorld` calls `PhysicsScene.Simulate` with a fixed step.
- Wheel rays must use that scene's `PhysicsScene.Raycast`. `Physics.Raycast` queries the default scene and finds nothing.

## 4. Vehicle model

One Rigidbody, one box chassis collider, four suspension raycasts. Apply forces **before every substep**.

- **Suspension:** `F = k*x + c*dx/dt` per wheel, never negative.
- **Motor (brushed DC with back-EMF):** `F = F_stall * (d - v/v_max)`, where d is throttle duty from -1 to 1.
  - From rest at full throttle, `v(t) = v_max * (1 - e^(-t/tau))` with `tau = m * v_max / F_stall`. This is the same first-order curve as RC charging, and `t90 = 2.3 * tau`.
  - Tune with `v_max` and `t90`, then derive `F_stall`.
  - Throttle released: `F = -dragBrake * F_stall * v/v_max` (an ESC "drag brake"; 0 means coast).
- **Brake and reverse:** full brake = motor braking plus tyre braking. Reverse engages only after the car has been stopped for 0.2 s.
- **Steering:** angle moves toward the target at a servo-like rate (start: lock to lock in 0.15 s). Maximum angle reduces with speed.
- **Lateral grip:** remove part of the sideways contact velocity, capped at `mu * normal force`.
- **Anti-snag:** low-friction chassis material, rounded lower edges, low centre of mass.
- **Recovery:** flipped for 1.5 s or out of bounds resets to the last safe pose with zero velocity.

**Rejected: WheelCollider.** It computes its own slip-based friction apart from the rest of the engine, and its suspension is internal. That makes toy-scale tuning and later state restore harder.
**Fallback** if the raycast car fails Gate G1: a sphere-driven arcade controller (simpler, weaker collisions).

## 5. Contracts

| Type | Content | Note |
|---|---|---|
| `DriveCommand` | tick, throttle [-1,1], steer [-1,1], brake [0,1], reset flag | source-agnostic, serialisable |
| `VehicleState` | tick, position, rotation, linear and angular velocity, steer angle, grounded mask, braking/reversing flags | course units |
| `VehicleConfig` | mass, centre of mass, wheel layout, springs, grip, `v_max`, `t90`, brake, servo rate | ScriptableObject |
| `IDriveInput` | `Sample(tick)` returns `DriveCommand` | |
| `VehicleMotor` | `Apply(command, dt)` adds forces and **never calls Simulate** | a different tick owner can drive it later |
| `ICourseFrame` | course-to-world pose and status (not ready, ready, lost) | |

## 6. Tick and render

- Command tick 50 Hz, 2 physics substeps per tick (configurable).
- Read the latest stick values at each tick. Latch one-shot buttons so none are missed.
- `VehicleView` interpolates between the last two states. `Rigidbody.interpolation` does not help: the visible car is not the rigidbody.
- Cap catch-up at 5 ticks per frame so a hitch cannot spiral.

## 7. Race

```mermaid
stateDiagram-v2
  [*] --> Setup
  Setup --> Ready: course placed
  Ready --> Countdown: start
  Countdown --> Racing: zero
  Racing --> Finished: line crossed
  Finished --> Results
  Results --> Ready: reset
  Countdown --> Paused: tracking lost, solo
  Racing --> Paused: tracking lost, solo
  Paused --> Countdown: recovered, elapsed time kept
```

- Finish: the front-bumper point crosses the finish plane in the required direction, inside the track width, after all checkpoints in order.
- Interpolate the crossing inside the tick so times are finer than 20 ms.
- Record time, block hits and resets. Penalty per hit is config.

## 8. Cameras

The AR view is the real phone. **Chase and cockpit are not AR views.** You cannot move the player's phone, so both are virtual cameras with passthrough off and their own floor and sky. The AR session keeps running underneath so switching back is immediate. Switching never touches input or simulation.

Cockpit uses `CockpitMount` on the model with a very small near clip plane (the car is about 30 cm long).

## 9. Car model

```
CarVisual                 origin at ground centre, +Z forward
  Body
  Wheel_FL, FR, RL, RR    pivot at hub, spin on X
  SteeringWheel           pivot on column
  CockpitMount
  BrakeLights
```

- The view animates wheel spin (`v / r`), front-wheel yaw and the steering wheel.
- Starting budgets (proposals, not measured): 30k triangles, 4 materials, textures up to 2048.
- **Licence first.** Record the source and licence before import. A real maker's name, badges and body design may need permission (check this; it is not legal advice). Keep a generic hatchback as fallback.

## 10. Feedback

- Motor audio: pitch from `|v| / v_max`; loudness from `d - v/v_max`, which is proportional to motor current in the model above.
- Brake lights from state flags. Impact effects and haptics from impact speed, rate-limited.
- Feedback reads `VehicleState` and never changes it.

## 11. AR

- Single device: plane detection, raycast, course preview, rotate, confirm, anchor. Hide planes afterwards.
- Tracking lost: solo pauses; multiplayer sends neutral input. Resume with a countdown.
- No AR support or camera permission denied: flat frame and chase camera.
- Obstacles are virtual. Real furniture has no collision, and without depth occlusion the car draws on top of it.

**Shared origin for multiplayer.** A scan on the host phone does not by itself give another phone the same coordinates. Each phone must locate itself against something shared.

| Option | Android and iOS | Offline | Cost |
|---|---|---|---|
| **Printed image marker (start here)** | yes | yes | needs a printout; error grows with distance |
| Two-tap alignment (tap both start posts) | yes | yes | accuracy depends on the player |
| ARCore Cloud Anchors (ARCore Extensions) | yes | no | Google Cloud setup; depends on scan quality |
| ARKit collaborative session | iOS only | yes | excludes Android |

## 12. Multiplayer

```mermaid
sequenceDiagram
  participant C as Client
  participant H as Host
  C->>H: command N plus previous 3, unreliable
  H->>H: apply and simulate all cars
  H->>C: snapshot of all cars, 30 Hz
  C->>C: render about 100 ms in the past
```

- Listen server. A client silent for 250 ms gets neutral throttle and brake.
- Race state and countdown are host-owned and scheduled by server tick.
- **Car-to-car collision is off in v1.** It is the hardest part to predict and a time race does not need it.
- Own-car delay without prediction: my estimate is 100 to 150 ms on good Wi-Fi. `P5-T4` measures it.
- Latency ladder, climbed only when measurement demands it: interpolation only, then smoothing the own car, then restore-and-replay in a client `SimWorld`, then Unity Netcode prediction.

**Netcode follows the project's Unity version. Do not upgrade mid-sprint for it.** If the platform already has networking, reuse it.

| Project Unity | Netcode for GameObjects | Prediction |
|---|---|---|
| 2022.3 | 1.x | build your own |
| 6.0 to 6.6 | 2.x | client anticipation only, no full rollback |
| 6.7 or later | 3.x available, depends on Netcode for Entities | new hybrid GhostObject prediction; Unity Netcode then drives physics |

The 3.x prediction path does not work with user-controlled physics stepping, so it would replace `SimWorld` as tick owner. Whether it can drive a separate local scene is unverified; assume not. A tick-agnostic `VehicleMotor` keeps that change small.

**Joining:** the host shows its IP and the client types it (unicast). Avoid broadcast discovery: iOS requires an Apple-approved multicast entitlement. iOS also needs a local-network usage description.

## 13. Folder structure

Follow the existing convention if the audit finds one.

```
Assets/ARPartyGame/
  Shared/RCCar/
    Sim/        RCCar.Sim.asmdef       contracts, SimWorld, VehicleMotor
    Client/     RCCar.Client.asmdef    input, view, feedback
    Tests/      EditMode/, PlayMode/
  Games/RCSprint/
    Runtime/    RCSprint.asmdef        course, race, HUD
    AR/         RCSprint.AR.asmdef     Phase 2
    Net/        RCSprint.Net.asmdef    Phase 5
    UI/  Config/  Scenes/RCSprint_Sandbox.unity
Docs/RC-Sprint/                        these documents
```

`RCCar.Sim` references no other project assembly and no AR, UI or netcode package, so the compiler enforces rule 1. That boundary is what makes soccer, delivery and bumper games possible later. Build no abstraction for a game that does not exist yet.

## 14. Assumptions for P0 to confirm or kill

| ID | Assumption | If false |
|---|---|---|
| A1 | Unity 6.x | API names and netcode line change |
| A2 | AR Foundation with ARCore and/or ARKit is installed | Phase 2 grows |
| A3 | Input System package is active | input adapters change |
| A4 | URP | material and occlusion work changes |
| A5 | App is portrait-locked | decision D1 changes |
| A6 | No reusable vehicle code exists | reuse instead of rewrite |
| A7 | The platform already has networking | if so, Phase 5 is redesigned around it |
| A8 | UI Toolkit with shared design tokens | create tokens |
| A9 | Android is the first target | add iOS work |
| A10 | An app shell registers games | add an integration task |
| A11 | Unity Test Framework is installed | add it (needs approval) |
| A12 | Bubble Rain has reusable AR placement | build placement from scratch |

## 15. Sources (checked 27 Dec 2026)

- Local physics scene stepping: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/physicsscene/simulate
- WheelCollider: https://docs.unity.com/en-us/engine/current/script-reference/unityengine/wheelcollider
- Client anticipation, no full prediction: https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@2.7/manual/advanced-topics/client-anticipation.html
- NGO 3.x requires Unity 6.7+: https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@3.0/manual/upgrade-guide.html
- Hybrid GhostObjects and physics ownership: https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@3.2/manual/ghostobjects.html
- AR Foundation platform features: https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.7/manual/index.html
- ARCore Extensions and Cloud Anchors: https://developers.google.com/ar/whatsnew-arcore
- iOS multicast entitlement: https://developer.apple.com/tutorials/data/documentation/bundleresources/entitlements/com.apple.developer.networking.multicast.md
- UI Toolkit multi-touch stuck buttons (fixed in 6000.1): https://issuetracker.unity3d.com/issues/multiple-simultaneous-input-with-the-touch-screen-sometimes-leaves-button-in-not-default-state
- Test Framework command line: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/test-framework-introduction/reference-command-line

The scale reasoning, force model, latency estimate, budgets and handling targets are engineering judgment, not sourced facts.
