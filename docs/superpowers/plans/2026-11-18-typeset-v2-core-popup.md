# Typeset v2 — Plan 1: Core + Popup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A C# NativeAOT `Typeset.exe` that reads the user's existing `typeset.ini`, formats Word text through the same global shortcuts as Typeset AHK 1.0.17, and offers an instant native preset popup where each preset is picked with one fixed letter.

**Architecture:** Two projects, following Glide. `Typeset.Core` is pure logic: INI access, the config parsers, preset letters, popup row model, shortcut parsing, and formatting rules written against an `IFormatTarget` interface, all unit tested. `Typeset.App` is the Win32 shell: message loop, `RegisterHotKey`, hand-written IDispatch calls into Word, a GDI-painted popup created once and then shown/hidden, toast, and tray. Every action reads `typeset.ini` fresh, so edits made by Typeset AHK show up without a restart.

**Tech Stack:** .NET 8 (SDK 8.0.426), C# latest, NativeAOT (`PublishAot`), xUnit 2.5.3, Win32 via `DllImport`/function pointers (no WinForms/WPF/WebView).

**Spec:** `docs/superpowers/specs/2026-11-18-typeset-csharp-native-design.md`. The behavior reference is `backup/doc-formatter-1.0.17-from-exe.ahk` (function names cited below are from that file).

**Out of scope (later plans):** Plan 2 = native Settings window (preset editor, letter editing, shortcut recorder, theme, export/import, reset) and the `Menu` shortcut. Plan 3 = auto-update, cleanup of old WebView files, Geist font registration, release 2.0.0.

## Global Constraints

- Branch `v2-csharp`. All v2 code under `v2/`. Do not touch `main`'s `update.json` or the AHK files, and do not commit the user's uncommitted `ui/` changes.
- `PublishAot=true`, no WebView, WPF, WinUI, or WinForms. Idle working set target: **under 15 MB** with the popup hidden.
- Storage is `typeset.ini` in the exe folder (override with `--ini <path>`), read and written only through `GetPrivateProfileStringW` / `GetPrivateProfileSectionW` / `WritePrivateProfileStringW`. A file v2 creates must start with the UTF-16 LE BOM `FF FE`.
- No caching of INI data between actions. Every hotkey re-reads the file.
- The popup **only changes the active preset**. It never applies formatting.
- Letter order: `ASDFGQWERTXCVB` (14). Letters never move on their own. They are stored in the new section `[PresetKeys]`.
- Smart Inline is dropped. `[Settings] SmartInline` is ignored and never deleted.
- Default shortcuts (1.0.17): Format=`Ctrl+Shift+F`, Switcher=`Win+Shift+Z`, CapTable=`Ctrl+Shift+T`, CapFig=`Ctrl+Shift+G`, Heading=`Ctrl+Alt` (+Left/Right), Menu=`Win+Shift+X`.
- User-visible strings stay in English, matching 1.0.17.
- During development, run against a **copy** of the user's INI (`backup/typeset-2026-11-18.ini` copied to a temp folder), never the live `C:\Users\Asus\Documents\AutoHotkey\typeset.ini`.

## Review Focus

1. **Typeset AHK still running.** Its hotkeys hold the same combos, so `RegisterHotKey` fails. The user should see one error toast listing the shortcuts that could not be registered and saying to close Typeset AHK. v2 must not silently do nothing. Pinned in Task 8 (`HotkeyHost` failure list) and Task 11 manual check.
2. **INI edited by AHK while v2 runs** (new preset, rename, active preset changed). The next hotkey must reflect it without a restart. Pinned in Task 3 test `Store_SeesExternalWrite`.
3. **Preset with a non-numeric size/before/after.** Show an error toast naming the preset and field, and change nothing in Word (1.0.17 showed a misleading "Select text in Word first."). Pinned in Task 6 test `InvalidSize_ThrowsBeforeAnySet`.
4. **Focus after the popup closes.** After a letter, Esc, or a click outside, the window that was in front before (Word) gets focus back, so Ctrl+Shift+F and typing work immediately. Pinned in Task 9 step (restore `previousForeground`) and Task 11 manual check.
5. **First run with no `typeset.ini`.** The file is created as UTF-16 LE with BOM, so AHK and v2 both keep non-ASCII preset names intact (e.g. `Laporan Résumé`). Pinned in Task 2 test `NewFile_HasUtf16Bom_AndRoundTripsNonAscii`.

---

### Task 1: Solution scaffold and branch

**Files:**
- Create: `v2/Typeset.sln`, `v2/Directory.Build.props`, `v2/Directory.Build.targets`, `v2/.gitignore`
- Create: `v2/src/Typeset.Core/Typeset.Core.csproj`
- Create: `v2/src/Typeset.App/Typeset.App.csproj`, `v2/src/Typeset.App/Program.cs` (stub `Main` returning 0)
- Create: `v2/tests/Typeset.Core.Tests/Typeset.Core.Tests.csproj`, `v2/tests/Typeset.Core.Tests/SmokeTests.cs`

