# RC Sprint — Vehicle simulation and controls

## Decision

Build a small, tunable arcade RC car with a real rigid body, steering and braking. Prioritize a responsive slalom on a bounded, mostly straight course. Use one simulation on the host once multiplayer is added. Keep visual suspension, wheel spin and audio separate from the authoritative body. Power-ups are outside the first handling test.

This is a proposed design. The project currently has no RC implementation in the inspected game scripts. Values below are starting experiments, not measured results.

## Compare implementation paths

| Approach | Benefits | Risks | Decision |
|---|---|---|---|
| Rigidbody + simplified axle forces | Explicit grip, steering, speed and collision tuning; small runtime model | Requires careful low-speed behavior and contact checks | Start here on a flat track |
| Rigidbody + WheelCollider | Built-in suspension and slip-based wheel forces [1] | Raycast wheel contact and slip curves need tuning at toy scale; wheel friction ignores ordinary PhysicsMaterials [1] | Evaluate if ramps/suspension become important |
| Pure kinematic bicycle | Easy to preview and predict | Collision response must be implemented explicitly; no automatic physical bounce from moving transforms | Use as a prediction/reference model, not a second authority |

Avoid combining a custom tire force model with active WheelCollider tire forces on the same wheels. Use one dynamic Rigidbody and a simple convex chassis collider for car-to-block and car-to-car contact. The wheel meshes are visual. On a flat course, constrain excessive roll/pitch or use visual-only lean, and retain vertical motion/contact as needed. Ground checks should only accept designated track surfaces.

## Simulation model

Use metres, seconds, kilograms and radians internally. Unity’s default gravity assumes metre-scale units [2]. Decide the virtual car length first, e.g. 0.25 m, then size the wheelbase, track width, collider and track consistently. Scale acceleration and speed for that size. Do not scale the physical root non-uniformly.

Suggested first implementation uses a bicycle approximation with front and rear contact points. Define local forward speed `u`, local lateral speed `v`, yaw rate `r` in rad/s, wheelbase `L = lf + lr`, steering angle `delta`, mass `m`, and yaw inertia `Iz`. Pick a consistent right/left sign convention and test it. For forward motion:

```text
alphaFront = atan2(v + lf*r, max(abs(u), epsilon)) - delta
alphaRear  = atan2(v - lr*r, max(abs(u), epsilon))
FyFront = clamp(-Cf * alphaFront, -mu*FzFront, mu*FzFront)
FyRear  = clamp(-Cr * alphaRear,  -mu*FzRear,  mu*FzRear)
```

`Cf` and `Cr` are cornering stiffness in N/rad. For a simple level static load, `FzFront = m*g*lr/L` and `FzRear = m*g*lf/L`. These are simplified small-angle tire forces. Rotate the front force into the body frame and apply each at its axle contact point using `Rigidbody.AddForceAtPosition` in `FixedUpdate`; the torque about the centre then follows from the application point. Do not also apply `Iz * yawAcceleration` or a second yaw torque. Split a bounded longitudinal drive/brake force across the chosen axles. Cap each axle’s combined force to a friction budget, e.g. scale `(Fx,Fy)` by `min(1, mu*Fz / max(length(Fx,Fy), epsilon))`. Work in the axle frame for the cap and rotation.

At near-zero speed, slip angles can be noisy and the forward equations do not cover reverse correctly. Start with a low-speed blend to a bounded lateral damping / steering response, or a carefully tested kinematic target `yawRate = u*tan(delta)/L` tracked with a bounded yaw torque. Blend over a speed range and sign-test reverse separately. Never directly set yaw every frame on a dynamic body. Cap motor force, top speed and steering angle; use a brake force opposing motion without overshooting zero. Check the model at standstill and when switching direction. The equations are an engineering proposal, not a Unity-provided tire solver.

Alternative first spike can use a bounded lateral force at the centre and a bounded yaw-rate servo, with the same input/state interface. Compare its slalom and impact response before investing in axle detail.

### Timing and collisions

- Read touch input during frame/event updates, cache the latest command, consume it on fixed physics ticks. Unity recommends applying Rigidbody forces in `FixedUpdate` [2]. Start with 0.02 s (50 Hz), then profile on target phones. Smaller timesteps increase CPU cost [3].
- Use a collision layer for virtual blocks and cars. Build static box colliders for course obstacles. For a car, use a simple chassis collider and test glancing corners as well as head-on impacts. Avoid teleporting via Transform during driving.
- Start with discrete collision detection and test tunneling at maximum speed. Unity documents speculative and sweep-based CCD tradeoffs [4]. Choose a mode from measured failures and profile it. Test thin blocks and car-to-car impacts; CCD support and cost depend on collider and body configuration. Add a swept chassis query for critical finish/checkpoint crossings if trigger events miss fast crossings.
- A speed of `v` travels `v * fixedDeltaTime` per tick. Compare with the smallest obstacle thickness and car length as a first risk estimate. Do not rely on this estimate alone for grazing contacts.
- Reset only to a clear, validated checkpoint or starting pose. Zero linear and angular velocities and clear cached inputs. On tracking loss, pause local driving or request host recovery; never silently teleport the shared car.

