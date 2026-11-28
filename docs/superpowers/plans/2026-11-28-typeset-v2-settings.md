# Typeset v2 — Plan 2: Native Settings Window Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A GDI-painted Win32 Settings window inside the existing `Typeset.exe`. It covers everything the 1.0.17 WebView Settings did except auto-update: the preset list (new, rename, delete), the Body Text editor with its popup letter, Caption & Heading, shortcuts, theme, Always on Top, JSON export/import, and reset. After this plan the user no longer needs Typeset AHK.

**Architecture:** Editing logic lives in `Typeset.Core` and is unit tested: a mutable `PresetDraft` that packs to the exact 1.0.17 INI strings, store write operations that follow the AHK `ProcessWebCommand` handlers, a `PresetSession` for dirty, switch and revert logic, shortcut capture rules, field steppers, color math, and JSON backup. `Typeset.App` gets a small immediate-mode GDI toolkit (`Canvas`). Every paint records hit rectangles with click callbacks. The Settings window uses that toolkit and is created on open and destroyed on close. Only text entry uses real `EDIT` child controls, for caret, selection, clipboard, and IME.

**Tech Stack:** .NET 8 (SDK 8.0.426), C# latest, NativeAOT, xUnit 2.5.3, Win32 via `DllImport`, `System.Text.Json` `Utf8JsonWriter`/`JsonDocument` only (no reflection serializer), comdlg32 file dialogs.

**Spec:** `docs/superpowers/specs/2026-11-18-typeset-csharp-native-design.md`, section "Jendela Settings". Behavior reference: `backup/doc-formatter-1.0.17-from-exe.ahk` (`ProcessWebCommand`, `ExportPresetsToFile`). UI reference: `ui/index.html` in the **main checkout** (`C:\Users\Asus\Documents\AutoHotkey\ui\index.html`). That file is the uncommitted 1.0.17 copy. Read it, do not edit it, and do not commit it. Its CSS gives the exact sizes and colors.

**Out of scope (Plan 3):** the Update Available card and red rail dot, the changelog link, Geist font registration, cleanup of old WebView files, and release 2.0.0. The version line at the bottom of the Settings page shows `Typeset v2.0.0-dev` and nothing else.

## Global Constraints

- Branch `v2-csharp`, worktree `C:\Users\Asus\Documents\AutoHotkey\.worktrees\v2-csharp`. All code under `v2/`. Do not touch `main`, `update.json`, the AHK files, or the main checkout's `ui/`.
- `PublishAot=true`. No WebView, WPF, WinUI, or WinForms. `publish.ps1` must stay free of AOT and trim warnings.
- Idle working set **under 15 MB** with Settings closed, including after Settings has been opened and closed. Settings is created on open and fully destroyed on close: window, GDI objects, fonts, `EDIT` children, font list. Then `TrimWorkingSet()` runs.
- INI access only through `IniFile` (Win32 profile API). Writes change only the keys an action owns. The whole file is never rewritten, so changes Typeset AHK makes at the same time survive.
- Pack formats written (1.0.17):
  - Body `[Presets]`: `font|size|spacing|before|after|color|align|flags8|style`, flags order `font,size,style,color,spacing,align,before,after`.
  - Caption `[Captions_<n>] Tabel/Gambar`: `font|size|align|before|after|color|flags8|spacing|style`, flags order `font,size,color,align,before,after,spacing,style`.
  - Heading `[Captions_<n>] Heading`: `font|size|style|color|align|spacing|before|after|flags8`, flags order `font,size,style,color,align,spacing,before,after`.
- Value lists from `ui/index.html`:
  - Sizes: body `9 10 11 12 14 16 18 20`, caption `9 10 11 12`, heading `10 11 12 13 14 16 18 20`.
  - Spacings: `1.0 1.15 1.5 2.0`. Aligns: `Left Center Right Justify`.
  - Before/After: step 1, clamped to 0–72.
  - Swatches: `#000000 #52525b #1e3a5f #0a9b6c #d70015 #2563eb #ffffff #a1a1aa #f5c518 #7c3aed #ea580c #0e7490`.
- Window: 860×640 at 96 DPI, scaled by the window DPI. Borderless, rounded corners (`DWMWA_WINDOW_CORNER_PREFERENCE` = round), on the taskbar (`WS_EX_APPWINDOW`), title bar dragged through `WM_NCHITTEST` → `HTCAPTION`. Topmost when `[Settings] AlwaysOnTop=1`.
- Fonts: UI face `Geist` if installed (`Fonts.IsInstalled`), else `Segoe UI`. Mono face `JetBrains Mono`, else `Consolas`. Same rule as `SwitcherWindow`.
- User-visible strings in English, copied from 1.0.17 where it has them.
- During development, run against a temp copy of `backup/typeset-2026-11-18.ini` passed with `--ini`. Never use the live `typeset.ini`.

## Review Focus

1. **Typeset AHK edits the INI while Settings is open** (adds or renames a preset, or the popup changes the active preset). Saving the current preset must not drop the other change. The preset list must show the change the next time the window is activated. Pinned in Task 2 `SaveDraft_KeepsExternalPreset` and Task 3 `Reload_PicksUpExternalPreset`.
2. **Unsaved edits** when the user switches preset, closes the window, or picks a preset from the popup. Switching or closing asks Save / Discard / Cancel. A popup activation updates the badge but does not throw the draft away. Pinned in Task 3 `Select_WhenDirty_NeedsConfirm`, `ExternalActivate_WhenDirty_KeepsDraft`, and Task 7 close prompt.
3. **Rename or delete of a preset that has a popup letter.** Rename moves the letter. Delete frees it, and the next new preset can take it. Other presets keep theirs. Pinned in Task 2 `Rename_MovesLetterAndLastUsed`, `Delete_FreesLetter`.
4. **A new shortcut that Windows refuses** (held by another app, or Typeset AHK still running). The INI keeps the old value, the old shortcut keeps working, and an error toast appears. Pinned in Task 11 `HotkeyHost.TryRebind` and its manual check.
5. **Import of an old or foreign file:** UTF-8 BOM, a name that already exists in another case, an empty name, a 1.0.15 pack format, or a JSON that is not a Typeset backup. Expected: counts in the toast, `(imported)` suffixes, the pack normalized to 1.0.17, and nothing written for a bad file. Pinned in Task 6 tests.

