using Typeset.Core;

namespace Typeset.Core.Tests;

public class RecordingTarget : IFormatTarget
{
    public List<(string Prop, object Value)> Calls { get; } = [];
    public string FontName { set => Calls.Add(("FontName", value)); }
    public float FontSize { set => Calls.Add(("FontSize", value)); }
    public bool Bold { set => Calls.Add(("Bold", value)); }
    public bool Italic { set => Calls.Add(("Italic", value)); }
    public int FontColor { set => Calls.Add(("FontColor", value)); }
    public int Alignment { set => Calls.Add(("Alignment", value)); }
    public float SpaceBefore { set => Calls.Add(("SpaceBefore", value)); }
    public float SpaceAfter { set => Calls.Add(("SpaceAfter", value)); }
    public int LineSpacingRule { set => Calls.Add(("LineSpacingRule", value)); }
    public float LineSpacing { set => Calls.Add(("LineSpacing", value)); }
    public string[] Names => Calls.Select(c => c.Prop).ToArray();
}

public class FormatApplierTests
{
    private static readonly string[] AllKeys = ["font", "size", "style", "color", "spacing", "align", "before", "after"];

    private static PresetConfig Preset(string spacing = "1.0", string align = "Left", string style = "none",
        string size = "12", string before = "0", string after = "0", params string[] use) =>
        new("Times New Roman", size, spacing, before, after, "#000000", align, style,
            new HashSet<string>(use.Length == 0 ? AllKeys : use));