**Interfaces:**
- Produces: namespaces `Typeset.Core`, `Typeset.App`. Tests reference Core only.

- [ ] **Step 1:** `git checkout -b v2-csharp` from `main` (uncommitted `ui/` changes stay unstaged).
- [ ] **Step 2:** Create the projects by copying the Glide pattern:
  - `Directory.Build.props` is Glide's (`D:\Kodingan\GitHub\Glide\Directory.Build.props`) with `Version=2.0.0-dev`, `RepositoryUrl=https://github.com/rfibyzan/typeset`.
  - `Directory.Build.targets` pins `Microsoft.DotNet.ILCompiler` 8.0.34 exactly like Glide.
  - Core csproj = `Glide.Core.csproj` with `RootNamespace=Typeset.Core`, plus `<SupportedOSPlatform>windows</SupportedOSPlatform>`.
  - App csproj = `Glide.App.csproj` with `AssemblyName=Typeset`, `RootNamespace=Typeset.App`, `ApplicationIcon=..\..\..\assets\typeset.ico`, and only the Core project reference. Keep `PublishAot`, `InvariantGlobalization`, the GC settings, and `ConserveMemory=5`.
  - Tests csproj = Glide's test csproj pointing at Typeset.Core.
  - `.gitignore`: `bin/`, `obj/`, `publish/`.
- [ ] **Step 3:** `SmokeTests.Core_Assembly_Loads` asserts `typeof(Typeset.Core.IniFile).Assembly` is not null. It fails to compile until Task 2, so for this task use `Assert.True(true)`.
- [ ] **Step 4:** Run `dotnet build v2/Typeset.sln` and `dotnet test v2/tests/Typeset.Core.Tests`. Expected: build succeeds, 1 test passes.
- [ ] **Step 5:** Commit: `git add v2 && git commit -m "v2: scaffold C# solution"`.

### Task 2: `IniFile` — Win32 profile API wrapper

**Files:**
- Create: `v2/src/Typeset.Core/IniFile.cs`
- Test: `v2/tests/Typeset.Core.Tests/IniFileTests.cs`
- Test fixture: `v2/tests/Typeset.Core.Tests/Fixtures/typeset-2026-11-18.ini` (byte-for-byte copy of `backup/typeset-2026-11-18.ini`, `<None CopyToOutputDirectory="PreserveNewest" />`)

**Interfaces:**
- Produces:
  ```csharp
  public sealed class IniFile(string path) {
      public string Path { get; }
      public bool Exists { get; }
      public string Read(string section, string key, string fallback = "");
      public IReadOnlyList<KeyValuePair<string, string>> ReadSection(string section); // file order
      public void Write(string section, string key, string value);
      public void CreateEmptyUtf16();   // writes FF FE only; no-op if file exists
  }
  ```

- [ ] **Step 1: Write the failing tests:**
  - `ReadsUserFixture`: `Read("Settings","ActivePreset")=="Laprak"`, and `ReadSection("Presets")` keys in order are `["Laprak","Kode","Kode Sisipan","TP"]`.
  - `Read_MissingKey_ReturnsFallback`: `Read("Nope","X","d")=="d"`.
  - `Write_ThenRead_RoundTrips` on a temp copy of the fixture.
  - `NewFile_HasUtf16Bom_AndRoundTripsNonAscii`: `CreateEmptyUtf16()` then `Write("Presets","Laporan Résumé","x")`. The first two bytes must be `0xFF,0xFE`, and reading it back must return `"x"`.
- [ ] **Step 2:** Run `dotnet test v2/tests/Typeset.Core.Tests --filter IniFileTests`. Expected: FAIL (type missing).
- [ ] **Step 3:** Implement with `[DllImport("kernel32", CharSet=Unicode)]` `GetPrivateProfileStringW` (32,767-char buffer), `GetPrivateProfileSectionW` (split on `\0`, then on the first `=`), and `WritePrivateProfileStringW`. Values are `Trim()`med the same way AHK `IniRead` does.
- [ ] **Step 4:** Run the same filter. Expected: 4 passed.
- [ ] **Step 5:** Commit: `v2: IniFile over Win32 profile API`.

### Task 3: Config parsers and `TypesetStore`

**Files:**
- Create: `v2/src/Typeset.Core/Config/PresetConfig.cs`, `CaptionConfig.cs`, `HeadingConfig.cs`, `WordColor.cs`
- Create: `v2/src/Typeset.Core/TypesetStore.cs`
- Test: `v2/tests/Typeset.Core.Tests/PresetConfigTests.cs`, `CaptionConfigTests.cs`, `HeadingConfigTests.cs`, `TypesetStoreTests.cs`

