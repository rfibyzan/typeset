# Typeset v2: Progress Handoff

Snapshot taken 2026-11-29, after Plan 3 (auto-update, Geist, legacy cleanup, release 2.0.0 packaging).

| | |
|---|---|
| Branch | `v2-csharp` |
| Build | .NET 8, NativeAOT, single 64-bit process, no WPF/WebView/WinForms |
| Publish | `powershell -File v2\scripts\publish.ps1` |
| Memory gate | `powershell -File v2\scripts\measure-memory.ps1` |

Goal: replace the AutoHotkey Typeset 1.0.17 with a native exe that idles under **15 MB**.

**Plan 2 (done):** native Settings window with preset bar (new, rename, delete), Body Text (popup-letter row, preview), Caption & Heading, font list, color picker with eyedropper, and a Settings page (shortcut recorder, theme, Always on Top, JSON export/import, reset). Tray left click and the Menu shortcut open Settings. Settings opens at startup unless `--tray`. Toasts go in-window only while Settings is the foreground window.

**Plan 3 (done):** auto-update (`UpdateService` with curl download, SHA-256 and size check, out-of-process apply script, Update Available card, rail dot, changelog link), Geist font registration, cleanup of old WebView files, release 2.0.0 packaging (v2\scripts\package.ps1, v2\RELEASE.md).

**Status: 2.0.0 ready to publish. Word cases 1-6 and Smart Inline were run in real Word by the agent; the rest of section 2 is still for a human.**

**Parity with 1.0.16/1.0.17:** Smart Inline Format (Settings toggle, `SmartInline` key) was missing from v2 and was ported before release. The other 1.0.16/1.0.17 changes (caption and heading line spacing, heading styling, caption font style, Win+Shift+Z/X defaults) were already in v2.

---

## 1. Measured numbers

Published NativeAOT binary, this machine, 2026-11-29. Memory runs use `--tray` (Settings not opened at startup).

| Check | Result | Budget |
|---|---:|---|
| `Typeset.exe` size | 2.99 MB (3,140,096 bytes) | |
| `Typeset-2.0.0.zip` | 1,580,827 bytes (exe + Geist TTFs + OFL); SHA-256 `629b3f151b28b48e10f05e86bf128a6bbf2d985f248958cce722cdead66a321e` for this build (`package.ps1` regenerates it) | |
| Publish warnings | 1 known (see section 3), no AOT/trim warnings | none other |
| Idle working set, 10 s after start, popup never shown | 0.20 MB (after the startup trim) | < 15 MB |
| Idle working set after the update check (local manifest offering 9.9.9, `--update-url`) | 0.22 MB | < 15 MB |
| Working set after 5 popup open/Esc cycles + 5 s | 1.68 MB (Plan 3 run, same) | < 15 MB |
| Working set while Settings is open (2 s after opening) | 10.04 MB, informational | none |
| Working set after 3 Settings open/close cycles, each + 5 s | 1.80, 2.63, 1.78 MB (Plan 3 run, cycles 1 to 3; Settings open 9.75 MB) | < 15 MB |
| GDI / USER objects after each Settings close (`GetGuiResources`) | GDI 26, 26, 26; USER 18, 18, 18 (no drift; warning if cycle 3 exceeds cycle 1 by more than 2) | none |
| Working set after a Word action (format, caption, heading) + toast | 0.22 MB (47-check Word run, 4 s after the last toast) | < 15 MB |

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

Plan 3 checks:

| # | Case | Status |
|---|---|---|
| 7 | AHK-path simulation: the 2.0.0 zip was expanded and robocopied (`/E /XF *.ini`) into a temp copy of Typeset-1.0.15 plus a fixture INI, as 1.0.17 `FinishDownloadAndInstall` does. First start of the new `Typeset.exe` removed `ui\`, `64bit\` and `WebView2Loader.dll`, left the INI byte-identical, held Ctrl+Shift+F/T/G (a second `RegisterHotKey` failed) and registered both Geist fonts | agent-verified (temp install, Typeset AHK not running) |
| 8 | Real GitHub update path once 2.0.0 is published (see `v2\RELEASE.md`) | human check pending |
| 9 | Update from an actual 1.0.15 / 1.0.17 install through its own updater | human check pending |
| 10 | Geist on a machine that does not have it installed | human check pending |
| 11 | Dirty preset (unsaved edit) -> Update -> relaunch: the edit must be in the INI. Also try Save from the dirty bar while the update downloads | agent-verified (published exe in a temp install, local --update-url offering 9.9.9: dirty Line Spacing 1.15, Update, Save in the prompt, relaunched, INI holds 1.15; stale zip/stage removed at startup); human check pending |

| # | Case | Status |
|---|---|---|
| 1 | Preset flow: Laprak paragraph; `S` + Ctrl+Shift+F on a code block; `D` + Ctrl+Shift+F on an inline code word; then `A` | agent-verified in real Word 2026-11-29 (published exe, Word started by the test, temp INI with shortcuts on Ctrl+Alt+Shift+F7..F11, keys sent with keybd_event, results read back through COM) |
| 2 | Caption Table/Figure picks up the per-caption 1.5 spacing from `Captions_Laprak` Gambar | agent-verified in real Word 2026-11-29 (published exe, Word started by the test, temp INI with shortcuts on Ctrl+Alt+Shift+F7..F11, keys sent with keybd_event, results read back through COM) |
| 3 | Heading cycler applies the heading font from the preset | agent-verified in real Word 2026-11-29 (published exe, Word started by the test, temp INI with shortcuts on Ctrl+Alt+Shift+F7..F11, keys sent with keybd_event, results read back through COM); +1, +2 and back to Normal |
| 4 | External INI edit of `ActivePreset` with Notepad while v2 runs; next Ctrl+Shift+F uses the new preset | agent-verified in real Word 2026-11-29 (published exe, Word started by the test, temp INI with shortcuts on Ctrl+Alt+Shift+F7..F11, keys sent with keybd_event, results read back through COM) (WritePrivateProfileString while running) |
| 5 | Typeset AHK running shows the "Shortcuts in use" toast | agent-verified: another process held the Format combo, the error toast showed for about 3 s. A running AHK may use its keyboard hook instead of RegisterHotKey, which is still a human check |
| 6 | Delete the INI copy and start again: new file with BOM and defaults, AHK 1.0.17 can open it | agent-verified: UTF-16 LE BOM, defaults written, AutoHotkey v2 IniRead returns Theme, Format and CaptionTabel Font |
| 12 | Smart Inline Format (1.0.16+ setting, on by default, `[Settings] SmartInline`): Kode on one word inside a Laprak paragraph changes only the word; the whole paragraph selected gets the full format; with SmartInline=0 a partial selection gets the paragraph format too | agent-verified in real Word 2026-11-29 (published exe, Word started by the test, temp INI with shortcuts on Ctrl+Alt+Shift+F7..F11, keys sent with keybd_event, results read back through COM) |

Plan 2 manual checks per task (Tasks 8 to 11). Rows marked `agent-verified (synthetic input)` were driven by an agent with
synthetic input (see `.superpowers/sdd/2026-11-28-typeset-v2-settings/task-8..11-report.md`); a real-hands run is still
`human check pending`.

| Task | Check | Status |
|---|---|---|
| 8 | Preset bar: create, rename and delete a preset; `[PresetKeys]` follows (letter kept on rename, freed on delete) | agent-verified (synthetic input), human check pending |
| 8 | Switching presets with unsaved edits shows the Cancel / Discard / Save prompt | agent-verified (synthetic input), human check pending |
| 8 | Renaming a preset that is not the active one leaves the active preset alone | agent-verified (synthetic input) for Core (`PresetSession.Show`); UI path human check pending |
| 9 | Color popover: type `cons` in the font filter, swatch click, Apply, Cancel, click outside; eyedropper | agent-verified (synthetic input), human check pending |
| 9 | Color popover and font popover close when a popup pick or window re-activation replaces the draft | human check pending |
| 9 | Hex field accepts `rrggbb` without `#` and writes `#rrggbb` | human check pending (Core `TryParseHex` covered by unit test) |
| 10 | Kode Figure spacing: edit the caption spacing and check the packed `Captions_Kode` Gambar line | agent-verified (synthetic input), human check pending |
| 11 | Format shortcut changed to Ctrl+Shift+K works in Word; Ctrl+Shift+T is rejected as already in use | agent-verified (synthetic input), human check pending |
| 11 | Export, Reset, Import round trip keeps the preset letters | agent-verified (synthetic input), human check pending |
| 11 | Alt+F4 during recording keeps the window open and ends recording | agent-verified (synthetic input), human check pending |
| 11 | Second launch of `Typeset.exe` (no `--tray`) opens Settings in the running instance; with `--tray` it does nothing | agent-verified (published exe, temp INI), human check pending |

Recorder note: a combo that another app already registered never reaches the recorder (Windows delivers it to that
app), so "Failed to bind shortcut" is reachable only through a race between recording and registering. While recording,
Settings shows the hint "Combos used by other apps can't be captured."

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
  with its own window and presses `Ctrl+Alt+Shift+F11` (popup), `Ctrl+Alt+Shift+F10` (Menu, opens Settings) and `Esc`
  only while that window or the popup is foreground. It starts the app with `--tray`, finds the Settings window by class
  `Typeset.v2.Settings` (owned by its own process) and posts `WM_CLOSE`.