---

### Task 1: Editable draft and 1.0.17 packing

**Files:**
- Modify: `v2/src/Typeset.Core/IniFile.cs`
- Create: `v2/src/Typeset.Core/Editing/StyleDraft.cs`, `v2/src/Typeset.Core/Editing/PresetDraft.cs`, `v2/src/Typeset.Core/Editing/PresetPack.cs`
- Test: `v2/tests/Typeset.Core.Tests/IniFileTests.cs`, `v2/tests/Typeset.Core.Tests/PresetPackTests.cs`

**Interfaces:**
- Consumes: `PresetConfig.Parse`, `CaptionConfig.Parse`, `HeadingConfig.Parse` (Plan 1).
- Produces:
  - `IniFile.DeleteKey(string section, string key)` and `IniFile.DeleteSection(string section)`, both through `WritePrivateProfileStringW` with a null value or null key.
  - `public sealed class StyleDraft { string Font, Size, Spacing, Before, After, Color, Align, Style; HashSet<string> Use; StyleDraft Clone(); bool SameAs(StyleDraft other); static StyleDraft From(PresetConfig c); static StyleDraft From(CaptionConfig c); static StyleDraft From(HeadingConfig c); }`
  - `public sealed class PresetDraft { StyleDraft Body, Table, Figure, Heading; PresetDraft Clone(); bool SameAs(PresetDraft other); static PresetDraft NewDefault(); }`
  - `public static class PresetPack { string Body(StyleDraft d); string Caption(StyleDraft d); string Heading(StyleDraft d); }`

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void DeleteKey_And_DeleteSection()   // write A/x, A/y, B/z; DeleteKey(A,x) → Read(A,x)=="" and Read(A,y)=="1"; DeleteSection(B) → ReadSection(B) empty

[Fact] public void Body_RoundTripsFixtureLaprak()
{
    var raw = /* [Presets] Laprak from Fixtures/typeset-2026-11-18.ini */;
    var d = StyleDraft.From(PresetConfig.Parse(raw)!);
    Assert.Equal(raw, PresetPack.Body(d));
}
[Fact] public void Body_FromOldEightColumn_PacksAsNine()   // "Arial|11|0|0|1.15|0|6|#112233" → "Arial|11|1.15|0|6|#112233|Left|11111111|none"
[Fact] public void Caption_PacksEightFlagsWithSpacingAndStyle()
    // Use = font,size,align,before,after,spacing (no color, no style), Spacing "1.5", Style "b"
    // → "Times New Roman|10|Center|6|3|#000000|11011110|1.5|b"
[Fact] public void Caption_RoundTripsFixtureKodeGambar()   // Parse(raw,"Center") → Caption(...) == raw
[Fact] public void Heading_RoundTrips()   // "Arial|14|b|#1E3A5F|Left|1.0|12|6|11000001"
[Fact] public void NewDefault_MatchesIndexHtmlDefaults()
    // Body: Times New Roman, 12, 1.5, 0, 0, #000000, Justify, none, all 8 on
    // Table: Times New Roman, 10, Left, 6, 3, #000000, 1.0, none, all on except style; Figure same with Center
    // Heading: Times New Roman, 12, b, #000000, Left, 1.0, 0, 0, Use empty
[Fact] public void SameAs_DetectsUseChange_And_CloneIsDeep()
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter "PresetPack|IniFile"`. Expected: build failure, because the types do not exist yet.
- [ ] **Step 3: Implement.** `Use` holds the same key names the parsers use (`font size style color spacing align before after`). `Clone` copies `Use` into a new set. Flags are built by walking the order list for each pack kind.
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: editable preset draft with 1.0.17 packing`.

### Task 2: Store write operations

**Files:**
- Modify: `v2/src/Typeset.Core/TypesetStore.cs` (make it `partial`)
- Create: `v2/src/Typeset.Core/TypesetStore.Editing.cs`, `v2/src/Typeset.Core/Editing/PresetNames.cs`
- Test: `v2/tests/Typeset.Core.Tests/StoreEditingTests.cs`

**Interfaces:**
- Consumes: Task 1, plus `GetCaption`, `GetHeading`, `RawPreset`, `Activate`, `ReadPresetKeys`, `ResolveAndPersistKeys`, `EnsureDefaults` (Plan 1).
- Produces (all `public` on `TypesetStore`; a `string?` return is an error message, null means success):
  - `PresetDraft LoadDraft(string name)`. Body comes from `RawPreset` (null → `PresetDraft.NewDefault().Body`). Table/Figure come from `GetCaption`, so the legacy fallback applies. Heading comes from `GetHeading`.
  - `void SaveDraft(string name, PresetDraft d)`. Writes `[Presets] name`, then `[Captions_name] Tabel/Gambar/Heading`. When `name == ActivePreset`, it also writes `[CaptionTabel]`/`[CaptionGambar]` `Font Size Alignment SpaceBefore SpaceAfter Color`, as the AHK `savePreset` handler does.
  - `string? CreatePreset(string name, PresetDraft from)`. Validates, saves, activates with `Activate(name, now)`, then calls `ResolveAndPersistKeys()`.
  - `string? RenamePreset(string oldName, string newName)`. Follows AHK `renamePreset` (Presets, Captions section, ActivePreset, LastUsed) and also moves `[PresetKeys]`.
  - `void DeletePreset(string name)`. Deletes `[Presets] name`, the `[Captions_name]` section, and the `[LastUsed] name` and `[PresetKeys] name` keys. If the preset was active, `ActivePreset` becomes the first remaining name or `""`.
  - `string? SetPresetKey(string name, char letter)`
  - `bool AlwaysOnTop { get; }`, `void SetAlwaysOnTop(bool on)` (writes `1`/`0`), `void SetTheme(bool dark)` (writes `dark`/`light`)
  - `void Reset()`. Deletes the INI file, then `EnsureDefaults()`.
  - `public static class PresetNames { string? Error(string name, IReadOnlyList<string> existing, string? except = null); }`

