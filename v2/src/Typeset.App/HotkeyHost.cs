using System.Runtime.InteropServices;
using Typeset.Core;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App;

/// <summary>
/// Owns the global shortcuts through a message-only window. WM_HOTKEY is handled on the thread that runs the
/// message loop, so the callback runs on the STA main thread.
/// </summary>
internal sealed unsafe class HotkeyHost
{
    private const string ClassName = "Typeset.v2.Hotkeys";

    // RegisterHotKey ids. The callback's int is the heading direction, 0 for the others.
    private static readonly (int Id, ShortcutId Shortcut, int Direction)[] Bindings =
    [
        (1, ShortcutId.Format, 0),
        (2, ShortcutId.Switcher, 0),
        (3, ShortcutId.CapTable, 0),
        (4, ShortcutId.CapFig, 0),
        (5, ShortcutId.Heading, +1),
        (6, ShortcutId.Heading, -1),
        (7, ShortcutId.Menu, 0),
    ];

    private static HotkeyHost? s_instance;

    private readonly Action<ShortcutId, int> _onHotkey;
    private readonly nint _hwnd;
    private readonly List<int> _registered = [];
    private bool _running;

    public HotkeyHost(Action<ShortcutId, int> onHotkey)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one HotkeyHost may exist.");
        _onHotkey = onHotkey;
        RegisterWindowClass(ClassName, &WndProc);
        _hwnd = CreateWindowExW(0, ClassName, "Typeset", 0, 0, 0, 0, 0, HWND_MESSAGE, 0, GetModuleHandleW(0), 0);
        if (_hwnd == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        s_instance = this;
    }

    /// <summary>Registers every shortcut Typeset v2 owns. Returns the display strings that failed.</summary>
    public IReadOnlyList<string> RegisterAll(TypesetStore store)
    {
        foreach (int id in _registered)
            UnregisterHotKey(_hwnd, id);
        _registered.Clear();

        var failed = new List<string>();
        foreach (var (id, shortcut, direction) in Bindings)
        {
            if (shortcut == ShortcutId.Heading)
                continue;
            string display = store.GetShortcut(shortcut);
            if (ShortcutParser.Parse(display) is not { } spec || !TryRegister(id, spec.Modifiers | MOD_NOREPEAT, spec.VirtualKey))
                failed.Add(display);
        }

        // Heading is a modifier set used with Left/Right. It keeps auto-repeat, as 1.0.17's AHK hotkeys did,
        // so holding the arrow steps through levels.
        string heading = store.GetShortcut(ShortcutId.Heading);
        if (ShortcutParser.ParseModifiers(heading) is not { } mods)
        {
            failed.Add(heading);
        }
        else
        {
            if (!TryRegister(5, mods, VK_RIGHT))
                failed.Add(heading + "+Right");
            if (!TryRegister(6, mods, VK_LEFT))
                failed.Add(heading + "+Left");
        }
        return failed;
    }

    private bool TryRegister(int id, uint modifiers, uint virtualKey)
    {
        if (RegisterHotKey(_hwnd, id, modifiers, virtualKey) == 0)
            return false;
        _registered.Add(id);
        return true;
    }

    private void OnHotkey(int id)
    {
        // A Word call can pump messages while it waits; a second hotkey must not start an action inside the first.
        if (_running)
            return;
        foreach (var (bindingId, shortcut, direction) in Bindings)
        {
            if (bindingId != id)
                continue;
            _running = true;
            try
            {
                _onHotkey(shortcut, direction);
            }
            finally
            {
                _running = false;
            }
            return;
        }
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == WM_HOTKEY && s_instance is { } host)
        {
            host.OnHotkey((int)wParam);
            return 0;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
