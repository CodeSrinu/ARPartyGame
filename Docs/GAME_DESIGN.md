# AR Party Game Suite — Game Design & Architecture (`v1.0`)

> **Status:** Spec locked for MVP (`Game 1: AR Bubble Rain`) — pre-Unity scaffold  
> **Workspace:** `c:\Redundant Projects\AR Game`  
> **Platform roadmap & game tracker:** See [ROADMAP.md](ROADMAP.md)  
> **Primary Target (v1):** Android (building from Windows) — iOS added later via macOS/cloud build  

---

## 1. Vision

A **local multiplayer AR party-game suite** where friends physically in the same room join a match on their phones using a short room code and play fast, chaotic, 60–90 second mini-games overlaid on the real room.

Instead of building one fragile mega-game or expensive 3D room-scanning pipeline, we build a **small, reusable AR multiplayer core** once and layer focused mini-games on top:

| Order | Mini-Game | Status |
|---|---|---|
| **Game 1** | **Bubble Rain** (shared mid-air AR target shooter) | **MVP — build first** |
| **Game 2** | **Treasure Hunt** (auto-spawned floor/surface relics + hot/cold radar + quick unlock tasks) | Parked until Game 1 is fun in a real room |
| **Game 3** | **Hot Bomb / Defuse** or **Zone Control** | Future ideas reusing the same origin & lobby |

---

## 2. Honest Technical Constraints (Design Around Reality)

These constraints come from real mobile AR limits and shape our design decisions directly:

1. **No raw room mesh recording or Gaussian splats in v1.**
   - Clean 3D meshing (`ARMeshManager`) works reliably on LiDAR devices, not standard Android phones.
   - 3D Gaussian Splatting requires slow cloud GPU training or heavy on-device compute, has zero built-in colliders, and adds tens of MBs per room. It's redundant when players are physically standing in the real room looking through live cameras.
2. **Short rounds beat tracking drift.**
   - 60–90 second matches finish before AR tracking drifts significantly, and players re-align naturally between games.
3. **One shared origin (`ISharedOriginProvider`).**
   - Without a common `(0, 0, 0)` reference, every phone disagrees on where objects sit.
   - **v1:** Shared image/QR marker (`ARTrackedImageManager`) — fast, free, offline, reliable.
   - **Future upgrade:** Swap in ARCore Cloud Anchors behind the same interface without rewriting mini-game logic.
4. **Generous hitboxes & spatial audio.**
   - Slight alignment drift between two phones is normal. Slightly oversized targets + clear sound/haptic feedback keep hits feeling fair and keep players reacting to each other instead of staring silently at screens.

---

## 3. Game 1 Spec: *AR Bubble Rain*

### Core Concept
Bubbles spawn in mid-air above the shared room origin and drift downward like rain. Everyone holds their phone like a blaster, aims at bubbles in the real room, and taps to pop them for points before their friends do.

### Player Flow
1. **Enter Display Name** (local, no accounts/login).
2. **Host or Join** using a short room code.
3. **Scan Shared Marker** (1 second — locks `(0, 0, 0)` and floor height on every phone; shows green checkmark when aligned).
4. **Lobby Ready Check** (host taps **Start** when players are aligned).
5. **90-Second Match** (live camera feed, reticle, falling bubbles, mini leaderboard).
6. **Results & Winner Screen** (final scores, crown icon, one-tap **Rematch** or **Back to Lobby**).

### Controls
- **Aim:** Move phone physically (AR camera center reticle).
- **Shoot:** Tap screen (or hold briefly if Rapid/Wide power-up is active).
- **Hit Detection:** Center-screen raycast / spherecast against bubble colliders (generous radius to absorb minor AR drift).
- **No on-screen joysticks or complex menus during play.**

### Bubble Types

| Type | Visual | Points / Effect | Spawn Rate | Purpose |
|---|---|---|---|---|
| **Normal** | Bright translucent blue/cyan | **+1 pt** | High | Steady flow & combo building |
| **Golden** | Metallic gold shimmer, faster fall | **+5 pts** | Low | High-value scramble moments |
| **Hazard (Red)** | Dark red, subtle pulsing outline | **−3 pts + 2s blaster jam** | Medium-Low | Punishes blind spam-tapping |
| **Power-Up: Wide Blast** | Purple ring glow | 5s larger blast radius (multi-pop nearby bubbles) | Rare | Big comeback swings |
| **Power-Up: Freeze** | Ice-white/cyan crystal | 3s slows all falling bubbles for everyone | Rare | Chaotic crowd moments |

