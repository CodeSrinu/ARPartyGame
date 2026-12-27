# ARPartyGame — Engineering Notes, Fixes & Decisions Log

A persistent feedback loop so any future session or model avoids repeating mistakes and keeps key architecture decisions visible.

---

## 1. Mistakes Hit & Exact Fixes

| Area | Mistake / Failure | Exact Fix |
|---|---|---|
| **Unity 6 + ARCore Depth** | `CheckDepthSurfaceCollisions()` sampled `XRCpuImage` using `(vp.x, 1 - vp.y)` directly in portrait mode. ARCore's depth buffer is **landscape sensor orientation**, so bubbles read wrong pixels and popped in **mid-air**. | **Removed raw unrotated depth pop checks.** Use **Pre-Game `ARPlaneManager` scan + locked `MeshCollider`s** for rock-solid floor/table/wall pops. Keep `AROcclusionManager` strictly for **visual occlusion**. *(If re-adding depth pop later, transform UVs with `ARCameraFrameEventArgs.displayMatrix.transpose` + 3-frame median filter.)* |
| **AROcclusionManager API (Unity 6.7)** | Assigned `occlusion.environmentDepthTemporalSmoothingEnabled = true;` → `CS0200` read-only property → booted Editor into **Safe Mode**. | Removed assignment; only set writable `requestedEnvironmentDepthMode` (`EnvironmentDepthMode.Medium` or `Fastest`). |
| **uGUI Layout Squishing / Overlap (`AddVerticalLayout`)** | `LobbyHeader` stretched vertically (`flexibleHeight` defaulted to `-1`); `Join Room` / `Host Room` tiles shrunk when `childControlWidth = false`. On Home v3, `AddVerticalLayout(homeCenter, ...)` set **`childControlHeight = false`**, so `VerticalLayoutGroup` used default `100px` heights and **`TilesRow` (290px) overlapped `Player 1` AND `Room code to join...`**! | Use explicit `VerticalLayoutGroup` with `childControlWidth = true; childControlHeight = true; childForceExpandWidth = true; childForceExpandHeight = false;` and set explicit `minHeight`, `preferredHeight`, and `flexibleHeight = 0f` on every row/input/button! Always visually inspect captures at `750×1334` / phone portrait. |
| **AddLayoutElement Overload** | Called `AddLayoutElement(..., flexibleHeight: 1f)` → `CS1739` compile error. | `AddLayoutElement` only takes `preferredWidth`, `minWidth`, `preferredHeight`, `minHeight`, `flexibleWidth`. Set `.GetComponent<LayoutElement>().flexibleHeight = 1f` separately if needed. |
| **Unity CLI Screenshot Capture** | `unity command capture game_view --source screen` in Edit Mode returned the exact same stale frame (`31626` bytes) at `1280×720`. | Use `--source camera --overlay true --width 750 --height 1334` for reliable portrait renders of camera + Screen Space Overlay UI. |
| **Unity CLI `BuildPlayer`** | Calling `BuildPipeline.BuildPlayer` synchronously inside `script eval` cancelled in 24.9s (`Callback unregistration failed`). Scheduling via `EditorApplication.delayCall` didn't fire when Editor was unfocused. | Run `BuildPipeline.BuildPlayer` directly inside a long-running background `script eval` (`--timeout 3600`), writing progress/result to `Temp/apk_build_result.txt`, and verify `bee_backend`/`clang++` started after ~45s. |
| **Unity CLI `script eval` Quoting** | Inline PowerShell `--code` strings with quotes failed; mixing positional code + flags returned `INVALID_COMMAND_ARGS`. | Always save C# snippets to a scratch `.cs` file and pass `--file <path>`. |
| **Networking Package Bloat** | `com.unity.netcode.gameobjects` **3.3.1** pulled in Entities/Burst and caused ~2.5-hour Android IL2CPP builds on this 2-core laptop. | Removed NGO 3.3.1. Keep `com.unity.services.multiplayer` (`2.6.0`) and plug room codes / lightweight state sync through `IMultiplayerSessionBridge.cs`. |
| **Studio / Package Branding** | Initial project used `com.codesrinu.arpartygame`. | Renamed to **Redundant Studios** / **`com.redundantstudios.arpartygame`** (Android & iOS). Uninstalled old `com.codesrinu.arpartygame` from test phone. |
| **ADB Daemon Glitch on Windows** | `adb.exe` on default port `5037` hung with `could not read ok from ADB Server`. | Pass `-P 5038` to `adb.exe` to start a clean server on port `5038`. *(If `devices` is still empty, check USB cable / MTP / USB Debugging popup on phone.)* |
| **Voice / Tool Capability Denial (Nano Banana)** | The voice layer repeatedly claimed it had no access to **Nano Banana** or image generation tools even though the built-in `image-generator` subagent (powered by Nano Banana) was actively available and had already generated mockups in this same session. | **Solution:** Never guess capabilities from memory — check the active subagent list first. Google Antigravity natively includes the **`image-generator`** subagent (powered by Nano Banana) to generate/edit UI mockups, icons, and assets directly via `invoke_subagent(TypeName="image-generator", ...)`. Always use it directly when the user requests image mockups. |
| **Missing Visual Room Tracking on Phone** | `ARPlaneManager` was added without assigning `planePrefab` (or `ARPointCloudManager`), so tracking ran silently in memory with zero visible grid, boundary, or feature dots. | Created custom URP world-space shader `ARScanGrid.shader` (animated cyan floor grid + purple vertical wall grid + pulse wave), auto-built `ARTrackedPlane.prefab` (`ARPlaneMeshVisualizer` + `MeshCollider` + `LineRenderer` border), and added `ARPointCloudManager` feature-point dots during the scan phase. Wire both prefabs in `PlatformSceneBuilder.cs`. |
| **Scan Grids Still Visible During Gameplay** | `LockScan()` disabled `MeshRenderer`/`LineRenderer` but left `ARPlaneMeshVisualizer` enabled, so Unity re-enabled the scan visuals on the next frame! | Always disable `ARPlaneMeshVisualizer.enabled = false` (and `ARPointCloudParticleVisualizer` + `pc.gameObject.SetActive(false)`) inside `LockScan()` and `ClearPlanes()`, keeping only `MeshCollider`s active. |

