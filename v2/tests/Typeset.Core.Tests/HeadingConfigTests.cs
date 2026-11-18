using Typeset.Core;

namespace Typeset.Core.Tests;

public class HeadingConfigTests
{
    [Fact]
    public void Parses()
    {
        var h = HeadingConfig.Parse("Times New Roman|12|b|#000000|Left|1.5|0|0|11110111");
        Assert.Equal(new HashSet<string> { "font", "size", "style", "color", "spacing", "before", "after" }, h.Use);
        Assert.Equal("b", h.Style);
        Assert.Equal("1.5", h.Spacing);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a|b|c")]
    [InlineData("Times New Roman|12|b|#000000|Left|1.5|0|0|1111011")]
    [InlineData("Times New Roman|12|b|#000000|Left|1.5|0|0|1111011x")]
    public void BadInput_EmptyUse(string raw)
    {
        var h = HeadingConfig.Parse(raw);
        Assert.Empty(h.Use);
        Assert.Equal("Times New Roman", h.Font);
    }

    [Fact]
    public void WordColor_Bgr()
    {
        Assert.Equal(0xC47244, WordColor.FromHex("#4472C4"));
        Assert.Equal(0, WordColor.FromHex("#12"));
    }
}
