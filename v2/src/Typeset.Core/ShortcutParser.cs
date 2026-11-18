namespace Typeset.Core;

/// <summary>Win32 RegisterHotKey modifiers (MOD_ALT=1, CTRL=2, SHIFT=4, WIN=8) and virtual-key code.</summary>
public readonly record struct HotkeySpec(uint Modifiers, uint VirtualKey);

/// <summary>Parses display shortcuts such as "Win+Shift+Z", following 1.0.17 ShortcutToCombo.</summary>
public static class ShortcutParser
{
    private static uint ModFlag(string m)
    {
        if (m.Equals("Alt", StringComparison.OrdinalIgnoreCase)) return 1;
        if (m.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) return 2;
        if (m.Equals("Shift", StringComparison.OrdinalIgnoreCase)) return 4;
        if (m.Equals("Win", StringComparison.OrdinalIgnoreCase)) return 8;
        return 0;
    }

    public static HotkeySpec? Parse(string display)
    {
        if (display is null) return null;
        var parts = display.Split('+');
        if (parts.Length < 2) return null;

        uint mods = 0;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            uint f = ModFlag(parts[i].Trim());
            if (f == 0) return null;
            mods |= f;
        }

        uint vk = KeyCode(parts[^1].Trim());
        return vk == 0 ? null : new HotkeySpec(mods, vk);
    }

    public static uint? ParseModifiers(string display)
    {
        if (display is null) return null;
        uint mods = 0;
        foreach (var p in display.Split('+'))
        {
            var m = p.Trim();
            if (m.Length == 0) continue;
            uint f = ModFlag(m);
            if (f == 0) return null;
            mods |= f;
        }
        return mods == 0 ? null : mods;
    }

    private static uint KeyCode(string key)
    {
        if (key.Length == 1)
        {
            char c = char.ToUpperInvariant(key[0]);
            return (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ? (uint)c : 0;
        }
        if (key.Length >= 2 && (key[0] == 'F' || key[0] == 'f'))
        {
            if (int.TryParse(key.AsSpan(1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int n)
                && n >= 1 && n <= 24 && key[1] != '0')
                return (uint)(0x70 + n - 1);
        }
        if (key.Equals("Space", StringComparison.OrdinalIgnoreCase)) return 0x20;
        if (key.Equals("PgUp", StringComparison.OrdinalIgnoreCase)) return 0x21;
        if (key.Equals("PgDn", StringComparison.OrdinalIgnoreCase)) return 0x22;
        if (key.Equals("End", StringComparison.OrdinalIgnoreCase)) return 0x23;
        if (key.Equals("Home", StringComparison.OrdinalIgnoreCase)) return 0x24;
        if (key.Equals("Left", StringComparison.OrdinalIgnoreCase)) return 0x25;
        if (key.Equals("Up", StringComparison.OrdinalIgnoreCase)) return 0x26;
        if (key.Equals("Right", StringComparison.OrdinalIgnoreCase)) return 0x27;
        if (key.Equals("Down", StringComparison.OrdinalIgnoreCase)) return 0x28;
        if (key.Equals("Insert", StringComparison.OrdinalIgnoreCase)) return 0x2D;
        if (key.Equals("Delete", StringComparison.OrdinalIgnoreCase)) return 0x2E;
        return 0;
    }
}