---

## 2. Key Architecture Decisions & Reminders

### Host-Scans-For-Everyone (IMPORTANT — Surface in In-Game UI!)
- **Decision:** In multiplayer rooms, the **Host** (ideally the phone with the best camera / LiDAR sensor) runs a short pre-game room scan (`ARPlaneManager`, or `ARMeshManager` on iPhone Pro LiDAR).
- **Network payload:** Tiny! Send only **static plane/box bounds** relative to the `SharedOrigin` (a few hundred bytes — *never* raw video or heavy 3D splats).
- **Guest benefits:** Every guest phone spawns invisible colliders + depth-writing occlusion boxes (`ColorMask 0`, `ZWrite On`) at those exact shared coordinates — giving identical bubble pops and clean wall/table occlusion even on mid-range phones without LiDAR or ARCore Depth.
- **UI Reminder (DO NOT FORGET):** Display a clear tip inside the **Align / Scan screen and Lobby info**:
  > *"Tip: Have the device with the best camera / LiDAR host & scan the room once so everyone else plays smoothly."*
- **Hardware Reality Caveat:** Even with host scanning, every participating phone still needs basic **ARCore / ARKit** 6-DoF tracking (camera + calibrated IMU) to know its own position relative to the shared marker.

### Current Project Baseline
- **Unity:** `6000.7.1f1` (URP Mobile), Android + iOS compatible.
- **Package:** `com.redundantstudios.arpartygame` (**Redundant Studios**).
- **Primary Scene:** `Assets/_Game/Scenes/Platform.unity`.
- **Audio:** 6 custom 44.1kHz WAVs in `Assets/_Game/Audio/` auto-wired into `FeedbackService` (`ui_click`, `bubble_pop_1`, `bubble_pop_2`, `ground_splash`, `golden_chime`, `hazard_buzzer`).
- **Build Policy:** Do **NOT** run Android APK builds unless the user explicitly requests one — verify in Editor first.
