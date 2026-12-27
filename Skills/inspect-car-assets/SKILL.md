---
name: inspect-car-assets
description: Evaluate a downloaded car model for Unity RC driving and cockpit cameras before integrating it.
---

# Inspect car assets

Read Docs/DeepSeek-Workflow/car-model-checklist.md. Inspect the actual files and license before import. Record source, license, scale, mesh hierarchy, materials, texture sizes and interior completeness.

Check for separate wheels, a steering wheel, dashboard, seats and windshield geometry. Identify the driver eye position and forward axis. Verify that an interior camera can see ahead without clipping the body. A closed exterior shell needs interior work before cockpit use.

Keep the physics root and collider independent of the visual hierarchy. Preserve original assets and record any import settings or mesh edits. Test exterior and cockpit views on the target device.