**Interfaces:**
- Consumes: `IniFile` (Task 2).
- Produces:
  ```csharp
  public enum CaptionKind { Table, Figure }               // INI keys "Tabel", "Gambar"
  public enum ShortcutId { Format, Switcher, CapTable, CapFig, Heading, Menu }
  public sealed record PresetConfig(string Font, string Size, string Spacing, string Before, string After,
      string Color, string Align, string Style, IReadOnlySet<string> Use) {
      public static PresetConfig? Parse(string raw); }     // null when < 7 fields
  public sealed record CaptionConfig(/* same fields */ ...) {
      public static CaptionConfig Parse(string raw, string defaultAlign); }
  public sealed record HeadingConfig(/* same fields */ ...) {
      public static HeadingConfig Parse(string raw); }
  public static class WordColor { public static int FromHex(string hex); } // BGR, 0 on invalid
  public sealed class TypesetStore(IniFile ini) {
      public void EnsureDefaults();
      public string ActivePreset { get; }
      public void Activate(string name, DateTime now);      // ActivePreset + [LastUsed] yyyyMMddHHmmss
      public IReadOnlyList<string> PresetNames();           // [Presets] file order
      public string? RawPreset(string name);
      public CaptionConfig GetCaption(string preset, CaptionKind kind);
      public HeadingConfig GetHeading(string preset);
      public string GetShortcut(ShortcutId id);            // falls back to 1.0.17 default when empty
      public bool IsDarkTheme { get; }                      // Theme != "light"
      public IReadOnlyDictionary<string, DateTime> LastUsed(); // case-insensitive keys
  }
  ```
  `Use` holds the property names that are on: `font size style color spacing align before after`.

- [ ] **Step 1: Write the failing tests**, porting `ParsePresetConfig`, `ParseCaptionConfig`, and `ParseHeadingConfig` from 1.0.17. Use these exact cases:
  - Preset v2 `"Times New Roman|12|1.5|0|0|#000000|Justify|11011111|none"`: Use = all except `style`; Spacing `"1.5"`; Align `"Justify"`.
  - Preset v2 `"Courier New|10|1.0|0|0|#000000|Left|11010011|none"`: Use = `{font,size,color,before,after}`.
  - Preset 8-col old `"Arial|11|1|0|1.15|6|6|#FF0000"`: Spacing `1.15`, Before `6`, After `6`, Color `#FF0000`, Align `Left`, Use all 8 on.
  - Preset 7-col new `"Arial|11|1.5|0|0|#112233|Center"`: Align `Center`, Color `#112233`.
  - Preset 7-col ancient `"Arial|11|1|0|2.0|3|4"`: Spacing `2.0`, Before `3`, After `4`, Color `#000000`, Align `Left`.
  - Preset `"a|b|c"`: `null`.
  - Caption 8-flag `"Times New Roman|10|Left|0|0|#000000|11111111|1.0|none"`: Use includes `spacing` and `style`, Spacing `1.0`, Style `none`.
  - Caption 7-flag `"Times New Roman|10|Center|0|0|#000000|1111111|1.5"`: Spacing `1.5`, Use excludes `style`.
  - Caption 6-flag `"Arial|9|Right|2|3|#00FF00|101010"`: Use = `{font,color,before,spacing}` (spacing stays on by default), Spacing `1.0`.
  - Caption legacy `"Arial|9|1|0|Center|4|5|#0000FF"`: Align `Center`, Before `4`, After `5`, Color `#0000FF`.
  - Caption legacy 6-col `"Arial|9|Right|2|3|#00FF00"`: Align `Right`.
  - Caption `""` with defaultAlign `"Center"`: Font `Times New Roman`, Size `10`, Align `Center`, Use = all except `style`.
  - Heading `"Times New Roman|12|b|#000000|Left|1.5|0|0|11110111"`: Use = `{font,size,style,color,spacing,before,after}`, Style `b`.
  - Heading `""` or bad flags: Use empty.
  - `WordColor.FromHex("#4472C4") == 0xC47244`, `FromHex("#12") == 0`.
  - Store (temp copy of fixture): `ActivePreset=="Laprak"`, `GetCaption("Kode", Figure).Spacing=="1.5"`, `GetShortcut(Switcher)=="Win+Shift+Z"`. When the preset has no `Captions_` section, `GetCaption` falls back to `[CaptionTabel]` with Spacing `1.0` and Use = all except `style`.
  - `Activate("Kode", new DateTime(2026,11,18,9,5,7))` writes `ActivePreset=Kode` and `[LastUsed] Kode=20261118090507`.
  - `Store_SeesExternalWrite`: write `[Settings] ActivePreset=TP` through a **second** `IniFile` instance. The first store then returns `"TP"`.
  - `EnsureDefaults_OnMissingFile`: creates the file with a BOM, and writes every key that 1.0.17 writes on first run (Settings, CaptionTabel/CaptionGambar defaults including `SpaceBefore=6`, all six default shortcuts). On an existing file it only fills missing keys and never overwrites.
