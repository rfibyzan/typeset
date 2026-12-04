# Typeset shadcn UI + Chronos "t" Logo (figcraft) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A figcraft design file with the new "t" logo variations and the Typeset UI redrawn in neutral shadcn (zinc) style, light and dark.

**Architecture:** One `.figcraft` file, one page per deliverable (Logo, Foundations, Settings, Switcher & Toast). Colors are figcraft variables in a `Theme` collection with `Light`/`Dark` modes; repeated UI are components with variants, screens use instances only.

**Tech Stack:** figcraft MCP (headless), fonts Chronos Serif (Filled/Stroked/Hatched) and Geist (installed).

**Spec:** `docs/superpowers/specs/2026-12-04-typeset-shadcn-ui-logo-design.md`

## Global Constraints

- File: `D:\app\Typeset\docs\design\typeset-ui.figcraft`; PNG exports in `D:\app\Typeset\docs\design\`.
- Colors only from the spec's token table, bound to variables, never raw hex on screens.
- Radius: controls 6, cards/popovers 8, window 10. Controls 32 tall. Card padding 16, row gap 12.
- Type: Geist 13 body, 12 label/muted, 15 section title, 20 page title.
- Emerald (success) only for status and a switch that is on.
- Nothing GDI cannot draw: no blur, no glass, no gradients on UI; shadow only on popovers/toasts (0 4 12 #0000001F).
- Settings window 860×640, header 40, rail 60; switcher 400 wide, rows 34.
- All copy taken from the current app strings (e.g. "Body Text", "Caption & Heading", "Unsaved changes", "Update Available").

## Review Focus

1. Logo at 16 px: Stroked and Hatched may disappear; the 16 px row must be judged from a 1× export, not the zoomed canvas.
2. Light mode: muted-foreground #71717A on #F4F4F5 must still pass 4.5:1; check with design.audit.
3. Long preset names in the preset bar and switcher must truncate, not overflow; one instance gets a 40-char name.
4. Disabled rows (toggle off, opacity 0.35) must stay legible enough to read the label.
5. Dirty bar and toast must not cover the last row of content; place them on a screen with content to the bottom.

---

### Task 1: Logo page

**Files:** Create `docs/design/typeset-ui.figcraft` (page `Logo`), export `docs/design/logo-variations.png`

- [ ] **Step 1:** Make text `t` in Chronos Serif Filled, Stroked, Hatched, plus "Filled + Stroked" (Stroked copy offset 6% right/down behind Filled, muted color).
- [ ] **Step 2:** Make each one a component `Logo/Style=<Filled|Stroked|Hatched|Echo>, Tile=<Dark|Light|None>` on a 512 tile (radius 112, the current app icon's ratio), glyph optically centered (center the glyph bounds, not the text box).
- [ ] **Step 3:** Size test row: instances at 512, 64, 32, 16 for every style on dark and light tiles.
- [ ] **Step 4:** Screenshot the page and export the 16/32 row at 1×; verify each glyph is visible and centered.
- [ ] **Step 5:** Save the file; show the user and get the pick for app icon + tray.

### Task 2: Foundations (tokens + components)

**Files:** Modify `typeset-ui.figcraft` (page `Foundations`)

- [ ] **Step 1:** Variable collection `Theme`, modes `Light`/`Dark`, every token from the spec table.
- [ ] **Step 2:** Components with variants: Button (Primary/Secondary/Outline/Ghost/Destructive, optional kbd), Input, Select, Switch (On/Off), Segmented (2–4 items), Badge, Kbd, Card (title + body slot), Toast (Success/Error/Info), Popover, DirtyBar, RailButton (Default/Active/Hover), plus Lucide-style icons for the rail (type, captions, settings).
- [ ] **Step 3:** Verify: screenshot the page in both modes; `design.audit` on the page has no error-level findings.
- [ ] **Step 4:** Save.

### Task 3: Settings screens

**Files:** Modify `typeset-ui.figcraft` (page `Settings`), export `docs/design/settings-*.png`

- [ ] **Step 1:** Frame 860×640 Dark: header (logo + "Typeset" + active preset badge + window buttons), rail, preset bar, Body Text page content in cards, with real rows from `StyleRows.cs` (Font & Size, Font Style, Color, Spacing & Alignment) and the preview card.
- [ ] **Step 2:** Same window for Caption & Heading (Table/Figure/Heading segmented, previews) and Settings (Global Keyboard Shortcuts, Theme, Preset Backup, Update Available card, Always on Top).
- [ ] **Step 3:** One Body Text state with Unsaved changes dirty bar and a 40-char preset name; one with a disabled row.
- [ ] **Step 4:** Duplicate all frames in Light mode (variable mode switch, not recolor).
- [ ] **Step 5:** Verify: screenshots of every frame; `design.audit` on the page with no errors; contrast of muted text in Light passes.
- [ ] **Step 6:** Export PNGs at 1× and save.

### Task 4: Switcher & Toast

**Files:** Modify `typeset-ui.figcraft` (page `Switcher & Toast`), export `docs/design/switcher-*.png`

- [ ] **Step 1:** Switcher 400 wide: search header 44, rows 34 (active row highlighted, kbd hint), footer 32; states: list, no match ("No matching presets"), empty ("No presets yet. Create one in Settings.").
- [ ] **Step 2:** Toasts: Success/Error/Info with real messages ("Shortcut updated", "Export failed.").
- [ ] **Step 3:** Light and Dark; verify screenshots, export, save.
- [ ] **Step 4:** Final: `design.audit` on the whole document; commit `docs/design/` and the spec/plan when the user asks.
