# Typeset shadcn UI Port (C# GDI) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Typeset v2's Settings window, preset switcher, toast, tray icon and app icon look like the approved figcraft design.

**Architecture:** Visual-only port inside the existing GDI toolkit (`Canvas`, `Gdi`, `SettingsTheme`). Colors move to the zinc tokens. The Chronos wordmark and rail glyphs ship as SVG path data, parsed by a new pure `SvgPath` in Typeset.Core and filled with GDI paths, so no Chronos font is bundled. Behavior does not change, except that the Body/Caption preview is pinned above the scrolled cards and the header badge goes away.

**Tech Stack:** .NET 8 NativeAOT, Win32 GDI (gdi32 paths: BeginPath/PolyBezierTo/FillPath), xUnit (tests/Typeset.Core.Tests), figcraft MCP for icon exports.

**Spec:** `docs/superpowers/specs/2026-12-04-typeset-shadcn-ui-logo-design.md`. The visual reference is `docs/design/*.png` (2× exports) and `docs/design/typeset-ui.figcraft`. Where a number below and a PNG disagree, the number wins.

## Global Constraints

- Tokens (Light / Dark): background #FFFFFF / #09090B; card same; muted #F4F4F5 / #27272A; border #E4E4E7 / #27272A; foreground #09090B / #FAFAFA; muted-foreground **#6B6B74** / #A1A1AA; primary #18181B / #FAFAFA; primary-fg #FAFAFA / #18181B; ring #A1A1AA / #52525B; destructive #DC2626 / #EF4444; success #059669 / #10B981.
- Success green only for status: a switch that is on, the active preset dot in the switcher, the success toast, the dirty-bar dot. Never on buttons, borders, rail or focus.
- Radius: controls 6, cards/popovers 8, dirty bar 10. Controls 32 px tall. Card padding 16, gap 12 between a card's heading and rows.
- Type: Geist 13 body, 12 label/muted, 15 card title (sentence case, Medium), 20 page title (Medium). Only Regular and Medium are bundled: use FW_NORMAL / FW_MEDIUM, never FW_SEMIBOLD or FW_BOLD for Geist (GDI would fake-bold it). Mono stays JetBrains Mono/Consolas.
- Nothing GDI cannot draw: no blur, no gradients, no alpha shadows on in-window controls.
- Window sizes stay: Settings 860×640, header 40, rail 60; switcher 400 wide, header 44, rows 34, footer 32.
- Hover wash = the muted token, not the old 0x7F7F8C tint.
- `D:\app\Typeset` is also the user's running install (`Typeset.exe`, `typeset.ini` in the repo root): never overwrite or delete those; build and run from `v2` outputs only.
- No new font files, no new NuGet packages. `dotnet test` stays green; `dotnet build -c Release` has no new warnings.

## Review Focus

1. **High DPI (150 %, 200 %):** the wordmark and rail glyphs are scaled paths, so they must stay crisp and centered; check at 144 and 192 DPI (Task 2 test pins the scaling math).
2. **Long content under the pinned preview:** with the preview pinned, the scroll viewport is shorter; the last row must still scroll clear of the dirty bar (52 px room stays) and the scrollbar must start under the preview, not under the preset bar.
3. **Preview with a huge font size (72 pt) or 2.0 spacing:** the pinned preview must cap its height (max 3 text lines, then clip) so the cards keep at least half the viewport.
4. **Light theme contrast:** muted text #6B6B74 on #F4F4F5 is 4.8:1; disabled rows (35 % blend) must still show the label.
5. **Lost entry point:** the header badge used to open the preset switcher popup; the preset bar's select must still open it, and the tray left click must still work.

---

### Task 1: SvgPath parser (Core)

**Files:**
- Create: `v2/src/Typeset.Core/Drawing/SvgPath.cs`
- Test: `v2/tests/Typeset.Core.Tests/SvgPathTests.cs`

