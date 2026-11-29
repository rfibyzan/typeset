using System.Globalization;

namespace Typeset.Core;

public static class FormatApplier
{
    /// <summary>
    /// Port of ApplyPresetToWord. With <paramref name="inline"/> (Smart Inline Format on and only part of one paragraph
    /// selected) only font, size, style and color are applied, so the paragraph keeps its alignment and spacing.
    /// </summary>
    public static void ApplyPreset(IFormatTarget t, PresetConfig c, bool inline = false)
    {
        Validate(c.Use, c.Size, c.Before, c.After);
        var u = c.Use;
        if (u.Contains("font")) t.FontName = c.Font;
        if (u.Contains("size")) t.FontSize = Num(c.Size);
        if (u.Contains("style")) Style(t, c.Style);
        if (u.Contains("color")) t.FontColor = WordColor.FromHex(c.Color);
        if (inline) return;
        if (u.Contains("align")) t.Alignment = Align(c.Align, 0);
        if (u.Contains("before")) t.SpaceBefore = Num(c.Before);
        if (u.Contains("after")) t.SpaceAfter = Num(c.After);
        if (u.Contains("spacing")) LineSpacing(t, c.Spacing);
    }

    public static void ApplyCaption(IFormatTarget t, CaptionConfig c, CaptionKind kind)
    {
        Validate(c.Use, c.Size, c.Before, c.After);
        var u = c.Use;
        if (u.Contains("font")) t.FontName = c.Font;
        if (u.Contains("size")) t.FontSize = Num(c.Size);
        if (u.Contains("color")) t.FontColor = WordColor.FromHex(c.Color);
        if (u.Contains("align")) t.Alignment = Align(c.Align, kind == CaptionKind.Table ? 0 : 1);
        if (u.Contains("before")) t.SpaceBefore = Num(c.Before);
        if (u.Contains("after")) t.SpaceAfter = Num(c.After);
        if (u.Contains("spacing")) LineSpacing(t, c.Spacing);
        if (u.Contains("style")) Style(t, c.Style);
    }

    public static void ApplyHeading(IFormatTarget t, HeadingConfig c)
    {
        Validate(c.Use, c.Size, c.Before, c.After);
        var u = c.Use;
        if (u.Contains("font")) t.FontName = c.Font;
        if (u.Contains("size")) t.FontSize = Num(c.Size);
        if (u.Contains("style")) Style(t, c.Style);
        if (u.Contains("color")) t.FontColor = WordColor.FromHex(c.Color);
        if (u.Contains("align")) t.Alignment = Align(c.Align, 0);
        if (u.Contains("spacing")) LineSpacing(t, c.Spacing);
        if (u.Contains("before")) t.SpaceBefore = Num(c.Before);
        if (u.Contains("after")) t.SpaceAfter = Num(c.After);
    }

    private static bool TryNum(string s, out float v) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && float.IsFinite(v);

    private static float Num(string s) => TryNum(s, out var v) ? v : 0f;

    private static void Validate(IReadOnlySet<string> use, string size, string before, string after)
    {
        if (use.Contains("size") && !TryNum(size, out _)) throw new InvalidPresetValueException("size");
        if (use.Contains("before") && !TryNum(before, out _)) throw new InvalidPresetValueException("before");
        if (use.Contains("after") && !TryNum(after, out _)) throw new InvalidPresetValueException("after");
    }

    private static void Style(IFormatTarget t, string style)
    {
        t.Bold = style.Contains('b', StringComparison.OrdinalIgnoreCase);
        t.Italic = style.Contains('i', StringComparison.OrdinalIgnoreCase);
    }

    private static int Align(string a, int fallback) => a.ToLowerInvariant() switch
    {
        "left" => 0,
        "center" => 1,
        "right" => 2,
        "justify" => 3,
        _ => fallback,
    };

    /// <summary>Port of ApplyLineSpacing. Unparseable input is ignored (AHK wrapped it in try).</summary>
    private static void LineSpacing(IFormatTarget t, string sp)
    {
        if (!TryNum(sp, out var v)) return;
        // AHK v2 switch compares numeric-looking strings numerically, so "1" and "1.00" hit the same case.
        if (v == 1.0f) t.LineSpacingRule = 0;
        else if (v == 1.5f) t.LineSpacingRule = 1;
        else if (v == 2.0f) t.LineSpacingRule = 2;
        else if (v == 1.15f) { t.LineSpacingRule = 5; t.LineSpacing = 13.8f; }
        else t.LineSpacing = v * 12;
    }
}
