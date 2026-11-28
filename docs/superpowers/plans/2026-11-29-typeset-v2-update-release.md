# Typeset v2 — Plan 3: Auto-Update, Fonts, Cleanup, Release 2.0.0 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make v2 a complete replacement for Typeset AHK. It updates itself from the same `update.json` as 1.0.x, registers the Geist font, removes the WebView files an AHK update leaves behind, and ships as release 2.0.0. A 1.0.15/1.0.17 user's updater can install that release.

**Architecture:** The rules are pure logic in `Typeset.Core` and unit tested: version compare, manifest parsing and URL validation, package layout checks, the legacy-cleanup decision, and the install script text. `Typeset.App` gets an `UpdateService` that does network I/O through `curl.exe`, the same as 1.0.17, so there is no TLS stack in the process and the exe and idle RAM stay small. Download progress is polled from the file size on a timer. The zip is extracted with `System.IO.Compression.ZipFile`. A helper `.bat` waits for the process to exit, runs `robocopy /E /XF *.ini`, and relaunches. The Settings page shows the Update Available card, the rail dot, and the version-line links.

**Tech Stack:** .NET 8 NativeAOT, C# latest, xUnit 2.5.3, Win32 P/Invoke, `curl.exe` and `robocopy` (both ship with Windows 10/11), `System.Text.Json` `JsonDocument`, `System.IO.Compression.ZipFile`, `System.Security.Cryptography.SHA256`.

**Spec:** `docs/superpowers/specs/2026-11-18-typeset-csharp-native-design.md`, sections "Fitur lain" (font, auto-update), "Rilis dan migrasi", and "RAM". Behavior references:
- `backup/doc-formatter-1.0.17-from-exe.ahk`: `InstallAppFonts` (~2145), `StartUpdateDownload`/`PollUpdateProgress`/`CancelUpdateDownload`/`FinishDownloadAndInstall` (~3717-3903).
- `ui/index.html` in the main checkout: `cmpVer`, `renderUpdate`, `checkForUpdate`, `manualCheck`, `openChangelog` (~1019-1190); `#updateCard` HTML and CSS; the `.app-ver` line (~879).
- `release/RELEASE.md` in the main checkout.

## Global Constraints

- Branch `v2-csharp`, worktree `.worktrees/v2-csharp`. Code under `v2/`. **Do not touch `main`, `update.json`, the GitHub release, or any remote.** Publishing 2.0.0 is the user's step (Task 6 prepares it).
- `PublishAot=true`, no WebView/WPF/WinForms, no `HttpClient`, no reflection-based JSON. `publish.ps1` warnings: only the known ILCompiler pin.
- Idle working set **< 15 MB**, including after an update check has run. Network and zip work happen out of process or only during install.
- Manifest URL: `https://raw.githubusercontent.com/rfibyzan/typeset/main/update.json`, fetched with a cache-busting `?t=<unix ms>`.
- Manifest format (unchanged from 1.0.x; `sha256` is a new optional field that 1.0.x ignores):
  `{ "version": "2.0.0", "url": "https://github.com/rfibyzan/typeset/releases/download/v2.0.0/Typeset-2.0.0.zip", "notes": "…", "size": <bytes>, "sha256": "<hex>" }`
