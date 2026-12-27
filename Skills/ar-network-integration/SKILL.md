---
name: ar-network-integration
description: Implement or review shared AR alignment, host-scanned course geometry and multiplayer driving synchronization.
---

# AR and networking

Read Docs/RC-Sprint-Research/03-ar-and-surfaces.md and Docs/RC-Sprint-Research/04-networking.md. Inspect Core/AR, Core/Networking and the current scene wiring.

Use shared-origin coordinates for layout and vehicle state. Each AR viewer needs local tracking. Validate marker orientation, tracking loss and alignment error at both ends of the course. Provide a non-AR view for unsupported phones.

Make the host authoritative for physics and race results. Validate input ownership and ranges. Measure latency, jitter and correction distance. Test two real devices and distinguish spatial drift from network delay. Check actual package APIs before adding dependencies.
