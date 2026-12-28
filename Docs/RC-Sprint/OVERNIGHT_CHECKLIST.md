# Overnight implementation checklist

Source of truth for the overnight (M1–M7) work. Read this first when resuming.

| Milestone | Status | Notes |
|---|---|---|
| M1 — Lobby UI (dropdown, copy, share, RC icon) | IN PROGRESS | see below |
| M2 — RC Sprint HUD | TODO | |
| M3 — Android checkpoint APK | TODO | |
| M4 — Platform multiplayer session | TODO | |
| M5 — Bubble Rain multiplayer | TODO | |
| M6 — RC Sprint multiplayer | TODO | |
| M7 — Shared AR alignment | TODO | |

## Baseline (before any change)

- `unity recompile`: 0 errors / 0 warnings.
- EditMode: **41 passed, 0 failed** (`Logs/baseline-editmode.json`).
- PlayMode: **27 passed, 2 failed** (`Logs/baseline-playmode.json`):
  - `LobbyDropdownOpensSelectsAndUpdatesIconAndName` — "Game list must open on click" (pointer-event
    simulation in the test never produced a `ClickEvent`, so the shipped ClickEvent handler never ran).
  - `RoomCodeButtonCopiesCodeToClipboard` — `GUIUtility.systemCopyBuffer` came back empty in the
    Editor PlayMode runner.
- Unity Editor already running (PID 5192, Pipeline port 7800) — all work goes through `unity ...`
  commands against that instance. **Never** start a second Editor on this project.

## M1 — Lobby and platform UI

- [x] Dropdown opens below the selector without overlapping it (`.game-list` in normal flow instead of `position: absolute; top: 62px`).
- [x] Arrow + main selector both toggle; selecting closes; outside tap closes (`OnRootPointerDown`, trickle-down on the root).
- [x] Copy uses an injectable clipboard (`ClipboardService.cs`); production uses Android JNI `ClipboardManager`, Editor fallback to `GUIUtility.systemCopyBuffer`.
- [x] Share button beside Copy opens the Android share sheet (`ShareService.cs`, `ACTION_SEND` + `Intent.createChooser`).
      Message is **room-code only** (user decision: no `arpartygame://` deep link until the manifest intent-filter ships).
- [x] RC Sprint icon redrawn (`Tools/generate_icons.py` → `Assets/_Game/UI/icon_rc_car.png`, upright, readable at 26 px).
- [x] PlayMode lobby tests reworked to drive real pointer events and injected clipboard/share fakes.

## M2 — RC Sprint landscape HUD

- [x] Steering wheel bottom-left, brake + gas pedals bottom-right (`RCCarControls.uxml/.uss`, 152 px wheel, 84×128 gas, 78×114 brake).
- [x] Top-centre speed pill (`SandboxSpeedLabel`, 24 px value + 14 px `m/s` unit) on its own full-width centred layer so it can never collide with the corner buttons on any aspect ratio.
- [x] Top corners: back / camera / reset in 52 px round buttons (`glyph-back`, `glyph-camera`, `glyph-reset`, `glyph-speed`).
- [x] Camera toggle wires `RCSprintSandbox.CycleCamera()` (Chase ↔ Roof, `RCSprintSandboxHost.CycleCamera()`).
- [x] Backdrop overlay no longer drawn in `Sandbox` (live 3D gameplay was being covered).
- [x] Landscape HUD scaling via `ApplyHudScale` (`PanelSettings.match = 1` while in landscape gameplay, restored on exit).
- [x] **RC Sprint rotates into landscape on device**: `PlayerSettings.defaultInterfaceOrientation = AutoRotation`
      (was `Portrait`, which generated `android:screenOrientation="portrait"` in the APK and blocked the runtime
      `Screen.orientation = LandscapeLeft` call). APK manifest now reports `screenOrientation=13` (`fullUser`).

## M3 — Android development checkpoint APK

- [x] Built with `unity command build run --target Android --output-path Builds/ARPartyGame_M3_Dev.apk`.
- [x] Result `Succeeded`, 0 errors, 46,323,907 bytes, development build.
- [x] Baseline `Builds/ARPartyGame.apk` left untouched.
- [x] Manifest check via `aapt2 dump xmltree`: `screenOrientation=13`, `configChanges=0x40003fff`.

## Evidence log

- `unity recompile --format json` → `"failed": false`, 0 errors / 0 warnings (before the M3 build).
- **EditMode: 41 passed / 0 failed** (final run after all HUD + orientation changes, id `ce3d021f3af14ce5a23ee9860097f5a9`).
- **PlayMode: 31 passed / 0 failed** (final run, id `0452dfa508ef484b805a1bc12bbed90e`).
  - Baseline PlayMode was 27/2; the two failures (`LobbyDropdownOpensSelectsAndUpdatesIconAndName`,
    `RoomCodeButtonCopiesCodeToClipboard`) are fixed by real pointer-event simulation and the injected clipboard.
  - Added: `ShareButtonSendsRoomCodeInviteAndCopiesWhenUnsupported`, `ShareInviteDeepLinkRoundTripsTheRoomCode`.
- Editor play-mode captures (in `Temp/UIReview/`): `m1_lobby_open.png` (lobby dropdown open, 750×1334),
  `m2_hud_screen4.png` (landscape HUD), `m2_fix_portrait.png` (portrait fallback — no more overlap).
- Camera toggle verified in play mode: `ChaseCamera` moved from `(0, 0.35, -0.55)` to `(0, 0.52, -0.20)` after `CycleCamera()`.
- APK: `C:\Redundant Projects\AR Game\ARPartyGame\Builds\ARPartyGame_M3_Dev.apk` (46,323,907 bytes, `Succeeded`,
  `buildId=build_5404fd680dda`).

## Not verified here (device-only)

- Native Android share sheet text and chooser behaviour (user will test on the phone).
- Device rotation feel, touch latency, AR camera tracking in RC Sprint.
- `arpartygame://` deep-link registration is deferred (no `intent-filter` in the manifest yet).
- Safe-area insets on a notched phone (the Editor reports a stale `Screen.safeArea` after Game View size changes).