- Accepted package URL prefix: `https://github.com/rfibyzan/typeset/releases/download/`. The changelog URL is `https://github.com/rfibyzan/typeset/releases`, plus `/tag/v<version>` when an update is available.
- Schedule: the first check runs 3 s after startup, then every 15 min while no update is shown, plus a manual "Check for updates". **Later** hides the card for that version for the rest of the session.
- Install never touches `*.ini`. The release zip never contains `typeset.ini`.
- Temp folder: `%TEMP%\Typeset_update\`. Download name: `Typeset-<version>.zip`.
- Fonts: copy `assets\fonts\*.ttf` (next to the exe) to `%LOCALAPPDATA%\Microsoft\Windows\Fonts`, call `AddFontResourceExW(dest, FR_PRIVATE=0x10, 0)`, and write `HKCU\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts` value `<file name> (TrueType)` = full path, as 1.0.17 does.
- Legacy cleanup (first start in an install folder): delete `ui\`, `WebView2Loader.dll`, `64bit\`, and `WebView2.ahk` next to the exe.
- User-visible strings in English, copied from 1.0.17:
  - Card: `Update Available`, `v<cur> -> v<new>`, `Update to v<new>`, `Later`, `Cancel`, `Installing`.
  - Notes: `Downloading… you can keep working`, `Installing… Typeset will close and reopen automatically`, `Update failed. Try again.`
  - Toasts: `Checking for updates...`, `You are up to date.`, `Update check failed. Try again.`
  - Version line: `Typeset v<ver> • View Changelog • Check for updates`.
- During development, never run against the live `C:\Users\Asus\Documents\AutoHotkey\typeset.ini` or the real `%TEMP%\Typeset_update` from an installed copy. Update tests use a local manifest through `--update-url` (Task 3).

## Review Focus

1. **v2 started from a folder that is not an AHK install** (the dev checkout, which holds `ui\` source and `doc-formatter.ahk`, or any folder with `.git`). Cleanup must delete nothing there. Pinned in Task 2 `Cleanup_SkipsDevFolder`.
2. **A truncated, wrong-size, wrong-hash, or non-Typeset zip.** Expected: the card shows `Update failed. Try again.`, nothing is copied, Typeset keeps running, and the temp files are removed. Pinned in Task 2 `FindPayload_RejectsZipWithoutExe` and Task 3 `Verify_*` tests plus a manual run with a bad local zip.
3. **Offline, GitHub down, or a malformed `update.json`.** An automatic check stays silent. A manual check shows `Update check failed. Try again.` Pinned in Task 1 `Parse_*` tests and Task 3 manual check with an unreachable `--update-url`.
4. **A manifest whose package URL points outside the repo** (an edited or hijacked `update.json`). It is treated as "no update" and never downloaded. Pinned in Task 1 `Parse_RejectsForeignUrl`.
5. **Update clicked with unsaved preset edits, or while recording a shortcut.** Update goes through the Save / Discard / Cancel prompt first, and recording stops (registrations restored) before the process exits. Pinned in Task 4 manual check.

---

### Task 1: Version and manifest rules

**Files:**
- Create: `v2/src/Typeset.Core/Update/AppVersion.cs`, `v2/src/Typeset.Core/Update/UpdateManifest.cs`
- Test: `v2/tests/Typeset.Core.Tests/UpdateManifestTests.cs`

**Interfaces:**
- Produces:
  - `public static class AppVersion { public const string Current = "2.0.0-dev"; public static int Compare(string a, string b); }`. `Compare` ports `cmpVer`: split on `.`, take the leading digits of each part as an int (`"0-dev"` → 0, garbage → 0), and pad missing parts with 0.
  - `public sealed record UpdateManifest(string Version, string Url, string Notes, long Size, string? Sha256)` with `public static UpdateManifest? Parse(string json, IReadOnlyList<string> allowedUrlPrefixes)` and `public bool IsNewerThan(string current) => AppVersion.Compare(Version, current) > 0;`
  - `public static class UpdateEndpoints { ManifestUrl; PackagePrefix; ChangelogBase; static string ChangelogFor(string? version); }`, holding the values from Global Constraints.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory]
[InlineData("2.0.0", "1.0.17", 1)] [InlineData("1.0.17", "1.0.15", 1)] [InlineData("1.0.9", "1.0.10", -1)]
[InlineData("2.0", "2.0.0", 0)] [InlineData("2.0.0-dev", "2.0.0", 0)] [InlineData("x", "0", 0)]
public void Compare(string a, string b, int sign)            // Math.Sign(AppVersion.Compare(a,b)) == sign

[Fact] public void Parse_Valid()                             // full manifest → fields; sha256 lowercased; notes "" when missing; size 0 when missing or non-numeric
[Fact] public void Parse_Bom()                               // leading U+FEFF accepted
[Theory] [InlineData("")] [InlineData("not json")] [InlineData("[]")] [InlineData("{\"version\":1,\"url\":\"…\"}")] [InlineData("{\"version\":\"2.0.0\"}")]
public void Parse_RejectsMalformed(string json)               // → null
[Theory]
[InlineData("http://github.com/rfibyzan/typeset/releases/download/v2.0.0/T.zip")]
[InlineData("https://github.com/someone/typeset/releases/download/v2.0.0/T.zip")]
[InlineData("https://github.com/rfibyzan/typeset/releases/download/../../evil/T.zip")]
[InlineData("https://github.com.evil.io/rfibyzan/typeset/releases/download/v2/T.zip")]
public void Parse_RejectsForeignUrl(string url)               // → null (Review Focus 4); reject any ".." segment
[Fact] public void Parse_RejectsBadSha()                      // sha256 present but not 64 hex chars → null
[Fact] public void IsNewer()                                  // 2.0.0 vs Current "2.0.0-dev" → false; 2.0.1 → true
[Fact] public void Changelog()                                // ChangelogFor(null) == ".../releases"; ChangelogFor("2.0.1") == ".../releases/tag/v2.0.1"
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter UpdateManifest`. Expected: build failure.
- [ ] **Step 3: Implement.** Use `JsonDocument`. `version` and `url` must be JSON strings; trim the version.
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: update manifest and version rules`.

### Task 2: Package layout, legacy cleanup, install script

**Files:**
- Create: `v2/src/Typeset.Core/Update/UpdatePackage.cs`, `v2/src/Typeset.Core/Update/LegacyCleanup.cs`, `v2/src/Typeset.Core/Update/ApplyScript.cs`
- Test: `v2/tests/Typeset.Core.Tests/UpdatePackageTests.cs`

**Interfaces:**
- Produces:
  - `public static class UpdatePackage { public static string? FindPayload(string extractedDir); }`. It returns `extractedDir` when it holds `Typeset.exe`, or else the single child directory that holds `Typeset.exe`. Otherwise it returns null. A payload containing any `*.ini` file is rejected (null).
  - `public static class LegacyCleanup { public static IReadOnlyList<string> Targets(string exeDir); public static void Run(string exeDir); }`
    - `Targets` returns only the existing entries among `ui`, `WebView2Loader.dll`, `64bit`, `WebView2.ahk`. It returns an empty list when `exeDir` contains `doc-formatter.ahk`, `.git`, or `Typeset.sln`/`v2` (a dev checkout).
    - `Run` deletes the targets and swallows `IOException` and `UnauthorizedAccessException` per entry.
  - `public static class ApplyScript { public static string Build(int waitPid, string sourceDir, string installDir, string exePath); }`. The `.bat` text, CRLF, ANSI-safe. It ports the 1.0.17 script: wait loop on `tasklist /FI "PID eq <pid>"`, `robocopy "<src>" "<dst>" /E /XF *.ini /NFL /NDL /NJH /NJS`, `start "" "<exe>"`, then self-delete with `(goto) 2>nul & del "%~f0"`. Paths are quoted. A path containing `"` or `%` throws `ArgumentException`.

