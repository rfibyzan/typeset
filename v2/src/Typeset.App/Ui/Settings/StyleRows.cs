using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>What differs between the pages that share the two style cards (Body Text, and Caption &amp; Heading in Task 10).</summary>
internal sealed class StyleRowsOptions
{
    public string FirstTitle { get; init; } = "Font & Size";
    public string SecondTitle { get; init; } = "Spacing & Alignment";
    /// <summary>The values the size stepper walks through.</summary>
    public required IReadOnlyList<string> Sizes { get; init; }
    /// <summary>Where a size that is not in <see cref="Sizes"/> starts stepping from.</summary>
    public required string SizeFallback { get; init; }
    /// <summary>The page's font EDIT; <see cref="StyleRows.WireFontBox"/> connects it to the draft.</summary>
    public required TextBox FontBox { get; init; }
    /// <summary>The font list under the font field. Create it with the same TextBox: <c>new FontPopup(window, box)</c>.</summary>
    public required FontPopup FontList { get; init; }
    /// <summary>The color palette the color button opens.</summary>
    public required ColorPopup ColorPicker { get; init; }
}

/// <summary>
/// The two style cards, Font &amp; Size (Font, Size, Style, Color) and Spacing &amp; Alignment (Spacing, Alignment, Before,
/// After). Each row has a switch for <c>Use[key]</c>; a row that is off dims its control. The draft is fetched through a
/// delegate on every use, never kept, because Save, Revert and preset switches replace it.
/// </summary>
internal static class StyleRows
{
    private const string DefaultFont = "Times New Roman";

    /// <summary>Paints both cards starting at <paramref name="top"/>; returns the y below the second card.</summary>
    public static int Paint(Canvas c, int top, Func<StyleDraft> draft, StyleRowsOptions o, Action changed)
    {
        int left = 0, right = c.Width;

        RECT first = Card(c, left, top, right, 4);
        c.Card(first);
        int y = c.CardHeading(first, o.FirstTitle) + c.S(1);
        y = Row(c, first, y, false, "Font", "font", draft, changed, (r, t, off) => FontControl(c, r, t, off, draft, o, changed));
        y = Row(c, first, y, true, "Size", "size", draft, changed, (r, t, off) => SizeControl(c, r, t, off, draft, o, changed));
        y = Row(c, first, y, true, "Font Style", "style", draft, changed, (r, t, off) => StyleControl(c, r, t, off, draft, changed));
        Row(c, first, y, true, "Color", "color", draft, changed, (r, t, off) =>
        {
            string hex = draft().Color;
            int w = c.ColorButtonWidth(hex);
            RECT button = Canvas.Rect(r - w, t, w, c.ControlHeight);
            // The draft is read again when Apply runs: a Save or preset switch may have replaced it meanwhile.
            c.ColorButton(button, hex, () => o.ColorPicker.Open(c.ToWindow(button), draft().Color, picked =>
            {
                draft().Color = picked;
                changed();
            }), off);
        });

        int secondTop = first.Bottom + c.S(8);
        RECT second = Card(c, left, secondTop, right, 4);
        c.Card(second);
        y = c.CardHeading(second, o.SecondTitle) + c.S(1);
        y = Row(c, second, y, false, "Line Spacing", "spacing", draft, changed, (r, t, off) => SpacingControl(c, r, t, off, draft, changed));
        y = Row(c, second, y, true, "Alignment", "align", draft, changed, (r, t, off) => AlignControl(c, r, t, off, draft, changed));
        y = Row(c, second, y, true, "Before", "before", draft, changed, (r, t, off) => PointsControl(c, r, t, off, draft, changed, before: true));
        Row(c, second, y, true, "After", "after", draft, changed, (r, t, off) => PointsControl(c, r, t, off, draft, changed, before: false));
        return second.Bottom;
    }

    /// <summary>Makes typing in the font field edit the draft. An emptied field means Times New Roman, so a blank font is never saved.</summary>
    public static void WireFontBox(TextBox box, Func<StyleDraft> draft, Action changed)
    {
        box.Changed += () =>
        {
            string raw = box.Text;
            // '|' separates the pack fields and a line break ends the INI value, so neither may reach the draft.
            string clean = raw.Replace("|", "").Replace("\r", "").Replace("\n", "");
            string text = clean.Trim();
            if (clean != raw)
                box.Text = clean;
            draft().Font = text == "" ? DefaultFont : text;
            changed();
        };
    }

    /// <summary>Shows the draft's font in the field when it differs, without raising Changed and without fighting a half-typed value.</summary>
    public static void SyncFontBox(TextBox box, StyleDraft d)
    {
        string current = box.Text.Trim();
        if (current == d.Font || (box.HasFocus && current == "" && d.Font == DefaultFont))
            return;
        box.Text = d.Font;
    }

