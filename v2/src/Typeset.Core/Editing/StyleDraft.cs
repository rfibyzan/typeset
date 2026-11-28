namespace Typeset.Core.Editing;

/// <summary>Mutable copy of one style block. <see cref="Use"/> holds the parser key names (font size style color spacing align before after).</summary>
public sealed class StyleDraft
{
    public string Font { get; set; } = "Times New Roman";
    public string Size { get; set; } = "12";
    public string Spacing { get; set; } = "1.0";
    public string Before { get; set; } = "0";
    public string After { get; set; } = "0";
    public string Color { get; set; } = "#000000";
    public string Align { get; set; } = "Left";
    public string Style { get; set; } = "none";
    public HashSet<string> Use { get; set; } = [];

    public StyleDraft Clone() => new()
    {
        Font = Font, Size = Size, Spacing = Spacing, Before = Before, After = After,
        Color = Color, Align = Align, Style = Style, Use = new HashSet<string>(Use),
    };

    public bool SameAs(StyleDraft o) =>
        Font == o.Font && Size == o.Size && Spacing == o.Spacing && Before == o.Before && After == o.After &&
        Color == o.Color && Align == o.Align && Style == o.Style && Use.SetEquals(o.Use);

    public static StyleDraft From(PresetConfig c) => new()
    {
        Font = c.Font, Size = c.Size, Spacing = c.Spacing, Before = c.Before, After = c.After,
        Color = c.Color, Align = c.Align, Style = c.Style, Use = new HashSet<string>(c.Use),
    };

    public static StyleDraft From(CaptionConfig c) => new()
    {
        Font = c.Font, Size = c.Size, Spacing = c.Spacing, Before = c.Before, After = c.After,
        Color = c.Color, Align = c.Align, Style = c.Style, Use = new HashSet<string>(c.Use),
    };

    public static StyleDraft From(HeadingConfig c) => new()
    {
        Font = c.Font, Size = c.Size, Spacing = c.Spacing, Before = c.Before, After = c.After,
        Color = c.Color, Align = c.Align, Style = c.Style, Use = new HashSet<string>(c.Use),
    };
}
