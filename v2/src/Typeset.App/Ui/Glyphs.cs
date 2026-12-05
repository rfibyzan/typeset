using Typeset.Core.Drawing;

namespace Typeset.App.Ui;

/// <summary>
/// One outlined drawing: parts in a <see cref="Width"/>×<see cref="Height"/> box, each filled, or stroked when it has a
/// stroke width (in box units).
/// </summary>
internal sealed class Glyph(double width, double height, IReadOnlyList<GlyphPart> parts)
{
    public double Width { get; } = width;
    public double Height { get; } = height;
    public IReadOnlyList<GlyphPart> Parts { get; } = parts;

    public static GlyphPart Part(string d, double[] matrix, double strokeWidth) =>
        new(SvgPath.Transform(SvgPath.Parse(d), matrix[0], matrix[1], matrix[2], matrix[3], matrix[4], matrix[5]), strokeWidth);
}

internal readonly record struct GlyphPart(IReadOnlyList<SvgSegment> Path, double StrokeWidth);

/// <summary>
/// Chronos Serif outlines exported from docs/design/typeset-ui.figcraft (wordmark.svg, icon-body.svg,
/// icon-caption.svg), so the app needs no Chronos font. Re-export from figcraft and paste the path data to change them.
/// </summary>
internal static class Glyphs
{
    /// <summary>"typeset" in Chronos Serif Filled, 22 px type in an 84×26 box.</summary>
    public static Glyph Wordmark => s_wordmark ??= new Glyph(84, 26,
    [
        Glyph.Part(
            "M10.076 18.39C7.106 18.39 6.732 16.74 6.754 13.682L6.754 10.734L8.932 10.734L8.932 11.834L9.108 11.834L9.108 9.458L8.932 9.458L8.932 10.558L6.754 10.558L6.754 4.508L6.578 4.508C5.126 6.004 2.772 6.158 1.32 6.158L1.32 6.334C1.76 6.334 2.288 6.312 2.86 6.268L2.86 15.662C2.86 18.39 3.894 19.732 6.402 19.732C7.59 19.732 8.954 19.446 10.868 18.39ZM21.627 9.458L21.627 9.634L23.167 9.634L19.427 19.358L15.709 9.634L17.205 9.634L17.205 9.458L10.429 9.458L10.429 9.634L11.529 9.634L15.357 19.6L19.339 19.6L18.855 20.876L18.635 21.404C17.997 22.636 17.161 22.9 14.895 22.9C13.223 22.9 12.343 23.538 12.343 24.638C12.343 25.738 13.267 26.332 14.323 26.332C16.413 26.332 17.381 24.946 19.031 20.898L23.365 9.634L24.465 9.634L24.465 9.458ZM32.862 9.326L32.774 9.326C31.52 9.326 30.288 9.92 29.474 10.8L29.474 9.458L29.298 9.458C27.846 10.954 25.932 11.108 24.48 11.108L24.48 11.284C24.81 11.284 25.184 11.284 25.58 11.24L25.58 26.024L24.48 26.024L24.48 26.2L29.474 26.2L29.474 18.258C30.288 19.138 31.52 19.732 32.774 19.732L32.862 19.732C35.656 19.732 38.054 17.972 38.054 14.54C38.054 11.086 35.678 9.326 32.862 9.326ZM32.642 19.556C31.74 19.556 30.288 19.006 29.474 17.994L29.474 11.064C30.288 10.052 31.74 9.502 32.642 9.502L32.862 9.502C33.676 9.502 34.16 10.074 34.16 11.57L34.16 17.488C34.16 18.984 33.676 19.556 32.862 19.556ZM43.714 15.068L43.714 14.518L49.786 14.518C49.786 11.548 48.07 9.502 44.88 9.458L44.792 9.458L44.726 9.458C41.536 9.48 39.82 11.548 39.82 14.518C39.82 17.532 41.536 19.732 44.792 19.732C46.618 19.732 48.598 19.116 49.412 17.158L49.214 17.158C48.378 17.994 43.714 18.478 43.714 15.068ZM44.792 9.634C45.628 9.634 45.892 10.184 45.892 11.702L45.892 14.342L43.714 14.342L43.714 11.702C43.714 10.184 43.978 9.634 44.792 9.634ZM53.464 9.898C54.036 9.722 54.74 9.634 55.62 9.634L55.708 9.634C56.148 9.634 57.248 9.722 57.27 11.02C57.292 12.076 58.26 12.472 59.008 12.472C59.888 12.472 60.482 12.208 60.482 11.548C60.482 9.942 57.38 9.436 55.62 9.458C52.76 9.458 51.55 10.47 51.55 12.186C51.55 15.926 58.898 16.806 59.052 19.182C58.436 19.424 57.666 19.556 56.742 19.556C54.19 19.556 51.726 17.95 51.726 16.63L51.55 16.63L51.55 18.962L51.726 18.962L51.726 17.312C52.342 18.522 54.476 19.732 56.742 19.732C59.448 19.732 60.878 18.588 60.878 16.872C60.878 13.088 53.486 12.384 53.464 9.898ZM66.552 15.068L66.552 14.518L72.624 14.518C72.624 11.548 70.908 9.502 67.718 9.458L67.63 9.458L67.564 9.458C64.374 9.48 62.658 11.548 62.658 14.518C62.658 17.532 64.374 19.732 67.63 19.732C69.456 19.732 71.436 19.116 72.25 17.158L72.052 17.158C71.216 17.994 66.552 18.478 66.552 15.068ZM67.63 9.634C68.466 9.634 68.73 10.184 68.73 11.702L68.73 14.342L66.552 14.342L66.552 11.702C66.552 10.184 66.816 9.634 67.63 9.634ZM82.027 18.39C79.057 18.39 78.683 16.74 78.705 13.682L78.705 10.734L80.883 10.734L80.883 11.834L81.059 11.834L81.059 9.458L80.883 9.458L80.883 10.558L78.705 10.558L78.705 4.508L78.529 4.508C77.077 6.004 74.723 6.158 73.271 6.158L73.271 6.334C73.711 6.334 74.239 6.312 74.811 6.268L74.811 15.662C74.811 18.39 75.845 19.732 78.353 19.732C79.541 19.732 80.905 19.446 82.819 18.39Z",
            [1, 0, 0, 1, 0, 0], 0),
    ]);
    private static Glyph? s_wordmark;

