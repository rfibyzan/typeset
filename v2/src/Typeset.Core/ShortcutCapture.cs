namespace Typeset.Core;

public readonly record struct CaptureResult(string? Display, string? Error)
{
    /// <summary>True when the press should be ignored and capture keeps waiting.</summary>
    public bool IsPending => Display is null && Error is null;
}

/// <summary>Turns a captured key press into a display shortcut, following 1.0.17 eventToDisplay.</summary>
public static class ShortcutCapture
{
    /// <summary>
    /// Three outcomes: a display string (accepted), an error message (rejected), or both null (pending: a
    /// bare Ctrl/Shift/Alt/Win key went down, so keep waiting without showing an error).
    /// </summary>
    public static CaptureResult FromKey(uint modifiers, uint virtualKey, bool forHeading)
    {
        if (virtualKey is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C || (virtualKey >= 0xA0 && virtualKey <= 0xA5))
            return new(null, null);

        bool arrow = virtualKey is 0x25 or 0x26 or 0x27 or 0x28;
        if (modifiers == 0) return new(null, "Include Ctrl/Shift/Alt/Win");

        if (forHeading)
        {
            if (!arrow) return new(null, "Heading requires an arrow key");
            return new(ModifierText(modifiers), null);
        }
        if (arrow) return new(null, "Arrow keys are reserved for Heading");

        var key = KeyName(virtualKey);
        return key == null ? new(null, "Key not supported") : new(ModifierText(modifiers) + "+" + key, null);
    }

    private static string ModifierText(uint m)
    {
        var parts = new List<string>(4);
        if ((m & 2) != 0) parts.Add("Ctrl");
        if ((m & 4) != 0) parts.Add("Shift");
        if ((m & 1) != 0) parts.Add("Alt");
        if ((m & 8) != 0) parts.Add("Win");
        return string.Join('+', parts);
    }

    private static string? KeyName(uint vk)
    {
        if ((vk >= 'A' && vk <= 'Z') || (vk >= '0' && vk <= '9')) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
        return vk switch
        {
            0x20 => "Space",
            0x21 => "PgUp",
            0x22 => "PgDn",
            0x23 => "End",
            0x24 => "Home",
            0x2D => "Insert",
            0x2E => "Delete",
            _ => null,
        };
    }
}