- [ ] **Step 2:** Run `dotnet test v2/tests/Typeset.Core.Tests`. Expected: FAIL (types missing).
- [ ] **Step 3:** Implement as straight ports of the 1.0.17 functions, keeping branch order exactly (caption: 8-flag, 7-flag, 6-flag, legacy ≥7, ≥6). `EnsureDefaults` also migrates `doc_formatter.ini` in the same folder the way 1.0.17 does: move it if `typeset.ini` is missing, delete it if both exist.
- [ ] **Step 4:** Run the tests. Expected: all pass.
- [ ] **Step 5:** Commit: `v2: config parsers and store (1.0.17 parity)`.

### Task 4: Preset letters

**Files:**
- Create: `v2/src/Typeset.Core/PresetKeys.cs`
- Modify: `v2/src/Typeset.Core/TypesetStore.cs` (add `ReadPresetKeys`, `WritePresetKey`)
- Test: `v2/tests/Typeset.Core.Tests/PresetKeysTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public static class PresetKeys {
      public const string Order = "ASDFGQWERTXCVB";
      // Result maps every preset that got a letter. `added` = assignments not in `stored`.
      public static IReadOnlyDictionary<string, char> Resolve(IReadOnlyList<string> presetNames,
          IReadOnlyDictionary<string, char> stored, out IReadOnlyList<KeyValuePair<string, char>> added);
  }
  // TypesetStore:
  public IReadOnlyDictionary<string, char> ReadPresetKeys();   // [PresetKeys], case-insensitive names, uppercase chars
  public void WritePresetKey(string preset, char key);
  public IReadOnlyDictionary<string, char> ResolveAndPersistKeys(); // Resolve + write `added`
  ```

- [ ] **Step 1: Write the failing tests:**
  - Fresh, `["Laprak","Kode","Kode Sisipan","TP"]` with nothing stored: `A,S,D,F`, and all 4 in `added`.
  - Stored `{Kode:'K'}`: `'K'` is not in Order, so it is ignored and Kode gets the next free letter.
  - Stored `{Kode:'A'}` with fresh Laprak: Kode keeps `A`, and Laprak gets `S`. **Letters never move.**
  - Delete `Kode` from names (stored `{Laprak:A,Kode:S,TP:D}`): Laprak `A` and TP `D` are unchanged, `S` is free, and a new preset `X1` gets `S`.
  - Duplicate stored letters `{Laprak:A,TP:A}`: the first name in preset order keeps it, and the other gets the next free letter.
  - 15 presets with nothing stored: the 15th is absent from the result.
  - A stale stored name (not in names) is ignored and does not block its letter.
- [ ] **Step 2:** Run `--filter PresetKeysTests`. Expected: FAIL.
- [ ] **Step 3:** Implement `Resolve`: walk the names in order and keep valid, unique stored letters. Then walk again and give each preset without a letter the first free letter in `Order`. `ResolveAndPersistKeys` writes only `added` and never deletes entries.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `v2: fixed preset letters`.

### Task 5: Shortcut parsing and popup row model

**Files:**
- Create: `v2/src/Typeset.Core/ShortcutParser.cs`, `v2/src/Typeset.Core/SwitcherModel.cs`
- Test: `v2/tests/Typeset.Core.Tests/ShortcutParserTests.cs`, `SwitcherModelTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public readonly record struct HotkeySpec(uint Modifiers, uint VirtualKey); // MOD_ALT=1 CTRL=2 SHIFT=4 WIN=8
  public static class ShortcutParser {
      public static HotkeySpec? Parse(string display);        // "Win+Shift+Z"
      public static uint? ParseModifiers(string display);     // "Ctrl+Alt" (Heading)
  }
  public sealed record SwitcherRow(string Name, char? Key, bool IsActive, DateTime? LastUsed);
  public static class SwitcherModel {
      public static IReadOnlyList<SwitcherRow> Build(IReadOnlyList<string> names, IReadOnlyDictionary<string,char> keys,
          string active, IReadOnlyDictionary<string, DateTime> lastUsed, string filter);
      public static string? NameForKey(IReadOnlyList<SwitcherRow> rows, char key);
      public static string RelativeTime(DateTime then, DateTime now);
  }
  ```

- [ ] **Step 1: Write the failing tests:**
  - `Parse("Ctrl+Shift+F") == (2|4, 0x46)`, `Parse("Win+Shift+Z") == (8|4, 0x5A)`, `Parse("Ctrl+Alt+F5") == (2|1, 0x74)`, `Parse("Ctrl+PgDn").VirtualKey == 0x22`, `Parse("F")==null` (needs a modifier), `Parse("Hyper+F")==null`, `ParseModifiers("Ctrl+Alt") == 3`.
  - Named keys follow 1.0.17 `ShortcutToCombo`: Space, Delete, Insert, Home, End, PgUp, PgDn, arrows, and F1–F24. Single characters `A–Z`/`0–9` map to their VK. Any other key returns `null`.
  - `Build` order: rows with a letter come first in `Order` sequence, then rows without one sorted alphabetically (OrdinalIgnoreCase). `IsActive` is set for the active name, case-insensitive.
  - The filter `"kode"` keeps "Kode" and "Kode Sisipan" (contains, case-insensitive) and keeps their letters.
  - `NameForKey(rows,'s')` returns the preset with `S`. A letter that is not assigned returns `null`.
  - `RelativeTime` matches `relTime` in `ui/switcher.html`: <1 min `"just now"`, `"5 min ago"`, `"3 hr ago"`, 1 day `"yesterday"`, `"4 days ago"`, `"2 wk ago"`, `"3 mo ago"`.
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `v2: shortcut parser and switcher model`.