    /// <summary>The Body Text rail icon: ¶.</summary>
    public static Glyph Pilcrow => s_pilcrow ??= new Glyph(24, 24,
    [
        Glyph.Part(
            "M1.44 8.884C1.44 10.756 2.232 12.532 4.584 12.532L6.984 12.532L6.984 21.7L7.176 21.7L7.176 5.236L4.584 5.236C2.232 5.236 1.44 7.012 1.44 8.884ZM9.144 5.236L9.144 21.7L9.336 21.7L9.336 5.236L9.144 5.236Z",
            [1.09422, 0, 0, 1.09329, 6.104, -2.724], 0),
        Glyph.Part(
            "M0 3.988C0 6.035 0.867 7.977 3.44 7.977L6.066 7.977L6.066 18L6.276 18L6.276 0L3.44 0C0.867 0 0 1.942 0 3.988ZM8.43 0L8.43 18L8.64 18L8.64 0L8.43 0Z",
            [1, 0, 0, 1, 7.68, 3], 0.9),
    ]);
    private static Glyph? s_pilcrow;

    /// <summary>The Caption &amp; Heading rail icon: §.</summary>
    public static Glyph Section => s_section ??= new Glyph(24, 24,
    [
        Glyph.Part(
            "M7.488 16.444C10.2 16.324 11.616 15.1 11.616 13.084C11.616 9.268 3.768 8.308 3.432 5.716C4.104 5.428 4.944 5.284 5.952 5.284C8.424 5.284 10.464 6.748 10.464 8.236L10.656 8.236L10.656 5.932L10.464 5.932L10.464 7.396C9.912 6.196 8.16 5.092 5.952 5.092C3 5.092 1.44 6.34 1.44 8.452C1.44 10.42 3.528 11.62 5.592 12.676C2.88 12.772 1.44 14.02 1.44 16.036C1.44 19.876 9.432 20.836 9.624 23.404C8.952 23.692 8.112 23.836 7.104 23.836C4.32 23.836 1.632 22.084 1.632 20.644L1.44 20.644L1.44 23.188L1.632 23.188L1.632 21.388C2.304 22.708 4.632 24.028 7.104 24.028C10.056 24.028 11.616 22.78 11.616 20.668C11.616 18.7 9.552 17.5 7.488 16.444ZM5.952 12.868C7.8 13.804 9.528 14.644 9.624 15.82C8.976 16.108 8.136 16.252 7.128 16.252C5.304 15.316 3.576 14.476 3.432 13.3C4.104 13.012 4.944 12.868 5.952 12.868Z",
            [0.950275, 0, 0, 0.95057, 5.802, -1.84], 0),
        Glyph.Part(
            "M5.747 10.791C8.324 10.677 9.67 9.513 9.67 7.597C9.67 3.97 2.212 3.057 1.893 0.593C2.532 0.319 3.33 0.183 4.288 0.183C6.637 0.183 8.575 1.574 8.575 2.989L8.758 2.989L8.758 0.798L8.575 0.798L8.575 2.19C8.051 1.049 6.386 0 4.288 0C1.482 0 0 1.186 0 3.194C0 5.065 1.984 6.205 3.946 7.209C1.368 7.3 0 8.487 0 10.403C0 14.053 7.595 14.966 7.777 17.407C7.138 17.681 6.34 17.817 5.382 17.817C2.737 17.817 0.182 16.152 0.182 14.783L0 14.783L0 17.202L0.182 17.202L0.182 15.49C0.821 16.745 3.033 18 5.382 18C8.188 18 9.67 16.814 9.67 14.806C9.67 12.935 7.709 11.795 5.747 10.791ZM4.288 7.392C6.044 8.281 7.686 9.08 7.777 10.198C7.161 10.471 6.363 10.608 5.405 10.608C3.672 9.719 2.03 8.92 1.893 7.802C2.532 7.529 3.33 7.392 4.288 7.392Z",
            [1, 0, 0, 1, 7.17, 3], 0.9),
    ]);
    private static Glyph? s_section;
    private static readonly double[] Identity = [1, 0, 0, 1, 0, 0];