### Match Pacing (90 Seconds)
- **0:00 – 0:30 (Warm-up):** Mostly normal bubbles, occasional golden, slow gentle sway.
- **0:30 – 1:15 (Escalation):** Faster spawns, more sway, hazard bubbles mixed in, rare power-ups.
- **1:15 – 1:30 (Fever Rain):** **2x points**, dense bubble shower, faster upbeat audio, clear on-screen/audio warning.

### Scoring, Combos & Juice
- **Combo Multiplier:** Consecutive non-hazard pops increase multiplier (`x1` → `x2` → `x3` → `x4` cap). Missing a shot, hitting a hazard, or waiting > 3s resets combo.
- **Audio:** Pop pitch rises with combo count; distinct chime for Golden, buzzer for Hazard, siren/beat shift for Fever Rain.
- **Haptics:** Short crisp pulse on pop; heavier double-buzz on Hazard jam.
- **VFX:** Colored pop burst particles, blaster muzzle/splash line from camera bottom to hit point, floating `+5` / `x3` world-space popup text.
- **UI:** Minimal HUD — timer top-center, own score + combo bottom-left, compact top-3 leaderboard top-right, red jam overlay when jammed.

### Future Variant (Same Codebase)
- **Co-op Mode:** Shared room lives (e.g., 5–10 hearts). Every normal/golden bubble that hits the floor costs 1 life; survive 90 seconds or beat high score together.

---

## 4. Explicitly Out of Scope for v1

- Player-vs-player shooting / laser-tag hit detection
- Accounts, cloud saves, cosmetics, shops, ads, or monetization
- On-device or cloud 3D room recording / Gaussian splats
- ARCore Cloud Anchors (marker first; upgrade later)
- Treasure Hunt (`Game 2`) implementation
- Direct iOS compilation (requires macOS / cloud build pipeline)

---

## 5. Technical Architecture

### Stack Decisions
| Layer | Package / Choice | Reason |
|---|---|---|
| **Engine** | Unity (latest installed LTS / Unity 6) + **URP** | Best mobile AR performance & shader tooling |
| **AR** | `com.unity.xr.arfoundation` + `com.unity.xr.arcore` | Camera feed, motion tracking, `ARTrackedImageManager` (marker origin), later `ARPlaneManager` for Game 2 |
| **Networking** | `com.unity.netcode.gameobjects` (**NGO**) | Casual local social game with no rollback prediction needed; much simpler than Unity Netcode (ECS/ghosts) |
| **Matchmaking** | Unity Multiplayer Services (Sessions / Relay) | Short room codes across local Wi-Fi or mobile data with zero dedicated server hosting |
| **Input** | `com.unity.inputsystem` | Touch / tap input (modern Unity default) |
| **UI** | `com.unity.ugui` (TextMeshPro) | Lightweight, reliable mobile HUD & lobby screens |

> **Netcode Decision Record:** Using **NGO (listen-server host authority)** because a trusted 2–6 player party game doesn't need rollback prediction or dedicated servers, and the host must be the single authority confirming bubble pops so two players can never double-score the same target.

### Authority & Sync Flow

```mermaid
sequenceDiagram
    participant Host as Host Phone (Authority)
    participant Client as Friend Phone
    Note over Host,Client: Both aligned to shared marker origin (0,0,0)
    Host->>Client: SpawnBubble(id, offsetXZ, startY, type, speed, swaySeed)
    Note over Host,Client: Both simulate fall locally from shared origin
    Client->>Host: RequestPopBubbleRpc(id)
    alt Bubble still alive
        Host->>Host: Mark popped, update score & combo
        Host->>Client: ConfirmPopRpc(id, winnerClientId, scoreDelta, newScore, newCombo)
        Note over Host,Client: Both play pop VFX, SFX, floating text
    else Already popped
        Host-->>Client: (Ignore — prevents double score)
    end
```

