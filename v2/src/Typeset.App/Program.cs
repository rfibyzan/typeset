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
        ComNative.EnsureSta();

        using var instance = new Mutex(initiallyOwned: true, @"Local\Typeset.v2", out bool createdNew);
        if (!createdNew)
            return 0;

        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        var store = new TypesetStore(new IniFile(ResolveIniPath(args)));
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

        MSG msg;
        int result;
        while ((result = GetMessageW(&msg, 0, 0, 0)) > 0)
        {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        return result == 0 ? (int)msg.wParam : 1;
    }

    /// <summary>
    /// <c>--ini &lt;path&gt;</c>, else typeset.ini next to the exe. Made absolute because the profile API resolves a
    /// relative path against the Windows folder.
    /// </summary>
    private static string ResolveIniPath(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--ini", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(args[i + 1]);
        }
        return Path.Combine(AppContext.BaseDirectory, "typeset.ini");
    }
}