    /// <summary>A circle as four cubic arcs, centered at (cx, cy).</summary>
    private static string Circle(double cx, double cy, double r)
    {
        double k = r * 0.5523;
        return FormattableString.Invariant(
            $"M{cx} {cy - r}C{cx + k} {cy - r} {cx + r} {cy - k} {cx + r} {cy}C{cx + r} {cy + k} {cx + k} {cy + r} {cx} {cy + r}C{cx - k} {cy + r} {cx - r} {cy + k} {cx - r} {cy}C{cx - r} {cy - k} {cx - k} {cy - r} {cx} {cy - r}Z");
    }

    /// <summary>A filled disc: the toast status disc and the active-preset dot.</summary>
    public static Glyph Disc => s_disc ??= new Glyph(16, 16, [Glyph.Part(Circle(8, 8, 8), Identity, 0)]);
    private static Glyph? s_disc;

    /// <summary>The toast marks on a 16 px disc, 1.5 px strokes with round ends.</summary>
    public static Glyph Check => s_check ??= new Glyph(16, 16, [Glyph.Part("M4.8 8.4L7 10.6L11.2 5.6", Identity, 1.5)]);
    private static Glyph? s_check;

    public static Glyph Cross => s_cross ??= new Glyph(16, 16,
        [Glyph.Part("M5.5 5.5L10.5 10.5", Identity, 1.5), Glyph.Part("M10.5 5.5L5.5 10.5", Identity, 1.5)]);
    private static Glyph? s_cross;

    public static Glyph Info => s_info ??= new Glyph(16, 16,
        [Glyph.Part("M8 7.5L8 11.5", Identity, 1.5), Glyph.Part(Circle(8, 5, 0.95), Identity, 0)]);
    private static Glyph? s_info;

    /// <summary>The search field magnifier: a ring and a handle in a 16 px box.</summary>
    public static Glyph Search => s_search ??= new Glyph(16, 16,
        [Glyph.Part(Circle(7, 7, 4.5), Identity, 1.5), Glyph.Part("M10.3 10.3L13.5 13.5", Identity, 1.5)]);
    private static Glyph? s_search;
}