## Controller contract

Proposed `DriveCommand` contains `sequence`, `steer` in [-1,1], `throttle` in [0,1], `brake` in [0,1] and an explicit reverse/recovery request. Validate and clamp on the host. Input is a request; clients never submit authoritative positions. A controller adapter maps UI to commands without coupling the vehicle to UI elements.

Use left thumb for horizontal steering and right thumb for throttle/brake. A vertical slider with a neutral centre is one candidate, with reverse only after stopping. Also test separate gas/brake buttons. Use large thumb zones, a steering dead zone and adjustable sensitivity. Keep the AR camera view clear. Ease steering toward its target with a rate limit; make steering less aggressive at high speed. Tune return-to-centre quickly enough to stop weaving. Tilt steering is an optional later experiment because it competes with aiming the phone at the car.

UI Toolkit implementation must use UXML structure, USS styling and C# callbacks per AGENTS.md. Track each pointer ID independently and capture its pointer on press. Release/reset on pointer up, capture loss, focus loss, pause and UI disable. Unity exposes pointer IDs and capture events [5][6]. Test holding throttle while steering and dragging outside the control. In the absence of fresh commands, neutralize throttle and apply a safe brake after a short timeout; evaluate that timeout under packet loss.

## Tuning sequence

1. **Straight line:** set max speed and acceleration using a timed run. Tune braking distance from a fixed speed. A useful approximate check is `stoppingDistance = speed²/(2*deceleration)` on level ground, excluding input delay.
2. **Constant-radius circle:** tune steering range and grip. A low-slip reference is `radius ≈ L / tan(delta)`. Check that tighter steering at speed does not cause violent oscillation or rollover.
3. **Slalom:** vary steering rate and lateral grip until the car can weave through three blocks predictably. Use identical course geometry and compare lap times, hits and steering reversals.
4. **Impact:** tune friction/restitution and cap extreme post-contact speeds only if necessary. Ensure a block cannot be pushed if intended as fixed scenery.
5. **Network:** retain local handling targets, then test host authority and prediction/reconciliation with latency and loss. Avoid assuming PhysX is deterministic across devices.

Initial tuning knobs belong in a `VehicleConfig` ScriptableObject, with units documented. Keep identical handling for all cosmetic bodies in the first race. Measure acceleration, top speed, stopping distance, turn radius and impact outcomes for each revision.

## Feedback and camera

Derive wheel spin from travelled distance and wheel radius, steering mesh angle from actual steering, brake lights from braking, and motor pitch from speed/load. Smooth cosmetic lean from lateral acceleration. Trigger brief impact particles/audio from meaningful collision impulses with a cooldown. Avoid excessive haptics, especially while AR tracking; Google notes vibration can interfere with pose estimation [7]. Keep cosmetic effects off the physics root.

AR view renders the same vehicle at the shared origin and requires the player to point the phone toward it. Chase/onboard views use a virtual camera in the shared track coordinate frame. They can render the virtual course without a camera feed; they cannot supply a real-world image from the car’s position. Test whether AR aiming and two-thumb input are comfortable together. Camera switching must not reset controls or physics.

## Acceptance checks

- One car completes the fixed slalom repeatedly with no input sticking or accidental reversing.
- At maximum speed, 100 scripted impacts against the thinnest supported block show no missed blocking contacts. Log failures and device/build settings.
- Release both touches, background the app and reconnect. Verify throttle becomes zero and recovery is safe.
- Record input-to-visible-response time with a high-frame-rate video or instrumentation, plus physics time and frame time on representative phones. Set final targets after baseline measurement.
- Two players compare the same impact and finish order under simulated latency/loss. Record corrections and divergence; host result wins. Test physical alignment separately from network movement.

## Primary sources

1. Unity, [WheelCollider API](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/WheelCollider.html) and [GetGroundHit](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/WheelCollider.GetGroundHit.html).
2. Unity, [Rigidbody API](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rigidbody.html).
3. Unity, [Set fixed timestep to optimize physics simulation frequency](https://docs.unity3d.com/6000.0/Documentation/Manual/physics-optimization-cpu-frequency.html).
4. Unity, [Optimize Rigidbody component collision detection modes](https://docs.unity3d.com/6000.0/Documentation/Manual/physics-optimization-cpu-rigidbody-collision-modes.html).
5. Unity, [UI Toolkit pointer ID](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/UIElements.IPointerEvent-pointerId.html).
6. Unity, [PointerCaptureEvent](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/UIElements.PointerCaptureEvent.html).
7. Google, [ARCore performance and tracking guidance](https://developers.google.com/ar/develop/runtime).
