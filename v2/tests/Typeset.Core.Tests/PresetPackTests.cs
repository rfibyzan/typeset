using Typeset.Core;
using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class PresetPackTests
{
    private static readonly string[] All8 = ["font", "size", "style", "color", "spacing", "align", "before", "after"];

    [Fact]
    public void Body_RoundTripsFixtureLaprak()
    {
        const string raw = "Times New Roman|12|1.5|0|0|#000000|Justify|11011111|none";
        var d = StyleDraft.From(PresetConfig.Parse(raw)!);
        Assert.Equal(raw, PresetPack.Body(d));
    }

    [Fact]
    public void Body_FromOldEightColumn_PacksAsNine()
    {
        var d = StyleDraft.From(PresetConfig.Parse("Arial|11|0|0|1.15|0|6|#112233")!);
        Assert.Equal("Arial|11|1.15|0|6|#112233|Left|11111111|none", PresetPack.Body(d));
    }

    [Fact]
    public void Caption_PacksEightFlagsWithSpacingAndStyle()
    {
        var d = new StyleDraft
        {
            Font = "Times New Roman", Size = "10", Align = "Center", Before = "6", After = "3",
            Color = "#000000", Spacing = "1.5", Style = "b",
            Use = ["font", "size", "align", "before", "after", "spacing"],
        };
        Assert.Equal("Times New Roman|10|Center|6|3|#000000|11011110|1.5|b", PresetPack.Caption(d));
    }

    [Fact]
    public void Caption_RoundTripsFixtureLaprakGambar()
    {
        const string raw = "Times New Roman|10|Center|0|0|#000000|11111111|1.5|none";
        var d = StyleDraft.From(CaptionConfig.Parse(raw, "Center"));
        Assert.Equal(raw, PresetPack.Caption(d));
    }

    [Fact]
    public void Caption_SevenFlagKodeGambar_RepacksToEight()
    {
        var d = StyleDraft.From(CaptionConfig.Parse("Times New Roman|10|Center|0|0|#000000|1111111|1.5", "Center"));
        Assert.Equal("Times New Roman|10|Center|0|0|#000000|11111110|1.5|none", PresetPack.Caption(d));
    }

    [Fact]
    public void Heading_RoundTrips()
    {
        const string raw = "Arial|14|b|#1E3A5F|Left|1.0|12|6|11000001";
        var d = StyleDraft.From(HeadingConfig.Parse(raw));
        Assert.Equal(raw, PresetPack.Heading(d));
    }

    [Fact]
    public void NewDefault_MatchesIndexHtmlDefaults()
    {
        var p = PresetDraft.NewDefault();
        var b = p.Body;
        Assert.Equal(("Times New Roman", "12", "1.5", "0", "0", "#000000", "Justify", "none"),
            (b.Font, b.Size, b.Spacing, b.Before, b.After, b.Color, b.Align, b.Style));
        Assert.True(b.Use.SetEquals(All8));

        var allButStyle = All8.Where(k => k != "style").ToArray();
        var t = p.Table;
        Assert.Equal(("Times New Roman", "10", "Left", "6", "3", "#000000", "1.0", "none"),
            (t.Font, t.Size, t.Align, t.Before, t.After, t.Color, t.Spacing, t.Style));
        Assert.True(t.Use.SetEquals(allButStyle));
        var f = p.Figure;
        Assert.Equal("Center", f.Align);
        Assert.Equal(("Times New Roman", "10", "6", "3", "#000000", "1.0", "none"),
            (f.Font, f.Size, f.Before, f.After, f.Color, f.Spacing, f.Style));
        Assert.True(f.Use.SetEquals(allButStyle));

        var h = p.Heading;
        Assert.Equal(("Times New Roman", "12", "b", "#000000", "Left", "1.0", "0", "0"),
            (h.Font, h.Size, h.Style, h.Color, h.Align, h.Spacing, h.Before, h.After));
        Assert.Empty(h.Use);
    }

    [Fact]
    public void SameAs_DetectsUseChange_And_CloneIsDeep()
    {
        var a = PresetDraft.NewDefault();
        var b = a.Clone();
        Assert.True(a.SameAs(b));
        b.Body.Use.Remove("font");
        Assert.False(a.SameAs(b));
        Assert.Contains("font", a.Body.Use);
        b.Body.Use.Add("font");
        Assert.True(a.SameAs(b));
        b.Heading.Size = "20";
        Assert.False(a.SameAs(b));
        Assert.Equal("12", a.Heading.Size);
    }
}