    private const int RowHeight = 38;

    private static RECT Card(Canvas c, int left, int top, int right, int rows) =>
        new()
        {
            Left = left,
            Top = top,
            Right = right,
            // border, h2 (7 + 14), then each row plus its 1 px divider, then the bottom border.
            Bottom = top + c.S(1) + c.S(7) + c.S(14) + c.S(1) + rows * c.S(RowHeight) + (rows - 1) * Math.Max(1, c.S(1)) + c.S(1),
        };

    /// <summary>One .row: the switch and name on the left, the control (drawn by <paramref name="control"/>) right-aligned. Returns the y below it.</summary>
    private static int Row(Canvas c, RECT card, int y, bool divider, string name, string key, Func<StyleDraft> draft, Action changed,
        Action<int, int, bool> control)
    {
        int line = Math.Max(1, c.S(1));
        if (divider)
        {
            c.Divider(card.Left + c.S(1), card.Right - c.S(1), y);
            y += line;
        }
        int height = c.S(RowHeight);
        int left = card.Left + c.S(14), right = card.Right - c.S(14);
        bool on = draft().Use.Contains(key);
        int mid = y + height / 2;

        c.Switch(Canvas.Rect(left, y, c.S(28), height), on, () =>
        {
            StyleDraft d = draft();
            if (!d.Use.Remove(key))
                d.Use.Add(key);
            changed();
        });
        int nameLeft = left + c.S(28) + c.S(10);
        c.Text(new RECT { Left = nameLeft, Top = y, Right = nameLeft + c.S(140), Bottom = y + height },
            name, c.Fonts.BodyMedium, on ? c.Theme.P.Text : c.Theme.P.Muted);

        control(right, mid - c.ControlHeight / 2, !on);
        return y + height;
    }

