# ARPartyGame spatial research and implementation guide

## Decision and scope

This is the consolidated design guide for real-floor AR in ARPartyGame. It combines the earlier research with the supplied Gemini report and Manus PDF and diagram. It is a proposal, not evidence that these systems are implemented. Verify the current repository, package versions and device capabilities before making changes.

**Start with a playable plane-only RC Sprint.** Select and confirm a real floor, anchor a bounded course, render the camera background, and drive the existing car over that floor with virtual obstacles. Add optional depth mapping only after this works. Do not require a complete room reconstruction, furniture labels or cloud services to play.

## Evidence and decisions

- Google and Unity documentation establish the available APIs and their limitations. Links are collected below.
- Gemini contributed timestamp-aware sampling, the distinction between grid search and steering feasibility, and proposed test gates. Its code is illustrative and has not been compiled against this project.
- Manus contributed the scan/freeze/play boundary, manual floor confirmation, a course-local grid and a marker alignment option. The supplied diagram is a useful conceptual map. Its four-wheel suspension, lowest-plane rule and fixed cell size are proposals, not requirements.
- Community reports describe shifting planes, noisy depth and occlusion problems. They are leads for testing, not measured failure rates or proof of a fix.
- Keep the existing vehicle model and physics initially. The previously reported planar motor freezes pitch and roll; inspect its current code before adding slope support. Four raycast wheels and a full vehicle rewrite are deferred until a ramp test demonstrates a need.

### Corrections to the supplied reports

1. Horizontal planes include tables and shelves. The lowest or largest plane alone is not a reliable floor classifier. Use context, continuity and explicit player confirmation. Plane boundaries do not prove that the interior is clear.
2. Raw depth is sparse and confidence is not a calibrated probability. Google's approximate half-compute comparison is for the depth API, not the whole game. The 0.5-5 m range is a useful accuracy guideline, not a guaranteed hard limit. Test thresholds on devices.
3. Check the installed AR Foundation and ARCore XR Plugin APIs. An environment-depth support flag alone does not establish raw confidence support. Confirm raw/temporal-smoothing behavior in that version. Do not copy Gemini's sample directly into production.
4. ARCore updates spatial estimates. Anchoring preserves local relationships approximately; freezing a map prevents collider churn but does not eliminate drift or tracking loss. Keep simulation in course coordinates and apply anchor transforms to presentation deliberately.
5. A heightfield cannot represent overhangs or multiple surfaces in one column. Store obstacle height intervals or separate occupancy evidence when needed. An unseen cell is unknown, not clear.
6. A grid path or a single endpoint collision check does not prove a car can follow a route. Check the swept footprint, heading, steering rate and speed. Hybrid A* is an option when simpler feasible templates fail.
7. A backup slab must stay inside the approved footprint. An infinite floor can conceal ledges. CCD and casts reduce tunneling but do not guarantee collision detection; sweep-based CCD misses some rotational contacts and speculative CCD can create false contacts.
8. A printed image enables a common frame but does not guarantee centimetre accuracy or establish a network session. Cloud Anchors need network and configuration. Quotas and device coverage can change; check the linked documentation before relying on numbers.
9. ARCore Scene Semantics targets outdoor portrait scenes and is unsuitable for indoor furniture classification. An indoor ML detector would be a separate, validated feature.
10. Recording/playback can help repeat investigations on supported devices, but is not a guarantee of deterministic tracking or CI replay. Verify support for the installed Unity integration.

## Architecture

```text
AR session / camera / tracking
  -> plane candidates + raycasts -> user-confirmed floor + course anchor
  -> optional depth + confidence -> calibrated course-local observations
       -> bounded spatial map -> course feasibility + preview
  -> frozen course data -> colliders + car simulation + HUD
  -> optional visual occlusion (independent of physics)

Later: shared marker -> per-device course transform
       host simulation -> network snapshots -> guest presentation
```

Separate sensing, mapping, placement, planning, physics and rendering. Keep the platform shell portrait, RC Sprint landscape in both directions, and Bubble Rain portrait plus both landscapes. Respect safe areas and clear held input on focus or orientation loss. Follow AGENTS.md for UI Toolkit styling and project verification.

## Floor selection and placement

1. Check AR session and tracking state. Start with horizontal plane detection and raycasts against tracked plane boundaries. Inspect plane subsumption and updates using the API for the installed package version.
2. Score candidates using upward normal, connected area, pose stability, plausible relative height and available course footprint. Height is a soft signal; allow tabletop mode only when explicitly selected. Never assume a universal camera height.
3. Show a placement ghost and the selected surface. Ask the player to confirm. Reject placement if the course footprint is unsupported or tracking is unreliable.
4. Create a course anchor and store start, finish, obstacles and car state in course-local coordinates. Prefer one nearby anchor for related content. Detach unused anchors.
5. Keep a bounded flat collider under the validated course. Preserve the existing motor and test a simple virtual course on a real floor before adding automatic obstacle mapping.
6. On tracking loss neutralize controls and suspend local interaction. Show recovery guidance. Resume after stable tracking or offer re-placement. Multiplayer requires a host policy for a guest losing tracking.

