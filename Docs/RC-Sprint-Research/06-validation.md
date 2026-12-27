# Validation and implementation sequence

## Stage 1 — driving sandbox

Build a single car and a flat virtual lane with three staggered blocks. Use a fixed timestep and record steering, throttle, speed, yaw rate and contacts. Expose tuning values as a configuration asset. Start with keyboard and touch adapters feeding the same input contract.

Test straight-line stability, full-lock circles at multiple speeds, braking distance, reverse engagement and repeated wall impacts. Drive at 30 and 60 rendered frames per second with the same fixed-step input recording. Compare trajectories within a declared tolerance. Verify thin blocks at maximum speed and initial overlap recovery.

## Stage 2 — feel and touch

Add motor audio, wheel motion, brake lights and impact feedback. Conduct short playtests with at least three people. Record missed gates, accidental resets and whether players can steer and accelerate together. Compare steering sensitivity and throttle layouts one variable at a time. Ask players to describe responsiveness and control in their own words.

## Stage 3 — AR course

Add marker alignment, host-confirmed bounds and shared layout serialization. Run a portrait Game View capture and compare against the approved mockup for each new screen per AGENTS.md. On physical devices measure marker alignment error, tracking loss, frame time and thermal behavior over repeated rounds. Confirm that car contact points visually sit on the floor.

## Stage 4 — multiplayer

Connect two devices first. Send identical layout and race IDs, input commands and authoritative snapshots. Test simultaneous starts, collisions, finish order, packet loss, late packets and disconnection. Compare direct LAN and Relay where available. Log latency distributions rather than only averages.

## Initial experiment targets

These are proposed gates for discussion, not measured results or platform guarantees.

| Measure | Initial target | If missed |
|---|---|---|
| Rendering | Stable 30 fps on baseline phone | Reduce AR features and effects; profile CPU/GPU |
| Input response | Local visual response within 100 ms | Check input sampling, prediction and render buffering |
| Cross-device alignment | Error well below car width at both ends | Shorten course, improve marker or require realignment |
| Collision | No missed thin-block contacts in stress test | Increase sweep coverage or substeps |
| Race consistency | Same finish order and timer on all clients | Audit host tick and reliable results |

## Handoff

Record device models, Unity/package versions, test conditions, measured results, known failures and tuning changes. Only mark a stage complete after its tests pass or its limitations are documented. Keep power-ups outside the initial acceptance gate. Preserve existing project files and avoid unrelated changes.
