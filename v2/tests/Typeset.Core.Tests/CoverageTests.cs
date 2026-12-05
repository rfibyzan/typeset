using Typeset.Core.Drawing;

namespace Typeset.Core.Tests;

public class CoverageTests
{
    [Fact]
    public void Downsample_averages_each_block()
    {
        // 4x2 source at k=2 -> 2x1: left block fully white, right block half white.
        uint w = 0x00FFFFFF, b = 0;
        uint[] src = [w, w, w, b,
                      w, w, b, w];
        byte[] cov = Coverage.Downsample(src, 2, 1, 2);
        Assert.Equal(new byte[] { 255, 128 }, cov);
    }

    [Fact]
    public void Blend_mixes_ink_over_destination_by_coverage()
    {
        Assert.Equal(0x00FFFFFFu, Coverage.Blend(0x00FFFFFF, 0x000000, 0));
        Assert.Equal(0x00000000u, Coverage.Blend(0x00FFFFFF, 0x000000, 255));
        Assert.Equal(0x00808080u, Coverage.Blend(0x00FFFFFF, 0x000000, 127));
    }

    [Fact]
    public void Blend_keeps_channel_order_of_the_dib()
    {
        // DIB pixels are 0x00RRGGBB, the same layout as the ink.
        Assert.Equal(0x00FF0000u, Coverage.Blend(0x00000000, 0xFF0000, 255));
    }
}