### Task 6: Formatting rules against `IFormatTarget`

**Files:**
- Create: `v2/src/Typeset.Core/Formatting/IFormatTarget.cs`, `FormatApplier.cs`, `HeadingCycler.cs`, `InvalidPresetValueException.cs`
- Test: `v2/tests/Typeset.Core.Tests/FormatApplierTests.cs` (with a `RecordingTarget : IFormatTarget` that logs `(property, value)` in order), `HeadingCyclerTests.cs`

**Interfaces:**
- Consumes: `PresetConfig`, `CaptionConfig`, `HeadingConfig`, `WordColor` (Task 3).
- Produces:
  ```csharp
  public interface IFormatTarget {
      string FontName { set; } float FontSize { set; } bool Bold { set; } bool Italic { set; } int FontColor { set; }
      int Alignment { set; } float SpaceBefore { set; } float SpaceAfter { set; }
      int LineSpacingRule { set; } float LineSpacing { set; }
  }
  public sealed class InvalidPresetValueException(string field) : Exception { public string Field { get; } }
  public static class FormatApplier {
      public static void ApplyPreset(IFormatTarget t, PresetConfig c);
      public static void ApplyCaption(IFormatTarget t, CaptionConfig c, CaptionKind kind);
      public static void ApplyHeading(IFormatTarget t, HeadingConfig c);
  }
  public static class HeadingCycler {
      public static int NextLevel(int outlineLevel, int direction); // 0 = Normal, 1..9
      public static int StyleFor(int level);                        // -1 Normal, -(level+1) heading
  }
  ```

- [ ] **Step 1: Write the failing tests:**
  - Line spacing: `"1.0"` sets Rule 0, `"1.5"` sets Rule 1, `"2.0"` sets Rule 2, `"1.15"` sets Rule 5 then LineSpacing 13.8, `"3"` sets only LineSpacing 36, and `"abc"` sets nothing and does not throw.
  - Alignment: Left 0, Center 1, Right 2, Justify 3. For a preset, an unknown value gives 0. For a caption, an unknown value gives 0 for Table and 1 for Figure. For a heading, an unknown value gives 0.
  - `ApplyPreset` with Laprak sets font, size, color, align, before, after, spacing in 1.0.17 order (font, size, style, color, align, before, after, spacing) and never sets Bold/Italic because style is off.
  - `ApplyPreset` with Kode Sisipan (`11010011`) sets only FontName, FontSize, FontColor, SpaceBefore, SpaceAfter. No alignment and no line spacing. **Smart Inline is gone, so no selection-shape logic is involved.**
  - Style `"bi"` with style on sets Bold=true and Italic=true. Style `"none"` sets both false.
  - `InvalidSize_ThrowsBeforeAnySet`: Size `"12pt"` with size on throws `InvalidPresetValueException{Field="size"}`, and the recording target has **zero** calls. The same applies to `before` and `after`. Numbers parse with `CultureInfo.InvariantCulture`.
  - Caption order follows 1.0.17: font, size, color, align, before, after, spacing, style.
  - `NextLevel(10,+1)==1`, `NextLevel(3,-1)==2`, `NextLevel(9,+1)==9`, `NextLevel(10,-1)==0`, `StyleFor(0)==-1`, `StyleFor(2)==-3`.
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement. Validate every enabled numeric field (size, before, after) **before** the first setter call.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `v2: formatting rules (1.0.17 parity)`.

### Task 7: Word over IDispatch (App)

**Files:**
- Create: `v2/src/Typeset.App/Word/Dispatch.cs`, `Variant.cs`, `WordSession.cs`, `ComNative.cs`

**Interfaces:**
- Consumes: `IFormatTarget` (Task 6).
- Produces:
  ```csharp
  internal sealed unsafe class Dispatch : IDisposable {
      public static Dispatch? GetActive(string progId);              // null when not running
      public object? Get(string name, params object[] args);         // DISPATCH_PROPERTYGET (|METHOD)
      public Dispatch GetObject(string name, params object[] args);
      public void Set(string name, object value);                     // DISPATCH_PROPERTYPUT, DISPID_PROPERTYPUT=-3
      public object? Call(string name, params object[] args);         // DISPATCH_METHOD
  }
  internal sealed class WordSession : IDisposable {
      public static WordSession? TryAttach();                         // GetActive("Word.Application")
      public IFormatTarget Selection { get; }                         // Selection.Font + Selection.ParagraphFormat
      public int SelectionOutlineLevel();                              // ParagraphFormat.OutlineLevel, 10 on failure
      public void SetSelectionStyle(int wdStyle);                      // Selection.Style = n
      public IEnumerable<IFormatTarget> SelectionParagraphRanges();    // Paragraphs.Item(i).Range, 1-based
      public IDisposable UndoRecord(string label);                     // UndoRecord.StartCustomRecord / End, as BeginWordUndo
  }
  ```

