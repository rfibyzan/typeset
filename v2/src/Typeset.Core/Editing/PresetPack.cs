using System.Text;

namespace Typeset.Core.Editing;

/// <summary>Writes the 1.0.17 pipe-separated formats. Flag order differs per kind.</summary>
public static class PresetPack
{
    private static readonly string[] BodyOrder = ["font", "size", "style", "color", "spacing", "align", "before", "after"];
    private static readonly string[] CaptionOrder = ["font", "size", "color", "align", "before", "after", "spacing", "style"];
    private static readonly string[] HeadingOrder = ["font", "size", "style", "color", "align", "spacing", "before", "after"];

    private static string Flags(StyleDraft d, string[] order)
    {
        var sb = new StringBuilder(order.Length);
        foreach (var k in order) sb.Append(d.Use.Contains(k) ? '1' : '0');
        return sb.ToString();
    }

    public static string Body(StyleDraft d) =>
        $"{d.Font}|{d.Size}|{d.Spacing}|{d.Before}|{d.After}|{d.Color}|{d.Align}|{Flags(d, BodyOrder)}|{d.Style}";

    public static string Caption(StyleDraft d) =>
        $"{d.Font}|{d.Size}|{d.Align}|{d.Before}|{d.After}|{d.Color}|{Flags(d, CaptionOrder)}|{d.Spacing}|{d.Style}";

    public static string Heading(StyleDraft d) =>
        $"{d.Font}|{d.Size}|{d.Style}|{d.Color}|{d.Align}|{d.Spacing}|{d.Before}|{d.After}|{Flags(d, HeadingOrder)}";
}
