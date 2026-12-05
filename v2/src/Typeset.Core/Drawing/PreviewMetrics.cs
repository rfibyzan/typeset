namespace Typeset.Core.Drawing;

/// <summary>
/// Size rules for the pinned document preview. Its text area has a fixed height, so the cards scrolled under it never
/// move while the size or spacing is edited, and they always keep at least half the column.
/// </summary>
public static class PreviewMetrics
{
    /// <summary>The tallest preview line, in 96-DPI pixels: 24 px type at 1.33 spacing.</summary>
    public const int MaxLineHeight = 32;

    /// <summary>The preview's text area, in 96-DPI pixels: three lines of 12 pt body text at 1.5 spacing.</summary>
    public const int TextAreaHeight = 72;

    /// <summary>The caption and heading preview's text area, in 96-DPI pixels: its samples are a single line.</summary>
    public const int CaptionTextAreaHeight = 48;

    /// <summary><paramref name="spacing"/> × <paramref name="fontPx"/>, rounded, from 1 up to <paramref name="capPx"/>.</summary>
    public static int LineHeight(double spacing, int fontPx, int capPx) =>
        Math.Clamp((int)Math.Round(spacing * fontPx), 1, Math.Max(1, capPx));

    /// <summary>How many lines of <paramref name="lineHeight"/> fit in <paramref name="areaPx"/>: at least 1, at most <paramref name="maxLines"/>.</summary>
    public static int VisibleLines(int areaPx, int lineHeight, int maxLines) =>
        Math.Clamp(areaPx / Math.Max(1, lineHeight), 1, Math.Max(1, maxLines));
}
