namespace Typeset.Core.Drawing;

/// <summary>Size rules for the pinned document preview, which must leave the cards at least half the column.</summary>
public static class PreviewMetrics
{
    /// <summary>The tallest preview line, in 96-DPI pixels: 24 px type at 1.33 spacing.</summary>
    public const int MaxLineHeight = 32;

    /// <summary><paramref name="spacing"/> × <paramref name="fontPx"/>, rounded, from 1 up to <paramref name="capPx"/>.</summary>
    public static int LineHeight(double spacing, int fontPx, int capPx) =>
        Math.Clamp((int)Math.Round(spacing * fontPx), 1, Math.Max(1, capPx));
}
