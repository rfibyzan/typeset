using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

internal enum ButtonStyle { Normal, Primary, Danger, Ghost }

/// <summary>The click targets recorded during one paint, in window client coordinates. The last one recorded is on top.</summary>
internal sealed class HitTargets
{
    private readonly List<(RECT Rect, Action? OnClick)> _items = [];

    public int Count => _items.Count;

    public void Clear() => _items.Clear();

    /// <summary>Adds a target. A null action only blocks: it swallows clicks without hover or a hand cursor.</summary>
    public void Add(RECT rect, Action? onClick) => _items.Add((rect, onClick));

    /// <summary>Drops the targets recorded after the first <paramref name="count"/>.</summary>
    public void Truncate(int count)
    {
        if (count < _items.Count)
            _items.RemoveRange(count, _items.Count - count);
    }

    /// <summary>The topmost target under <paramref name="p"/>, or null.</summary>
    public (RECT Rect, Action? OnClick)? Find(POINT p)
    {
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (Canvas.Contains(_items[i].Rect, p))
                return _items[i];
        }
        return null;
    }
}

/// <summary>
/// Drawing surface for one paint of the Settings window: a memory DC, an origin, a clip and the DPI scale. Every
/// rectangle passed in is in local device pixels (origin at the top-left of the area this canvas covers, after
/// scrolling); use <see cref="S"/> to turn 96-DPI design pixels into device pixels. Controls record their click
/// target as they draw. A control drawn with <c>disabled: true</c> is blended 35 % toward the card color and records
/// no target. The target under the cursor draws the hover wash.
/// </summary>
internal sealed unsafe class Canvas
{
    private readonly HitTargets _hits;
    private readonly POINT? _mouse;
    private readonly int _originX;
    private readonly int _originY;
    private readonly RECT _clip;
    private readonly IReadOnlyList<RECT> _occluders;
    private bool _dim;

    /// <param name="occluders">
    /// Window-coordinate rects drawn later on top of this canvas (dirty bar, toast). An EDIT that would overlap one is
    /// hidden, and nothing under one shows hover.
    /// </param>
    /// <param name="hideChildren">True while a popover is open: every <see cref="TextField"/> keeps its EDIT hidden.</param>
    /// <param name="exemptBox">The one TextBox that stays usable while <paramref name="hideChildren"/> is set (<see cref="ISettingsPopover.AnchorBox"/>).</param>
    internal Canvas(nint dc, SettingsTheme theme, SettingsFonts fonts, HitTargets hits, POINT? mouse,
        int originX, int originY, RECT clip, int width, int height, IReadOnlyList<RECT>? occluders = null, bool hideChildren = false,
        TextBox? exemptBox = null)
    {
        _occluders = occluders ?? [];
        HideChildren = hideChildren;
        ExemptBox = exemptBox;
        Dc = dc;
        Theme = theme;
        Fonts = fonts;
        _hits = hits;
        _mouse = mouse;
        _originX = originX;
        _originY = originY;
        _clip = clip;
        Width = width;
        Height = height;
    }

    public nint Dc { get; }
    public SettingsTheme Theme { get; }
    public SettingsFonts Fonts { get; }
    /// <summary>Width of the area this canvas covers, device pixels.</summary>
    public int Width { get; }
    /// <summary>Visible height of the area (the viewport for a scrolled page), device pixels.</summary>
    public int Height { get; }

    /// <summary>True while a popover covers this canvas; child windows (EDITs) must stay hidden.</summary>
    public bool HideChildren { get; }

    /// <summary>The TextBox a popover keeps visible while <see cref="HideChildren"/> is set, or null.</summary>
    public TextBox? ExemptBox { get; }

    private Palette P => Theme.P;

    /// <summary>96-DPI design pixels to device pixels.</summary>
    public int S(int px) => (int)Math.Round(px * Fonts.Dpi / 96.0);

    /// <summary>Standard control height (button, segment, stepper, input): 32 px.</summary>
    public int ControlHeight => S(32);

    internal static bool Contains(RECT r, POINT p) => p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;

    public static RECT Rect(int left, int top, int width, int height) =>
        new() { Left = left, Top = top, Right = left + width, Bottom = top + height };

    /// <summary>A local rectangle in window client coordinates (for popovers and child windows).</summary>
    public RECT ToWindow(RECT r) =>
        new() { Left = r.Left + _originX, Top = r.Top + _originY, Right = r.Right + _originX, Bottom = r.Bottom + _originY };

