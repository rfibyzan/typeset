using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Typeset.App.Ui;
using Typeset.Core.Update;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Update;

internal enum UpdatePhase { None, Available, Downloading, Installing, Failed }

/// <summary>
/// Update check, download, verify and self-install (1.0.17 parity). All state lives on the UI thread. curl runs out
/// of process; waiting for it, verifying and extracting run on the thread pool and report back by PostMessageW to
/// this service's message-only window, whose procedure applies the result.
/// </summary>
internal sealed unsafe class UpdateService : IDisposable
{
    private const string ClassName = "Typeset.v2.Update";
    private const uint WM_CHECK_DONE = WM_APP + 10;
    private const uint WM_DOWNLOAD_EXITED = WM_APP + 11;
    private const uint WM_INSTALL_READY = WM_APP + 12;

    /// <summary>
    /// Dev-only control channel, answered only when the service was created with <c>devControl</c> (the
    /// <c>--update-url</c> flag). wParam: 0 query, 1 check, 2 manual check, 3 download, 4 cancel, 5 later.
    /// Query returns <c>phase | (percent + 1) &lt;&lt; 8 | dismissed &lt;&lt; 16 | hasOffer &lt;&lt; 17</c>.
    /// It stands in for the update card until the UI exists, and lets the manual tests drive the service.
    /// </summary>
    private const uint WM_DEV_COMMAND = WM_APP + 20;

    private const nuint FirstCheckTimer = 1, RepeatTimer = 2, PollTimer = 3;
    private const uint FirstCheckDelayMs = 3000;
    private const uint RepeatMs = 15 * 60 * 1000;
    private const uint PollMs = 400;
    private const int StallPolls = 150;
    private const int MaxManifestChars = 64 * 1024;

    private static UpdateService? s_instance;

    private readonly Action<string, ToastKind> _toast;
    private readonly Action<Action> _confirmThenRun;
    private readonly string _manifestUrl;
    private readonly IReadOnlyList<string> _allowedPrefixes;
    private readonly bool _devControl;
    // curl --proto / --proto-redir: https only; the dev flag also allows file:// for local tests.
    private readonly string _protocols;
    private readonly nint _hwnd;

    private string? _dismissedFor;
    private bool _checking;
    private bool _manualPending;

    private Process? _download;
    private int _downloadGen;
    private bool _cancelling;
    private bool _stalled;
    private long _lastSize;
    private int _stallPolls;

    public UpdateService(Action<string, ToastKind> toast, Action<Action> confirmThenRun, string manifestUrl,
        IReadOnlyList<string> allowedPrefixes, bool devControl = false)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one UpdateService may exist.");
        _toast = toast;
        _confirmThenRun = confirmThenRun;
        _manifestUrl = manifestUrl;
        _allowedPrefixes = allowedPrefixes;
        _devControl = devControl;
        _protocols = devControl ? "=https,file" : "=https";
        RegisterWindowClass(ClassName, &WndProc);
        _hwnd = CreateWindowExW(0, ClassName, "Typeset", 0, 0, 0, 0, 0, HWND_MESSAGE, 0, GetModuleHandleW(0), 0);
        if (_hwnd == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        s_instance = this;
    }

    public UpdatePhase Phase { get; private set; }
    public UpdateManifest? Offer { get; private set; }
    /// <summary>Download progress 0..99, or -1 when unknown (no size in the manifest, or not downloading).</summary>
    public int Percent { get; private set; } = -1;
    /// <summary>Later was pressed for the offered version; cleared by a manual check or a newer version.</summary>
    public bool Dismissed { get; private set; }

    public bool ShouldShowCard => Offer is not null && !Dismissed
        && Phase is UpdatePhase.Available or UpdatePhase.Downloading or UpdatePhase.Installing or UpdatePhase.Failed;

    /// <summary>Phase, Offer, Percent or Dismissed changed. Raised on the UI thread.</summary>
    public event Action? Changed;

    /// <summary>The install script is running; the app must exit through its normal path so the bat can copy.</summary>
    public event Action? ExitRequested;

    // cmd metacharacters in the staging path would make the apply script unbuildable, so fall back to a folder
    // under LOCALAPPDATA when %TEMP% contains one.
    private static readonly string TempDir = ChooseTempDir();