- [ ] **Step 1: Write the failing tests** (temp dirs):

```csharp
[Fact] public void FindPayload_Root()                         // dir/Typeset.exe → dir
[Fact] public void FindPayload_SingleInnerFolder()            // dir/Typeset-2.0.0/Typeset.exe → inner
[Fact] public void FindPayload_RejectsZipWithoutExe()         // only ui/ → null (Review Focus 2)
[Fact] public void FindPayload_RejectsIni()                   // payload with typeset.ini → null
[Fact] public void Cleanup_ListsOnlyExisting()                // ui/ + WebView2Loader.dll present → those two
[Fact] public void Cleanup_SkipsDevFolder()                   // same + doc-formatter.ahk → empty; same + .git dir → empty (Review Focus 1)
[Fact] public void Cleanup_Run_DeletesTargets_KeepsIni()      // typeset.ini and assets/ survive
[Fact] public void Script_ExcludesIni_AndRelaunches()         // contains "/XF *.ini", "PID eq 1234", "start \"\" \"C:\\T\\Typeset.exe\"", "\r\n"
[Fact] public void Script_RejectsQuoteOrPercent()             // path with '"' or '%' → ArgumentException
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter UpdatePackage`. Expected: build failure.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS.
- [ ] **Step 5: Commit** `v2: update package layout, legacy cleanup, apply script`.

### Task 3: UpdateService (check, download, verify, install)