    /// <summary>True when the whole rectangle is inside the visible area.</summary>
    public bool IsVisible(RECT r)
    {
        RECT w = ToWindow(r);
        return w.Left >= _clip.Left && w.Top >= _clip.Top && w.Right <= _clip.Right && w.Bottom <= _clip.Bottom;
    }

    /// <summary>
    /// True when a child window (EDIT) may be shown over <paramref name="r"/>: no popover is open, the whole rect is in
    /// view, and it does not overlap the dirty bar or toast. While a popover is open only its <see cref="ExemptBox"/>
    /// passes, so name the box in <paramref name="box"/> to ask about it.
    /// </summary>
    public bool CanShowChild(RECT r, TextBox? box = null)
    {
        if ((HideChildren && (box is null || box != ExemptBox)) || !IsVisible(r))
            return false;
        RECT w = ToWindow(r);
        foreach (RECT o in _occluders)
        {
            if (w.Left < o.Right && o.Left < w.Right && w.Top < o.Bottom && o.Top < w.Bottom)
                return false;
        }
        return true;
    }

    public bool IsHovered(RECT r)
    {
        if (_mouse is not { } m || !Contains(_clip, m))
            return false;
        foreach (RECT o in _occluders)
        {
            if (Contains(o, m))
                return false;
        }
        return Contains(ToWindow(r), m);
    }

    /// <summary>
    /// Records a rect that swallows clicks without an action, so clicks on a panel's background do not reach what is
    /// drawn under it. Record it before the panel's own controls. Popovers call it for their whole box.
    /// </summary>
    public void Block(RECT r) => AddTarget(r, null);

    /// <summary>Draws what follows as a disabled control (blended toward the card) until called with false. For custom-drawn controls.</summary>
    public void SetDisabled(bool disabled) => _dim = disabled;

    /// <summary>Records a click target for custom drawing. Returns true when the cursor is over it.</summary>
    public bool Hit(RECT r, Action onClick)
    {
        AddTarget(r, onClick);
        return IsHovered(r);
    }

    private void AddTarget(RECT r, Action? onClick)
    {
        RECT w = ToWindow(r);
        RECT visible = new()
        {
            Left = Math.Max(w.Left, _clip.Left),
            Top = Math.Max(w.Top, _clip.Top),
            Right = Math.Min(w.Right, _clip.Right),
            Bottom = Math.Min(w.Bottom, _clip.Bottom),
        };
        if (visible.Right > visible.Left && visible.Bottom > visible.Top)
            _hits.Add(visible, onClick);
    }

    /// <summary>Drops every target recorded so far in this paint, so what is drawn next is modal.</summary>
    public void ClearHits() => _hits.Clear();

    // ---- primitives -------------------------------------------------------------------------------------------

    /// <summary>The color as drawn now: blended toward the card while a disabled control draws.</summary>
    public int Ink(int rgb) => _dim ? Gdi.Blend(P.Panel, rgb, SettingsTheme.DisabledAlpha) : rgb;

    /// <summary>The hover fill over <paramref name="fill"/>: the muted token over the background, else a step toward the background.</summary>
    public int Hover(int fill) => fill == P.Background ? Theme.MutedFill : Gdi.Blend(fill, P.Background, 0.12);

    public void Fill(RECT r, int rgb) => Gdi.Fill(Dc, ToWindow(r), Ink(rgb));

    /// <summary>A rounded box with a CSS border-radius of <paramref name="radius"/> device pixels.</summary>
    public void Box(RECT r, int fill, int? border, int radius) =>
        Gdi.RoundBox(Dc, ToWindow(r), Ink(fill), border is { } b ? Ink(b) : null, radius * 2);

    /// <summary>Single line, vertically centered in <paramref name="r"/>. <paramref name="align"/> is DT_LEFT, DT_CENTER or DT_RIGHT, optionally with DT_END_ELLIPSIS.</summary>
    public void Text(RECT r, string text, nint font, int rgb, uint align = DT_LEFT) =>
        Gdi.DrawText(Dc, font, Ink(rgb), text, ToWindow(r), align);

    public int TextWidth(string text, nint font) => Gdi.Measure(Dc, font, text).Cx;

    /// <summary>An outlined drawing (wordmark, rail icon) fitted and centered in <paramref name="r"/>, antialiased.</summary>
    public void Glyph(RECT r, Glyph glyph, int rgb) => Gdi.Glyph(Dc, glyph, ToWindow(r), Ink(rgb));

    public void Line(int x1, int y1, int x2, int y2, int rgb, int width) =>
        Gdi.Line(Dc, x1 + _originX, y1 + _originY, x2 + _originX, y2 + _originY, Ink(rgb), width);