## Scanning experience

Use a camera-visible search state, a subtle reticle and short guidance to move slowly sideways across the intended floor. Include texture and seams in view. Highlight only observed candidate surfaces, fade boundaries and show a course footprint. Distinguish detected, uncertain, blocked and unknown regions with patterns as well as color. Use platform cyan, navy and green tokens. Offer rescan, cancel and manual placement. Show specific lighting or motion guidance when available. Avoid claiming that the entire room is scanned.

For advanced scans, request additional viewpoints of missing course regions. Enable placement when the actual footprint and route pass validation. A coverage percentage alone cannot establish traversability. Keep developer-only overlays for plane IDs, tracking, depth confidence, map cells, path and contact probes.

## Capability tiers

| Mode | Behavior |
|---|---|
| AR tracking and planes | Confirmed floor, bounded course, virtual barriers and optional manual barriers. No promise of real furniture collision. |
| Optional depth | Add environment occlusion and, after validation, confidence-aware obstacle evidence. Check support and image availability at runtime. |
| No usable AR tracking | Offer a clearly labeled non-AR sandbox or controller mode if implemented; explain device limitations. |

Depth can be estimated from motion without a ToF sensor. Use the device support API and current device list. Do not require depth for the baseline experience.

## Depth acquisition and geometry

Use smoothed environment depth for visual occlusion where supported. Evaluate raw depth and its confidence image for mapping. New raw measurements need not arrive every frame. Compare timestamps to avoid counting reprojected data as new evidence. Pair observations with the appropriate pose and calibration; a new timestamp alone does not prove geometric accuracy.

For optical-axis depth Z and calibrated image coordinates, unproject with `X=(u-cx)*Z/fx`, `Y=(v-cy)*Z/fy`. Then transform into the course frame using the matching camera pose and the correct coordinate conventions. Depth is not ray length. Account for crop, image orientation, intrinsics resolution, stride, units and display transforms. Test with known points in both landscape directions.

Acquire and dispose native CPU images promptly. Copy only required data into bounded worker buffers, avoid Unity object access from worker threads, and drop stale work rather than accumulate a queue. Handle missing images and confidence explicitly. Use a small synthetic projection test before trusting a visual overlay.

## Spatial map

Start with a bounded 2.5D course-local grid. Each cell can hold ground height, variance or robust spread, normal, independent observation count, last observation time, confidence/evidence source and occupancy flags. Use separate obstacle height intervals where a column has a low overhang. Keep unknown, observed ground, blocked and stale states distinct.

Integrate multiple views, reject invalid samples and use robust estimates near edges. Keep plane-only and depth observations distinguishable. A median or trimmed estimate can reduce outliers, but do not average floor and chair samples into a fictional ramp. Require evidence of ground before clearing a cell. Do not erase an obstacle just because a later frame cannot see it. Track freshness and allow manual correction.

For a 4 x 5 m area with 2.5 cm cells there are 32,000 cells. At 32 bytes per cell the raw cell array is about 1 MB, excluding buffers and overhead. A 2 cm grid resolves more detail but cannot recover geometry the sensor never observed. Profile resolution against the car footprint and sensor error.

Planning treats unknown as unavailable. Physics uses only confirmed colliders and the approved driving boundary. Never generate invisible interior walls from unknown cells; guide the player to scan or revise the course.

## Obstacles and semantics

Estimate local ground first. Cluster elevated observations intersecting the car's clearance volume; include tall walls and overhead structures where relevant. Expand obstacles by the vehicle footprint plus measured uncertainty. Thin legs, glass, reflective surfaces and occluded areas can be missed. Provide manual virtual barriers or exclusion zones and show uncertain regions.

Detecting a chair by name requires a separate indoor model, 2D-to-3D association and evaluation. Defer it until geometry-based interaction is stable. Occlusion, collision and navigation are separate systems. A chair hiding the car does not automatically block it.

## Slopes and ground support

Estimate normals from local ground patches, not single noisy depth pixels. Slope is `acos(clamp(dot(normalizedNormal, up), -1, 1))` in radians. Check height discontinuities, roughness over the car footprint, support under wheels, clearance and distance to edges. A step is distinct from a continuous ramp.

First test a known virtual ramp. If slope driving is needed, add short support probes at wheel positions and derive a bounded support normal and height. Decide whether to use physical suspension forces or a constrained grounding model and test contact stability. Smooth visual pitch and roll without hiding invalid support. Adjust or remove the existing planar rotation constraints only for the slope mode. Reject stairs, ledges and uncertain patches initially.