- [ ] **Step 1: Write the failing tests** (fixture copy in a temp dir, same helper as `TypesetStoreTests`):

```csharp
[Fact] public void SaveDraft_WritesAllFourPacks()            // edit Body.Size="13", Table.Spacing="1.5"; reload via LoadDraft → equal (SameAs)
[Fact] public void SaveDraft_Active_MirrorsLegacyCaption()   // ActivePreset=Laprak; Table.Font="Arial" → ini.Read("CaptionTabel","Font")=="Arial"
[Fact] public void SaveDraft_NotActive_LeavesLegacyAlone()
[Fact] public void SaveDraft_KeepsExternalPreset()           // LoadDraft(Laprak); second IniFile on same path writes [Presets] Extra=...; SaveDraft(Laprak) → RawPreset("Extra") != null
[Fact] public void Create_RejectsDuplicateIgnoringCase()     // CreatePreset("laprak", ...) == "Preset name already exists: laprak"
[Fact] public void Create_ActivatesAndGivesLetter()          // ActivePreset == new name, ReadPresetKeys() has it
[Fact] public void Rename_MovesLetterAndLastUsed()           // Kode has 'S' → rename to "Kode Blok": key 'S' under new name, none under old, LastUsed moved, Captions_Kode gone, Captions_Kode Blok present
[Fact] public void Rename_CaseOnly_Works()                   // "Kode" → "KODE"
[Fact] public void Delete_FreesLetter()                      // delete Kode ('S'); CreatePreset("New") → its letter is 'S'
[Fact] public void Delete_Active_FallsBackToFirst()
[Fact] public void SetPresetKey_RejectsTaken()               // SetPresetKey("Laprak",'S') == "Letter S is used by Kode"
[Fact] public void SetPresetKey_RejectsOutsideOrder()        // 'Z' → "Letter Z is not available"
[Fact] public void Reset_RecreatesDefaults()                 // after Reset: PresetNames empty, Theme dark, shortcuts default, file starts with FF FE
[Theory] // PresetNames.Error
[InlineData("", "Preset name cannot be empty")]
[InlineData("  ", "Preset name cannot be empty")]
[InlineData("A=B", "Preset name cannot contain = [ ] or start with ;")]
[InlineData("[x]", "Preset name cannot contain = [ ] or start with ;")]
[InlineData(";x", "Preset name cannot contain = [ ] or start with ;")]
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter StoreEditing`. Expected: FAIL to build.
- [ ] **Step 3: Implement.** Names are trimmed before validation. `Create`/`Rename` return `PresetNames.Error(...)` when it is not null. `Rename` with the same name in another case must not delete the new section: follow the `StrLower` checks in AHK `renamePreset`.
- [ ] **Step 4: Run** all Core tests (`dotnet test v2/tests/Typeset.Core.Tests`). Expected: PASS, Plan 1 tests included.
- [ ] **Step 5: Commit** `v2: store write operations for presets, letters, theme, reset`.

### Task 3: Editing session (dirty, switch, revert)

**Files:**
- Create: `v2/src/Typeset.Core/Editing/PresetSession.cs`
- Test: `v2/tests/Typeset.Core.Tests/PresetSessionTests.cs`

**Interfaces:**
- Consumes: Task 2.
- Produces:

```csharp
public enum SelectResult { Switched, NeedsConfirm, Unknown }
public sealed class PresetSession(TypesetStore store)
{
    public IReadOnlyList<string> Names { get; }
    public string Current { get; }        // preset in the editor, "" when there are none
    public string Active { get; }         // store.ActivePreset at last Reload/Select
    public PresetDraft Draft { get; }     // edited in place by the UI
    public bool IsDirty { get; }          // !Draft.SameAs(snapshot)
    public void Reload();                 // re-read Names and Active; if Current vanished → Active, else first, else ""
    public SelectResult Select(string name);   // dirty and name != Current → NeedsConfirm (no change); else load, store.Activate, Switched
    public void Save();                   // store.SaveDraft(Current, Draft); snapshot = Draft.Clone()
    public void Revert();                 // Draft = snapshot.Clone()
    public void ExternalActivate(string name); // Active = name; if !IsDirty and name exists → load it as Current
}
```

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Select_WhenClean_SwitchesAndActivates()     // Select("Kode") → Switched, Current=="Kode", store.ActivePreset=="Kode"
[Fact] public void Select_WhenDirty_NeedsConfirm()             // Draft.Body.Size="99"; Select("Kode") → NeedsConfirm, Current unchanged, ActivePreset unchanged
[Fact] public void Revert_ClearsDirty()
[Fact] public void Save_ClearsDirty_AndPersists()
[Fact] public void ExternalActivate_WhenDirty_KeepsDraft()     // dirty on Laprak; ExternalActivate("Kode") → Active=="Kode", Current=="Laprak", IsDirty
[Fact] public void ExternalActivate_WhenClean_Follows()
[Fact] public void Reload_PicksUpExternalPreset()              // other IniFile adds [Presets] Extra; Reload → Names contains Extra
[Fact] public void Reload_CurrentDeletedExternally_FallsBack()
[Fact] public void Empty_HasNoCurrent()                        // after store.Reset(): Current=="", Names empty, IsDirty false
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter PresetSession`. Expected: FAIL to build.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: preset editing session`.

