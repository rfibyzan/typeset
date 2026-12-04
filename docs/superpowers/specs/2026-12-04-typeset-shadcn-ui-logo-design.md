# Typeset UI shadcn-style + logo "t" Chronos (figcraft design)

## Why
The current UI feels uncomfortable, and the logo (green brackets plus a T built from boxes) is
too busy. The goal is a simple, elegant look.

## Scope
- **Included:** a figcraft design file `docs/design/typeset-ui.figcraft` plus PNG exports in
  `docs/design/`. Made headless, reviewed through screenshots.
- **Not included:** implementing it in the C# code (GDI). That is a separate follow-up project
  once this design is approved.
- **Anti-goal:** a design that cannot be built with the current GDI drawing (blur,
  transparent glass, complex animation). Everything must be reproducible with
  rectangles, rounded corners, 1px borders, text, and simple shadows.

## Approaches (chosen: A)
- **A. Neutral shadcn (zinc):** monochrome; primary button solid black/white;
  emerald only for status (success, switch on). Calmest, closest to
  shadcn, and fits the Chronos serif. **Chosen.**
- B. shadcn + emerald as brand color: familiar, but busier.
- C. Warm editorial (cream/paper): distinctive, but moves away from shadcn.

## Tokens (shadcn zinc)
| Token | Light | Dark |
|---|---|---|
| background | #FFFFFF | #09090B |
| card / popover | #FFFFFF | #09090B |
| muted (fill control, hover) | #F4F4F5 | #27272A |
| border / input | #E4E4E7 | #27272A |
| foreground | #09090B | #FAFAFA |
| muted-foreground | #71717A | #A1A1AA |
| primary / primary-fg | #18181B / #FAFAFA | #FAFAFA / #18181B |
| ring | #A1A1AA | #52525B |
| destructive | #DC2626 | #EF4444 |
| success (status, switch on) | #059669 | #10B981 |

Radius: controls 6, cards/popovers 8, window 10. Type: Geist (already bundled)
13 px body, 12 px label/muted, 15 px section title, 20 px page title. Controls 32 px
tall, row spacing 12, card padding 16. Shadow only on popovers/toasts
(0 4 12 #0000001F).

## Logo
Lowercase letter **t**, Chronos Serif. Variations on one figcraft page:
- Filled, Stroked, Filled + Stroked (stroked echo offset behind filled), plus
  Hatched as a bonus.
- Each on a dark tile (#09090B, white t), a light tile (#FFFFFF, black t),
  and without a tile.
- Every variation tested at 512, 64, 32, 16 px (tray icon) side by side.
A recommendation for the final variation (app icon + tray) is given after viewing the 16 px test.

**Decided (2026-12-04/05):**
- App icon: Filled "t" on the dark tile. Tray and 16 px: the "Tray" style (larger glyph, thickened crossbar).
- Title bar (Settings header and the preset switcher): no icon and no Geist "Typeset" label; the
  lowercase wordmark **typeset** in Chronos Serif Filled, 22 px, in the foreground color of the
  theme. Exported as outlines in `docs/design/wordmark.svg` so the app does not need the Chronos font.

## Screens in the figcraft file
1. Logo (above).
2. Tokens & components: button (primary, secondary, outline, ghost, destructive, with kbd),
   input, select/font picker, switch, segmented control, badge, kbd, card, toast,
   popover, dirty bar.
3. Settings window 860×640, dark and light: Body Text, Caption & Heading, Settings
   (shortcuts, theme, preset backup, update card).
4. Preset switcher popup (400 wide), dark and light.
5. Toast (success / error / info).

On Body Text and Caption & Heading the document preview sits right under the page title and stays
put while the cards below it scroll (decided 2026-12-05), so the preview is visible without scrolling.
Otherwise the layout stays the same as today (header 40, icon rail on the left, preset bar, content) so the
C# port is cheap; changes are in visuals, spacing, and grouping into cards with
section titles.

## Builder's call
Exact spacing details and sample text in previews.

Rail icons (decided 2026-12-05, replacing the Lucide-style line icons): Chronos Serif glyphs as
outlines, ¶ for Body Text and § for Caption & Heading, plus a drawn switch (rounded track + knob) for
Settings. Inactive icons at 60% opacity. Exported as `docs/design/icon-body.svg`, `icon-caption.svg`,
`icon-settings.svg`.
