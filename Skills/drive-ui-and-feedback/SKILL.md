---
name: drive-ui-and-feedback
description: Build or test RC driving HUD, multitouch controls, camera switching and driving feedback in Unity UI Toolkit.
---

# Driving UI and feedback

Read AGENTS.md and Docs/RC-Sprint-Research/05-views-and-feel.md. Use UXML for structure, USS for styling and named C# queries for behavior. Follow the project palette and safe-area rules.

Track each touch independently. Release controls on pointer cancel, capture loss, focus loss and view switching. Keep steering and throttle usable together. Bind wheel motion, motor audio and brake lights to actual simulation state.

Follow the project’s portrait Game View capture and approved-mockup comparison workflow. Record device-only checks separately from editor screenshots.
