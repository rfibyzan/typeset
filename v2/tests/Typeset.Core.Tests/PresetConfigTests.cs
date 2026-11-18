using Typeset.Core;

namespace Typeset.Core.Tests;

public class PresetConfigTests
{
    private static readonly string[] All = ["font", "size", "style", "color", "spacing", "align", "before", "after"];

    [Fact]
    public void V2_Justify()
    {
        var c = PresetConfig.Parse("Times New Roman|12|1.5|0|0|#000000|Justify|11011111|none")!;
        Assert.Equal(All.Where(k => k != "style").ToHashSet(), c.Use);
        Assert.Equal("1.5", c.Spacing);
        Assert.Equal("Justify", c.Align);
        Assert.Equal("none", c.Style);
    }

    [Fact]
    public void V2_Code()
    {
        var c = PresetConfig.Parse("Courier New|10|1.0|0|0|#000000|Left|11010011|none")!;
        Assert.Equal(new HashSet<string> { "font", "size", "color", "before", "after" }, c.Use);
    }

    [Fact]
    public void EightCol_Old()
    {
        var c = PresetConfig.Parse("Arial|11|1|0|1.15|6|6|#FF0000")!;
        Assert.Equal("1.15", c.Spacing);
        Assert.Equal("6", c.Before);
        Assert.Equal("6", c.After);
        Assert.Equal("#FF0000", c.Color);
        Assert.Equal("Left", c.Align);
        Assert.Equal(All.ToHashSet(), c.Use);
    }

    [Fact]
    public void SevenCol_New()
    {
        var c = PresetConfig.Parse("Arial|11|1.5|0|0|#112233|Center")!;
        Assert.Equal("Center", c.Align);
        Assert.Equal("#112233", c.Color);
        Assert.Equal("1.5", c.Spacing);
    }

    [Fact]
    public void SevenCol_Ancient()
    {
        var c = PresetConfig.Parse("Arial|11|1|0|2.0|3|4")!;
        Assert.Equal("2.0", c.Spacing);
        Assert.Equal("3", c.Before);
        Assert.Equal("4", c.After);
        Assert.Equal("#000000", c.Color);
        Assert.Equal("Left", c.Align);
    }

    [Fact]
    public void TooFewFields_Null()
    {
        Assert.Null(PresetConfig.Parse("a|b|c"));
        Assert.Null(PresetConfig.Parse(""));
    }
}