### Task 4: Shortcut capture and conflict rules

**Files:**
- Create: `v2/src/Typeset.Core/ShortcutCapture.cs`
- Modify: `v2/src/Typeset.Core/TypesetStore.Editing.cs`
- Test: `v2/tests/Typeset.Core.Tests/ShortcutCaptureTests.cs`

**Interfaces:**
- Consumes: `ShortcutParser` (Plan 1).
- Produces:
  - `public readonly record struct CaptureResult(string? Display, string? Error);`
  - `public static class ShortcutCapture { CaptureResult FromKey(uint modifiers, uint virtualKey, bool forHeading); }`. `modifiers` uses the same bits as `HotkeySpec` (Alt 1, Ctrl 2, Shift 4, Win 8). Display order is `Ctrl+Shift+Alt+Win+Key`, as in `eventToDisplay`.
  - `TypesetStore.string? CheckShortcut(ShortcutId id, string display)` returns `"Shortcut already in use"` or null, using the rules in `finishRec`: Heading clashes when `display+"+Right"` or `+Left` equals another shortcut. Any other shortcut clashes with every non-heading shortcut and with both heading arrows. The comparison ignores case.
  - `TypesetStore.void SetShortcut(ShortcutId id, string display)` writes `[Shortcuts]`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory]
[InlineData(2|4, 0x46, false, "Ctrl+Shift+F", null)]
[InlineData(8|4, 0x5A, false, "Shift+Win+Z", null)]          // order Ctrl, Shift, Alt, Win
[InlineData(2, 0x70, false, "Ctrl+F1", null)]
[InlineData(1, 0x20, false, "Alt+Space", null)]
[InlineData(2|1, 0x27, true, "Ctrl+Alt", null)]              // heading: arrow → modifiers only
[InlineData(2, 0x27, false, null, "Arrow keys are reserved for Heading")]
[InlineData(2, 0x46, true, null, "Heading requires an arrow key")]
[InlineData(0, 0x46, false, null, "Include Ctrl/Shift/Alt/Win")]
[InlineData(2, 0x0D, false, null, "Key not supported")]       // Enter; same for Tab 0x09, Backspace 0x08
[InlineData(2, 0xBA, false, null, "Key not supported")]       // OEM key
public void FromKey(uint mods, uint vk, bool heading, string? display, string? error)

[Fact] public void Check_RejectsSameAsOther()        // CheckShortcut(CapFig, "ctrl+shift+f") == "Shortcut already in use"
[Fact] public void Check_RejectsHeadingArrow()       // CheckShortcut(Format, "Ctrl+Alt+Right") rejected
[Fact] public void Check_HeadingAgainstOthers()      // set Format="Ctrl+Alt+Left"; CheckShortcut(Heading,"Ctrl+Alt") rejected
[Fact] public void Check_SameIdIsFine()              // CheckShortcut(Format,"Ctrl+Shift+F") == null
[Fact] public void Every_Display_Parses()            // each display produced by FromKey (non-heading) parses with ShortcutParser.Parse
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter ShortcutCapture`. Expected: FAIL to build.
- [ ] **Step 3: Implement.** Supported keys are the ones `ShortcutParser.KeyCode` accepts: A–Z, 0–9, F1–F24, Space, PgUp, PgDn, End, Home, Insert, Delete, and the arrows (heading only).
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: shortcut capture and conflict rules`.

### Task 5: Field steppers and color math

**Files:**
- Create: `v2/src/Typeset.Core/Editing/FieldSteps.cs`, `v2/src/Typeset.Core/Editing/ColorMath.cs`
- Test: `v2/tests/Typeset.Core.Tests/FieldStepsTests.cs`, `v2/tests/Typeset.Core.Tests/ColorMathTests.cs`

**Interfaces:**
- Produces:
  - `public static class FieldSteps { IReadOnlyList<string> BodySizes, CaptionSizes, HeadingSizes, Spacings, Aligns; string StepSize(string current, int dir, IReadOnlyList<string> list, string fallback); string StepPoints(string current, int dir); string ToggleStyle(string style, char which); }`
  - `public static class ColorMath { bool TryParseHex(string text, out int rgb); string ToHex(int rgb); (double H, double S, double L) ToHsl(int rgb); int FromHsl(double h, double s, double l); IReadOnlyList<string> Swatches; }`

- [ ] **Step 1: Write the failing tests**

