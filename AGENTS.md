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
