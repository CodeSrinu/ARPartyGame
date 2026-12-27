---
name: rc-vehicle-simulation
description: Implement or tune the RC car driving model, collision behavior and touch controls for RC Sprint.
---

# RC vehicle simulation

Read AGENTS.md and Docs/RC-Sprint-Research/02-vehicle-and-controls.md. Inspect the current implementation before changing it.

Use one authoritative simulation with fixed-step forces and a simple chassis collider. Cache input from touch events and consume it on physics ticks. Keep visual wheel motion, body lean and audio separate from physics. Begin with a flat slalom and no power-ups.

Document units for tuning values. Test standstill steering, reverse engagement, straight-line acceleration, braking distance, full-lock circles, thin-block impacts and repeated resets. Compare behavior at different render rates. Record observed results and remaining uncertainty.

For a failure, follow Skills/diagnose-and-record-errors/SKILL.md. Avoid changing several tuning values at once when diagnosing handling.