```csharp
StepSize("12", +1, BodySizes, "12") == "14";  StepSize("20", +1, ...) == "20";  StepSize("abc", -1, BodySizes, "12") == "11"
StepSize("13", +1, CaptionSizes, "10") == "11"   // value not in list → starts from fallback, as index.html does
StepPoints("6", +1) == "7";  StepPoints("0", -1) == "0";  StepPoints("72", +1) == "72";  StepPoints("6.5", +1) == "7.5";  StepPoints("x", +1) == "1"
ToggleStyle("none",'b') == "b";  ToggleStyle("b",'i') == "bi";  ToggleStyle("bi",'b') == "i";  ToggleStyle("i",'i') == "none"
TryParseHex("#1E3A5F", out rgb) && rgb == 0x1E3A5F;  TryParseHex("1e3a5f", ...) is true;  TryParseHex("#12345", ...) is false
ToHex(0x1E3A5F) == "#1e3a5f"
FromHsl(ToHsl(c)) == c for every swatch
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter "FieldSteps|ColorMath"`. Expected: FAIL to build.
- [ ] **Step 3: Implement.** Numbers are formatted with `CultureInfo.InvariantCulture` and `"0.##"`. H is 0–360, S and L are 0–1. Round each channel to the nearest integer.
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: field steppers and color math`.

### Task 6: JSON export and import

**Files:**
- Create: `v2/src/Typeset.Core/Editing/PresetBackup.cs`
- Test: `v2/tests/Typeset.Core.Tests/PresetBackupTests.cs`

**Interfaces:**
- Consumes: Tasks 1–2.
- Produces:
  - `public readonly record struct ImportResult(int Imported, int Renamed, int Skipped);`
  - `public static class PresetBackup { string Export(TypesetStore store, DateTime now); ImportResult? Import(TypesetStore store, string json); }`. `Import` returns null when the file is not a Typeset backup, and writes nothing in that case.

Export format (byte-compatible with AHK `ExportPresetsToFile`, plus an optional `key` that 1.0.17 ignores):

```json
{"app":"Typeset","kind":"presets","version":1,"exported":"20261128093000","presets":{"Laprak":{"pack":"…","tabel":"…","gambar":"…","heading":"…","key":"A"}}}
```

`tabel`/`gambar`/`heading` hold the raw `[Captions_<n>]` values, `""` when the key is missing. Export uses `Utf8JsonWriter` with `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`, so names like `Laporan Résumé` stay readable. The file is written as UTF-8 without a BOM.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Export_ThenImportIntoEmpty_RoundTrips()     // fixture → Export → Reset → Import → same PresetNames, same RawPreset, same Captions values, same letters
[Fact] public void Import_StripsBom()
[Fact] public void Import_RenamesCollisions()                  // import "laprak" into fixture → "laprak (imported)"; again → "laprak (imported) 2"; Renamed==2 across both
[Fact] public void Import_SkipsEmptyName()                     // "  " entry → Skipped==1
[Fact] public void Import_NormalizesOldPack()                  // pack "Arial|11|0|0|1.15|0|6|#112233" → RawPreset == "Arial|11|1.15|0|6|#112233|Left|11111111|none"
[Fact] public void Import_EmptyCaption_NotWritten()            // tabel "" → ini.Read("Captions_X","Tabel") == ""
[Fact] public void Import_KeyUsedIfFree_ElseAuto()
[Theory] [InlineData("{}")] [InlineData("[]")] [InlineData("not json")] [InlineData("{\"app\":\"Other\",\"kind\":\"presets\",\"presets\":{}}")]
public void Import_Rejects(string json)                        // returns null; file bytes unchanged
[Fact] public void Import_1017File()                           // hand-written 1.0.17 export string without "key" imports fine
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter PresetBackup`. Expected: FAIL to build.
- [ ] **Step 3: Implement.** Parse with `JsonDocument`. Normalize each entry: body through `PresetPack.Body(StyleDraft.From(PresetConfig.Parse(pack)))`, which falls back to `NewDefault().Body` when the parse returns null. Write a non-empty caption or heading after parse and repack. Write everything with `ini.Write`; do not use `SaveDraft`, because `SaveDraft` would fill empty captions. Call `ResolveAndPersistKeys()` at the end, after writing any free `key`.
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: preset JSON export and import`.

### Task 7: Canvas toolkit and Settings window shell

**Files:**
- Create: `v2/src/Typeset.App/Ui/Gdi.cs` (move `Fill`, `RoundBox`, `DrawText`, `Measure`, `Blend` out of `SwitcherWindow.cs`)
- Create: `v2/src/Typeset.App/Ui/Settings/Canvas.cs`, `v2/src/Typeset.App/Ui/Settings/SettingsTheme.cs`, `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs`, `v2/src/Typeset.App/Ui/Settings/TextBox.cs`
- Modify: `v2/src/Typeset.App/Ui/SwitcherWindow.cs`, `v2/src/Typeset.App/Win32/NativeMethods.cs`, `v2/src/Typeset.App/Program.cs`, `v2/src/Typeset.App/HotkeyHost.cs`

**Interfaces:**
- Consumes: `PresetSession` (Task 3), `TypesetStore`, `Toast`, `TrimWorkingSet`.
- Produces:
  - `internal static class Gdi { Fill; RoundBox; DrawText; Measure; Blend }`, with the same signatures the popup uses today.
  - `internal sealed class Canvas`. Built per paint over a memory DC, with an origin and a DPI scale. It offers `int S(int px)` (96-DPI → device) and these draw calls, each of which also records a hit target: `Button(RECT r, string label, ButtonStyle style, Action onClick)` (`Normal`, `Primary`, `Danger`, `Ghost`), `Switch(RECT r, bool on, Action onToggle)`, `Segment(RECT r, IReadOnlyList<string> labels, int selected, Action<int> onPick)`, `Stepper(RECT r, string value, Action onMinus, Action onPlus)`, `ColorButton(RECT r, string hex, Action onClick)`, `Text(...)`, `Card(RECT r)`, `Divider(...)`. A disabled flag draws at 35 % opacity (blend toward the card color) and records no hit, matching `.row.off .ctl`. Hover: the target under the cursor draws `rgba(127,127,140,0.14)`.
  - `internal sealed class SettingsTheme`. Holds `Palette` plus `Panel2`, `Border2`, `Dim`, `Danger`, `Paper`, `PaperText`, `SwitchOff`, all from `ui/index.html` `:root` and `body.light`.
  - `internal sealed class TextBox : IDisposable { TextBox(nint parent, int id, nint font, SettingsTheme t); string Text { get; set; } void Place(RECT r); void Show(bool v); void Focus(); void SelectAll(); event Action? Changed; event Action? Enter; event Action? Escape; }`. It wraps a borderless `EDIT` child, colored through `WM_CTLCOLOREDIT` on the parent, and subclassed (`SetWindowSubclass`) for Enter and Esc.
  - `internal sealed class SettingsWindow { SettingsWindow(TypesetStore store, HotkeyHost hotkeys, Action openPopup); void Open(); bool IsOpenAndVisible { get; } void ShowToast(string text, ToastKind kind); void OnExternalActivate(string name); }`
  - `HotkeyHost` registers the `Menu` shortcut (binding id 7) and gains `ShortcutId.Menu` in its callback.

- [ ] **Step 1: Extract `Gdi`** from `SwitcherWindow` without changing behavior. Build and run the popup: it looks the same as before.
- [ ] **Step 2: Window lifecycle.**
  - `Open()` creates the window if it does not exist, or else restores it (`SW_RESTORE`) and brings it to the front.
  - Size and style follow Global Constraints. The window is centered on the monitor under the cursor.
  - `WM_DPICHANGED` uses the suggested rect.
  - Closing destroys the window and frees every GDI object, font, and child. It then calls `TrimWorkingSet()`.
  - `WM_ACTIVATE` (activated) calls `session.Reload()` and repaints. This covers Review Focus 1.
- [ ] **Step 3: Chrome**, measured from `ui/index.html`:
  - Header 40 px on `Panel2` with a bottom border. It shows the `[T]` logo (18 px, radius 4, accent, `T` in bold), `Typeset`, the badge `ACTIVE: <name>` (`-` when empty), and minimize and close buttons on the right. Clicking the badge calls `openPopup` (`SwitcherWindow.Toggle`).
  - Rail 60 px on `Panel2`: `Aa` (Body Text), a caption icon, and the Settings gear at the bottom. Each button is 38×38, radius 10. The active button sits on `Panel` with an accent glyph. Draw the icons as GDI lines; no image assets.
  - Main column padding `10 18 12`. The preset bar card sits on top (Task 8 fills it). The page area is clipped below it and scrolls with the wheel when its content is taller.
- [ ] **Step 4: Dirty bar and in-window toast.**
  - The dirty bar is centered 10 px from the bottom while `session.IsDirty`: an accent dot, `Unsaved changes`, `Save` (Ctrl S kbd), and `Revert` (Esc kbd).
  - Ctrl+S saves and shows the toast `Preset "<n>" saved!`. Esc reverts and shows `Changes reverted`, unless a popover, the font list, or recording is open; then it closes that first.
  - The in-window toast is a pill above the dirty bar, ok/error/info dot, 1.2 s (3.5 s for error).
- [ ] **Step 5: Confirm prompt.** One popover is reused for switch-with-unsaved-changes and close-with-unsaved-changes. The text is `Preset "<n>" has unsaved changes. Save first?` with the buttons `Cancel` / `Discard` / `Save`. Cancel keeps everything. Discard reverts, then continues. Save saves, then continues.
- [ ] **Step 6: Wiring in `Program`.**
  - Settings opens at startup unless `--tray` is passed.
  - Tray left click → `Open()`. Menu shortcut → `Open()`.
  - The `toast` sink given to `TypesetActions` and `SwitcherWindow` routes to `settings.ShowToast` while `IsOpenAndVisible` (not minimized), else to `Toast.Show`.
  - `SwitcherWindow` gets an `Action<string> onActivated` that calls `settings.OnExternalActivate`.
  - The popup's empty text becomes `No presets yet. Create one in Settings.`
- [ ] **Step 7: Manual check.** Run `dotnet run --project v2/src/Typeset.App -- --ini <temp copy>`.
  - The window opens, drags by the header, minimizes, and restores from the taskbar.
  - Both themes render after changing `Theme` in the INI and reopening.
  - Close, wait 5 s, then `Get-Process Typeset | % WorkingSet64` is under 15 MB.
- [ ] **Step 8: Commit** `v2: settings window shell and canvas toolkit`.

### Task 8: Preset bar and Body Text page

**Files:**
- Create: `v2/src/Typeset.App/Ui/Settings/PresetBar.cs`, `v2/src/Typeset.App/Ui/Settings/BodyPage.cs`, `v2/src/Typeset.App/Ui/Settings/StyleRows.cs`
- Modify: `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs`

**Interfaces:**
- Consumes: Tasks 2, 3, 5, 7.
- Produces:
  - `internal static class StyleRows { int Paint(Canvas c, int top, StyleDraft d, StyleRowsOptions o, Action changed); }`. It paints the two cards `Font & Size` (Font, Size, Style, Color) and `Spacing & Alignment` (Spacing, Alignment, Before, After). Each row has a toggle switch on the left that flips `d.Use[key]` and dims the control when off. Task 10 reuses it. `StyleRowsOptions` carries the size list, the second card's title, the font text box, `Action onFontList`, and `Action onColor`.
  - `PresetBar` paints into the preset card. It owns the name `TextBox` and its popovers.

- [ ] **Step 1: Preset bar.**
  - The dropdown shows `Current`. Clicking it opens a list popover of `session.Names`; picking a name calls `session.Select`. On `NeedsConfirm`, the Task 7 prompt appears, then the switch completes. When the switch succeeds, the toast is `Active preset: <n>`.
  - `New` and `Rename` swap the row for the inline editor (name `TextBox`, `Save`, `Cancel`). Enter saves and Esc cancels.
  - `New` calls `store.CreatePreset(name, session.Draft.Clone())`, or `PresetDraft.NewDefault()` when there are no presets. The toast is `New preset: <n>`.
  - `Rename` shows `Preset renamed to: <n>`.
  - Errors from the store appear as an error toast, and the editor stays open.
  - `Delete` opens the popover `Delete preset "<n>"?` with `Cancel` / `Delete` and then shows `Preset deleted: <n>`.
  - With no presets, the bar shows `No presets yet`, the note `Create your first preset to start formatting.`, and `Create preset`.
  - After each write, call `session.Reload()`.
- [ ] **Step 2: Body page header.** The page title is `Body Text` (20 px, bold) and the subtitle is `Paragraph typography for Format Text`.
- [ ] **Step 3: Body rows.** Paint them through `StyleRows` with `FieldSteps.BodySizes`.
  - Size and before/after use `FieldSteps.StepSize`/`StepPoints`. Bold and Italic use `ToggleStyle`. Spacing and alignment use segments; alignment segments use GDI line glyphs like the SVGs.
  - The font `TextBox` commits on change. An empty font becomes `Times New Roman` on save.
  - Each change calls `changed`, which invalidates the window and refreshes the dirty bar.
- [ ] **Step 4: Popup letter row** (new in v2). Add a card under the rows.
  - Label: `Popup letter`, followed by the subtle note `· pick the preset with this key in the popup`.
  - Control: the 14 letters of `PresetKeys.Order` as small mono key caps. The current letter is accent. Letters used by other presets are dimmed.
  - Clicking calls `store.SetPresetKey` immediately; it is not part of the draft. Errors become an error toast, success shows `Popup letter: <L>`.
- [ ] **Step 5: Document preview card.**
  - Header: `Document Preview`, plus the meta line `<font> • <size>pt • <spacing> • <align>`.
  - Paper: white paper (`Paper`/`PaperText`), radius 10. The sample sentence from `#previewText` in `ui/index.html` is drawn with `DrawTextW` `DT_WORDBREAK`, in the draft font at `size × 1.3` px (× DPI), with its weight, italic, and color. Justify falls back to left, because GDI has no justify. Line height is `spacing × font height`, drawn line by line.
  - A toggle that is off still previews the stored value, as `index.html` does.
