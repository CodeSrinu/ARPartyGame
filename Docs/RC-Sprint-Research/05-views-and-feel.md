# Views, controls and driving feedback

## Viewing modes

AR view is the core experience. The player points the phone toward the car and steers with touch. Show a small edge indicator and distance when the car leaves the camera view; offer a recenter hint without moving the physical phone for them. Avoid requiring players to walk while staring at the screen.

Chase and onboard cameras are virtual cameras in the game scene. They can render a stylized version of the shared track with the same car state. They cannot capture the real room from the car’s position. A host’s plane scan does not provide photorealistic imagery. Test chase first because it exposes nearby obstacles and provides steering context. Onboard can be an optional later experiment with reduced camera motion.

Switch at a deliberate button press. Keep input mappings identical across views, release touches on switching and preserve race state. A non-AR track view can also serve devices without AR tracking. For v1 render only the active view; test the cost of additional cameras before adding picture-in-picture.

## Touch UI

Use UXML structure, USS styling and a C# UI Toolkit controller with named queries. Follow AGENTS.md palette, spacing and safe-area rules. Place steering under the left thumb and throttle/brake under the right. Offer left-handed mirroring and adjustable control size. Keep the center clear for the car. Use a labeled reset control and a distinct camera icon. Display countdown, speed and finish progress compactly.

Track pointer IDs independently. Capture each pointer on press and release on up, cancel, capture loss, focus loss or view change. Neutralize input on interruption. Test simultaneous steering and throttle on physical phones. UI Toolkit provides pointer events and capture. [Unity pointer events](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/UIElements.PointerEventBase_1.html), [pointer capture](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/UIElements.PointerCaptureEvent.html).

## Feedback tied to simulation

- Motor loop pitch and volume follow smoothed speed and throttle. Crossfade transitions and cap the loudness. Unity AudioSource supports clip pitch. [Unity audio pitch](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource-pitch.html).
- Wheel rotation derives from travel distance and wheel radius. Front wheel angle follows actual steering. Add modest visual body roll from lateral acceleration.
- Brake lights follow braking. Show brief impact sparks and a sound only for meaningful impact speed. Rate-limit repeated contact effects.
- Use subtle tire marks only during real slip, with a bounded pool. Keep shadows grounded using a cheap contact decal in AR.
- Offer optional short haptics and sound controls. Vibration can affect tracking; test it on devices and avoid continuous vibration. [Google runtime guidance](https://developers.google.com/ar/develop/runtime).
- Give start and finish clear audio and visuals. Color each car consistently and add a number or icon for color accessibility.

## Visual QA

Use the existing project UI Toolkit assets as the integration starting point. New screens must follow the project’s Unity workflow and approved mockup process. Capture Game View in portrait at 750×1334 or 1080×2280 using camera source and overlay, then inspect side-by-side with the approved mockup. Physical touch comfort and AR visibility still require device tests.
