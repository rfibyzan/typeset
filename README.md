# Typeset

One-click document formatting for Microsoft Word, driven by presets.
Pick a preset, press the shortcut, and the selected text is reformatted:
font, size, style, color, spacing, alignment, and spacing before/after,
each applied only when its toggle is on.

## Features

- **Presets**: named formatting profiles, e.g. Laprak, TP, Kode, with
  per-property toggles, rename with duplicate-name guard, and delete.
- **Body Text**: paragraph typography applied by Format Text.
- **Caption & Heading**: Table, Figure, and Heading styles (font, size,
  color, alignment, line spacing, spacing before/after), plus an
  automatic heading cycler (H1–H9) and Normal style reset.
- **Preset switcher popup**: `Win+Shift+Z` opens a focused preset picker that closes itself when you click away.
- **Global shortcuts**: fully remappable from Settings; conflicts are
  rejected with a warning.
- **Auto-update**: checks GitHub shortly after launch and every 15
  minutes, downloads in the background, verifies size and SHA-256, then
  installs and restarts without touching your `typeset.ini`.
- **Preset backup**: Export saves presets to a JSON file, Import merges
  one back. Keep the file in a cloud drive to share presets between
  PCs, free, no account needed.
- **Themes**: dark and light, per-user font list, Always-on-Top option.

## Install

1. Download the latest `Typeset-X.Y.Z.zip` from the
   [releases page](https://github.com/rfibyzan/typeset/releases).
2. Extract it anywhere and run `Typeset.exe`.
3. Select text in Word, press `Ctrl+Shift+F` to format it.

No installer, no admin rights. Settings live in `typeset.ini`
next to the exe and are preserved across updates.

## Default shortcuts

| Action          | Shortcut       |
|-----------------|----------------|
| Format Text     | Ctrl+Shift+F   |
| Select Preset   | Win+Shift+Z    |
| Table Caption   | Ctrl+Shift+T   |
| Figure Caption  | Ctrl+Shift+G   |
| Heading Cycler  | Ctrl+Alt+Arrow |
| Typeset Menu    | Win+Shift+X    |

All of them can be changed in Settings.

## Updating

When a new version is published, a red `Update Available` card appears
at the top of Settings (plus a red dot on the Settings rail icon on
other tabs). Click `Update`, keep working while it downloads, and the
app restarts itself on the new version. `Later` hides it until the next
launch. `View Changelog` opens the release notes on GitHub.

## Fonts

The Settings window uses Geist, bundled under `assets/fonts/` (SIL Open
Font License, see `OFL.txt`). It is registered to the per-user font
store on first run; no admin rights needed and nothing is installed
system-wide.

## For maintainers

- Typeset 2.x is a native Windows app in `v2/` (C#, .NET 8 NativeAOT,
  Win32/GDI, no WebView). Build with `powershell -File v2\scripts\publish.ps1`;
  tests: `dotnet test v2\tests\Typeset.Core.Tests`.
- Release: `v2\scripts\package.ps1`, then follow `v2\RELEASE.md`
  (GitHub release first, `update.json` last).
- The AutoHotkey 1.x sources are in git history and the `v1.0.x` tags.
- `CHANGELOG.md` has the version history.