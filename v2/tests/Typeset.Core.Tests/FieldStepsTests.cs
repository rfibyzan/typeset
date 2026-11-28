using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class FieldStepsTests
{
    [Fact]
    public void StepSize_moves_within_the_list()
    {
        Assert.Equal("14", FieldSteps.StepSize("12", +1, FieldSteps.BodySizes, "12"));
        Assert.Equal("11", FieldSteps.StepSize("12", -1, FieldSteps.BodySizes, "12"));
    }

    [Fact]
    public void StepSize_clamps_at_the_ends()
    {
        Assert.Equal("20", FieldSteps.StepSize("20", +1, FieldSteps.BodySizes, "12"));
        Assert.Equal("9", FieldSteps.StepSize("9", -1, FieldSteps.BodySizes, "12"));
    }

    [Fact]
    public void StepSize_unknown_value_starts_from_fallback()
    {
        Assert.Equal("11", FieldSteps.StepSize("abc", -1, FieldSteps.BodySizes, "12"));
        Assert.Equal("11", FieldSteps.StepSize("13", +1, FieldSteps.CaptionSizes, "10"));
    }

    [Fact]
    public void StepPoints_adds_direction_and_clamps()
    {
        Assert.Equal("7", FieldSteps.StepPoints("6", +1));
        Assert.Equal("0", FieldSteps.StepPoints("0", -1));
        Assert.Equal("72", FieldSteps.StepPoints("72", +1));
        Assert.Equal("7.5", FieldSteps.StepPoints("6.5", +1));
    }

    [Fact]
    public void StepPoints_unparseable_is_zero_then_steps()
    {
        Assert.Equal("1", FieldSteps.StepPoints("x", +1));
    }

    [Fact]
    public void Value_lists_match_constraints()
    {
        Assert.Equal(new[] { "9", "10", "11", "12", "14", "16", "18", "20" }, FieldSteps.BodySizes);
        Assert.Equal(new[] { "9", "10", "11", "12" }, FieldSteps.CaptionSizes);
        Assert.Equal(new[] { "10", "11", "12", "13", "14", "16", "18", "20" }, FieldSteps.HeadingSizes);
        Assert.Equal(new[] { "1.0", "1.15", "1.5", "2.0" }, FieldSteps.Spacings);
        Assert.Equal(new[] { "Left", "Center", "Right", "Justify" }, FieldSteps.Aligns);
    }

    [Theory]
    [InlineData("none", 'b', "b")]
    [InlineData("b", 'i', "bi")]
    [InlineData("bi", 'b', "i")]
    [InlineData("i", 'i', "none")]
    [InlineData("b", 'b', "none")]
    public void ToggleStyle_flips_one_flag(string style, char which, string expected)
    {
        Assert.Equal(expected, FieldSteps.ToggleStyle(style, which));
    }
}