- [ ] **Step 6: Manual check** against the temp INI.
  - Edit Laprak's size and save. The INI line matches `PresetPack.Body`, and Typeset AHK 1.0.17 opened on the same file shows the same values.
  - Create, rename, and delete a preset. Watch `[PresetKeys]` follow along.
  - Switch while dirty: the prompt appears.
- [ ] **Step 7: Commit** `v2: preset bar and body text page`.

### Task 9: Font list and color picker

**Files:**
- Create: `v2/src/Typeset.App/Ui/Settings/FontPopup.cs`, `v2/src/Typeset.App/Ui/Settings/ColorPopup.cs`
- Modify: `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs`, `v2/src/Typeset.App/Ui/Settings/BodyPage.cs`

**Interfaces:**
- Consumes: Tasks 5, 7, 8.
- Produces:
  - `internal sealed class FontPopup { void Open(RECT anchor, string filter, Action<string> onPick); void Close(); bool IsOpen; }`. Painted inside the Settings window as a popover; not a separate window.
  - `internal sealed class ColorPopup { void Open(RECT anchor, string hex, Action<string> onApply); void Close(); bool IsOpen; }`

- [ ] **Step 1: Font popup.**
  - Fonts come from `EnumFontFamiliesExW` (`DEFAULT_CHARSET`), skipping names that start with `@`, deduplicated and sorted. They are enumerated on first open and dropped when Settings closes.
  - Typing in the font `TextBox` filters the list (contains, ignoring case).
  - The combo arrow opens it unfiltered. Up/Down/Enter/Esc work from the text box.
  - Each row draws its name in its own face, 12 px. At most 8 rows show, and the list scrolls with the wheel.
