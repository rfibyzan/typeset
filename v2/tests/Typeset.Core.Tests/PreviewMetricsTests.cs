using Typeset.Core.Drawing;
using Xunit;

namespace Typeset.Core.Tests;

public class PreviewMetricsTests
{
    [Fact]
    public void LineHeight_IsSpacingTimesFont_BelowTheCap() =>
        Assert.Equal(24, PreviewMetrics.LineHeight(1.5, 16, 32));

    [Fact]
    public void LineHeight_IsCapped_AtHugeSizeAndDoubleSpacing() =>
        Assert.Equal(32, PreviewMetrics.LineHeight(2.0, 24, 32));

    [Fact]
    public void LineHeight_IsAtLeastOnePixel() =>
        Assert.Equal(1, PreviewMetrics.LineHeight(0.01, 5, 32));

    [Fact]
    public void PinnedPreview_LeavesHalfTheColumn_At72ptDoubleSpacing()
    {
        // 640 px window at 96 DPI: 510 px column; title 44 + gap 12 + card chrome 50 + paper chrome 22 + gap 12.
        int line = PreviewMetrics.LineHeight(2.0, 24, PreviewMetrics.MaxLineHeight);
        int pinned = 44 + 12 + 50 + 22 + 3 * line + 12;
        Assert.True(510 - pinned >= 255, $"viewport {510 - pinned} px of 510");
    }
}