- [ ] **Step 1:** Implement `ComNative`:
  - `CoInitializeEx(STA)`, `CLSIDFromProgID`, and oleaut32 `GetActiveObject`.
  - `QueryInterface` for IID_IDispatch `00020400-0000-0000-C000-000000000046`.
  - `VariantClear`, `SysFreeString`.
- [ ] **Step 2:** Implement `Dispatch` by calling vtable slots through `delegate* unmanaged[Stdcall]`: slot 2 Release, 5 GetIDsOfNames, 6 Invoke. Arguments go in reverse order in `DISPPARAMS`.
- [ ] **Step 3:** Implement `Variant`, a 24-byte x64 `VARIANT`:
  - In: int→VT_I4, float/double→VT_R8, bool→VT_BOOL (-1/0), string→VT_BSTR, Dispatch→VT_DISPATCH.
  - Out: VT_I2/I4/R4/R8/BOOL/BSTR/DISPATCH/EMPTY.
  - An Invoke failure throws `COMException` carrying the `EXCEPINFO` description.
  - No `dynamic` and no `Marshal.GetObjectForIUnknown` (both are unavailable or trimmed under AOT).
- [ ] **Step 4:** Implement `WordSession`. The `Selection` adapter caches the `Font` and `ParagraphFormat` Dispatch objects and maps every `IFormatTarget` setter to one `Set`. `UndoRecord` only starts a record when `IsRecordingCustomRecord` is false, and swallows errors, matching 1.0.17.
- [ ] **Step 5:** Verify with a throwaway console path. Add `Program.cs` flag `--probe-word`, which attaches, prints `Selection.Font.Name`, sets the selection font to `Courier New`, and exits. With Word open and some text selected, run `dotnet run --project v2/src/Typeset.App -- --probe-word`. Expected: the old font name is printed, the selected text becomes Courier New, and one Ctrl+Z in Word reverts it.
- [ ] **Step 6:** Remove the probe flag, then commit: `v2: Word automation over IDispatch`.

### Task 8: App shell — message loop, hotkeys, actions, toast

**Files:**
- Create: `v2/src/Typeset.App/Program.cs` (replace stub), `Win32/NativeMethods.cs`, `HotkeyHost.cs`, `TypesetActions.cs`, `Ui/Palette.cs`, `Ui/Toast.cs`

**Interfaces:**
- Consumes: `TypesetStore`, `ShortcutParser`, `FormatApplier`, `HeadingCycler` (Core), `WordSession` (Task 7).
- Produces:
  ```csharp
  internal sealed class HotkeyHost {                       // message-only window (HWND_MESSAGE)
      public HotkeyHost(Action<ShortcutId, int> onHotkey);  // int = heading direction (+1/-1), else 0
      public IReadOnlyList<string> RegisterAll(TypesetStore store); // returns display strings that FAILED
  }
  internal sealed class TypesetActions(TypesetStore store, Action<string, ToastKind> toast) {
      public void FormatText(); public void Caption(CaptionKind kind); public void CycleHeading(int direction);
  }
  internal enum ToastKind { Ok, Error, Info }
  internal static class Toast { public static void Show(string message, ToastKind kind); }
  internal readonly record struct Palette(...)               // dark/light tokens, see Task 9
  ```

- [ ] **Step 1:** `Program.Main`:
  - Initialize COM STA.
  - Create the single-instance mutex `Local\Typeset.v2`. If it already exists, exit 0.
  - Resolve the INI path from `--ini <path>`, else `AppContext.BaseDirectory\typeset.ini`.
  - Call `store.EnsureDefaults()`, create `HotkeyHost`, create the switcher (Task 9) and tray (Task 10), register hotkeys, then run the `GetMessage` loop.
- [ ] **Step 2:** `HotkeyHost.RegisterAll`:
  - Register `Format`, `Switcher`, `CapTable`, and `CapFig` with `MOD_NOREPEAT (0x4000)`.
  - For Heading, register `ParseModifiers(Heading)` combined with `VK_RIGHT` (+1) and with `VK_LEFT` (-1).
  - Do **not** register `Menu` (Plan 2).
  - Collect every display string that fails to parse or register.