**Files:**
- Create: `v2/src/Typeset.App/Update/UpdateService.cs`, `v2/src/Typeset.App/Update/CurlProcess.cs`
- Modify: `v2/src/Typeset.App/Program.cs` (create the service, `--update-url <url>` dev flag, start the schedule)
- Test: `v2/tests/Typeset.Core.Tests/UpdateVerifyTests.cs` for the pure verify helper, which goes in Core as `Typeset.Core.Update.PackageVerifier`

**Interfaces:**
- Consumes: Tasks 1–2.
- Produces:
  - `public static class PackageVerifier { public static bool Verify(string file, long expectedSize, string? sha256); }` in Core. Size 0 means do not check the size; `sha256` null means do not check the hash. A missing file returns false.
  - `internal enum UpdatePhase { None, Available, Downloading, Installing, Failed }`
  - `internal sealed class UpdateService { UpdateService(Action<string, ToastKind> toast, Action<Action> confirmThenRun, string manifestUrl, IReadOnlyList<string> allowedPrefixes); UpdatePhase Phase; UpdateManifest? Offer; int Percent /* -1 = unknown */; bool Dismissed; event Action? Changed; void Start(); void CheckNow(bool manual); void Download(); void Cancel(); void Later(); }`

- [ ] **Step 1: Write the failing verify tests:**

```csharp
[Fact] public void Verify_SizeMismatch_False()
[Fact] public void Verify_ShaMismatch_False()
[Fact] public void Verify_Match_True()          // size + lowercase sha of a temp file
[Fact] public void Verify_Missing_False()
```

- [ ] **Step 2: Run** `dotnet test v2/tests/Typeset.Core.Tests --filter UpdateVerify`. Expected: build failure. Then implement `PackageVerifier` and run again. Expected: PASS.
- [ ] **Step 3: `CurlProcess`.** Start `%SystemRoot%\System32\curl.exe` with `CreateNoWindow`.
  - Check: `-L --fail --silent --show-error --max-time 8 <url>?t=<ms>`. Stdout is read on a background thread. The result comes back on the UI thread through `PostMessageW` to a message-only window owned by the service.
  - Download: `-L --fail --silent --show-error -o "<file>" <url>`. Keep the `Process` so Cancel can `Kill(true)` exactly its own child; no WMI.
  - A curl failure or a missing `curl.exe` is a failed check or download, never an exception out of the callback.
- [ ] **Step 4: `UpdateService` behavior** (1.0.17 parity):
  - `Start()` schedules the first check after 3 s and a 15-min repeat, which skips while `Dismissed` or `Phase` is not `None`/`Available`.
  - `CheckNow(manual)` behaves as follows:
    - A manual check clears `Dismissed` and shows `Checking for updates...`.
    - When the manifest is newer and not dismissed for that version, the phase becomes `Available` and `Changed` fires.
    - When the manifest is not newer and the check was manual, the toast is `You are up to date.`
    - A failure is silent unless manual; a manual failure shows `Update check failed. Try again.`
  - `Download()`:
    1. Calls `confirmThenRun(continuation)`; this stops recording and, when Settings is dirty, shows the unsaved-changes prompt. Cancel never runs the continuation.
    2. Deletes any old file and starts curl.
    3. Polls the file size every 400 ms. Percent = `got*100/size`, capped at 99, or -1 when size is 0.
    4. Done when curl exits with 0. A non-zero exit, or 150 polls with no growth, goes to `Failed`.
  - `Cancel()` kills curl, deletes the file, and returns to `Available`.
  - On done:
    1. `PackageVerifier.Verify`.
    2. Extract to `stage-<version>` with `ZipFile.ExtractToDirectory`, after clearing the stage first.
    3. `UpdatePackage.FindPayload`.
    4. Write `update_apply.bat` from `ApplyScript.Build(Environment.ProcessId, payload, AppContext.BaseDirectory, Environment.ProcessPath)`.
    5. Start the script hidden through `cmd /c`.
    6. Post `WM_QUIT` through the normal exit path, so the tray icon is removed and hotkeys are released.

    Any failure in these steps sets `Failed`, deletes the zip and stage, and keeps running.
  - `Later()` sets `Dismissed` for the offered version.