## Planning and course generation

Begin with a hand-authored course template transformed into the confirmed area. Later generate candidates on the grid. Use a distance field or obstacle inflation to maintain footprint clearance. Test a swept, oriented vehicle footprint along the route, including corners and start/finish regions.

Grid A* can find coarse connectivity. It does not guarantee turning feasibility. Smooth and validate with the current motor's steering limits, turning radius and steering rate at the intended speed. Use heading-aware motion primitives or Hybrid A* if needed. Check the entire arc, not only its endpoint. Allow reverse only if the game permits it. A closed loop needs explicit closure and direction checks.

The earlier measured full-lock radius was about 0.49 m. Re-measure against the current vehicle configuration. Place checkpoints and virtual obstacles only after validating the route. Reject impossible courses and offer a smaller template or more scanning.

## Physics and map lifetime

Freeze an immutable course snapshot before the race. Build bounded ground and simplified static obstacle colliders at that point. Avoid cooking mesh colliders or moving collision geometry every rendered frame. Retain the existing 50 Hz simulation as the baseline and profile before changing it.

At 1.2 m/s and 50 Hz the car moves about 2.4 cm per step. Test CCD modes and swept shape casts against thin obstacles and rotation. Handle initial overlaps and limit depenetration. Synchronize transforms after deliberate geometry changes when needed. Reset only to validated poses. Test real speed and shape, not just a point ray.

Frozen maps do not detect moving people or newly moved furniture. Offer pause/rescan and clearly communicate the fixed course. Later evaluate conservative dynamic checks, stopping distance and safe updates away from cars. Never silently rebuild colliders under a moving car.

## Shared AR and multiplayer

Independent AR sessions have different world coordinates. For local prototype alignment, evaluate a flat feature-rich reference image of known physical size. Google recommends an image quality score of at least 75 and a sufficiently large initial view. A QR code can carry a room code but is not necessarily a good tracking image.

Each device resolves the marker pose and applies the same marker-to-course transform. Confirm full tracking, show alignment axes and allow re-alignment. Use a second physical reference to measure disagreement; a device cannot independently prove its own absolute error. Marker size, pose quality and drift all matter. Transmit course-local states and the host's versioned course definition. The host owns physics and results; clients interpolate snapshots. Networking and join discovery are separate from alignment.

Cloud Anchors are an optional alternative requiring ARCore Extensions, API setup, internet and an ID exchange mechanism. Evaluate current quotas and privacy requirements before adopting them. A local marker works offline after setup, subject to device tracking support.

## Initial tuning experiments

These values are hypotheses for device trials, not shipping guarantees.

| Parameter | Starting experiment |
|---|---|
| Plane normal | Within 10 degrees of up for flat placement |
| Candidate stability | 0.5-1 second with hysteresis |
| Depth distance | Start around 0.5-5 m, test near-range behavior separately |
| Raw confidence | Try 128/255 and compare false blocks versus missed obstacles |
| Grid resolution | 2-4 cm in a bounded course area |
| Mapping cadence | Try 5-10 Hz with bounded worker time |
| Slopes | Initially flat only; later trial 5-12 degree mild slopes on known ramps |
| Physics | Existing 50 Hz; validate swept checks at maximum speed |
| Render target | Stable 30 fps baseline, test 60 fps where sustainable |

Use measured car dimensions, stopping distance and tracking error to set clearance, step and slope limits. No single confidence cutoff or inflation radius is universally correct.

## Implementation milestones

1. **Audit and placement.** Inspect current AR code, packages and car simulation. Implement confirmed plane placement, anchor-relative course, bounded floor, tracking recovery and basic virtual barriers. Exit when a real phone can drive a simple course on a real floor.
2. **Scanning UX.** Improve surface and boundary visualization, guided scanning, rescan and failure messages. Test portrait platform and landscape gameplay transitions. Exit when players can understand placement without developer help.
3. **Optional depth mapping.** Add capability checks, calibrated projection, copied buffers, evidence grid, coverage and manual correction. Test with recorded synthetic inputs and devices without depth. Exit when controlled obstacles are measured and false-clear regions are visible.
4. **Frozen obstacle course.** Validate and freeze the map, build simplified colliders and test thin barriers. Add optional occlusion separately. Exit when repeatable races avoid confirmed obstacles without collider churn.
5. **Terrain and planning.** Test known ramps and steps, add bounded grounding as needed, validate turning-aware routes and then procedural courses. Exit when a test driver completes validated routes.
6. **Shared AR.** Add marker alignment and recalibration with host-authoritative networking. Test two devices and measure spatial error and session behavior. Exit when alignment and race state meet measured targets.
7. **Hardening.** Profile thermals, frame pacing, fallback behavior and repeated sessions. Consider dynamic obstacles, saved courses and cloud persistence only after the core experience is validated.

