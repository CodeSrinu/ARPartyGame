# AR alignment and collision geometry

## Findings

ARCore motion tracking combines camera features and inertial measurements. Each viewer needs its own supported tracking session to place a car correctly as the phone moves. A host can share a simplified layout, but cannot supply another phone’s live pose. Depth support is separate from basic ARCore support and does not always require a dedicated depth sensor. Depth can be noisy or unavailable. [Google AR overview](https://developers.google.com/ar/develop), [supported devices](https://developers.google.com/ar/devices/), [Depth API](https://developers.google.com/ar/develop/depth).

Plane hits describe detected surfaces. They do not provide a complete room mesh or guarantee detection of chair legs, gaps and moving objects. Treat scan output as a draft. Use host confirmation and virtual blocks for the race. [AR Foundation hit testing](https://developers.google.com/ar/develop/unity-arf/hit-test/developer-guide).

## Proposed flow

1. Place a known-size reference image on the floor. The host scans a bounded flat area and aligns the origin to the image. Calibrate the marker-to-floor offset and forward direction explicitly.
2. Show the detected floor outline and let the host adjust start, finish and bounds. Reject insufficient area. Choose a course that fits inside the confirmed polygon with car-width clearance.
3. Serialize a versioned layout in shared-origin coordinates in meters. Include layout ID, origin convention, floor height, bounds, obstacle IDs, poses and dimensions. Send it reliably before the countdown and require readiness acknowledgements.
4. Each AR guest observes the same marker, establishes its local transform to the shared frame and renders the received layout. Guests need tracking but can skip the room scan. A non-AR guest can use a virtual top-down controller view.
5. Freeze gameplay geometry during a round. Keep tracking the origin through a suitable anchor and monitor tracking quality. On tracking loss, hide unstable world content and offer realignment or a non-AR view. Never silently move the authoritative course.

Google recommends anchors for stable placement and reusing nearby anchors for related objects. A world transform copied once can become stale as tracking updates. [Working with anchors](https://developers.google.com/ar/develop/anchors), [performance guidance](https://developers.google.com/ar/develop/performance).

## Collision implementation

Use a simple planar driving surface for v1, with explicit box colliders for virtual blocks and boundaries. Keep the simulation in shared coordinates. Align the car’s wheel contact plane to the confirmed floor. Set the collider center and visual mesh offsets independently. Use a small contact tolerance measured against the chosen car size.

Start with the dynamic Rigidbody approach in study 02. Test discrete and appropriate continuous collision modes on the actual collider shapes. Use swept footprint queries for diagnostics and critical trigger crossings where needed. A center ray misses corner contacts. Check thin obstacles and high-speed diagonal hits. If a later kinematic implementation is selected, resolve the earliest swept hit and consume remaining motion along the surface with a bounded iteration count. Handle initial overlaps separately. Do not apply both custom movement resolution and Rigidbody forces to the same authoritative body.

Unity physics runs at a fixed timestep, with CPU costs increasing as the step rate rises. Continuous collision modes have different supported pairs and tradeoffs. [Unity fixed timestep](https://docs.unity3d.com/6000.0/Documentation/Manual/physics-optimization-cpu-frequency.html), [Continuous mode](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/CollisionDetectionMode.Continuous.html).

## Existing code and gaps

- MarkerOriginProvider currently locks a pose and stops searching. Check anchor creation, tracking loss and marker orientation before relying on it for a race.
- RoomPlaneScanner tracks local plane meshes and colliders; LockScan disables the plane manager. Confirm collider lifetime in a device test. Add an explicit confirmed-layout export rather than transmitting Unity world transforms.
- Existing engineering notes propose host geometry sharing. The inspected network interface has no layout message, and sharing has not been verified.
- Cloud Anchors are a future option for compatible devices and require internet. They do not eliminate guest tracking. [Cloud Anchors](https://developers.google.com/ar/develop/cloud-anchors).

## Experiments

Place visible virtual checkpoints over physical reference marks at the near and far ends. Measure alignment error in centimeters and yaw error across two phones before and after a round. Repeat in dim light and on low-texture floors. If error approaches the car width, enlarge the car/course margins, shorten the course or require realignment. Track drift and tracking-loss recovery separately from network delay.
