using System.Globalization;
using Typeset.Core.Drawing;
using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// What a page decides about its preview: the heading, the px-per-pt scale, the style and spacing shown, whether the meta
/// line ends with the alignment, and the fixed height of the text area (96-DPI px).
/// </summary>
internal readonly record struct PreviewLook(string Title, double Scale, string Style, string Spacing, bool ShowAlign,
    int TextArea = PreviewMetrics.TextAreaHeight);

/// <summary>
/// The Document Preview card: a white paper with the sample text drawn in the draft's font, weight, italic, color,
/// alignment and line spacing. Shared with the Caption page. Owns one GDI font, rebuilt only when the look changes.
/// </summary>
internal sealed class PreviewCard : IDisposable
{
    private const int MaxFontPx = 24;
    private const int MaxLines = 3;

    private nint _font;
    private string _fontKey = "";

    /// <summary>Paints the body preview at <paramref name="top"/> and returns its bottom y.</summary>
    public int Paint(Canvas c, int top, StyleDraft d, string sample) =>
        Paint(c, top, d, sample, new PreviewLook("Document Preview", 1.3, d.Style, d.Spacing, true));

    /// <summary>Paints the card with the page's own title, size scale, shown style and spacing, and meta line.</summary>
    public int Paint(Canvas c, int top, StyleDraft d, string sample, PreviewLook look)
    {
        SettingsTheme t = c.Theme;
        string face = d.Font.Trim() == "" ? "Times New Roman" : d.Font;
        double size = double.TryParse(d.Size, NumberStyles.Float, CultureInfo.InvariantCulture, out double s) && s > 0 ? s : 12;
        double spacing = double.TryParse(look.Spacing, NumberStyles.Float, CultureInfo.InvariantCulture, out double sp) && sp > 0 ? sp : 1.0;
        // The preview is pinned above the cards, so its text area has a fixed height: big sizes are drawn at most 24 px tall,
        // lines at most 32 px apart, and only the lines that fit are shown. The meta line still names the real size.
        int fontPx = Math.Clamp((int)Math.Round(size * look.Scale * c.Fonts.Dpi / 96.0), 1, c.S(MaxFontPx));
        int lineHeight = PreviewMetrics.LineHeight(spacing, fontPx, c.S(PreviewMetrics.MaxLineHeight));
        bool bold = look.Style.Contains('b'), italic = look.Style.Contains('i');
        nint font = FontFor(face, fontPx, bold, italic);
        int color = ColorMath.TryParseHex(d.Color, out int rgb) ? rgb : t.PaperText;

        // The paper is as wide as the card minus the 12 px padding, text inset 16; GDI has no justify, so Justify draws left.
        int border = Math.Max(1, c.S(1));
        int pad = c.S(12);
        int cardLeft = 0, cardRight = c.Width;
        int paperLeft = cardLeft + pad, paperRight = cardRight - pad;
        int textLeft = paperLeft + border + c.S(16), textRight = paperRight - border - c.S(16);
        int area = c.S(look.TextArea);
        int visible = PreviewMetrics.VisibleLines(area, lineHeight, MaxLines);
        List<string> lines = Wrap(c, sample, font, Math.Max(1, textRight - textLeft));
        if (lines.Count > visible)
        {
            lines.RemoveRange(visible, lines.Count - visible);
            lines[visible - 1] += " …";
        }

        int headTop = top + c.S(10);
        int headHeight = c.S(18);
        int paperTop = headTop + headHeight + c.S(8);
        int paperHeight = border * 2 + c.S(10) * 2 + area;
        RECT paper = new() { Left = paperLeft, Top = paperTop, Right = paperRight, Bottom = paperTop + paperHeight };
        RECT card = new() { Left = cardLeft, Top = top, Right = cardRight, Bottom = paper.Bottom + pad };

        c.Card(card);
        int titleWidth = c.TextWidth(look.Title, c.Fonts.BodyMedium);
        c.Text(new RECT { Left = card.Left + pad, Top = headTop, Right = card.Left + pad + titleWidth, Bottom = headTop + headHeight },
            look.Title, c.Fonts.BodyMedium, t.P.Text);
        string meta = look.ShowAlign ? $"{face} · {d.Size}pt · {look.Spacing} · {d.Align}" : $"{face} · {d.Size}pt · {look.Spacing}";
        c.Text(new RECT { Left = card.Left + pad + titleWidth + c.S(16), Top = headTop, Right = card.Right - pad, Bottom = headTop + headHeight },
            meta, c.Fonts.Small, t.P.Muted, DT_RIGHT | DT_END_ELLIPSIS);

        c.Box(paper, t.Paper, t.Border2, c.S(6));
        uint align = d.Align.ToLowerInvariant() switch
        {
            "center" => DT_CENTER,
            "right" => DT_RIGHT,
            _ => DT_LEFT,
        };
        // The lines sit centered in the fixed area, so a short sample does not leave the space below it empty.
        int y = paper.Top + border + c.S(10) + Math.Max(0, area - lines.Count * lineHeight) / 2;
        foreach (string line in lines)
        {
            c.Text(new RECT { Left = textLeft, Top = y, Right = textRight, Bottom = y + lineHeight }, line, font, color, align | DT_END_ELLIPSIS);
            y += lineHeight;
        }
        return card.Bottom;
    }

    /// <summary>Greedy word wrap with the preview font. A word wider than the line stands alone and is clipped.</summary>
    private static List<string> Wrap(Canvas c, string text, nint font, int width)
    {
        var lines = new List<string>();
        string current = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string tryLine = current == "" ? word : current + " " + word;
            if (current != "" && c.TextWidth(tryLine, font) > width)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = tryLine;
            }
        }
        if (current != "")
            lines.Add(current);
        return lines;
    }

    private nint FontFor(string face, int px, bool bold, bool italic)
    {
        string key = $"{face}|{px}|{bold}|{italic}";
        if (_font != 0 && key == _fontKey)
            return _font;
        if (_font != 0)
            DeleteObject(_font);
        _font = Fonts.FromPixels(px, bold ? FW_BOLD : FW_NORMAL, face, italic);
        _fontKey = key;
        return _font;
    }

    public void Dispose()
    {
        if (_font != 0)
            DeleteObject(_font);
        _font = 0;
        _fontKey = "";
    }
}