## Module boundaries

Suggested responsibilities, to be mapped onto existing assemblies rather than imposed as new folders:

- AR provider: tracking state, plane/raycast/anchor lifecycle and capability checks.
- Depth provider: image lifetime, calibration, timestamps and coordinate conversion.
- Spatial map: pure geometry and evidence fusion with synthetic test inputs.
- Placement and course builder: confirmation, feasibility and frozen course data.
- Vehicle simulation: existing fixed-step motor, support and collision rules.
- Visualization: scan overlays, HUD, occlusion and recovery UI.
- Shared frame and networking: marker transforms, host authority and snapshots.

Keep AR APIs out of pure mapping and planning code. Save a versioned course snapshot for deterministic geometry and planning tests. Avoid serializing device-local Unity world coordinates as shared coordinates.

## Verification and performance

Automate plane filtering, projection, grid fusion, unknown handling, obstacle inflation, swept route feasibility, reset and lifecycle behavior. Exercise missing depth, tracking loss, anchor changes and invalid input. Test car collision on known geometry and ramps separately from sensor estimation.

On physical devices test textured wood, plain tile, carpet, glossy floors, dim rooms, chair legs, glass, ledges, tables and moving people. Include an ARCore phone without depth and low/mid/high performance depth devices when available. Compare observed ground and obstacles with measured reference positions. Log false-clear and false-blocked areas, scan time, placement error, drift over 60 seconds, frame-time percentiles, thermal state and recovery time. Test two-phone alignment at multiple points, not just the marker.

Suggested initial gates include five repeat laps without a fall-through, a ten-minute sustained performance trial, and placement and alignment error measured against a physical reference. Set pass thresholds from measured device results. Editor tests cannot establish AR tracking quality, real touch feel or Android network latency.

Profile AR tracking, depth copies, fusion, collider cooking, rendering, GC and physics separately. Limit work per frame and reduce mapping frequency or occlusion quality when load rises. Avoid starving tracking. Check device thermals and verify the fallback remains playable.

## Sources

- [ARCore fundamentals](https://developers.google.com/ar/develop/fundamentals)
- [Hit tests](https://developers.google.com/ar/develop/hit-test) and [anchors](https://developers.google.com/ar/develop/anchors)
- [AR Foundation capabilities](https://developers.google.com/ar/develop/unity-arf/features) and [Unity plane manager](https://docs.unity.cn/Packages/com.unity.xr.arfoundation@6.1/manual/features/plane-detection/arplanemanager.html)
- [Depth overview](https://developers.google.com/ar/develop/depth), [Unity depth guide](https://developers.google.com/ar/develop/unity-arf/depth/developer-guide) and [raw depth](https://developers.google.com/ar/develop/unity-arf/depth/raw-depth)
- [Device support](https://developers.google.com/ar/devices), [Scene Semantics limitations](https://developers.google.com/ar/develop/scene-semantics)
- [Google DepthLab samples](https://github.com/googlesamples/arcore-depth-lab) and [research paper](https://research.google/pubs/experiencing-real-time-3d-interaction-with-depth-maps-for-mobile-augmented-reality-in-depthlab/)
- [Unity AR Foundation samples](https://github.com/Unity-Technologies/arfoundation-samples) and [Open3D plane segmentation](https://github.com/isl-org/Open3D/blob/main/examples/python/geometry/point_cloud_plane_segmentation.py)
- [Unity sweep CCD](https://docs.unity.com/en-us/engine/6000.0/manual/physics-section/physics-overview/collision-section/collision-detection/continuous/sweep-based-ccd) and [speculative CCD](https://docs.unity.com/en-us/engine/6000.7/manual/physics-section/physics-overview/collision-section/collision-detection/continuous/speculative-ccd)
- [Unity navigation](https://docs.unity3d.com/Manual/com.unity.ai.navigation.html) and [agent slope](https://docs.unity3d.com/6000.0/ScriptReference/AI.NavMeshBuildSettings-agentSlope.html)
- [Augmented Images](https://developers.google.com/ar/develop/augmented-images) and [Cloud Anchors](https://developers.google.com/ar/develop/unity-arf/cloud-anchors/developer-guide)
- [ARCore performance](https://developers.google.com/ar/develop/performance) and [tracking failure reasons](https://developers.google.com/ar/reference/java/com/google/ar/core/TrackingFailureReason)
- Anecdotal reports [Unity plane detection](https://www.reddit.com/r/unity/comments/1ggjkdt) and [placement issues](https://www.reddit.com/r/Unity3D/comments/1sncx02)

## Handoff

Start with milestone 1. Audit existing functionality before editing, keep changes bounded, run relevant tests and build a phone-testable checkpoint. Document device checks honestly. The adjacent prompt can be used for a fresh coding session.