- [ ] **Step 3:** If the failure list is not empty, show the toast `"Shortcuts in use: <a, b>. Close Typeset AHK, then restart Typeset."` (Error kind). This covers Review Focus 1.
- [ ] **Step 4:** `TypesetActions` reproduces `ApplyPresetToWord`, `ApplyCaptionFormat`, and `CycleHeading` from 1.0.17 using Core plus `WordSession`, inside `UndoRecord`. The exact toast copy:
  - Format: `"Create a preset in Typeset first."` (Info), `"Preset '<n>' not found!"` (Error), `"Incomplete preset configuration!"` (Error), and `"Format applied: <n>"`.
  - Caption: `"Table Caption (<n>) applied"` / `"Figure Caption (<n>) applied"`. The ` (<n>)` part is omitted when no preset is active.
  - Heading: `"Style: Heading <k>"` / `"Style: Normal"`, and on a COM error `"Failed: <message>"` (Error). Heading formatting is applied to each paragraph range only when the level is ≥1 and a preset is active.
  - Word not running or no usable selection: `"Select text in Word first."` (Error).
  - New in v2: an invalid value gives `"Preset '<n>' has an invalid <field> value."` (Error). This covers Review Focus 3.
- [ ] **Step 5:** `Toast`:
  - One reusable `WS_POPUP` window with `WS_EX_TOOLWINDOW|WS_EX_TOPMOST|WS_EX_NOACTIVATE`, background `0x141416`.
  - A colored dot `●` (Ok `#10B981`, Error `#F87171`, Info `#A1A1AA`) followed by the text in Geist 9pt semibold white. Fall back to `Segoe UI` when Geist is not installed.
  - Position: 20 px from the right and 18 px from the bottom of the work area of the monitor under the cursor.
  - `AnimateWindow` blend 180 ms in and out. Duration 1200 ms, or 3500 ms for Error.
  - A new toast replaces the current one and restarts its timer.
  - Rounded corners via `DwmSetWindowAttribute(33, DWMWCP_ROUND)`.
- [ ] **Step 6:** Run `dotnet build v2/Typeset.sln`. Then run `dotnet run --project v2/src/Typeset.App -- --ini %TEMP%\tsv2\typeset.ini` (a copy of the fixture) with Typeset AHK closed. With text selected in Word:
  - Ctrl+Shift+F shows "Format applied: Laprak" and gives Times New Roman 12 justified.
  - Ctrl+Shift+T shows "Table Caption (Laprak) applied".
  - Ctrl+Alt+→ shows "Style: Heading 1".
  - With Typeset AHK running instead, the "Shortcuts in use" toast appears.
- [ ] **Step 7:** Commit: `v2: app shell, hotkeys, actions, toast`.

### Task 9: Native preset popup

**Files:**
- Create: `v2/src/Typeset.App/Ui/SwitcherWindow.cs`
- Modify: `v2/src/Typeset.App/Ui/Palette.cs`, `Program.cs` (wire Switcher hotkey → `SwitcherWindow.Toggle()`)

**Interfaces:**
- Consumes: `TypesetStore.ResolveAndPersistKeys`, `PresetNames`, `ActivePreset`, `LastUsed`, `Activate` (Tasks 3–4); `SwitcherModel` (Task 5); `Toast` (Task 8).
- Produces: `internal sealed class SwitcherWindow { public SwitcherWindow(TypesetStore store); public void Toggle(); public bool IsVisible { get; } }`

- [ ] **Step 1:** Create the window **once** at startup: `WS_POPUP`, `WS_EX_TOOLWINDOW|WS_EX_TOPMOST`, rounded corners, hidden, width 400. Follow Glide `SearchWindow` show/hide (`ShowWindow` SW_SHOW / SW_HIDE). It is never destroyed until exit.
- [ ] **Step 2:** `Toggle()` when visible hides it. When hidden it:
  1. Stores `previousForeground = GetForegroundWindow()`.
  2. Re-reads the store and resolves letters.
  3. Builds rows with an empty filter.
  4. Sizes the window: header 44 + rows × 34 (max 10 rows visible, then wheel/arrow scroll) + footer 32.
  5. Centers it on the monitor under the cursor.
  6. Shows it, calls `SetForegroundWindow`, and highlights the active row.
- [ ] **Step 3:** Paint with GDI double-buffering:
  - Header: "Typeset". When search mode is on, it shows the search text with a caret. Otherwise the subtle hint `/ search`.
  - Rows: the letter badge in JetBrains Mono (fallback Consolas) or `·` for no letter, the name, `●` in accent for the active row, and `RelativeTime` on the right in mono subtle.
  - Footer: `letter: activate · / search · Esc cancel`.
  - When there are no presets, show `"No presets yet. Create one in Typeset AHK."`
  - Dark tokens come from `ui/switcher.html` `:root`: bg `#0b0b0d`, panel `#17171c`, ctl `#111114`, border `#1e2029`, text `#f5f5f7`, muted `#a1a1aa`, subtle `#63636b`, accent `#10b981`. Light tokens come from the same file's light-theme block. `store.IsDarkTheme` chooses between them.
