# Typeset v2: Progress Handoff

Snapshot taken 2026-11-29, after Plan 2 (native Settings window), Task 12 (publish and memory gate).

| | |
|---|---|
| Branch | `v2-csharp` |
| Build | .NET 8, NativeAOT, single 64-bit process, no WPF/WebView/WinForms |
| Publish | `powershell -File v2\scripts\publish.ps1` |
| Memory gate | `powershell -File v2\scripts\measure-memory.ps1` |

Goal: replace the AutoHotkey Typeset 1.0.17 with a native exe that idles under **15 MB**.

**Plan 2 (done):** native Settings window with preset bar (new, rename, delete), Body Text (popup-letter row, preview), Caption & Heading, font list, color picker with eyedropper, and a Settings page (shortcut recorder, theme, Always on Top, JSON export/import, reset). Tray left click and the Menu shortcut open Settings. Settings opens at startup unless `--tray`. Toasts go in-window only while Settings is the foreground window.

**Plan 3 still covers:** auto-update (Update Available card, rail dot, changelog link), Geist font registration, cleanup of old WebView files, release 2.0.0.

---

## 1. Measured numbers

Published NativeAOT binary, this machine, 2026-11-29. Memory runs use `--tray` (Settings not opened at startup).

| Check | Result | Budget |
|---|---:|---|
| `Typeset.exe` size | 2.34 MB (2,457,600 bytes) | |
| Publish warnings | 1 known (see section 3), no AOT/trim warnings | none other |
| Idle working set, 10 s after start, popup never shown | 0.21 to 0.22 MB (2 runs, after the startup trim) | < 15 MB |
| Working set after 5 popup open/Esc cycles + 5 s | 1.66 to 1.67 MB (2 runs) | < 15 MB |
| Working set while Settings is open (2 s after opening) | 10.07 to 10.08 MB (2 runs), informational | none |
| Working set after Settings open, close, + 5 s | 1.84 to 1.89 MB (2 runs) | < 15 MB |
| Working set after a Word action (format, caption, heading) + toast | human check pending | < 15 MB |

Before the startup trim, idle was 14.10, 13.41 and 13.40 MB (3 runs), about 1 MB under the budget.

The working set is trimmed with `SetProcessWorkingSetSize(-1, -1)` (`NativeMethods.TrimWorkingSet`) at three points:
2.5 s after startup (one-shot timer), when the popup hides, and when a toast finishes fading out. Every action and
every letter pick ends with a toast, so the COM/OLE pages a Word action pulls in are released a second or two after
it. The after-Word-action number needs Word, so it was not measured by the agent.

`measure-memory.ps1` runs against a temp copy of the fixture INI with every shortcut remapped to
`Ctrl+Alt+Shift+F7..F11`, drives the popup from its own throwaway window (foreground pid verified before every key), and
kills only what it started.

---

## 2. End-to-end check (plan Step 3)

Needs the user's Word, so none of these were run by the agent. All are **human check pending**.

| # | Case | Status |
|---|---|---|
| 1 | Preset flow: Laprak paragraph; `S` + Ctrl+Shift+F on a code block; `D` + Ctrl+Shift+F on an inline code word; then `A` | human check pending |
| 2 | Caption Table/Figure picks up the per-caption 1.5 spacing from `Captions_Laprak` Gambar | human check pending |
| 3 | Heading cycler applies the heading font from the preset | human check pending |
| 4 | External INI edit of `ActivePreset` with Notepad while v2 runs; next Ctrl+Shift+F uses the new preset | human check pending |
| 5 | Typeset AHK running shows the "Shortcuts in use" toast | human check pending |
| 6 | Delete the INI copy and start again: new file with BOM and defaults, AHK 1.0.17 can open it | human check pending |

Also pending, collected during review:

- Live Word formatting through the real hotkeys.
- Real conflict with a running Typeset AHK. AHK may use its keyboard hook, which would mean double-firing rather than a
  `RegisterHotKey` failure and no toast.
- Popup flow: press `S`, then Ctrl+Shift+F in Word.
- Win held + `S` in the popup.
- High DPI and a second monitor (popup placement, toast placement, font size).
- Toast fade (layered window, alpha stepped from a 16 ms timer): looks smooth, keeps its rounded corners, and a
  hotkey pressed during a fade opens the popup without delay.
- Startup errors: `Typeset.exe --ini` (no value) and `--ini` pointing into a missing folder each show one error box and
  exit non-zero.
- Tray: real left-click opens Settings (Plan 2; it toggled the popup before), icon looks right, icon is removed on exit, icon is re-added after an Explorer
  restart.

---

Plan 2 (Settings window), all **human check pending**:

- Real Word formatting through edited presets: Ctrl+Shift+F, Ctrl+Shift+T, Ctrl+Shift+G, Ctrl+Alt+Arrow.
- Typeset AHK 1.0.17 opens an INI saved by v2 and shows the same values.
- Import a backup exported by 1.0.17.
- DPI 125% or more, and a second monitor with a different DPI (WM_DPICHANGED: fonts, layout, EDIT font rescale).
- Drag by the header (refused over the badge and window buttons), minimize, restore from the taskbar, taskbar right-click Close window (goes through the confirm prompt when dirty).
- Alt+F4 during shortcut recording: window stays open, recording ends, shortcuts re-register.
- Real Ctrl+S when dirty (synthetic input cannot set the Ctrl key state), including a font typed by hand and committed.
- Hover visuals and hand cursor over the rail, badge, window buttons, dirty-bar buttons; cross cursor over the color wheel.
- Badge click opens the popup; picking a letter while Settings is open shows "Active preset: X" in-window and updates the badge.
- Menu shortcut (Win+Shift+X) opens and restores Settings (only when AHK does not hold it). `Typeset.exe --tray` starts without the window.
- Color picker: real drag outside the window, eyedropper over other apps; wheel pick math follows the HTML, so the centre picks mid grey.
- Font list may extend 10 px past the field edge (min width 190, as in the CSS). Hex field uses the Body font, not mono.
- Shortcut recorder: keys held by another app or Windows-reserved Win+letter cannot be recorded; Reset toast with "Shortcuts in use"; Heading atomic rollback and the dirty-session Import/Reset confirm were reviewed in code only.
- Preview paper does not apply Use for font/size/color/align (1.0.17 does not either).

## 3. Known issues

- `v2/Directory.Build.targets` pins `Microsoft.DotNet.ILCompiler` 8.0.34 (GHSA-p3jp-9v83-76w9). The SDK emits
  "Delete explicit 'Microsoft.DotNet.ILCompiler' package reference" for it. `Directory.Build.props` has
  `TreatWarningsAsErrors=true`, which turns that warning into a publish error, so `publish.ps1` passes
  `-p:TreatWarningsAsErrors=false` and fails itself on any other warning or error line.
- AOT publish needs `vswhere` on PATH; `publish.ps1` prepends the Visual Studio Installer folder for its own process.
- `publish.ps1` sets `DebugType=none`, so `v2/publish/` holds only `Typeset.exe`.

---

## 4. Working notes

```
powershell -File v2\scripts\publish.ps1
powershell -File v2\scripts\measure-memory.ps1
```

- Do not run `measure-memory.ps1` with a window you care about focused in the first seconds: it takes the foreground
  with its own window and presses `Ctrl+Alt+Shift+F11` and `Esc` only while that window or the popup is foreground.
- `measure-memory.ps1` starts the app with `--tray`, and its Settings phase sends the Menu combo (`Ctrl+Alt+Shift+F10`) only while its own window is foreground. It then finds the window by class `Typeset.v2.Settings` (owned by its own process) and posts `WM_CLOSE`.