- [ ] **Step 2: Color popover**, laid out like `#palPop`:
  - A hue/saturation wheel (render it once per open into a DIB at the device size), a vertical luminance bar with its % label, the previous and current split swatch, a hex `TextBox`, an eyedropper button, the 12-swatch grid, and `Cancel` / `Apply`.
  - Dragging uses `SetCapture`.
  - Eyedropper: capture the mouse and set a cross cursor. A click reads `GetPixel(GetDC(0), x, y)`, and Esc cancels.
  - Apply writes `ColorMath.ToHex` into the draft. An invalid hex disables Apply.
- [ ] **Step 3: Manual check.**
  - Type `cons` to filter down to Consolas, then pick it.
  - Pick a swatch, drag the wheel, and pick a color from the screen with the eyedropper.
  - Apply sets the color, Cancel leaves it, and clicking outside acts as Cancel.
- [ ] **Step 4: Commit** `v2: font list and color picker`.

### Task 10: Caption & Heading page

**Files:**
- Create: `v2/src/Typeset.App/Ui/Settings/CaptionPage.cs`
- Modify: `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs`

**Interfaces:**
- Consumes: `StyleRows` (Task 8), `FontPopup`/`ColorPopup` (Task 9), `PresetSession.Draft.Table/Figure/Heading`.

- [ ] **Step 1: Page head.**
  - Title `Caption & Heading`, subtitle `Caption & Heading Styles`.
  - A segment on the right: `Table` / `Figure` / `Heading`. The selection lives for the window's lifetime and starts at Table.
- [ ] **Step 2: Rows.** Use `StyleRows` on the selected `StyleDraft`.
  - The size list is `CaptionSizes` for Table and Figure, `HeadingSizes` for Heading, with fallbacks `10` and `12`.
  - The second card's title is `Alignment & Spacing`.
- [ ] **Step 3: Preview.**
  - Titles: `Caption Preview` for Table and Figure, `Heading Preview` for Heading. Use the meta line from Task 8.
  - Sample text: `Table 1.1 Sample Observation Results and Spectrophotometer Absorbance Measurements` for Table. For Figure and Heading, use the texts `renderCaptionPreview` in `ui/index.html` uses.
- [ ] **Step 4: Manual check.**
  - Set Kode's Figure spacing to 1.5 and save. `[Captions_Kode] Gambar` ends with `|1.5|<style>`.
  - Ctrl+Shift+G in Word now uses it.
  - Turn on Heading toggles, save, and check that Ctrl+Alt+Right applies them.