**Interfaces:**
- Produces: `enum SvgOp { Move, Line, Cubic, Close }`; `readonly record struct SvgSegment(SvgOp Op, double X1, double Y1, double X2, double Y2, double X, double Y)` (Move/Line use only X,Y); `static IReadOnlyList<SvgSegment> SvgPath.Parse(string d)`; `static IReadOnlyList<SvgSegment> SvgPath.Transform(IReadOnlyList<SvgSegment> path, double a, double b, double c, double d, double e, double f)` (SVG `matrix(a b c d e f)`); `static (double X, double Y, double W, double H) SvgPath.Bounds(IReadOnlyList<SvgSegment> path)` (over end points and control points).

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Parse_reads_absolute_M_L_C_Z()
{
    var p = SvgPath.Parse("M1 2L3 4C5 6 7 8 9 10Z");
    Assert.Equal(new[] { SvgOp.Move, SvgOp.Line, SvgOp.Cubic, SvgOp.Close }, p.Select(s => s.Op));
    Assert.Equal((9.0, 10.0), (p[2].X, p[2].Y));
    Assert.Equal((5.0, 6.0, 7.0, 8.0), (p[2].X1, p[2].Y1, p[2].X2, p[2].Y2));
}
[Fact] public void Parse_accepts_commas_negatives_and_implicit_repeats()
    => Assert.Equal(3, SvgPath.Parse("M0,0 L1,-2 3-4").Count); // second L pair is an implicit L
[Fact] public void Parse_rejects_unsupported_commands()
    => Assert.Throws<FormatException>(() => SvgPath.Parse("M0 0 A1 1 0 0 1 2 2"));
[Fact] public void Transform_applies_matrix()
{
    var p = SvgPath.Transform(SvgPath.Parse("M1 1"), 2, 0, 0, 3, 10, 20);
    Assert.Equal((12.0, 23.0), (p[0].X, p[0].Y));
}
[Fact] public void Bounds_cover_all_points()
    => Assert.Equal((0.0, -2.0, 3.0, 6.0), SvgPath.Bounds(SvgPath.Parse("M0 0L3 4L1 -2Z")));