- [ ] **Step 5: `--update-url <url>` dev flag.** It replaces the manifest URL. The allowed prefixes then also accept `file:///`, for local tests only, and only when the flag is present.
- [ ] **Step 6: Manual check** with local files in a temp folder. Use a copy of the published exe in a temp "install" folder with a fixture INI; never the live INI.
  - (a) Manifest `version` 9.9.9 pointing to a good local zip, a copy of the published payload with a marker file. Update installs; the marker appears in the install folder; the INI bytes are unchanged; Typeset relaunches.
  - (b) A zip with the wrong size: `Failed`; the app keeps running; the stage is gone.
  - (c) An unreachable `--update-url`: the automatic check is silent; the manual check shows the toast.
  - (d) Cancel during a download: point the manifest at a large local file (≥ 500 MB, created with `fsutil file createnew`), size set to its length, and press Cancel within 1 s. The phase returns to `Available` and the file is gone.
- [ ] **Step 7: Commit** `v2: update service with curl download and self-install`.

### Task 4: Update card, rail dot, version-line links

**Files:**
- Create: `v2/src/Typeset.App/Ui/Settings/UpdateCard.cs`
- Modify: `v2/src/Typeset.App/Ui/Settings/AppSettingsPage.cs`, `v2/src/Typeset.App/Ui/Settings/SettingsWindow.cs` (or `Chrome.cs`, where the rail is drawn), `v2/src/Typeset.App/Program.cs`

**Interfaces:**
- Consumes: `UpdateService` (Task 3), `UpdateEndpoints.ChangelogFor` (Task 1).

- [ ] **Step 1: The card** at the top of the Settings page, shown while `Phase` is `Available`, `Downloading`, `Installing`, or `Failed` and the offer is not dismissed. Follow `#updateCard` and its CSS in `ui/index.html`:
  - Title `Update Available` and the version `v<cur> -> v<new>`. The version gets ` • <pct>%` or a spinner + `Downloading` while downloading, and a spinner + `Installing` while installing.
  - The note line shows the notes, or the phase note from Global Constraints.
  - Buttons per phase, as in `renderUpdate`: `Update to v<new>` (primary white) + `Later`; `Cancel`; a disabled `Installing`; on failure, `Update to v<new>` + `Later`.
  - A 3 px progress bar. It is indeterminate when the percent is -1; animate it from the existing pulse timer pattern, and stop the timer when idle.
- [ ] **Step 2: Rail dot.** Draw a red dot (`Danger`) on the Settings rail icon while the card would show and another page is active.
- [ ] **Step 3: Version line.** `Typeset v<AppVersion.Current> • View Changelog • Check for updates`, with the two links as underlined hit targets.
  - Changelog opens `ChangelogFor(offer?.Version)` with `ShellExecuteW(…, "open", url, …)`, only when the URL starts with `UpdateEndpoints.ChangelogBase`.
  - Check calls `CheckNow(true)`; it is ignored while downloading or installing.
- [ ] **Step 4: Wiring in `Program`.**
  - `confirmThenRun` closes no window by itself. When Settings is open and dirty, it runs `ConfirmUnsaved` and continues after Save or Discard. It always stops shortcut recording first.
  - `Changed` repaints Settings when it is open.
  - When an update becomes available while Settings is closed, show nothing; 1.0.17 also showed only the card.
- [ ] **Step 5: Manual check** with the Task 3 local manifest.
  - Screenshots of the card in `Available`, `Downloading` (stop mid-way), and `Failed`, in dark and light.
  - The rail dot is visible on Body Text.
  - Later hides the card and the dot for the session.
  - With a dirty preset, Update shows the prompt (Review Focus 5).
- [ ] **Step 6: Commit** `v2: update card, rail dot, changelog link`.

### Task 5: Geist registration, legacy cleanup at startup, publish layout

**Files:**
- Create: `v2/src/Typeset.App/AppFonts.cs`
- Modify: `v2/src/Typeset.App/Program.cs`, `v2/scripts/publish.ps1`

**Interfaces:**
- Consumes: `LegacyCleanup` (Task 2).
- Produces: `internal static class AppFonts { public static void Install(string exeDir); }`

- [ ] **Step 1: `AppFonts.Install`.** Port `InstallAppFonts` per Global Constraints.
  - Skip when `assets\fonts` is missing. Do not copy over an existing file. Every step goes in its own try block.
  - Run it at startup before any window is created, so `Fonts.IsInstalled("Geist")` finds the font.
