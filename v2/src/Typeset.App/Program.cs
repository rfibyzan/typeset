using System.Runtime.InteropServices;
using Typeset.App.Ui;
using Typeset.App.Ui.Settings;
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
            bool trayOnly = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
            return Run(iniPath, trayOnly);
        }
        catch (Exception ex)
        {
            ShowError("Typeset could not start.\n\n" + ex.Message);
            return 1;
        }
    }

    /// <param name="trayOnly"><c>--tray</c>: start in the notification area without opening Settings.</param>
    private static int Run(string iniPath, bool trayOnly)
    {
        ComNative.EnsureSta();

        using var instance = new Mutex(initiallyOwned: true, @"Local\Typeset.v2", out bool createdNew);
        if (!createdNew)
        {
            // A second launch opens Settings in the running instance; --tray means start quietly, so it does nothing.
            if (!trayOnly)
                TrayIcon.SignalRunningInstance();
            return 0;
        }

        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        var store = new TypesetStore(new IniFile(iniPath));
        store.EnsureDefaults();

        // Messages show in the Settings window while it is the foreground window, else as the desktop toast
        // (with Settings open behind Word, an in-window toast would not be seen).
        SettingsWindow? settings = null;
        void ShowToast(string text, ToastKind kind)
        {
            if (settings is { IsForeground: true })
                settings.ShowToast(text, kind);
            else
                Toast.Show(text, kind);
        }

        var actions = new TypesetActions(store, ShowToast);
        var switcher = new SwitcherWindow(store, ShowToast, name => settings?.OnExternalActivate(name));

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
                    case ShortcutId.Menu: settings?.Open(); break;
                }
            }
            catch (Exception ex)
            {
                // The hotkey arrives through an UnmanagedCallersOnly window procedure; an escaping exception would end the process.
                ShowToast("Failed: " + ex.Message, ToastKind.Error);
            }
        });

        settings = new SettingsWindow(store, host, switcher.Toggle);
        // Exit from the tray quits at once, even with unsaved edits in Settings (no prompt).
        using var tray = new TrayIcon(settings.Open, () => PostQuitMessage(0));

        if (!trayOnly)
            settings.Open();

        IReadOnlyList<string> failed = host.RegisterAll(store);
        if (failed.Count > 0)
            ShowToast($"Shortcuts in use: {string.Join(", ", failed)}. Close Typeset AHK, then restart Typeset.", ToastKind.Error);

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
    /// the profile API resolves a relative path against the Windows folder. False when <c>--ini</c> has no value
    /// (including when the next argument is another flag such as <c>--tray</c>).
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
            if (path == "" || path.StartsWith("--", StringComparison.Ordinal))
                return false;
            path = Path.GetFullPath(path);
            return true;
        }
        path = Path.Combine(AppContext.BaseDirectory, "typeset.ini");
        return true;
    }
}
