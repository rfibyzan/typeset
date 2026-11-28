namespace Typeset.Core.Editing;

/// <summary>Everything one preset owns: body, table caption, figure caption, heading.</summary>
public sealed class PresetDraft
{
    public StyleDraft Body { get; set; } = new();
    public StyleDraft Table { get; set; } = new();
    public StyleDraft Figure { get; set; } = new();
    public StyleDraft Heading { get; set; } = new();

    public PresetDraft Clone() => new()
    {
        Body = Body.Clone(), Table = Table.Clone(), Figure = Figure.Clone(), Heading = Heading.Clone(),
    };

    public bool SameAs(PresetDraft o) =>
        Body.SameAs(o.Body) && Table.SameAs(o.Table) && Figure.SameAs(o.Figure) && Heading.SameAs(o.Heading);

    public static PresetDraft NewDefault()
    {
        StyleDraft Caption(string align) => new()
        {
            Font = "Times New Roman", Size = "10", Align = align, Before = "6", After = "3",
            Color = "#000000", Spacing = "1.0", Style = "none",
            Use = ["font", "size", "color", "align", "before", "after", "spacing"],
        };
        return new PresetDraft
        {
            Body = new StyleDraft
            {
                Font = "Times New Roman", Size = "12", Spacing = "1.5", Before = "0", After = "0",
                Color = "#000000", Align = "Justify", Style = "none",
                Use = ["font", "size", "style", "color", "spacing", "align", "before", "after"],
            },
            Table = Caption("Left"),
            Figure = Caption("Center"),
            Heading = new StyleDraft
            {
                Font = "Times New Roman", Size = "12", Style = "b", Color = "#000000", Align = "Left",
                Spacing = "1.0", Before = "0", After = "0", Use = [],
            },
        };
    }
}