    public void Ellipse(RECT r, int? fill, int? border, int borderWidth = 1) =>
        Gdi.Ellipse(Dc, ToWindow(r), fill is { } f ? Ink(f) : null, border is { } b ? Ink(b) : null, borderWidth);

    /// <summary>A small filled down-pointing triangle centered at (cx, cy), half-width <paramref name="half"/>.</summary>
    public void Caret(int cx, int cy, int half, int rgb)
    {
        int x = cx + _originX, y = cy + _originY;
        Gdi.Polygon(Dc, [new POINT { X = x - half, Y = y - half / 2 }, new POINT { X = x + half, Y = y - half / 2 }, new POINT { X = x, Y = y + half / 2 + 1 }], Ink(rgb));
    }

    // ---- layout pieces ----------------------------------------------------------------------------------------

    /// <summary>Card: card fill, 1 px border, radius 8.</summary>
    public void Card(RECT r) => Gdi.RoundBox(Dc, ToWindow(r), P.Panel, P.Border, S(8) * 2);

    /// <summary>.row + .row: a 1 px border line from <paramref name="left"/> to <paramref name="right"/> at <paramref name="y"/>.</summary>
    public void Divider(int left, int right, int y) =>
        Gdi.Fill(Dc, ToWindow(new RECT { Left = left, Top = y, Right = right, Bottom = y + Math.Max(1, S(1)) }), P.Border);

    /// <summary>Page title (20 px Medium) over the subtitle (12 px muted) at <paramref name="top"/>. Returns the y below the subtitle.</summary>
    public int PageTitle(int top, string title, string subtitle, int left = 0)
    {
        int titleHeight = S(28);
        Text(new RECT { Left = left, Top = top, Right = Width, Bottom = top + titleHeight }, title, Fonts.PageTitle, P.Text);
        int subTop = top + titleHeight;
        int subHeight = S(16);
        Text(new RECT { Left = left, Top = subTop, Right = Width, Bottom = subTop + subHeight }, subtitle, Fonts.Small, P.Muted);
        return subTop + subHeight;
    }

    /// <summary>Card padding, all sides.</summary>
    public int CardPad => S(16);

    /// <summary>A card's title: 15 px Medium, sentence case, at the card's 16 px padding. Returns the y below it plus the 12 px gap.</summary>
    public int CardHeading(RECT card, string text)
    {
        int top = card.Top + CardPad;
        Text(new RECT { Left = card.Left + CardPad, Top = top, Right = card.Right - CardPad, Bottom = top + S(20) },
            text, Fonts.CardTitle, P.Text, DT_LEFT | DT_END_ELLIPSIS);
        return top + S(20) + S(12);
    }

    // ---- controls ---------------------------------------------------------------------------------------------

    /// <summary>Natural width of a <see cref="Button"/>: padding 12 px each side, plus the .kbd chip when given.</summary>
    public int ButtonWidth(string label, string? kbd = null, ButtonStyle style = ButtonStyle.Normal)
    {
        nint font = style == ButtonStyle.Primary ? Fonts.SmallSemibold : Fonts.SmallMedium;
        int width = S(12) + TextWidth(label, font) + S(12);
        if (kbd is not null)
            width += S(4) + KbdWidth(kbd);
        return width + S(2);
    }

    private int KbdWidth(string kbd) => TextWidth(kbd, Fonts.MonoSmall) + S(8);

    /// <summary>.btn and its variants. <paramref name="kbd"/> draws a .kbd chip after the label (the dirty bar's Ctrl S / Esc).</summary>
    public void Button(RECT r, string label, ButtonStyle style, Action onClick, bool disabled = false, string? kbd = null)
    {
        _dim = disabled;
        try
        {
            bool hover = !disabled && Hit(r, onClick);
            int fill, text;
            int? border;
            int radius = S(6);
            nint font = Fonts.SmallMedium;
            switch (style)
            {
                case ButtonStyle.Primary:
                    fill = hover ? Gdi.Blend(Theme.PrimaryBg, P.Background, 0.12) : Theme.PrimaryBg;
                    border = null;
                    text = Theme.PrimaryText;
                    break;
                case ButtonStyle.Danger:
                    fill = hover ? Gdi.Blend(Theme.Danger, P.Background, 0.12) : Theme.Danger;
                    border = null;
                    text = 0xFFFFFF;
                    break;
                case ButtonStyle.Ghost:
                    fill = hover ? Theme.MutedFill : Theme.GhostBg;
                    border = null;
                    text = Theme.GhostText;
                    break;
                default:
                    // Outline.
                    fill = hover ? Theme.MutedFill : P.Control;
                    border = Theme.Border2;
                    text = P.Text;
                    break;
            }
            Box(r, fill, border, radius);

            if (kbd is null)
            {
                Text(r, label, font, text, DT_CENTER | DT_END_ELLIPSIS);
                return;
            }
            int labelWidth = TextWidth(label, font);
            int kbdWidth = KbdWidth(kbd);
            int x = r.Left + (r.Right - r.Left - labelWidth - S(4) - kbdWidth) / 2;
            Text(new RECT { Left = x, Top = r.Top, Right = x + labelWidth, Bottom = r.Bottom }, label, font, text);
            bool primary = style == ButtonStyle.Primary;
            int chipHeight = S(15);
            int chipTop = r.Top + (r.Bottom - r.Top - chipHeight) / 2;
            RECT chip = new() { Left = x + labelWidth + S(4), Top = chipTop, Right = x + labelWidth + S(4) + kbdWidth, Bottom = chipTop + chipHeight };
            Box(chip, fill, primary ? Theme.PrimaryKbdBorder : Theme.Border2, S(4));
            Text(chip, kbd, Fonts.MonoSmall, primary ? Theme.PrimaryKbdText : Theme.KbdText, DT_CENTER);
        }
        finally
        {
            _dim = false;
        }
    }

