using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class ColorMathTests
{
    [Fact]
    public void TryParseHex_accepts_with_or_without_hash_any_case()
    {
        Assert.True(ColorMath.TryParseHex("#1E3A5F", out int rgb));
        Assert.Equal(0x1E3A5F, rgb);
        Assert.True(ColorMath.TryParseHex("1e3a5f", out rgb));
        Assert.Equal(0x1E3A5F, rgb);
    }

    [Theory]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GGGGGG")]
    [InlineData("")]
    public void TryParseHex_rejects_malformed(string text)
    {
        Assert.False(ColorMath.TryParseHex(text, out _));
    }

    [Fact]
    public void ToHex_is_lowercase_with_hash()
    {
        Assert.Equal("#1e3a5f", ColorMath.ToHex(0x1E3A5F));
        Assert.Equal("#000000", ColorMath.ToHex(0));
    }

    [Fact]
    public void ToHsl_uses_degrees_and_unit_saturation_lightness()
    {
        var (h, s, l) = ColorMath.ToHsl(0xFF0000);
        Assert.Equal(0, h, 6);
        Assert.Equal(1, s, 6);
        Assert.Equal(0.5, l, 6);
    }

    [Fact]
    public void Swatches_match_constraints()
    {
        Assert.Equal(
            new[]
            {
                "#000000", "#52525b", "#1e3a5f", "#0a9b6c", "#d70015", "#2563eb",
                "#ffffff", "#a1a1aa", "#f5c518", "#7c3aed", "#ea580c", "#0e7490",
            },
            ColorMath.Swatches);
    }

    [Fact]
    public void FromHsl_round_trips_every_swatch()
    {
        foreach (var hex in ColorMath.Swatches)
        {
            Assert.True(ColorMath.TryParseHex(hex, out int rgb));
            var (h, s, l) = ColorMath.ToHsl(rgb);
            Assert.Equal(rgb, ColorMath.FromHsl(h, s, l));
        }
    }

    [Fact]
    public void FromHsl_wraps_hue_360_to_0()
    {
        Assert.Equal(ColorMath.FromHsl(0, 1, 0.5), ColorMath.FromHsl(360, 1, 0.5));
    }
}