- [ ] **Step 2: Cleanup at startup.** Call `LegacyCleanup.Run(AppContext.BaseDirectory)` at startup, after the single-instance check. It must not throw.
- [ ] **Step 3: `publish.ps1`.** Copy `assets\fonts\*.ttf` and `assets\fonts\OFL.txt` from the repo root into `v2\publish\assets\fonts\`.
- [ ] **Step 4: Manual check.**
  - Publish. Run `v2\publish\Typeset.exe --ini <temp>`.
  - Settings now renders in Geist; compare a screenshot to a Plan 2 one.
  - `%LOCALAPPDATA%\Microsoft\Windows\Fonts\Geist-Regular.ttf` exists.
  - Make a temp folder with a copy of the exe plus fake `ui\`, `WebView2Loader.dll`, `64bit\`, `WebView2.ahk`, `typeset.ini`: after start, only the four legacy entries are gone.
  - Copy the exe into a temp folder that also has `doc-formatter.ahk`: nothing is deleted.
- [ ] **Step 5: Commit** `v2: Geist font registration, legacy cleanup, publish fonts`.

### Task 6: Release 2.0.0 preparation

**Files:**
- Create: `v2/scripts/package.ps1`
- Modify: `v2/Directory.Build.props` (`Version` → `2.0.0`), `v2/src/Typeset.Core/Update/AppVersion.cs` (`Current` → `"2.0.0"`), `v2/PROGRESS.md`, `v2/RELEASE.md` (new)

- [ ] **Step 1: Version test.** Add `AppVersion_MatchesBuildProps` to `UpdateManifestTests`: it reads `Directory.Build.props` (path relative to the test assembly → repo) and asserts `<Version>` equals `AppVersion.Current`. Run it; it fails until both values are bumped. Bump both and run it again: PASS.
- [ ] **Step 2: `package.ps1`.**
  1. Runs `publish.ps1`.
  2. Builds `release\Typeset-2.0.0\` (repo-relative, under the worktree) containing `Typeset.exe` and `assets\fonts\` (TTF + OFL).
  3. Refuses to continue if any `*.ini` is present.
  4. Zips the folder as `release\Typeset-2.0.0.zip`, with the top folder inside, as 1.0.x zips have it.
  5. Prints the byte size, the SHA-256, and the exact `update.json` text for 2.0.0, using the Global Constraints URL format.
  6. Writes that `update.json` text to `release\update-2.0.0.json`. It never writes the repo-root `update.json`.
- [ ] **Step 3: AHK → v2 path check (manual, local).**
  - Expand the zip the way 1.0.17's `FinishDownloadAndInstall` does: `Expand-Archive` into a stage folder, find the inner folder with `Typeset.exe`, then `robocopy /E /XF *.ini`.
  - Target: a temp copy of the 1.0.15 release folder (`release\Typeset-1.0.15` in the main checkout) plus a fixture `typeset.ini`.
  - Start the resulting `Typeset.exe` and confirm:
    - the legacy files are gone;
    - the INI is unchanged;
    - the presets show;
    - the hotkeys register (Typeset AHK closed).
- [ ] **Step 4: Documentation.**
  - `v2/RELEASE.md`: how to publish 2.0.0. Run `package.ps1`. Create GitHub release `v2.0.0` and upload the zip. Merge `v2-csharp` into `main`. Replace `update.json` on `main` with `release\update-2.0.0.json`. The order matters: the zip must be downloadable before `update.json` points at it.
  - `PROGRESS.md`: the Plan 3 numbers, the remaining human checks, and "2.0.0 ready to publish, pending the human checks in section 2".
- [ ] **Step 5: Memory gate.** Run `measure-memory.ps1`; add an "after update check" reading by starting with a local `--update-url` manifest. Expected: all phases under 15 MB.
- [ ] **Step 6: Commit** `v2: release 2.0.0 packaging and guide`. Do not commit `release\` artifacts; they are ignored by `.gitignore` (`release/*.zip`, `release/Typeset-*/`). Check that `release/update-2.0.0.json` is ignored as well, and add it to `.gitignore` if it is not.