    private static RecordingTarget Spacing(string sp)
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(spacing: sp, use: "spacing"));
        return t;
    }

    [Fact]
    public void LineSpacing_Presets()
    {
        Assert.Equal([("LineSpacingRule", (object)0)], Spacing("1.0").Calls);
        Assert.Equal([("LineSpacingRule", (object)1)], Spacing("1.5").Calls);
        Assert.Equal([("LineSpacingRule", (object)2)], Spacing("2.0").Calls);
        Assert.Equal([("LineSpacingRule", (object)5), ("LineSpacing", (object)13.8f)], Spacing("1.15").Calls);
        Assert.Equal([("LineSpacing", (object)36f)], Spacing("3").Calls);
        Assert.Empty(Spacing("abc").Calls);
        Assert.Equal([("LineSpacingRule", (object)0)], Spacing("1").Calls);
        Assert.Equal([("LineSpacingRule", (object)1)], Spacing("1.50").Calls);
        Assert.Equal([("LineSpacingRule", (object)2)], Spacing("2").Calls);
        Assert.Equal([("LineSpacingRule", (object)5), ("LineSpacing", (object)13.8f)], Spacing("1.150").Calls);
        Assert.Empty(Spacing("NaN").Calls);
    }

    [Theory]
    [InlineData("Left", 0)]
    [InlineData("Center", 1)]
    [InlineData("Right", 2)]
    [InlineData("Justify", 3)]
    [InlineData("weird", 0)]
    public void Preset_Alignment(string a, int expected)
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(align: a, use: "align"));
        Assert.Equal([("Alignment", (object)expected)], t.Calls);
    }

    [Theory]
    [InlineData(CaptionKind.Table, "weird", 0)]
    [InlineData(CaptionKind.Figure, "weird", 1)]
    [InlineData(CaptionKind.Figure, "Right", 2)]
    public void Caption_Alignment(CaptionKind k, string a, int expected)
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyCaption(t, new CaptionConfig("F", "10", a, "0", "0", "#000000", "1.0", "none",
            new HashSet<string> { "align" }), k);
        Assert.Equal([("Alignment", (object)expected)], t.Calls);
    }

    [Theory]
    [InlineData("weird", 0)]
    [InlineData("Justify", 3)]
    public void Heading_Alignment(string a, int expected)
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyHeading(t, new HeadingConfig("F", "12", "b", "#000000", a, "1.0", "0", "0",
            new HashSet<string> { "align" }));
        Assert.Equal([("Alignment", (object)expected)], t.Calls);
    }

    [Fact]
    public void Preset_Order_NoStyleWhenOff()
    {
        var c = PresetConfig.Parse("Times New Roman|12|1.5|6|6|#112233|Center|11011111|bi")!;
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, c);
        Assert.Equal(["FontName", "FontSize", "FontColor", "Alignment", "SpaceBefore", "SpaceAfter", "LineSpacingRule"], t.Names);
    }

    [Fact]
    public void Preset_KodeSisipan_NoAlignNoSpacing()
    {
        var c = PresetConfig.Parse("Courier New|10|1.0|0|0|#000000|Left|11010011|none")!;
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, c);
        Assert.Equal(["FontName", "FontSize", "FontColor", "SpaceBefore", "SpaceAfter"], t.Names);
    }

    [Fact]
    public void Preset_FullOrder()
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(style: "b"));
        Assert.Equal(["FontName", "FontSize", "Bold", "Italic", "FontColor", "Alignment", "SpaceBefore", "SpaceAfter", "LineSpacingRule"], t.Names);
    }

    [Theory]
    [InlineData("bi", true, true)]
    [InlineData("b", true, false)]
    [InlineData("i", false, true)]
    [InlineData("none", false, false)]
    public void Style(string s, bool b, bool i)
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(style: s, use: "style"));
        Assert.Equal([("Bold", (object)b), ("Italic", (object)i)], t.Calls);
    }

    [Theory]
    [InlineData("size")]
    [InlineData("before")]
    [InlineData("after")]
    public void InvalidNumber_ThrowsBeforeAnySet(string field)
    {
        var t = new RecordingTarget();
        var c = Preset(size: field == "size" ? "12pt" : "12", before: field == "before" ? "x" : "0",
            after: field == "after" ? "1,5" : "0");
        var ex = Assert.Throws<InvalidPresetValueException>(() => FormatApplier.ApplyPreset(t, c));
        Assert.Equal(field, ex.Field);
        Assert.Empty(t.Calls);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void NonFinite_Rejected(string bad)
    {
        var t = new RecordingTarget();
        var ex = Assert.Throws<InvalidPresetValueException>(() => FormatApplier.ApplyPreset(t, Preset(size: bad)));
        Assert.Equal("size", ex.Field);
        Assert.Empty(t.Calls);
    }

    [Fact]
    public void InvalidNumber_IgnoredWhenFieldOff()
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(size: "12pt", use: "font"));
        Assert.Equal(["FontName"], t.Names);
    }

    [Fact]
    public void Number_UsesInvariantCulture()
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(size: "10.5", use: "size"));
        Assert.Equal([("FontSize", (object)10.5f)], t.Calls);
    }

    [Fact]
    public void Caption_Order_AndValidation()
    {
        var c = new CaptionConfig("F", "10", "Center", "1", "2", "#000000", "1.5", "i",
            new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing", "style" });
        var t = new RecordingTarget();
        FormatApplier.ApplyCaption(t, c, CaptionKind.Figure);
        Assert.Equal(["FontName", "FontSize", "FontColor", "Alignment", "SpaceBefore", "SpaceAfter", "LineSpacingRule", "Bold", "Italic"], t.Names);

        var bad = new RecordingTarget();
        Assert.Throws<InvalidPresetValueException>(() => FormatApplier.ApplyCaption(bad, c with { Size = "x" }, CaptionKind.Table));
        Assert.Empty(bad.Calls);
    }

    [Fact]
    public void Heading_Order_AndValidation()
    {
        var c = new HeadingConfig("F", "14", "b", "#000000", "Left", "1.5", "6", "6",
            new HashSet<string>(AllKeys));
        var t = new RecordingTarget();
        FormatApplier.ApplyHeading(t, c);
        Assert.Equal(["FontName", "FontSize", "Bold", "Italic", "FontColor", "Alignment", "LineSpacingRule", "SpaceBefore", "SpaceAfter"], t.Names);

        var bad = new RecordingTarget();
        var ex = Assert.Throws<InvalidPresetValueException>(() => FormatApplier.ApplyHeading(bad, c with { After = "?" }));
        Assert.Equal("after", ex.Field);
        Assert.Empty(bad.Calls);
    }

    [Fact]
    public void Preset_Inline_AppliesCharacterFormatOnly()
    {
        var t = new RecordingTarget();
        FormatApplier.ApplyPreset(t, Preset(spacing: "1.5", align: "Justify", style: "b", before: "6", after: "6"), inline: true);
        Assert.Equal(["FontName", "FontSize", "Bold", "Italic", "FontColor"], t.Names);
    }

    [Fact]
    public void Preset_Inline_StillValidates()
    {
        Assert.Throws<InvalidPresetValueException>(() =>
            FormatApplier.ApplyPreset(new RecordingTarget(), Preset(after: "x"), inline: true));
    }
}