- [ ] **Step 4:** Keyboard (`WM_KEYDOWN`/`WM_CHAR`):
  - If Win, Ctrl, or Alt is held (`GetKeyState(...) < 0`), ignore letters. Shift is allowed.
  - Outside search mode:
    - A letter runs `NameForKey` and then `Activate`.
    - `/` enters search mode.
    - Up/Down move the highlight, and Enter activates the highlighted row.
    - Esc hides.
  - In search mode:
    - Characters append to the filter and rebuild the rows.
    - Backspace deletes one character.
    - Enter activates the highlight.
    - Esc clears the search, or hides when the search is already empty.
  - A mouse click on a row activates it.
- [ ] **Step 5:** Activate:
  1. `store.Activate(name, DateTime.Now)` (writes `ActivePreset` and `LastUsed`, the same as 1.0.17 `setActivePreset`).
  2. Hide.
  3. `Toast.Show("Active preset: <n>", Ok)`.

  **Never apply formatting.**
- [ ] **Step 6:** Hide (shared by Esc, a letter, a click, `WM_ACTIVATE` with `WA_INACTIVE`, and the hotkey pressed again):
  1. `ShowWindow(SW_HIDE)`.
  2. If `previousForeground` is still a window (`IsWindow`) and is not the popup, call `SetForegroundWindow(previousForeground)`. This covers Review Focus 4.
  3. Call `SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1)` to trim.
- [ ] **Step 7:** Manual check with Word focused:
  - Win+Shift+Z appears with no visible delay.
  - Releasing Win and pressing `S` shows the toast "Active preset: Kode", the popup disappears, and Word has focus (typing goes into the document).
  - Ctrl+Shift+F then formats as Kode.
  - `/ko` + Enter works.
  - Win still held + `S` opens the Snipping Tool and the popup does not activate anything.
  - Clicking outside the popup hides it.
- [ ] **Step 8:** Commit: `v2: native preset popup with fixed letters`.

### Task 10: Tray icon

**Files:**
- Create: `v2/src/Typeset.App/Ui/TrayIcon.cs`
- Modify: `v2/src/Typeset.App/Program.cs`

**Interfaces:**
- Consumes: `SwitcherWindow.Toggle()` (Task 9).
- Produces: `internal sealed class TrayIcon : IDisposable { public TrayIcon(Action onLeftClick, Action onExit); }`

- [ ] **Step 1:** Port the `Shell_NotifyIconW` pattern from Glide `src/Glide.App/Ui/TrayIcon.cs`:
  - Icon = the exe's own icon, tooltip `Typeset`.
  - Left click → `onLeftClick` (in Plan 1 this opens the popup; Plan 2 will change it to Settings, as in 1.0.17).
  - Right click → a menu with a single `Exit` item.
  - Re-add the icon on `TaskbarCreated`.
- [ ] **Step 2:** Run the app. Expected: the icon appears, left click opens the popup, and Exit ends the process and removes the icon.
- [ ] **Step 3:** Commit: `v2: tray icon`.

### Task 11: AOT publish, memory gate, end-to-end check

**Files:**
- Create: `v2/scripts/publish.ps1`, `v2/scripts/measure-memory.ps1`
- Create: `v2/PROGRESS.md` (results table, following Glide's `PROGRESS.md`)

- [ ] **Step 1:** `publish.ps1` runs `dotnet publish v2/src/Typeset.App -c Release -r win-x64 -o v2/publish`. Expected: a single `Typeset.exe` and zero AOT/trim warnings (warnings are errors).
- [ ] **Step 2:** `measure-memory.ps1 -Ini <copy>`:
  1. Starts the published exe and waits 10 s.
  2. Records `WorkingSet64`.
  3. Triggers the popup 5× by sending Win+Shift+Z and then Esc through a `keybd_event` P/Invoke declared with `Add-Type` in the script.
  4. Waits 5 s, records again, then kills the process.

  Expected: both values are **< 15 MB**. Write them to `PROGRESS.md`.
- [ ] **Step 3:** End-to-end manual run on a copy of the user's INI. Each case must pass, and the results get recorded in `PROGRESS.md`:
  1. Preset flow from the spec: Laprak paragraph, then `S` + Ctrl+Shift+F on a code block, `D` + Ctrl+Shift+F on an inline code word, then `A`.
  2. Caption Table/Figure picks up the per-caption 1.5 spacing from `Captions_Laprak` Gambar.
  3. The heading cycler applies the heading font from the preset.
  4. While v2 runs, AHK-style external edit: change `ActivePreset` in the INI copy with Notepad. The next Ctrl+Shift+F uses the new preset.
  5. Typeset AHK running shows the "Shortcuts in use" toast.
  6. Delete the INI copy and start again: a new file with BOM and defaults, and AHK 1.0.17 can open it.
- [ ] **Step 4:** Commit: `v2: publish script, memory gate, progress log`.