    private static void FontControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, StyleRowsOptions o, Action changed)
    {
        int width = c.S(180), height = c.ControlHeight;
        RECT field = Canvas.Rect(right - width, top, width, height);
        c.TextField(field, o.FontBox, off, rightInset: c.S(16));

        // The list hangs under the field and writes the pick to whichever draft is current when it is picked.
        Action<string> pick = name =>
        {
            draft().Font = name;
            o.FontBox.Text = name;
            changed();
        };
        RECT anchor = c.ToWindow(field);
        o.FontList.Bind(anchor, pick);

        // The combo arrow: a 22 px hit area inside the field's right edge.
        RECT arrow = Canvas.Rect(field.Right - c.S(24), top + c.S(2), c.S(22), height - c.S(4));
        c.SetDisabled(off);
        bool hover = !off && c.Hit(arrow, () =>
        {
            o.FontList.Open(anchor, "", pick);
            o.FontBox.SelectAll();
        });
        if (hover)
            c.Box(arrow, Canvas.Hover(c.Theme.P.Control), null, c.S(6));
        c.Caret(arrow.Left + (arrow.Right - arrow.Left) / 2, (arrow.Top + arrow.Bottom) / 2, c.S(4), c.Theme.Dim);
        c.SetDisabled(false);
    }

    private static void SizeControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, StyleRowsOptions o, Action changed)
    {
        int width = c.StepperWidth;
        void Step(int dir)
        {
            StyleDraft d = draft();
            d.Size = FieldSteps.StepSize(d.Size, dir, o.Sizes, o.SizeFallback);
            changed();
        }
        c.Stepper(Canvas.Rect(right - width, top, width, c.ControlHeight), draft().Size + " pt", () => Step(-1), () => Step(1), off);
    }

    private static void PointsControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, Action changed, bool before)
    {
        int width = c.StepperWidth;
        void Step(int dir)
        {
            StyleDraft d = draft();
            if (before)
                d.Before = FieldSteps.StepPoints(d.Before, dir);
            else
                d.After = FieldSteps.StepPoints(d.After, dir);
            changed();
        }
        StyleDraft cur = draft();
        c.Stepper(Canvas.Rect(right - width, top, width, c.ControlHeight), (before ? cur.Before : cur.After) + " pt", () => Step(-1), () => Step(1), off);
    }

    private static void SpacingControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, Action changed)
    {
        IReadOnlyList<string> labels = FieldSteps.Spacings;
        int width = c.SegmentWidth(labels);
        int selected = -1;
        for (int i = 0; i < labels.Count; i++)
        {
            if (labels[i] == draft().Spacing)
                selected = i;
        }
        c.Segment(Canvas.Rect(right - width, top, width, c.ControlHeight), labels, selected, i =>
        {
            draft().Spacing = labels[i];
            changed();
        }, off);
    }

    /// <summary>.seg with the Bold and Italic .tgl-btn buttons: an active one takes the accent tint, border and text.</summary>
    private static void StyleControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, Action changed)
    {
        SettingsTheme t = c.Theme;
        string style = draft().Style;
        (string Label, char Key, nint Font)[] items =
        [
            ("Bold", 'b', c.Fonts.SmallSemibold),
            ("Italic", 'i', c.Fonts.SmallSemiboldItalic),
        ];
        int pad = c.S(1) + c.S(2), gap = c.S(2), itemPad = c.S(10);
        int width = pad * 2 + gap;
        foreach (var item in items)
            width += c.TextWidth(item.Label, item.Font) + itemPad * 2;
        RECT group = Canvas.Rect(right - width, top, width, c.ControlHeight);

        c.SetDisabled(off);
        c.Box(group, t.P.Control, t.Border2, c.S(8));
        int x = group.Left + pad;
        foreach (var item in items)
        {
            int w = c.TextWidth(item.Label, item.Font) + itemPad * 2;
            RECT r = new() { Left = x, Top = group.Top + pad, Right = x + w, Bottom = group.Bottom - pad };
            bool active = style.Contains(item.Key);
            char key = item.Key;
            bool hover = !off && c.Hit(r, () =>
            {
                StyleDraft d = draft();
                d.Style = FieldSteps.ToggleStyle(d.Style, key);
                changed();
            });
            if (active)
            {
                c.Box(r, Gdi.Blend(t.P.Control, t.P.Accent, 0.14), Gdi.Blend(t.P.Control, t.P.Accent, 0.4), c.S(6));
                c.Text(r, item.Label, item.Font, t.P.Accent, DT_CENTER);
            }
            else
            {
                if (hover)
                    c.Box(r, Canvas.Hover(t.P.Control), null, c.S(6));
                c.Text(r, item.Label, item.Font, hover ? t.P.Text : t.P.Muted, DT_CENTER);
            }
            x += w + gap;
        }
        c.SetDisabled(false);
    }

    /// <summary>.align-group: four 26×24 glyph buttons; line ends are the SVG's, in a 24-unit box drawn at 14 px.</summary>
    private static void AlignControl(Canvas c, int right, int top, bool off, Func<StyleDraft> draft, Action changed)
    {
        // Each glyph is three lines as (x1, x2) at y = 6, 12, 18.
        (string Name, int[] Ends)[] glyphs =
        [
            ("Left", [21, 3, 15, 3, 19, 3]),
            ("Center", [21, 3, 17, 7, 19, 5]),
            ("Right", [21, 3, 21, 9, 21, 5]),
            ("Justify", [21, 3, 21, 3, 21, 3]),
        ];
        SettingsTheme t = c.Theme;
        int pad = c.S(1) + c.S(2), gap = c.S(1);
        int bw = c.S(26), bh = c.S(24);
        int width = pad * 2 + glyphs.Length * bw + (glyphs.Length - 1) * gap;
        RECT group = Canvas.Rect(right - width, top, width, c.ControlHeight);
        string current = draft().Align;

        c.SetDisabled(off);
        c.Box(group, t.P.Control, t.Border2, c.S(8));
        int x = group.Left + pad;
        int stroke = Math.Max(1, c.S(1));
        foreach (var (name, ends) in glyphs)
        {
            RECT r = new() { Left = x, Top = group.Top + pad, Right = x + bw, Bottom = group.Top + pad + bh };
            string align = name;
            bool active = current.Equals(name, StringComparison.OrdinalIgnoreCase);
            bool hover = !off && !active && c.Hit(r, () =>
            {
                draft().Align = align;
                changed();
            });
            int ink;
            if (active)
            {
                c.Box(r, t.PrimaryBg, null, c.S(6));
                ink = t.PrimaryText;
            }
            else
            {
                if (hover)
                    c.Box(r, Canvas.Hover(t.P.Control), null, c.S(6));
                ink = hover ? t.P.Text : t.Dim;
            }
            int icon = c.S(14);
            int gx = r.Left + (bw - icon) / 2, gy = r.Top + (bh - icon) / 2;
            for (int line = 0; line < 3; line++)
            {
                int ly = gy + (6 + 6 * line) * icon / 24;
                c.Line(gx + ends[2 * line + 1] * icon / 24, ly, gx + ends[2 * line] * icon / 24, ly, ink, stroke);
            }
            x += bw + gap;
        }
        c.SetDisabled(false);
    }
}