### Compact Network Messages
- **Host → All (`SpawnBubble`):** `ushort id`, `Vector2 offsetXZ` (meters from origin), `float startY`, `byte type`, `float fallSpeed`, `uint swaySeed`
- **Client → Host (`RequestPopBubbleRpc`):** `ushort id`, `byte hitFlags` (e.g., wide blast radius)
- **Host → All (`ConfirmPopRpc`):** `ushort id`, `ulong winnerClientId`, `short scoreDelta`, `int newScore`, `byte newCombo`
- **Synced Game State (`NetworkVariable`):** `MatchState` (`Lobby`, `Aligning`, `Countdown`, `Playing`, `Fever`, `Results`), `float timeRemaining`, player roster (name + score + aligned flag)

### Why This Scales Cleanly
- **Shared Core (`Assets/_Game/Core/`):** Does not know what a bubble or treasure is. Handles room-code sessions, player list, marker alignment (`ISharedOriginProvider`), match state machine, audio/haptics helper, and scene/HUD shell.
- **Pluggable Mini-Games (`Assets/_Game/Games/<GameName>/`):** Each mini-game implements a simple controller hooked to the shared origin transform and match timer.

### Planned Folder Structure
```text
Assets/
└── _Game/
    ├── Core/
    │   ├── AR/              # ISharedOriginProvider, MarkerOriginProvider (future: CloudAnchorOriginProvider)
    │   ├── Networking/      # SessionManager (room codes), PlayerRoster, MatchStateController
    │   ├── Feedback/        # Haptics, SFX helper, floating text pool
    │   └── UI/              # Name entry, Lobby, Alignment guide, Results/Rematch
    ├── Games/
    │   ├── BubbleRain/
    │   │   ├── Scripts/     # BubbleSpawner, BubbleEntity, BubbleBlaster, BubbleScoreService
    │   │   ├── Prefabs/     # Normal, Golden, Hazard, PowerUp bubbles + pop VFX
    │   │   └── Data/        # BubbleRainConfig (ScriptableObject for pacing & tuning)
    │   └── TreasureHunt/    # (Future Game 2 — placeholder)
    └── Scenes/
        ├── Bootstrap.unity
        ├── Lobby.unity
        └── BubbleRain.unity
```

---

## 6. Build Milestones (Vertical Slice First)

1. **M0 — Project Scaffold:** Confirm Unity version, Android Build Support, auth/license; create URP project with AR Foundation, ARCore, NGO, Multiplayer Services, Input System, and local git repo.
2. **M1 — Solo AR Prototype (No Networking):** Point camera, spawn test bubbles in front of you, tap to pop with particles/sound/combo/timer. Verify feel on one Android phone.
3. **M2 — Room-Code Multiplayer:** Host/Join flow with short room code, synced `MatchState`, networked spawn + pop confirmation (`RequestPopBubbleRpc` / `ConfirmPopRpc`), live leaderboard.
4. **M3 — Shared Marker Alignment:** Print/display reference marker image, wire `MarkerOriginProvider` so two phones see bubbles in the exact same physical space.
5. **M4 — Juice & Game Rules:** Add Golden/Hazard/Power-Up bubbles, Fever Rain phase, blaster jam state, haptics, pitch-rising pop SFX, floating score popups, Winner/Rematch flow.
6. **M5 — Real-Room Playtest (2+ Phones):** Test tracking drift, spawn radius/height in a normal bedroom/living room, readability in daylight vs indoor light, and tune `BubbleRainConfig`.

---

## 7. Open Decisions / Notes for Later

- **Marker image choice:** Pick a high-contrast, non-symmetrical image (no glossy glare) — physical card or secondary phone screen. Test size (e.g., 15–20 cm wide) for fast lock.
- **Play-zone radius:** Start with bubbles spawning in a ~`2.5 m` radius, `2.2 m–2.8 m` above the marker, tunable in `BubbleRainConfig`.
- **Cloud Anchors upgrade:** Only add after M5 playtesting if carrying/displaying a marker feels annoying.
- **Game 2 (`Treasure Hunt`) carry-over:** Reuses `Core/AR` + `Core/Networking` + adds `ARPlaneManager` to pick spread-out floor/table spots relative to the shared origin, with hot/cold proximity radar and quick unlock tasks.
