# ARPartyGame — Project & UI Rules (UI Toolkit Pipeline)

## Installed Plugins & Required Workflow
- **Mobbin (`mobbin_mobbin`):** Use for real shipped mobile app UI patterns & references before redesigning screens.
- **Figma (`figma_figma`):** Use to create/inspect frames, exact spacing, colors, typography, and exportable icons — extract specs directly instead of guessing from flat JPGs.
- **Unity Plugin Skills + Unity CLI (`unity`):** Always read the relevant Unity skill guide first (`create-ui`, `uitk-skill.md`, `create-xr`, `unity-cli`), compile with `unity recompile`, and verify with `unity command capture game_view`. Never make blind choices.

## UI Architecture (Mandatory for all new screens)
- **Framework:** **Unity UI Toolkit** (`UXML` + `USS` + `PanelSettings`), **NOT** procedural C# `uGUI` (`new GameObject` / `VerticalLayoutGroup`).
- **Separation of concerns:**
  - `.uxml`: Structure & semantic names only. **NO inline styles.**
  - `.uss`: Layout (Flexbox), colors, radii, borders, typography, states (`:hover`, `:active`, `:disabled`).
  - `.cs` controller: Query elements by name (`Q<Button>("...")`), bind callbacks, toggle `.hidden` / state classes.
- **Design Tokens (Exact Reference Palette):**
  - Background / Navy: `#0B1120` / `#0F172A`
  - Surface / Slate Card: `#1A2336` (border `1px rgba(148,163,184,0.16)`, radius `24px`)
  - Join Blue: `#2563EB`
  - Host Purple: `#7C3AED`
  - Scan / Highlight Cyan: `#38BDF8`
  - Ready Green: `#22C55E`
  - Waiting Amber: `#F59E0B`
  - Primary CTA / Fire Orange: `#F97316`
  - Text Primary: `#F8FAFC`
  - Text Secondary: `#94A3B8`
  - Spacing scale: `8px / 12px / 16px / 24px / 32px`
- **No clutter rules:**
  - Zero filler text, zero dev jargon (`"comes in M3"`, etc.) in player-facing UI.
  - Testing-only buttons MUST carry a small orange `TEST` pill badge.
  - Use crisp transparent PNG/SVG icon assets instead of text hacks (`v`, `>`, `●`).
- **Mandatory Visual QA Loop:**
  - Always capture Game View at portrait mobile resolution (`750×1334` or `1080×2280`) with `--source camera --overlay true` and inspect with `read_file` **side-by-side against the approved mockup** before calling any screen done.

## Orientation policy (per-game)
- **Platform shell (Home, Lobby, Scan, Results): portrait only.**
- **Bubble Rain: portrait + both landscape directions.**
- **RC Sprint: landscape only — the game enters landscape immediately on start (no portrait moment), supports left/right landscape, and portrait is blocked.**
- **Future games: choose per gameplay; default is the platform portrait policy.**
- Implemented in `ARParty.Core.GameFlow.GameOrientationPolicy`, applied by `GameManager.SetState`: gameplay states (Countdown/Playing/Fever/Sandbox) use the selected game's allowed set; every other state restores the platform portrait policy. Landscape-only games rotate to `LandscapeLeft` on entry so the screen turns immediately; afterwards auto-rotation is constrained to the allowed set.
- On rotation, held touch input MUST neutralize within one tick (see `RCCarControlsView.TryDetectRotation`), and UI Toolkit layouts must respect safe areas. Portrait captures remain the mandatory QA baseline for new screens; games that allow landscape (Bubble Rain, RC Sprint) must also be visually checked in landscape.

## RC Sprint and coding-model handoff

- Start RC Sprint tasks with Docs/RC-Sprint-Research/01-vision-and-scope.md and the relevant study.
- Project skills are in Skills/. Read the relevant SKILL.md explicitly when your coding host does not discover project skills.
- Use Docs/DeepSeek-Workflow/task-prompt.md for bounded coding assignments.
- Search Docs/ERRORS.md and Docs/ENGINEERING_NOTES.md for recurring failures. Record verified fixes and their evidence in Docs/ERRORS.md.
