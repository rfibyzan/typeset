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
    private readonly Dictionary<int, (uint Modifiers, uint VirtualKey)> _registered = [];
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

    /// <summary>Unregisters every shortcut, so a combo Typeset owns can be pressed again (the Settings recorder).</summary>
    public void UnregisterAll()
    {
        foreach (int id in _registered.Keys)
            UnregisterHotKey(_hwnd, id);
        _registered.Clear();
    }

    /// <summary>Registers every shortcut Typeset v2 owns. Returns the display strings that failed.</summary>
    public IReadOnlyList<string> RegisterAll(TypesetStore store)
    {
        UnregisterAll();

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

    /// <summary>
    /// Moves one shortcut to <paramref name="display"/> (for Heading, the modifier set, covering both arrows).
    /// On failure the previous registrations of that shortcut are restored and false is returned.
    /// </summary>
    public bool TryRebind(ShortcutId shortcut, string display)
    {
        var ids = new List<int>();
        foreach (var (id, bound, _) in Bindings)
        {
            if (bound == shortcut)
                ids.Add(id);
        }

        var wanted = new List<(int Id, uint Modifiers, uint VirtualKey)>();
        if (shortcut == ShortcutId.Heading)
        {
            if (ShortcutParser.ParseModifiers(display) is not { } mods)
                return false;
            wanted.Add((5, mods, VK_RIGHT));
            wanted.Add((6, mods, VK_LEFT));
        }
        else
        {
            if (ShortcutParser.Parse(display) is not { } spec)
                return false;
            wanted.Add((ids[0], spec.Modifiers | MOD_NOREPEAT, spec.VirtualKey));
        }

        var old = new List<(int Id, (uint Modifiers, uint VirtualKey) Combo)>();
        foreach (int id in ids)
        {
            if (_registered.TryGetValue(id, out var combo))
                old.Add((id, combo));
            UnregisterHotKey(_hwnd, id);
            _registered.Remove(id);
        }

        bool ok = true;
        foreach (var (id, modifiers, virtualKey) in wanted)
        {
            if (!TryRegister(id, modifiers, virtualKey))
            {
                ok = false;
                break;
            }
        }
        if (ok)
            return true;

        foreach (int id in ids)
        {
            if (_registered.Remove(id))
                UnregisterHotKey(_hwnd, id);
        }
        foreach (var (id, combo) in old)
            TryRegister(id, combo.Modifiers, combo.VirtualKey);
        return false;
    }

    private bool TryRegister(int id, uint modifiers, uint virtualKey)
    {
        if (RegisterHotKey(_hwnd, id, modifiers, virtualKey) == 0)
            return false;
        _registered[id] = (modifiers, virtualKey);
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
