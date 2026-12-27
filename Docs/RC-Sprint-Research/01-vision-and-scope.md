# RC Sprint — research and implementation brief

## Product intent

Friends in the same room drive miniature virtual RC cars on a real floor using touch controls. The first course is a short, mostly straight sprint with virtual blocks, a start line and a finish line. Driving should feel responsive and enjoyable even with no power-ups. Players can point their phones at the cars to watch them in the room. Onboard and chase views are optional virtual views to investigate after the core feel works.

## Prototype boundaries

- Begin with one car, a virtual test course and keyboard/touch input. Tune driving before adding AR.
- Add a bounded, host-confirmed floor course with three or more alternating obstacles. Keep the course clear of real hazards and encourage seated or stationary viewing.
- Add two-player host-authoritative racing, then test more players against device budgets. Host scans once; guests align to the same origin and receive the course.
- Defer power-ups, ramps, realistic suspension, free-roaming furniture traversal and photorealistic onboard views. These can be explored after the baseline is fun.
- Keep vehicle simulation independent of game rules so soccer, delivery and bumper games can reuse it.

## Project baseline

Unity 6000.7.1f1, URP, AR Foundation/ARCore/ARKit 6.7.1 and Multiplayer Services 2.6.0 are listed in the project. Core/AR includes ISharedOriginProvider, MarkerOriginProvider and RoomPlaneScanner. Core/GameFlow includes GameManager and IMiniGameController. Core/Networking contains an interface and a local mock; PartySessionState also simulates rooms. There is no verified live multiplayer transport in the inspected code. Existing UI Toolkit and legacy uGUI both exist; use UI Toolkit for new screens per AGENTS.md.

## Study index

1. [Vehicle and controls](02-vehicle-and-controls.md)
2. [AR alignment and collision geometry](03-ar-and-surfaces.md)
3. [Networking and latency](04-networking.md)
4. [Views, UI and driving feedback](05-views-and-feel.md)
5. [Validation and implementation sequence](06-validation.md)

## Instructions for coding agents

Read all studies and AGENTS.md before implementing. Treat numeric settings as starting hypotheses unless measured. Preserve existing user changes. Use the relevant Unity skill guides when available, compile with the project’s Unity workflow, and follow the mandatory portrait Game View visual QA for new screens. Record actual device results and revise tuning values with evidence. No APK build is requested by this brief.