```

- [ ] **Step 2:** Run `dotnet test v2/tests/Typeset.Core.Tests --filter SvgPathTests` → FAIL (type not found).
- [ ] **Step 3:** Implement `SvgPath` (namespace `Typeset.Core.Drawing`). Tokenizer over numbers (sign, decimal, exponent) and the letters M L C Z, uppercase only; any other letter → `FormatException`. Parse with `CultureInfo.InvariantCulture`.
- [ ] **Step 4:** Run the filter again → PASS; run the whole suite → PASS.
- [ ] **Step 5:** Commit `Core: SvgPath parser for embedded glyph outlines`.

### Task 2: Glyphs and the GDI path painter

**Files:**
- Create: `v2/src/Typeset.App/Ui/Glyphs.cs`
- Modify: `v2/src/Typeset.App/Ui/Gdi.cs`, `v2/src/Typeset.App/Win32/NativeMethods.cs` (BeginPath, EndPath, FillPath, StrokeAndFillPath, StrokePath, PolyBezierTo, MoveToEx already exists, LineTo, CloseFigure)
- Test: `v2/tests/Typeset.Core.Tests/SvgPathTests.cs` (add the fit test)

**Interfaces:**
- Consumes: `SvgPath` from Task 1.
- Produces:
  - `static (double Scale, double OffsetX, double OffsetY) SvgPath.Fit(double boxW, double boxH, double contentW, double contentH)`: uniform scale that fits, centered (pure, in Core).
  - `internal sealed record Glyph(IReadOnlyList<SvgSegment> Fill, IReadOnlyList<SvgSegment>? Stroke, double StrokeWidth, double Width, double Height)` in `Glyphs.cs`, with `static Glyph Glyphs.Wordmark` (84×26), `Glyphs.Pilcrow` and `Glyphs.Section` (24×24). Path data is copied verbatim from `docs/design/wordmark.svg`, `icon-body.svg` and `icon-caption.svg`, and each `<path transform="matrix(...)">` is applied with `SvgPath.Transform`. Parse once, lazily.
  - `static void Gdi.Glyph(nint dc, Glyph g, RECT box, int rgb)`: draws the glyph fitted and centered in `box`. Fill via BeginPath, segments, EndPath, FillPath with a NULL_PEN. If `Stroke` is set, also StrokePath with a geometric pen of `StrokeWidth × scale` (min 1 px), round join. Coordinates are rounded to device pixels. Use polygon fill mode WINDING, because the wordmark counters ("e", "p") are separate contours.

- [ ] **Step 1: Write the failing test** `Fit_centers_and_keeps_aspect`: `SvgPath.Fit(100, 40, 84, 26)` gives scale `40/26` and offsetX `(100 - 84*40/26)/2`, offsetY 0 (tolerance 1e-9).
- [ ] **Step 2:** Run the test → FAIL.
- [ ] **Step 3:** Implement `Fit`, then `Glyphs.cs` and `Gdi.Glyph`.
- [ ] **Step 4:** Tests PASS. Build `dotnet build v2 -c Release`, with no new warnings.
- [ ] **Step 5:** Commit `UI: Chronos glyph outlines drawn with GDI paths`.

### Task 3: Zinc tokens, radii and type

**Files:**
- Modify: `v2/src/Typeset.App/Ui/Palette.cs`, `Ui/Settings/SettingsTheme.cs`, `Ui/Settings/SettingsFonts.cs`, `Ui/Settings/Canvas.cs`

**Interfaces:**
- Produces: `SettingsTheme` keeps its property names, so pages compile unchanged. It adds `int Ring` and `int MutedFill`, and drops `BadgeBg`, `BadgeBorder`, `BadgeText` and `RailActiveBorder` (their users go in Task 4). `SettingsFonts` adds `CardTitle` (15, Medium) and `Wordmark` is not a font. `Brand`, `Badge`, `Logo` and `Rail` are removed in Task 4 together with their callers.

Token mapping (Light / Dark), applied to both `Palette` and `SettingsTheme`:

| Property | Value |
|---|---|
| Background, Panel, Panel2, Control, Paper-card | background |
| Border, Border2, SwitchOff, GhostBorder | border |
| Text, GhostText | foreground |
| Muted, Subtle, Dim, KbdText | muted-foreground |
| MutedFill (new), GhostBg, hover wash | muted |
| Accent | success |
| PrimaryBg / PrimaryText | primary / primary-fg |
| PrimaryKbdText / PrimaryKbdBorder | muted-foreground / Blend(primary, primary-fg, 0.25) |
| Danger | destructive; DangerHoverBg = Blend(background, destructive, 0.10) |
| Ring (new) | ring |
| WinHover / CloseHover | muted / destructive |
| ToastBg / ToastText / ToastBorder | card / foreground / border (the toast follows the theme now) |
| DirtyBarBg | card |

- [ ] **Step 1:** Change the tokens. `Canvas.Hover(fill)` becomes `Theme.MutedFill`. It turns into an instance method, so update its callers.
- [ ] **Step 2:** Canvas metrics:
  - `ControlHeight` = S(32).
  - `Card` radius 8, `Box` controls radius 6.
  - `Switch` track 36×20 with a 16 px knob; the off track is `Border`, the knob is background.
  - `Segment` container radius 6, padding 4, item height 24 radius 4. The active item is background on muted fill with foreground text, as in the design (not primary black).
  - `Stepper` = 24 + 54 + 24, radius 6.
  - Focus border on `TextField` = `Ring`, not Accent.
  - `CardHeading` draws sentence case with `CardTitle` in foreground at padding 16 and returns the y after it + 12.
  - `PageTitle` uses 20 Medium plus 12 muted.
- [ ] **Step 3:** In `SettingsFonts`, map every `FW_SEMIBOLD`/`FW_BOLD` Geist font to `FW_MEDIUM`. Body 13, Small 12.
- [ ] **Step 4:** Build, then run the app (`dotnet run --project v2/src/Typeset.App`). Open Settings in Light and Dark. Each control (button styles, stepper, segment, switch, select, color button) must match `docs/design/settings-body-light.png` / `-dark.png` side by side. Note any mismatches and fix them before committing.
- [ ] **Step 5:** Commit `UI: zinc tokens, radius 6/8, Geist Regular/Medium`.

### Task 4: Header wordmark, rail icons, no badge

**Files:**
- Modify: `v2/src/Typeset.App/Ui/Settings/SettingsWindow.Chrome.cs`, `Ui/Settings/SettingsFonts.cs`, `Ui/Settings/SettingsTheme.cs`

**Interfaces:**
- Consumes: `Gdi.Glyph`, `Glyphs.Wordmark/Pilcrow/Section` (Task 2); tokens (Task 3).

- [ ] **Step 1:** Header:
  - Delete `BrandTitle`, the T logo tile and `PaintBadge`.
  - Draw `Glyphs.Wordmark` in `foreground`: box height 26 at S(), left 16, vertically centered in the 40 px header.
  - Window buttons keep their place. Hover: muted, close hover destructive with white ink.
  - Delete the now-unused fonts `Brand`, `Badge`, `Logo`, `Rail` and the badge colors.
- [ ] **Step 2:** Rail:
  - Three 40×40 buttons with radius 8, stacked from top + 12 with gap 4. Settings moves up from the bottom to third place.
  - Active: muted fill with foreground ink. Inactive: ink = Blend(background, foreground, 0.6). Hover: muted fill.
  - Icons (24 px box): Body = `Glyphs.Pilcrow`, Caption = `Glyphs.Section`. Settings = a switch drawn with primitives: a rounded track 19×11 at (2.5, 6.5) with a 1.75 stroke, and a filled knob 6 px at (13, 9).
  - Delete `PaintGear` and the "Aa"/caption-lines code. Keep `PaintRailDot` for the update dot.
- [ ] **Step 3:** Run the app. The header and rail must match `settings-body-light.png` and `settings-caption-dark.png`. Check at 150 % scaling (Windows display settings, or `SetThreadDpiAwarenessContext` is already per-monitor: move the window to a 150 % monitor if available). Otherwise check that the glyph code takes its size from `S()` only.
- [ ] **Step 4:** Commit `UI: typeset wordmark in the header, Chronos rail icons, drop the preset badge`.

### Task 5: Pinned preview on Body Text and Caption & Heading

**Files:**
- Modify: `v2/src/Typeset.App/Ui/Settings/SettingsPage.cs`, `SettingsWindow.Chrome.cs` (PaintPage), `BodyPage.cs`, `CaptionPage.cs`, `PreviewCard.cs`

**Interfaces:**
- Produces: `ISettingsPage.PaintPinned(Canvas c, int top) => top` (default interface method; returns the y below what it drew). The window calls it on a non-scrolled canvas between the preset bar and the scroll viewport, and the viewport starts at its return value + S(12).

- [ ] **Step 1:** `PaintPage`:
  - Paint the pinned part first, at `bar.Bottom + S(MainGap)`, on a Canvas with origin = viewport left and no scroll.
  - Then lay out the viewport under it.
  - The scrollbar track starts at the new viewport top.
  - Clicks in the pinned area must not reach scrolled content: it is outside the viewport clip, so no extra block is needed. Confirm with a click on the preview while scrolled.
- [ ] **Step 2:** Body and Caption move `PageTitle` and the preview into `PaintPinned`. `Paint` keeps the cards (and the Caption page keeps its Table/Figure/Heading segment next to the title in the pinned part, right-aligned as in `settings-caption-dark.png`).
- [ ] **Step 3:** `PreviewCard` restyle:
  - Title "Document Preview" / "Caption Preview" in `CardTitle` sentence case.
  - Meta line joined with " · " in 12 muted, right-aligned.
  - Card padding 12 (top 10).
  - Paper radius 6, border on both themes.
  - **Cap at 3 text lines**: lines past 3 are not drawn and the last one gets "…" (Review Focus 3).
- [ ] **Step 4:** Popup letter card:
  - Copy changes to "Pick this preset with the key in the popup" (no leading "·").
  - Caps 24 px with radius 4. Mine: primary fill with primary-fg letter (not green, per Global Constraints). Used by others: 35 % dim.
- [ ] **Step 5:** Run the app.
  - Scroll the Body page: the title and preview stay put.
  - Set size 72 and spacing 2.0: the preview stays at most 3 lines high.
  - Make the draft dirty and scroll to the end: the Popup letter card clears the dirty bar.
  - Compare with `settings-body-dark-full.png`.
- [ ] **Step 6:** Commit `UI: pin the document preview above the scrolled cards`.

### Task 6: Settings page, preset bar, dirty bar and in-window toast

**Files:**
- Modify: `Ui/Settings/AppSettingsPage.cs`, `UpdateCard.cs`, `PresetBar.cs`, `SettingsWindow.Chrome.cs` (dirty bar, toast), `StyleRows.cs` (row metrics only)

- [ ] **Step 1:** Row metrics in `StyleRows` and `AppSettingsPage`:
  - Row = 6 + 32 + 6 with a 1 px border divider.
  - The switch sits at the left, then the label at 13 px, with the control right-aligned.
  - On the Settings page, Appearance rows show no leading switch, as in `settings-app-light.png`.
- [ ] **Step 2:** Version line: "Typeset v{ver} · View Changelog · Check for updates", left-aligned under the page subtitle, in 12 muted with underlined links. `UpdateCard`: drop the status dot. Title "Update Available" in Medium. Buttons: "Later" ghost, "Update to v{x}" primary.
- [ ] **Step 3:** `PresetBar`:
  - "Preset" label 12 muted.
  - The select is 32 tall with radius 6 and a chevron.
  - New / Rename are outline buttons and Delete is a ghost button. Reset (Settings page) stays destructive.
  - Clicking the select still opens the preset popup (Review Focus 5).
- [ ] **Step 4:** Dirty bar:
  - card fill + border, radius 10, height 46.
  - 6 px success dot, then "Unsaved changes" 13.
  - Save is primary with a "Ctrl S" kbd, Revert is outline with "Esc".
  - It keeps the 52 px room.
- [ ] **Step 5:** In-window toast:
  - card fill + border, radius 8, height 39.
  - 16 px status disc (success / destructive / muted-foreground) with a white check, cross or "i" drawn with `Line`, then the message 13.
- [ ] **Step 6:** Run the app. Compare with `settings-app-light.png`, `settings-app-dark-full.png`, `settings-states-light.png` and `toasts.png`. Trigger a toast by setting a popup letter, then trigger the dirty bar.
- [ ] **Step 7:** Commit `UI: settings page, preset bar, dirty bar and toast in the zinc style`.

### Task 7: Switcher popup and desktop toast

**Files:**
- Modify: `v2/src/Typeset.App/Ui/SwitcherWindow.cs`, `Ui/Toast.cs`

- [ ] **Step 1:** Switcher header:
  - Remove `Title`.
  - Draw `Glyphs.Wordmark` (box height 26, same as the Settings header) at left 16 in foreground.
  - The search box goes on the right: 200×28, radius 6, Search icon (circle + handle with `Line`), hint "Search presets", and a "/" kbd chip at the right edge. The focus border is `Ring`.
- [ ] **Step 2:** Rows:
  - Highlight = muted fill, radius 6.
  - The key cap is 20 px with radius 4 and a border.
  - The active dot is a 6 px success `Ellipse` (replace the "●" glyph and `_symbolFont`).
  - The time is in 12 muted.
- [ ] **Step 3:** Footer:
  - "Letter" chip + "activate", "/" chip + "search", "Esc" chip + "close", in 12 muted.
  - No-match copy: `$"No presets match “{_filter}”. Press Esc to clear the search."`
  - Empty copy unchanged.
- [ ] **Step 4:** `Toast.cs` (desktop toast): follow the theme (`Palette.For(dark)`).
  - card + border, radius 8, with the same 16 px status disc as Task 6.
  - Text 13 Geist Regular.
  - Delete `Palette.Toast*` constants that end up unused.
- [ ] **Step 5:** Run the app.
  - Open the switcher with Win+Shift+Z (or the configured shortcut).
  - Type "/" plus text, then a non-matching query.
  - Compare with `switcher.png`.
  - Run Format Text with Word closed to see the error toast.
- [ ] **Step 6:** Commit `UI: switcher and desktop toast in the zinc style`.

### Task 8: App and tray icon

**Files:**
- Create: `v2/scripts/make-icon.ps1`, `assets/icon/` (PNG sources)
- Modify: `assets/typeset.ico`, `assets/typeset.svg`, `assets/typeset-512.png`

- [ ] **Step 1:** From `docs/design/typeset-ui.figcraft` (figcraft MCP), export the Logo set to `assets/icon/`:
  - `Style=Filled, Tile=Dark` (id 8) at 256, 64, 48 and 32 px.
  - `Style=Tray, Tile=Dark` (id 36) at 24, 20 and 16 px.
  - Also export id 8 at 512 as `assets/typeset-512.png` and as SVG to `assets/typeset.svg`.
- [ ] **Step 2:** `make-icon.ps1 -Source assets/icon -Out assets/typeset.ico`:
  - Writes an ICONDIR with one PNG-compressed entry per file, sorted by size.
  - Byte layout: ICONDIR `0,1,count` as UInt16 LE. Then 16-byte entries `w,h(0=256),0,0,planes=1,bpp=32,size,offset`. Then the PNG bytes.
  - Prints the sizes it packed.
- [ ] **Step 3:** Run the script.
  - Build Release and check the exe icon in Explorer (large icons) and the tray icon at 100 % and 150 %. The tray must show the thick Tray "t", not a blur.
  - Note that `TrayIcon` loads `SM_CXSMICON`, which picks the 16/20/24 entries.
- [ ] **Step 4:** Commit `Icon: Chronos "t" app icon, Tray variant for small sizes`.

### Task 9: Final pass

- [ ] **Step 1:** `dotnet test v2` → all pass. `dotnet build v2 -c Release` → no new warnings. `scripts/publish.ps1` runs (NativeAOT), and `scripts/measure-memory.ps1` stays within the existing budget in `PROGRESS.md`.
- [ ] **Step 2:**
  - Grep `v2/src` for leftover hex colors outside `Palette.cs`/`SettingsTheme.cs` (`0x[0-9A-F]{6}`), FW_SEMIBOLD/FW_BOLD on Geist, and "ACTIVE:".
  - Fix any real leftovers. The paper (#FFFFFF) and preview text color are allowed.
- [ ] **Step 3:** Add a "Changed" entry for the new look to the changelog and update the README screenshot if it shows the UI. Commit `Docs: new look`.
