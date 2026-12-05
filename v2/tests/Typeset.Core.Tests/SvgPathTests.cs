using Typeset.Core.Drawing;

namespace Typeset.Core.Tests;

public class SvgPathTests
{
    [Fact]
    public void Parse_reads_absolute_M_L_C_Z()
    {
        var p = SvgPath.Parse("M1 2L3 4C5 6 7 8 9 10Z");
        Assert.Equal(new[] { SvgOp.Move, SvgOp.Line, SvgOp.Cubic, SvgOp.Close }, p.Select(s => s.Op));
        Assert.Equal((9.0, 10.0), (p[2].X, p[2].Y));
        Assert.Equal((5.0, 6.0, 7.0, 8.0), (p[2].X1, p[2].Y1, p[2].X2, p[2].Y2));
    }

    [Fact]
    public void Parse_accepts_commas_negatives_and_implicit_repeats()
    {
        var p = SvgPath.Parse("M0,0 L1,-2 3-4");
        Assert.Equal(3, p.Count);
        Assert.Equal(SvgOp.Line, p[2].Op);
        Assert.Equal((3.0, -4.0), (p[2].X, p[2].Y));
    }

    [Fact]
    public void Parse_treats_pairs_after_M_as_lines()
    {
        var p = SvgPath.Parse("M0 0 5 5");
        Assert.Equal(new[] { SvgOp.Move, SvgOp.Line }, p.Select(s => s.Op));
    }

    [Fact]
    public void Parse_reads_decimals_without_leading_zero()
    {
        var p = SvgPath.Parse("M.5-.25");
        Assert.Equal((0.5, -0.25), (p[0].X, p[0].Y));
    }

    [Fact]
    public void Parse_rejects_unsupported_commands()
        => Assert.Throws<FormatException>(() => SvgPath.Parse("M0 0 A1 1 0 0 1 2 2"));

    [Fact]
    public void Transform_applies_matrix()
    {
        var p = SvgPath.Transform(SvgPath.Parse("M1 1"), 2, 0, 0, 3, 10, 20);
        Assert.Equal((12.0, 23.0), (p[0].X, p[0].Y));
    }

    [Fact]
    public void Transform_moves_control_points()
    {
        var p = SvgPath.Transform(SvgPath.Parse("M0 0C1 1 2 2 3 3"), 1, 0, 0, 1, 10, 0);
        Assert.Equal((11.0, 12.0, 13.0), (p[1].X1, p[1].X2, p[1].X));
    }

    [Fact]
    public void Fit_centers_and_keeps_aspect()
    {
        var (scale, ox, oy) = SvgPath.Fit(200, 26, 84, 26);
        Assert.Equal(1, scale, 9);
        Assert.Equal((200 - 84) / 2.0, ox, 9);
        Assert.Equal(0, oy, 9);
    }

    [Fact]
    public void Fit_uses_the_tighter_side()
    {
        var (scale, ox, oy) = SvgPath.Fit(24, 48, 24, 24);
        Assert.Equal(1, scale, 9);
        Assert.Equal((0.0, 12.0), (ox, oy));
    }

    [Fact]
    public void Bounds_cover_all_points()
        => Assert.Equal((0.0, -2.0, 3.0, 6.0), SvgPath.Bounds(SvgPath.Parse("M0 0L3 4L1 -2Z")));
}
