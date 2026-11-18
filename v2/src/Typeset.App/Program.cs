using System.Runtime.InteropServices;
using Typeset.App.Ui;
using Typeset.App.Word;
using Typeset.Core;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App;

internal static unsafe class Program
{
    // Word automation (Word/WordSession) expects an STA thread, and every action runs on this one.
    [STAThread]
    private static int Main(string[] args)
    {
        // A WinExe has no console, so a startup failure (bad --ini, unwritable INI) must be shown or it is invisible.
        try
        {
            if (!TryResolveIniPath(args, out string iniPath))
            {
                ShowError("--ini needs a file path, for example:\n\nTypeset.exe --ini \"C:\\Folder\\typeset.ini\"");
                return 2;
            }
            return Run(iniPath);
        }
        catch (Exception ex)
        {
            ShowError("Typeset could not start.\n\n" + ex.Message);
            return 1;
        }
    }

    private static int Run(string iniPath)
    {
        ComNative.EnsureSta();

        using var instance = new Mutex(initiallyOwned: true, @"Local\Typeset.v2", out bool createdNew);
        if (!createdNew)
            return 0;

        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        var store = new TypesetStore(new IniFile(iniPath));
        store.EnsureDefaults();

        var actions = new TypesetActions(store, Toast.Show);
        var switcher = new SwitcherWindow(store);
        using var tray = new TrayIcon(() => switcher.Toggle(), () => PostQuitMessage(0));

        var host = new HotkeyHost((shortcut, direction) =>
        {
            try
            {
                switch (shortcut)
                {
                    case ShortcutId.Format: actions.FormatText(); break;
                    case ShortcutId.CapTable: actions.Caption(CaptionKind.Table); break;
                    case ShortcutId.CapFig: actions.Caption(CaptionKind.Figure); break;
                    case ShortcutId.Heading: actions.CycleHeading(direction); break;
                    case ShortcutId.Switcher: switcher.Toggle(); break;
                }
            }
            catch (Exception ex)
            {
                // The hotkey arrives through an UnmanagedCallersOnly window procedure; an escaping exception would end the process.
                Toast.Show("Failed: " + ex.Message, ToastKind.Error);
            }
        });

        IReadOnlyList<string> failed = host.RegisterAll(store);
        if (failed.Count > 0)
            Toast.Show($"Shortcuts in use: {string.Join(", ", failed)}. Close Typeset AHK, then restart Typeset.", ToastKind.Error);

        // Startup touches far more pages than idle needs; drop them once things have settled.
        SetTimer(0, 0, StartupTrimDelayMs, (nint)(delegate* unmanaged<nint, uint, nuint, uint, void>)&OnStartupTrim);

        MSG msg;
        int result;
        while ((result = GetMessageW(&msg, 0, 0, 0)) > 0)
        {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        return result == 0 ? (int)msg.wParam : 1;
    }

    private const uint StartupTrimDelayMs = 2500;

    [UnmanagedCallersOnly]
    private static void OnStartupTrim(nint hwnd, uint msg, nuint id, uint time)
    {
        KillTimer(0, id);
        TrimWorkingSet();
    }

    private static void ShowError(string text) => MessageBoxW(0, text, "Typeset", MB_ICONERROR);

    /// <summary>
    /// <c>--ini &lt;path&gt;</c> or <c>--ini=&lt;path&gt;</c>, else typeset.ini next to the exe. Made absolute because
    /// the profile API resolves a relative path against the Windows folder. False when <c>--ini</c> has no value.
    /// </summary>
    private static bool TryResolveIniPath(string[] args, out string path)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string? value = null;
            if (args[i].Equals("--ini", StringComparison.OrdinalIgnoreCase))
                value = i + 1 < args.Length ? args[i + 1] : "";
            else if (args[i].StartsWith("--ini=", StringComparison.OrdinalIgnoreCase))
                value = args[i]["--ini=".Length..];
            if (value is null)
                continue;

            path = value.Trim();
            if (path == "")
                return false;
            path = Path.GetFullPath(path);
            return true;
        }
        path = Path.Combine(AppContext.BaseDirectory, "typeset.ini");
        return true;
    }
}