- [ ] **Step 5: Commit** `v2: caption and heading page`.

### Task 11: Settings page

**Files:**
- Create: `v2/src/Typeset.App/Ui/Settings/AppSettingsPage.cs`, `v2/src/Typeset.App/Win32/FileDialogs.cs`
- Modify: `v2/src/Typeset.App/HotkeyHost.cs`, `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs`, `v2/src/Typeset.App/Win32/NativeMethods.cs`

**Interfaces:**
- Consumes: Tasks 2, 4, 6, 7.
- Produces:
  - `HotkeyHost.bool TryRebind(ShortcutId id, string display)`. It unregisters that shortcut's ids and registers the new combo; for Heading, both arrows. On failure it re-registers the old combo and returns false.
  - `FileDialogs.string? Save(nint owner, string defaultName, string filter)` and `FileDialogs.string? Open(nint owner, string filter)`, through `GetSaveFileNameW`/`GetOpenFileNameW`.

- [ ] **Step 1: Header and theme.**
  - Page header `Settings` / `Shortcuts and app info.`
  - Theme card: `Theme` with the segment `Light` / `Dark`. Choosing one calls `store.SetTheme` and repaints. The popup picks the theme up the next time it opens.
- [ ] **Step 2: Always on Top.** The card has an `Always on Top` switch that calls `store.SetAlwaysOnTop` and `SetWindowPos(HWND_TOPMOST/NOTOPMOST)`. Smart Inline is not shown.
- [ ] **Step 3: Shortcuts.**
  - The card `Global Keyboard Shortcuts` has rows `Format Text`, `Select Preset`, `Table Caption`, `Figure Caption`, `Heading Cycler` (shown as `<mods>+Arrow`), and `Typeset Menu`. Each row shows its combo in mono, an `Edit` button, and the note `Click Edit, then press a new shortcut. Shortcuts already in use will be rejected with a warning.`
  - Recording: the row pulses and shows `Press a new shortcut… (Esc to cancel)`. While recording, every Typeset hotkey is unregistered so the old combo can be captured. Read `WM_KEYDOWN`/`WM_SYSKEYDOWN`, and build the modifiers from `GetKeyState` on Ctrl, Shift, Alt, LWin, and RWin.
  - Esc cancels. A `ShortcutCapture` error shows as an info toast and recording continues, as in 1.0.17.
  - On a valid capture:
    1. `CheckShortcut`. A clash shows `Shortcut already in use`.
    2. Re-register all hotkeys, then `TryRebind`. On failure the toast is `Failed to bind shortcut` and the INI is left alone.
    3. On success, `SetShortcut`, then the toast `Shortcut updated`.
  - Every exit from recording, including closing the window, restores the registrations.
- [ ] **Step 4: Preset Backup.**
  - `Export`: `FileDialogs.Save(…, "Typeset-presets.json", "JSON (*.json)")`, adding `.json` when it is missing, then `PresetBackup.Export` written as UTF-8 without BOM. Toast `Exported <n> preset(s).`, or `Export failed.` on error.
  - `Import`: `FileDialogs.Open`, then `PresetBackup.Import`.
    - null → `Import failed: not a Typeset backup.`
    - A read error → `Import failed: cannot read file.`
    - Otherwise `Imported <i> preset(s)[, <r> renamed][, <s> skipped].`, then `session.Reload()`.
  - Note under the buttons: `Save presets to JSON (cloud drive syncs PCs). Import merges the file here.`
- [ ] **Step 5: Reset.** The card has the danger border, the label `Restore all presets and settings to defaults`, and a `Reset` button. It opens a popover: `Discard all changes and restore defaults?` with `Cancel` / `Reset`. Confirming runs `store.Reset()`, `hotkeys.RegisterAll(store)`, `session.Reload()`, then the toast `Settings reset`.
- [ ] **Step 6: Version line.** Mono, subtle, centered: `Typeset v2.0.0-dev`.
- [ ] **Step 7: Manual check.**
  - Rebind Format to Ctrl+Shift+K; it works in Word and Ctrl+Shift+F no longer fires.
  - Try Ctrl+Shift+T on Format: rejected as in use.
  - Try a combo another app holds (start Typeset AHK and rebind CapFig to its combo): `Failed to bind shortcut`, the INI is unchanged, and the old CapFig still works.
  - Export, Reset, Import: all presets and letters come back.
  - Import a file exported by 1.0.17 works.
- [ ] **Step 8: Commit** `v2: settings page (shortcuts, theme, backup, reset)`.

### Task 12: Publish, memory gate, progress log

**Files:**
- Modify: `v2/scripts/measure-memory.ps1`, `v2/PROGRESS.md`

- [ ] **Step 1: Update the memory script.**
  - Start the app with `--tray`. The fixture copy already remaps shortcuts to `Ctrl+Alt+Shift+F7..F11`; add `Menu` to that remap.
  - Add a phase that opens Settings with the Menu combo, waits 2 s, sends `WM_CLOSE` to the Settings window (found by class `Typeset.v2.Settings`), waits 5 s, and measures.
  - Report the working set while Settings is open as well; it is informational and has no budget.
- [ ] **Step 2: Publish and measure.** Run `powershell -File v2\scripts\publish.ps1`, then `powershell -File v2\scripts\measure-memory.ps1`.
  - Expected: publish shows only the known ILCompiler warning.
  - Idle, after the popup cycles, and after the Settings open/close cycle are all under 15 MB.
- [ ] **Step 3: Update `PROGRESS.md`.**
  - Section 1 gets the new numbers and the exe size.
  - Section 2 gets the Plan 2 human checks (Tasks 7–11 manual steps) as `human check pending`.
  - Add one line on what Plan 3 still covers.
- [ ] **Step 4: Run every test.** `dotnet test v2/tests/Typeset.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `v2: settings memory gate and progress log`.
