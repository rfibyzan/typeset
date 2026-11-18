using Typeset.Core;

namespace Typeset.Core.Tests;

public class CaptionConfigTests
{
    [Fact]
    public void EightFlag()
    {
        var c = CaptionConfig.Parse("Times New Roman|10|Left|0|0|#000000|11111111|1.0|none", "Left");
        Assert.Contains("spacing", c.Use);
        Assert.Contains("style", c.Use);
        Assert.Equal("1.0", c.Spacing);
        Assert.Equal("none", c.Style);
    }

    [Fact]
    public void SevenFlag()
    {
        var c = CaptionConfig.Parse("Times New Roman|10|Center|0|0|#000000|1111111|1.5", "Left");
        Assert.Equal("1.5", c.Spacing);
        Assert.DoesNotContain("style", c.Use);
        Assert.Contains("spacing", c.Use);
    }

    [Fact]
    public void SixFlag()
    {
        var c = CaptionConfig.Parse("Arial|9|Right|2|3|#00FF00|101010", "Left");
        Assert.Equal(new HashSet<string> { "font", "color", "before", "spacing" }, c.Use);
        Assert.Equal("1.0", c.Spacing);
        Assert.Equal("Right", c.Align);
    }

    [Fact]
    public void Legacy_Ge7()
    {
        var c = CaptionConfig.Parse("Arial|9|1|0|Center|4|5|#0000FF", "Left");
        Assert.Equal("Center", c.Align);
        Assert.Equal("4", c.Before);
        Assert.Equal("5", c.After);
        Assert.Equal("#0000FF", c.Color);
    }

    [Fact]
    public void Legacy_6Col()
    {
        var c = CaptionConfig.Parse("Arial|9|Right|2|3|#00FF00", "Left");
        Assert.Equal("Right", c.Align);
        Assert.Equal("#00FF00", c.Color);
    }

    [Fact]
    public void Empty_UsesDefaults()
    {
        var c = CaptionConfig.Parse("", "Center");
        Assert.Equal("Times New Roman", c.Font);
        Assert.Equal("10", c.Size);
        Assert.Equal("Center", c.Align);
        Assert.Equal(new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing" }, c.Use);
    }
}
