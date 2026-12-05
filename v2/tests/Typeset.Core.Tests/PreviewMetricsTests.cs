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

    [Theory]
    [InlineData(24, 3)] // 12 pt body at 1.5: three lines
    [InlineData(16, 3)] // small type: still at most three
    [InlineData(32, 2)] // the line-height cap: two lines fit
    [InlineData(80, 1)] // a line taller than the area: one line, clipped
    public void VisibleLines_FitsTheFixedArea(int lineHeight, int expected) =>
        Assert.Equal(expected, PreviewMetrics.VisibleLines(PreviewMetrics.TextAreaHeight, lineHeight, 3));

    [Fact]
    public void VisibleLines_NeverOverflowTheArea_UpToTheLineCap()
    {
        for (int line = 1; line <= PreviewMetrics.MaxLineHeight; line++)
            Assert.True(PreviewMetrics.VisibleLines(PreviewMetrics.TextAreaHeight, line, 3) * line <= PreviewMetrics.TextAreaHeight, $"line {line}");
    }

    [Fact]
    public void PinnedPreview_LeavesHalfTheColumn()
    {
        // 640 px window at 96 DPI: 510 px column; title 44 + gap 12 + card chrome 50 + paper chrome 22 + text area + gap 12.
        // The text area is fixed, so this holds for every size and spacing, and the cards below never move while editing.
        int pinned = 44 + 12 + 50 + 22 + PreviewMetrics.TextAreaHeight + 12;
        Assert.True(510 - pinned >= 255, $"viewport {510 - pinned} px of 510");
    }

    [Theory]
    [InlineData(13, 3)] // 10 pt caption at 1.0
    [InlineData(30, 1)] // 12 pt heading at 1.5
    [InlineData(32, 1)] // the line-height cap
    public void VisibleLines_FitTheCaptionArea(int lineHeight, int expected) =>
        Assert.Equal(expected, PreviewMetrics.VisibleLines(PreviewMetrics.CaptionTextAreaHeight, lineHeight, 3));

    [Fact]
    public void CaptionArea_HoldsOneCappedLine_AndIsShorterThanTheBodyArea()
    {
        Assert.True(PreviewMetrics.CaptionTextAreaHeight >= PreviewMetrics.MaxLineHeight);
        Assert.True(PreviewMetrics.CaptionTextAreaHeight < PreviewMetrics.TextAreaHeight);
    }
}