    private static string ChooseTempDir()
    {
        string temp = Path.GetTempPath();
        if (temp.IndexOfAny("\"%&^|<>!".ToCharArray()) < 0)
            return Path.Combine(temp, "Typeset_update");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrEmpty(local) ? Path.Combine(temp, "Typeset_update") : Path.Combine(local, "Typeset", "update");
    }

    private static string ZipPath(string version) => Path.Combine(TempDir, $"Typeset-{version}.zip");
    private static string StagePath(string version) => Path.Combine(TempDir, $"stage-{version}");

    /// <summary>First check after 3 s, then every 15 min while nothing is dismissed or in progress.</summary>
    public void Start()
    {
        SetTimer(_hwnd, FirstCheckTimer, FirstCheckDelayMs, 0);
        SetTimer(_hwnd, RepeatTimer, RepeatMs, 0);
        // A finished install leaves its zip and stage behind (the old process cannot delete them); nothing is downloading yet.
        try
        {
            if (Directory.Exists(TempDir))
                DeleteStale();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void CheckNow(bool manual)
    {
        if (Phase is UpdatePhase.Downloading or UpdatePhase.Installing)
            return;
        bool dismissCleared = false;
        if (manual)
        {
            dismissCleared = Dismissed;
            Dismissed = false;
            _dismissedFor = null;
            _manualPending = true;
            _toast("Checking for updates...", ToastKind.Info);
        }
        if (_checking)
        {
            if (dismissCleared)
                RaiseChanged();
            return;
        }
        _checking = true;

        string url = _manifestUrl + (_manifestUrl.Contains('?') ? '&' : '?') + "t=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string proto = _protocols;
        nint hwnd = _hwnd;
        Task.Run(() =>
        {
            string? body = null;
            try
            {
                body = CurlProcess.Fetch(url, MaxManifestChars, proto);
            }
            catch
            {
                // Any failure is a failed check; _checking must still be cleared on the UI thread.
            }
            Post(hwnd, WM_CHECK_DONE, new CheckResult(body));
        });
        if (dismissCleared)
            RaiseChanged();
    }

    public void Download()
    {
        if (Offer is null || Phase is not (UpdatePhase.Available or UpdatePhase.Failed))
            return;
        _confirmThenRun(StartDownload);
    }

    public void Cancel()
    {
        if (Phase != UpdatePhase.Downloading || _download is null || _cancelling)
            return;
        // The exit notification finishes the cancel: the file is deleted only once curl has let go of it.
        _cancelling = true;
        KillTimer(_hwnd, PollTimer);
        CurlProcess.Kill(_download);
    }

    public void Later()
    {
        if (Offer is null)
            return;
        Dismissed = true;
        _dismissedFor = Offer.Version;
        RaiseChanged();
    }

    private void OnCheckDone(string? body)
    {
        _checking = false;
        bool manual = _manualPending;
        _manualPending = false;
        if (Phase is UpdatePhase.Downloading or UpdatePhase.Installing)
            return;

        UpdateManifest? m = body is null ? null : UpdateManifest.Parse(body, _allowedPrefixes);
        bool changed = false;
        if (m is null)
        {
            if (manual)
                _toast("Update check failed. Try again.", ToastKind.Error);
        }
        else if (!m.IsNewerThan(AppVersion.Current))
        {
            if (manual)
                _toast("You are up to date.", ToastKind.Info);
        }
        else if (!(Dismissed && _dismissedFor == m.Version))
        {
            bool newVersion = Offer is null || Offer.Version != m.Version;
            Offer = m;
            if (newVersion || Phase == UpdatePhase.None)
            {
                Phase = UpdatePhase.Available;
                Percent = -1;
                Dismissed = false;
                _dismissedFor = null;
            }
            changed = true;
        }
        TrimWorkingSet();
        if (changed)
            RaiseChanged();
    }

    private void StartDownload()
    {
        // The confirmation may have pumped messages; check again.
        if (Offer is not { } offer || Phase is not (UpdatePhase.Available or UpdatePhase.Failed))
            return;
        string zip = ZipPath(offer.Version);
        try
        {
            Directory.CreateDirectory(TempDir);
            DeleteStale();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Fail(offer);
            return;
        }

        Process? p = CurlProcess.StartDownload(offer.Url, zip, offer.Size, _protocols);
        if (p is null)
        {
            Fail(offer);
            return;
        }
        _download = p;
        int gen = ++_downloadGen;
        _cancelling = false;
        _stalled = false;
        _lastSize = 0;
        _stallPolls = 0;
        Phase = UpdatePhase.Downloading;
        Percent = offer.Size > 0 ? 0 : -1;
        SetTimer(_hwnd, PollTimer, PollMs, 0);

        nint hwnd = _hwnd;
        CurlProcess.ExitCodeAsync(p).ContinueWith(
            t => Post(hwnd, WM_DOWNLOAD_EXITED, new DownloadExit(gen, t.Result)), TaskScheduler.Default);
        RaiseChanged();
    }

    private void OnPoll()
    {
        if (Phase != UpdatePhase.Downloading || _cancelling || _stalled || _download is null || Offer is not { } offer)
            return;
        long got = 0;
        try
        {
            var info = new FileInfo(ZipPath(offer.Version));
            if (info.Exists)
                got = info.Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        if (got == _lastSize)
            _stallPolls++;
        else
        {
            _stallPolls = 0;
            _lastSize = got;
        }
        if (_stallPolls >= StallPolls)
        {
            // The exit notification turns this into Failed.
            _stalled = true;
            KillTimer(_hwnd, PollTimer);
            CurlProcess.Kill(_download);
            return;
        }

        int pct = offer.Size > 0 ? (int)Math.Min(99, got * 100 / offer.Size) : -1;
        if (pct != Percent)
        {
            Percent = pct;
            RaiseChanged();
        }
    }

    private void OnDownloadExited(DownloadExit exit)
    {
        if (exit.Gen != _downloadGen || Offer is not { } offer)
            return;
        KillTimer(_hwnd, PollTimer);
        _download?.Dispose();
        _download = null;

        if (_cancelling)
        {
            _cancelling = false;
            TryDeleteFile(ZipPath(offer.Version));
            Phase = UpdatePhase.Available;
            Percent = -1;
            TrimWorkingSet();
            RaiseChanged();
            return;
        }
        if (exit.Code != 0 || _stalled)
        {
            Fail(offer);
            return;
        }

        Phase = UpdatePhase.Installing;
        string zip = ZipPath(offer.Version), stage = StagePath(offer.Version);
        int gen = exit.Gen;
        nint hwnd = _hwnd;
        Task.Run(() => Post(hwnd, WM_INSTALL_READY, new InstallReady(gen, Prepare(zip, stage, offer))));
        RaiseChanged();
    }

    /// <summary>Verify, extract and locate the payload. Background thread; returns null on any failure.</summary>
    private static string? Prepare(string zip, string stage, UpdateManifest offer)
    {
        try
        {
            if (!PackageVerifier.Verify(zip, offer.Size, offer.Sha256))
                return null;
            if (Directory.Exists(stage))
                Directory.Delete(stage, recursive: true);
            Directory.CreateDirectory(stage);
            ZipFile.ExtractToDirectory(zip, stage);
            return UpdatePackage.FindPayload(stage);
        }
        catch
        {
            // Any failure here (bad zip, disk, path) is a failed install; the UI thread cleans up.
            return null;
        }
    }

    private void OnInstallReady(InstallReady ready)
    {
        if (ready.Gen != _downloadGen || Offer is not { } offer || Phase != UpdatePhase.Installing)
            return;
        if (ready.Payload is null)
        {
            Fail(offer);
            return;
        }
        try
        {
            string bat = Path.Combine(TempDir, "update_apply.bat");
            string script = ApplyScript.Build(Environment.ProcessId, ready.Payload, AppContext.BaseDirectory,
                Path.Combine(AppContext.BaseDirectory, "Typeset.exe"));
            File.WriteAllText(bat, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add(bat);
            using Process? cmd = Process.Start(info);
            if (cmd is null)
            {
                Fail(offer);
                return;
            }
        }
        catch (ArgumentException)
        {
            // ApplyScript refuses a path with a cmd metacharacter; retrying can never succeed.
            Fail(offer);
            _toast("Typeset can't update itself from this folder. Download the new version from GitHub.", ToastKind.Error);
            return;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Fail(offer);
            return;
        }
        // The script waits for this process to exit; leave through the tray's Exit path.
        ExitRequested?.Invoke();
    }

    private void Fail(UpdateManifest offer)
    {
        KillTimer(_hwnd, PollTimer);
        TryDeleteFile(ZipPath(offer.Version));
        TryDeleteDir(StagePath(offer.Version));
        Phase = UpdatePhase.Failed;
        Percent = -1;
        TrimWorkingSet();
        RaiseChanged();
    }

    /// <summary>Raised last in every transition; a throwing subscriber must not leave the state half-applied.</summary>
    private void RaiseChanged()
    {
        try
        {
            Changed?.Invoke();
        }
        catch
        {
            // The UI listener failed; the service state is already consistent.
        }
    }

    /// <summary>Leftovers of an earlier failed or interrupted run: any downloaded zip and stage folder.</summary>
    private static void DeleteStale()
    {
        foreach (string d in Directory.EnumerateDirectories(TempDir, "stage-*"))
            TryDeleteDir(d);
        foreach (string f in Directory.EnumerateFiles(TempDir, "*.zip"))
            TryDeleteFile(f);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteDir(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private int DevQuery() =>
        (int)Phase | ((Percent + 1) & 0xFF) << 8 | (Dismissed ? 1 : 0) << 16 | (Offer is null ? 0 : 1) << 17;

    private nint OnDevCommand(nint command)
    {
        switch ((int)command)
        {
            case 1: CheckNow(false); break;
            case 2: CheckNow(true); break;
            case 3: Download(); break;
            case 4: Cancel(); break;
            case 5: Later(); break;
        }
        return DevQuery();
    }

    public void Dispose()
    {
        KillTimer(_hwnd, FirstCheckTimer);
        KillTimer(_hwnd, RepeatTimer);
        KillTimer(_hwnd, PollTimer);
        // Exiting from the tray mid-download: stop our curl; the next download removes the partial zip.
        if (_download is { } p)
        {
            CurlProcess.Kill(p);
            p.Dispose();
            _download = null;
        }
        if (_hwnd != 0)
            DestroyWindow(_hwnd);
        s_instance = null;
    }

    private sealed record CheckResult(string? Body);
    private sealed record DownloadExit(int Gen, int Code);
    private sealed record InstallReady(int Gen, string? Payload);

    // Background results wait here, keyed by a token; only the token crosses the message. Any process on the
    // desktop can post to this window, so a forged or replayed token simply finds nothing.
    private static readonly object s_resultsLock = new();
    private static readonly Dictionary<int, object> s_results = [];
    private static int s_nextToken;

    /// <summary>Hands <paramref name="result"/> to the UI thread. Safe from any thread.</summary>
    private static void Post(nint hwnd, uint msg, object result)
    {
        int token = Interlocked.Increment(ref s_nextToken);
        lock (s_resultsLock)
            s_results[token] = result;
        if (PostMessageW(hwnd, msg, token, 0) == 0)
        {
            lock (s_resultsLock)
                s_results.Remove(token);
        }
    }

    private static T? Take<T>(nint token) where T : class
    {
        lock (s_resultsLock)
        {
            // Removed only when the message kind matches, so a wrong-kind token cannot swallow a real result.
            if (!s_results.TryGetValue((int)token, out object? result) || result is not T typed)
                return null;
            s_results.Remove((int)token);
            return typed;
        }
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            switch (msg)
            {
                case WM_CHECK_DONE:
                    if (Take<CheckResult>(wParam) is { } check)
                        s_instance?.OnCheckDone(check.Body);
                    return 0;
                case WM_DOWNLOAD_EXITED:
                    if (Take<DownloadExit>(wParam) is { } exit)
                        s_instance?.OnDownloadExited(exit);
                    return 0;
                case WM_INSTALL_READY:
                    if (Take<InstallReady>(wParam) is { } ready)
                        s_instance?.OnInstallReady(ready);
                    return 0;
                case WM_DEV_COMMAND:
                    if (s_instance is { _devControl: true } dev)
                        return dev.OnDevCommand(wParam);
                    return 0;
                case WM_TIMER when s_instance is { } service:
                    switch ((nuint)wParam)
                    {
                        case FirstCheckTimer:
                            KillTimer(hwnd, FirstCheckTimer);
                            service.CheckNow(false);
                            break;
                        case RepeatTimer:
                            if (!service.Dismissed && service.Phase is UpdatePhase.None or UpdatePhase.Available)
                                service.CheckNow(false);
                            break;
                        case PollTimer:
                            service.OnPoll();
                            break;
                    }
                    return 0;
            }
        }
        catch
        {
            // An exception escaping an UnmanagedCallersOnly procedure ends the process.
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