    /// <summary>Switch width: the 36 px track.</summary>
    public int SwitchWidth => S(36);

    /// <summary>A 36×20 track at the left of <paramref name="r"/>, vertically centered, 16 px knob; the whole rect is the target.</summary>
    public void Switch(RECT r, bool on, Action onToggle, bool disabled = false)
    {
        _dim = disabled;
        try
        {
            bool hover = !disabled && Hit(r, onToggle);
            int w = S(36), h = S(20);
            int top = r.Top + (r.Bottom - r.Top - h) / 2;
            RECT track = new() { Left = r.Left, Top = top, Right = r.Left + w, Bottom = top + h };
            int fill = on ? P.Accent : Theme.SwitchOff;
            Box(track, hover ? Gdi.Blend(fill, P.Text, 0.08) : fill, null, h / 2);
            int inset = S(2), knob = S(16);
            int knobLeft = track.Left + inset + (on ? w - 2 * inset - knob : 0);
            Ellipse(new RECT { Left = knobLeft, Top = top + inset, Right = knobLeft + knob, Bottom = top + inset + knob }, 0xFFFFFF, null);
        }
        finally
        {
            _dim = false;
        }
    }

    /// <summary>Natural width of a <see cref="Segment"/>: each label 12 px with 10 px padding, gap 2, track padding 4.</summary>
    public int SegmentWidth(IReadOnlyList<string> labels)
    {
        int width = S(4) * 2 + S(2) * Math.Max(0, labels.Count - 1);
        foreach (string label in labels)
            width += TextWidth(label, Fonts.SmallMedium) + S(20);
        return width;
    }

    /// <summary>Segmented control: a muted track (radius 6); the selected item is a background-colored chip (radius 4). Extra width is shared out evenly.</summary>
    public void Segment(RECT r, IReadOnlyList<string> labels, int selected, Action<int> onPick, bool disabled = false)
    {
        _dim = disabled;
        try
        {
            Box(r, Theme.MutedFill, null, S(6));
            if (labels.Count == 0)
                return;
            int pad = S(4), gap = S(2);
            RECT inner = new() { Left = r.Left + pad, Top = r.Top + pad, Right = r.Right - pad, Bottom = r.Bottom - pad };
            int natural = 0;
            Span<int> widths = labels.Count <= 16 ? stackalloc int[labels.Count] : new int[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                widths[i] = TextWidth(labels[i], Fonts.SmallMedium) + S(20);
                natural += widths[i];
            }
            int available = inner.Right - inner.Left - gap * (labels.Count - 1);
            int extra = Math.Max(0, available - natural);
            int x = inner.Left;
            for (int i = 0; i < labels.Count; i++)
            {
                int w = widths[i] + extra / labels.Count + (i < extra % labels.Count ? 1 : 0);
                if (i == labels.Count - 1)
                    w = inner.Right - x;
                RECT item = new() { Left = x, Top = inner.Top, Right = x + w, Bottom = inner.Bottom };
                int index = i;
                bool hover = !disabled && i != selected && Hit(item, () => onPick(index));
                if (i == selected)
                {
                    Box(item, P.Background, null, S(4));
                    Text(item, labels[i], Fonts.SmallMedium, P.Text, DT_CENTER);
                }
                else
                {
                    Text(item, labels[i], Fonts.SmallMedium, hover ? P.Text : P.Muted, DT_CENTER);
                }
                x += w + gap;
            }
        }
        finally
        {
            _dim = false;
        }
    }

