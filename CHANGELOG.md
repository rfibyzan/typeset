# Changelog

All notable changes to Typeset, newest first.
Version numbers follow the in-app `APP_VERSION`.

## [2.1.1]

### Fixed

- The cards on Body Text and Caption & Heading no longer move while you
  change the size or spacing: the pinned preview keeps a fixed height and
  shows as many lines as fit.

## [2.1.0]

### Changed

- New look: zinc colors, Geist Regular and Medium, 32 px controls, 6 px
  and 8 px corners, in both the light and the dark theme.
- The window header, the preset popup and the app icon use the
  "typeset" wordmark and "t" in Chronos Serif, drawn from outlines so
  no extra font ships. The tray icon uses a heavier "t" that stays
  sharp at 16 px.
- The Body Text and Caption & Heading pages keep the title and the
  document preview pinned at the top while the cards scroll.
- New rail icons (¶, §, a switch), a "Preset" select with a chevron,
  a shorter Settings page grouped into Appearance, Shortcuts, Backup
  and Reset cards, and toasts with a status mark that follow the theme.
- The preset name badge in the header is gone; the preset select
  already shows it.
- Status dots are round, and the "Ctrl S" hint in Save is easier to read.

## [2.0.0]

### Changed

- Typeset is now a native Windows app (C#, NativeAOT, Win32/GDI). No
  WebView2 and no AutoHotkey runtime: one 3 MB exe whose idle working
  set stays well under 15 MB.
- Updating from 1.0.x keeps `typeset.ini` (presets, captions, headings,
  shortcuts, popup letters). Old `ui\`, `64bit\` and
  `WebView2Loader.dll` are removed on first start.
- Updates are checked against `update.json` every 15 minutes; the
  download is checked for size and SHA-256 before it is installed.

### Same as 1.0.17

- Presets, preset popup, Table/Figure captions, Heading Cycler with
  heading styling, Smart Inline Format, shortcut recorder, JSON
  export/import, light and dark theme, Always on Top.
## [1.0.17]

### Added

- Font Style (Bold, Italic) for Table and Figure captions, with its
  own toggle. Off by default, so existing captions look the same.

## [1.0.16]

### Added

- Line Spacing for captions (Table and Figure each have their own
  value and toggle). Older presets keep single spacing, as before.
- Heading target next to Table and Figure: font, size, bold/italic,
  color, alignment, line spacing, before and after per preset. The
  Heading Cycler applies Word's Heading 1-9 style, then these
  settings on top. Every toggle is off by default.

### Changed

- Settings: version footer (View Changelog, Check for updates) is
  pinned to the bottom of the window.
- Preset switcher (Win+Shift+F) sizes its window to the list, so no
  empty area under the hints bar; the popup fills the window.
- Format Text tab renamed Body Text.
- New default shortcuts, closer to the modifier keys: Select Preset
  Win+Shift+Z (was Win+Shift+F), Typeset Menu Win+Shift+X (was
  Win+Shift+C, which PowerToys Color Picker also uses). Shortcuts
  already saved in typeset.ini are kept; change them in Settings.
- Smart Inline Format (Settings, on by default): when the selection is
  only part of a paragraph, Format Text applies font, size, style and
  color only, so inline code no longer overwrites the paragraph's line
  spacing, alignment or spacing. One Code preset now covers both cases.
- Caption target switch moved next to the page title; preview meta
  sits in the preview header to save vertical space.

## [1.0.15]

### Added

- Full-width title bar with bracket [T] logo, active preset badge,
  and window buttons; the side rail starts below it.
- Toast lift: save confirmations sit above the dirty bar instead of
  floating mid-window.

### Changed

- Error toasts say what to do ("Select text in Word first.").
- Light theme contrast and toast style aligned with dark.

## [1.0.14]

### Added

- Toast variants: success (emerald), error (rose, longer), info (gray),
  with screen-reader roles.
- Dirty bar Save hints Ctrl+S; Esc reverts when nothing else is open.
- Active preset badge opens the preset switcher.

### Fixed

- Web toast timer resets so rapid toasts no longer kill each other.
- Native toast timer can no longer delete a newer toast early.
- Toast lifts above the dirty bar instead of covering Save/Revert.
- Mislabeled Caption After stepper, leftover Indonesian toast text.
- Low-contrast note text raised to AA-friendly grays; small text to
  11px minimum; off rows dim only their controls.

## [1.0.13]

### Fixed

- Settings tab layout compacted so the version footer (View
  Changelog, Check for updates) is fully visible at 860x640, with
  and without the update card showing.

## [1.0.12]

### Added

- First-run onboarding: fresh installs start with no presets and a
  guided empty state instead of pre-made ones. Deleting the last
  preset returns to it.
- Preset backup: Export saves presets to a JSON file, Import merges
  one back (name clashes auto-renamed). Keep the file in a cloud
  drive to share presets between PCs, free, no account needed.

### Changed

- Formatting without any preset guides to creating one first.

## [1.0.11]

### Changed

- Native toast fades in and out over 180ms instead of popping;
  focus never leaves the active window.

## [1.0.10]

### Added

- Bundled Geist typeface auto-registers on first run (user fonts,
  no admin), so the native toast uses the exact same font as the UI.

## [1.0.9]

### Changed

- Native toast text uses semibold weight to match the app type.
- Preset switcher debug readout removed.

### Removed

- Leftover switcher instrumentation (debug footer element, keystroke
  counter, 200ms polling loop).

## [1.0.8]

### Changed

- Native toast matches the approved mockup (charcoal pill, emerald
  dot, comfortable padding) and sits snug above the taskbar on the
  active monitor instead of floating.

## [1.0.7]

### Added

- Custom font dropdown popover matching the app style, with
  type-to-filter, arrow-key navigation, Enter to pick, and Esc to
  close. Shared by the text and caption font pickers.

### Changed

- Native toast anchors to the active monitor work area with wider
  margins, so it never hugs the screen edge.

## [1.0.6]

### Added

- Frameless window with custom title bar: app logo, active preset
  badge, and working minimize and close buttons. Drag the bar to
  move the window; close returns to tray as before.

### Changed

- In-app success toasts restored for save, rename, delete, revert,
  and shortcut changes. Native toasts stay gated to closed or
  minimized windows, so the two never double up.
- Native toast dot renders with a guaranteed glyph font.

### Fixed

- Color wheel no longer shifts when the brightness percent changes;
  the label column has a fixed width.

## [1.0.5]

### Added

- Manual `Check for updates` link in the Settings footer, with
  up-to-date and failure feedback.
- Update check now busts caches and retries every 15 minutes while
  the app runs (a `Later` dismissal is still honored until restart).

### Changed

- Notifications fire only on preset switch. Settings edits
  (save, rename, delete, revert, shortcut change) are silent;
  the dirty bar clearing is the save confirmation. Errors and
  warnings still notify, as do Word formatting results and updates.
- Native toast restyled to match the app (charcoal pill with emerald
  dot, bottom-right) and only appears when the main window is closed
  or minimized; otherwise the in-app toast shows.
- Config file renamed to `typeset.ini` with one-time automatic
  migration from `doc_formatter.ini`.
- Tray hover tooltip reads `Typeset`; right-click shows the menu,
  left-click opens the window.
- Color picker top row centered so no lopsided gap remains.

## [1.0.4]

### Changed

- Color picker popup: brightness slider now docks to the right edge so
  no empty gap sits beside it, bottom padding tightened to hug the
  action buttons, and the screen-color button uses a proper droplet
  icon matching the app icon set.

## [1.0.3]

### Changed

- Tray right-click shows the menu again (Exit only); only left-click
  opens the Typeset window directly.

## [1.0.2]

### Added

- Tray icon now opens the Typeset window on left or right click.
  The tray menu keeps only `Exit`.
- `README.md` project documentation and this changelog.

### Changed

- Font picker controls restyled to match the preset dropdown
  (same chevron, padding, and border treatment).
- Settings subtexts generalized: `Typography Settings` and
  `Caption & Heading Styles`.

### Fixed

- Unsaved-changes indicator reliability: the dirty state is now
  recorded before the live preview renders, so a notification can
  never be skipped even if preview rendering throws on raw input.
  Covered by an automated check across all 17 edit paths.

## [1.0.1]

### Added

- `View Changelog` link in the Settings footer. Opens the matching
  GitHub release tag when an update is available, otherwise the
  releases page.
- App version footer in Settings (`Typeset vX.Y.Z`).

## [1.0.0]

### Added

- Initial release: preset-driven Word formatting with per-property
  toggles, caption and heading tools, preset switcher popup,
  remappable global shortcuts, themes, and GitHub-based auto-update
  with background download and self-install.
- Preset rename with case-insensitive duplicate-name guard.
- App icon (T monogram on charcoal tile with emerald accent).
