# AR Party Game Platform — Roadmap & Game Tracker

> **Purpose:** Single living tracker for every game idea, platform feature, and future upgrade so nothing gets forgotten.  
> **Active game spec:** See [GAME_DESIGN.md](GAME_DESIGN.md) for full `Bubble Rain` rules and technical architecture.

Status tags: `[Active MVP]` · `[Planned]` · `[Idea]` · `[Experimental]` · `[Done]`

---

## 1. Mini-Game Tracker

### Game 1: **Bubble Rain** — `[Active MVP]`
- **Core Idea:** Bubbles spawn in mid-air above the shared room origin and fall like rain. Everyone holds their phone like a blaster and taps to pop them before friends do.
- **Why First:** Simplest possible multiplayer AR loop — no floor hiding spots, tiny network payloads, instant fun in a real room.
- **Planned Features (v1):**
  - Normal (`+1`), Golden (`+5`), Hazard (`-3` + 2s blaster jam), Wide Blast & Freeze power-ups
  - 90s match pacing with 15s **Fever Rain** (`2x` points)
  - Combo multiplier (`x1`–`x4`), pitch-rising pop SFX, haptics, burst VFX, floating score text
  - Live mini-leaderboard, winner screen, one-tap rematch
- **Future Variant (v1.x):** Co-op mode with shared room lives (don't let bubbles hit the floor).
- **Reuses:** `Core/AR` (`ISharedOriginProvider`), `Core/Networking` (room codes, host authority, roster), `Core/Feedback`.
- **New Tech Needed:** Mid-air spawner, center-screen raycast/spherecast blaster, `BubbleRainConfig` ScriptableObject.

---

### Game 2: **Treasure Hunt** — `[Planned]`
- **Core Idea:** The *app itself* automatically spawns 3–5 virtual relics/chests around the room (no human "hider" player — everyone plays together). Players physically walk around searching and complete quick tasks to unlock each treasure.
- **Key Mechanics to Keep:**
  - Auto-placement on detected flat surfaces (floor/tables) relative to the shared marker origin
  - Hot/cold proximity radar + audio beep (so treasures stay "cloaked" until you walk close and can't all be tapped from the doorway)
  - Quick 3–5 second unlock tasks / mini-puzzles when found
- **Known Limit to Design Around:** Auto-placement works on open surfaces the camera scanned, not inside closed drawers or behind pillows.
- **Reuses:** `Core/AR` shared origin, `Core/Networking` room codes & scoring, `Core/Feedback`.
- **New Tech Needed:** `ARPlaneManager` quick room sweep, minimum-distance random surface spot picker, proximity radar HUD.

---

### Game 3: **Hot Bomb / Defuse** — `[Idea]`
- **Core Idea:** A ticking AR bomb appears in the center of the room. Players race together (or take turns) to find hidden digit clues placed around the space and enter the defuse code before time runs out.
- **Reuses:** Shared origin, surface/mid-air spawning, match timer, cooperative RPC input.

---

### Game 4: **Zone Control** — `[Idea]`
- **Core Idea:** Glowing virtual zones appear on the real floor. Players physically walk into zones to earn points and push/steal control from friends.
- **Reuses:** Shared origin, floor height, player position tracking synced over NGO.

---

### Game 5: **AR Laser Tag / Player Tag** *(Light War AR inspiration)* — `[Idea]`
- **Core Idea:** Fast face-to-face physical arena mode where players tag opponents directly with virtual blasters, power drops, and shields.
- **Why Later:** Real-world player detection/occlusion and fair hit registration across phones are much harder than target-based games.

---

### Side Concept: **Capture-My-Room Vault (Remote 3D / Gaussian Splats)** — `[Experimental]`
- **Core Idea:** One player pre-captures their room (with an external scanning app like Polycam / KIRI Engine / Scaniverse) and exports a compressed `.spz` Gaussian splat. Friends in **different houses** explore that photorealistic 3D room together to find clues.
- **Why Parked:** Not live AR, slow capture pipeline, no built-in colliders, large mobile file sizes (`org.nesnausk.gaussian-splatting` requires Vulkan/Metal + aggressive pruning). Keep separate from the same-room party suite unless we decide to explore remote 3D later.

---

## 2. Platform Roadmap (Shared Tech & Future Upgrades)

### Phase 1 — Foundation (`Now`)
- [ ] Local Unity project scaffold (URP, Android target, Git)
- [ ] `Core/Networking`: NGO + Unity Multiplayer Services (host/join by short room code)
- [ ] `Core/AR`: `ISharedOriginProvider` interface + `MarkerOriginProvider` (shared image/QR marker)
- [ ] `Core/UI`: Display name entry, Lobby, Alignment guide, Results/Rematch shell
- [ ] `Core/Feedback`: Haptics, pitch-scaled SFX helper, floating world-space popup pool
- [ ] Ship & playtest **Game 1: Bubble Rain** on 2+ real Android phones

### Phase 2 — Second Game & Better Room Interaction
- [ ] Add `ARPlaneManager` sweep & surface picker helper to `Core/AR`
- [ ] Build **Game 2: Treasure Hunt** plugged into the same Lobby/Game Selector
- [ ] Add **Mini-Game Picker** in the Lobby (host chooses next game between rounds without re-entering codes)
- [ ] Playtest lighting, indoor vs outdoor readability, and battery/heat on mid-range Android phones

### Phase 3 — Frictionless Alignment & Cross-Platform
- [ ] Prototype `CloudAnchorOriginProvider` (ARCore Cloud Anchors) behind `ISharedOriginProvider` so players don't need a printed/phone marker
- [ ] Compare Cloud Anchor lock speed & reliability in plain rooms vs marker fallback (keep marker as backup!)
- [ ] Add **iOS support** (ARKit + macOS/cloud build pipeline) for true cross-platform parties
- [ ] Test **Co-op / Team modes** across games

### Phase 4 — Polish, Social & Growth *(Only after games are genuinely fun)*
- [ ] Better audio cues, spatial sound, countdown voiceovers, party-ready UI polish
- [ ] Optional simple progression / local stats (wins per session, high scores)
- [ ] Consider **Parallel Rooms Escape** (remote cooperative AR where friends play simultaneously in their own rooms without needing room alignment)
- [ ] Evaluate monetization / store release (Android Play Store first) only after retention testing with real friend groups

---

## 3. Parked / Rejected for v1 (Why)

| Idea | Decision | Reason |
|---|---|---|
| In-app live 3D room recording | Cut for v1 | Too slow/heavy on standard phones; Android lacks clean native LiDAR room meshing |
| On-device Gaussian Splatting | Cut for v1 | High compute, battery/heat drain, no colliders, redundant for same-room live AR |
| Dedicated servers | Not needed yet | Trusted 2–6 player local sessions work cleanly with listen-server NGO + Relay |
| Player-vs-player shooting first | Deferred | Hit detection/occlusion between moving people is much harder than mid-air targets |

---

## 4. Template: Add a New Game Idea

Copy this block under **Section 1** whenever a new idea comes up:

```markdown
### Game X: **<Name>** — `[Idea]`
- **Core Idea:** 1–2 sentences on what players actually do.
- **Win Condition / Round Length:** e.g., 90s, highest score wins.
- **Why It's Fun in a Real Room:** What gets people moving, shouting, or laughing.
- **Reuses:** Which `Core/` modules already cover it.
- **New Tech Needed:** Any AR/networking piece we don't have yet.
- **Risks / Catches:** Honest downside or hard edge case.
```
