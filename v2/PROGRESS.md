# Typeset v2: Progress Handoff

Snapshot taken 2026-11-18, after Task 11 (publish and memory gate) and the final-review fixes.

| | |
|---|---|
| Branch | `v2-csharp` |
| Build | .NET 8, NativeAOT, single 64-bit process, no WPF/WebView/WinForms |
| Publish | `powershell -File v2\scripts\publish.ps1` |
| Memory gate | `powershell -File v2\scripts\measure-memory.ps1` |

Goal: replace the AutoHotkey Typeset 1.0.17 with a native exe that idles under **15 MB**.

---

## 1. Measured numbers

Published NativeAOT binary, this machine, 2026-11-18.

| Check | Result | Budget |
|---|---:|---|
| `Typeset.exe` size | 1.89 MB (1,984,000 bytes) | |
| Publish warnings | 1 known (see section 3), no AOT/trim warnings | none other |
| Idle working set, 10 s after start, popup never shown | 0.21 MB (1 run, after the startup trim) | < 15 MB |
| Working set after 5 popup open/Esc cycles + 5 s | 1.34 MB | < 15 MB |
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
- Tray: real left-click toggles the popup, icon looks right, icon is removed on exit, icon is re-added after an Explorer
  restart.

---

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