    /// <summary>Natural width of a <see cref="Stepper"/>: two 24 px buttons around a 54 px value.</summary>
    public int StepperWidth => S(24) * 2 + S(54);

    /// <summary>Stepper: − value +, the value 13 px between 1 px border lines, radius 6.</summary>
    public void Stepper(RECT r, string value, Action onMinus, Action onPlus, bool disabled = false)
    {
        _dim = disabled;
        try
        {
            Box(r, P.Control, Theme.Border2, S(6));
            int b = Math.Max(1, S(1));
            int button = S(24);
            RECT minus = new() { Left = r.Left + b, Top = r.Top + b, Right = r.Left + button, Bottom = r.Bottom - b };
            RECT plus = new() { Left = r.Right - button, Top = r.Top + b, Right = r.Right - b, Bottom = r.Bottom - b };
            StepButton(minus, "−", onMinus, disabled);
            StepButton(plus, "+", onPlus, disabled);
            Fill(new RECT { Left = minus.Right, Top = r.Top, Right = minus.Right + b, Bottom = r.Bottom }, Theme.Border2);
            Fill(new RECT { Left = plus.Left - b, Top = r.Top, Right = plus.Left, Bottom = r.Bottom }, Theme.Border2);
            Text(new RECT { Left = minus.Right + b, Top = r.Top, Right = plus.Left - b, Bottom = r.Bottom }, value, Fonts.Body, P.Text, DT_CENTER);
        }
        finally
        {
            _dim = false;
        }
    }

    private void StepButton(RECT r, string glyph, Action onClick, bool disabled)
    {
        bool hover = !disabled && Hit(r, onClick);
        if (hover)
            Fill(r, Theme.MutedFill);
        Text(r, glyph, Fonts.Body, hover ? P.Text : P.Muted, DT_CENTER);
    }

    /// <summary>Natural width of a <see cref="ColorButton"/>.</summary>
    public int ColorButtonWidth(string hex) => S(9) + S(14) + S(7) + TextWidth(hex, Fonts.Body) + S(7) + S(8) + S(9) + S(2);

    /// <summary>Color button: a 14 px color dot, the hex at 13 px and a small ▾, radius 6.</summary>
    public void ColorButton(RECT r, string hex, Action onClick, bool disabled = false)
    {
        _dim = disabled;
        try
        {
            bool hover = !disabled && Hit(r, onClick);
            Box(r, hover ? Theme.MutedFill : P.Control, Theme.Border2, S(6));
            int dot = S(14);
            int x = r.Left + S(9);
            int top = r.Top + (r.Bottom - r.Top - dot) / 2;
            int color = Typeset.Core.Editing.ColorMath.TryParseHex(hex, out int rgb) ? rgb : 0;
            Ellipse(new RECT { Left = x, Top = top, Right = x + dot, Bottom = top + dot }, color, P.Border);
            x += dot + S(7);
            int caretX = r.Right - S(9) - S(4);
            Text(new RECT { Left = x, Top = r.Top, Right = caretX - S(4), Bottom = r.Bottom }, hex, Fonts.Body, P.Text, DT_LEFT | DT_END_ELLIPSIS);
            Caret(caretX, (r.Top + r.Bottom) / 2, S(3), Theme.Dim);
        }
        finally
        {
            _dim = false;
        }
    }

    /// <summary>
    /// .form-input around a <see cref="TextBox"/>: draws the box (ring border while the box has focus) and places the
    /// EDIT inside it. The EDIT is hidden (and its text drawn instead) while any part of <paramref name="r"/> is scrolled
    /// out of view, overlaps the dirty bar or toast, the field is disabled, or a popover is open (see <see cref="CanShowChild"/>).
    /// </summary>
    public void TextField(RECT r, TextBox box, bool disabled = false, int rightInset = 0)
    {
        _dim = disabled;
        try
        {
            Box(r, P.Control, box.HasFocus && !disabled ? Theme.Ring : Theme.Border2, S(6));
            int lineHeight = S(16);
            int top = r.Top + (r.Bottom - r.Top - lineHeight) / 2;
            RECT inner = new() { Left = r.Left + S(8), Top = top, Right = r.Right - S(8) - rightInset, Bottom = top + lineHeight };
            if (!disabled && CanShowChild(r, box))
            {
                box.Place(ToWindow(inner));
                box.Show(true);
            }
            else
            {
                box.Show(false);
                Text(inner, box.Text, Fonts.Body, P.Text, DT_LEFT | DT_END_ELLIPSIS);
            }
        }
        finally
        {
            _dim = false;
        }
    }
}
