using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The color palette (#palPop): a hue/saturation wheel, a luminance bar with its percentage, the previous and current
/// color side by side, a hex field, the eyedropper, the 12 swatches and Cancel / Apply. Nothing is written until
/// Apply; Cancel, Esc and a click outside leave the color alone. One instance per page.
/// </summary>
internal sealed unsafe class ColorPopup : ISettingsPopover, IPointerPopover, IWheelPopover, IDisposable
{
    private enum Drag { None, Wheel, Luminance }

    private readonly SettingsWindow _w;
    private readonly TextBox _hex;

    private Action<string>? _onApply;
    private RECT _anchor;
    private int _original;
    private bool _originalValid;
    private int _rgb;
    private double _h, _s, _l;
    private bool _valid = true;

    private Drag _drag;
    private bool _eyedropper;
    private RECT _wheelRect;
    private RECT _lumRect;

    private PickerBitmap? _wheel;
    private PickerBitmap? _lum;
    private int _lumHue = -1;

    public ColorPopup(SettingsWindow window)
    {
        _w = window;
        _hex = window.CreateTextBox();
        SendMessageW(_hex.Handle, EM_LIMITTEXT, 7, 0);
        _hex.Changed += OnHexTyped;
        _hex.Enter += Apply;
        _hex.Escape += () =>
        {
            OnEscape();
            return true;
        };
    }

    public bool IsOpen => ReferenceEquals(_w.Popover, this);

    /// <summary>Opens the palette under <paramref name="anchor"/> (the color button, window coordinates) showing <paramref name="hex"/>.</summary>
    /// <param name="onApply">Gets the chosen color as lowercase #rrggbb. Not called for Cancel, or when Apply leaves the color unchanged.</param>
    public void Open(RECT anchor, string hex, Action<string> onApply)
    {
        _anchor = anchor;
        _onApply = onApply;
        _originalValid = ColorMath.TryParseHex(hex, out _original);
        SetRgb(_originalValid ? _original : 0, writeText: true);
        _eyedropper = false;
        _drag = Drag.None;
        _w.ShowPopover(this);
    }

    public void Close()
    {
        if (IsOpen)
            _w.ClosePopover();
    }

    public void Dispose() => FreeBitmaps();

    // ---- state --------------------------------------------------------------------------------------------------

    private void SetRgb(int rgb, bool writeText)
    {
        _rgb = rgb;
        (_h, _s, _l) = ColorMath.ToHsl(rgb);
        _valid = true;
        if (writeText)
            ShowHex();
    }

    /// <summary>A color from the wheel or bar: the HSL stays as given, so dragging through black or white does not lose the hue.</summary>
    private void SetHsl(double h, double s, double l)
    {
        _h = h;
        _s = s;
        _l = l;
        _rgb = ColorMath.FromHsl(h, s, l);
        _valid = true;
        ShowHex();
    }

    private void ShowHex() => _hex.Text = ColorMath.ToHex(_rgb).ToUpperInvariant();

    /// <summary>The user typed in the hex field. Only a complete #rrggbb counts; anything else disables Apply.</summary>
    private void OnHexTyped()
    {
        if (ColorMath.TryParseHex(_hex.Text.Trim(), out int rgb))
        {
            _rgb = rgb;
            (_h, _s, _l) = ColorMath.ToHsl(rgb);
            _valid = true;
        }
        else
        {
            _valid = false;
        }
    }

    private void Apply()
    {
        if (!_valid)
            return;
        int rgb = _rgb;
        Action<string>? apply = _onApply;
        Close();
        if (apply is not null && (!_originalValid || rgb != _original))
            apply(ColorMath.ToHex(rgb));
    }

    private void StartEyedropper()
    {
        _eyedropper = true;
        _w.BeginPointerCapture();
        SetCursor(LoadCursorW(0, IDC_CROSS));
    }

    private void StopEyedropper()
    {
        _eyedropper = false;
        _w.EndPointerCapture();
    }

    /// <summary>Reads the screen pixel under a window client point and makes it the current color.</summary>
    private void PickPixel(POINT p)
    {
        ClientToScreen(_w.Hwnd, &p);
        nint dc = GetDC(0);
        uint color;
        try
        {
            color = GetPixel(dc, p.X, p.Y);
        }
        finally
        {
            ReleaseDC(0, dc);
        }
        if (color == CLR_INVALID)
            return;
        // COLORREF is 0x00BBGGRR.
        SetRgb((int)(((color & 0xFF) << 16) | (color & 0xFF00) | ((color >> 16) & 0xFF)), writeText: true);
    }

    // ---- pointer ------------------------------------------------------------------------------------------------

    public bool OnPointerDown(POINT p)
    {
        if (_eyedropper)
            return false;
        int radius = (_wheelRect.Right - _wheelRect.Left) / 2;
        double dx = p.X - (_wheelRect.Left + radius), dy = p.Y - (_wheelRect.Top + radius);
        if (dx * dx + dy * dy <= (double)radius * radius)
        {
            _drag = Drag.Wheel;
            UpdateWheel(p);
            return true;
        }
        int slack = (_lumRect.Right - _lumRect.Left) / 2;
        if (p.X >= _lumRect.Left - slack && p.X < _lumRect.Right + slack && p.Y >= _lumRect.Top && p.Y < _lumRect.Bottom)
        {
            _drag = Drag.Luminance;
            UpdateLuminance(p);
            return true;
        }
        return false;
    }

    public void OnPointerMove(POINT p)
    {
        if (_drag == Drag.Wheel)
            UpdateWheel(p);
        else if (_drag == Drag.Luminance)
            UpdateLuminance(p);
        else if (_eyedropper)
            SetCursor(LoadCursorW(0, IDC_CROSS));
    }

    public void OnPointerUp(POINT p)
    {
        if (_eyedropper)
        {
            StopEyedropper();
            PickPixel(p);
            return;
        }
        if (_drag == Drag.Wheel)
            UpdateWheel(p);
        else if (_drag == Drag.Luminance)
            UpdateLuminance(p);
        _drag = Drag.None;
        _w.EndPointerCapture();
    }

    public void OnPointerCancel()
    {
        _drag = Drag.None;
        _eyedropper = false;
    }

    public nint GetCursor(POINT p)
    {
        if (_eyedropper || _drag != Drag.None)
            return LoadCursorW(0, IDC_CROSS);
        int radius = (_wheelRect.Right - _wheelRect.Left) / 2;
        double dx = p.X - (_wheelRect.Left + radius), dy = p.Y - (_wheelRect.Top + radius);
        return radius > 0 && dx * dx + dy * dy <= (double)radius * radius ? LoadCursorW(0, IDC_CROSS) : 0;
    }

    private void UpdateWheel(POINT p)
    {
        int radius = (_wheelRect.Right - _wheelRect.Left) / 2;
        double reach = radius - _w.S(6);
        double dx = p.X - (_wheelRect.Left + radius), dy = p.Y - (_wheelRect.Top + radius);
        double dist = Math.Min(reach, Math.Sqrt(dx * dx + dy * dy));
        double hue = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
        // Keep the luminance, but a near-black or near-white color has no visible hue: restart from the middle.
        double l = _l < 0.08 || _l > 0.92 ? 0.5 : _l;
        SetHsl(hue, reach > 0 ? dist / reach : 0, l);
    }

    private void UpdateLuminance(POINT p)
    {
        int height = _lumRect.Bottom - _lumRect.Top;
        double fraction = height > 0 ? Math.Clamp((p.Y - _lumRect.Top) / (double)height, 0, 1) : 0;
        SetHsl(_h, _s, 1 - fraction);
    }

    // ---- popover ------------------------------------------------------------------------------------------------

    public void OnWheel(int delta)
    {
        // Modal: the wheel must not scroll the page under the palette.
    }

    public void OnOutsideClick() => Close();

    public void OnEscape()
    {
        if (_eyedropper)
            StopEyedropper();
        else
            Close();
    }

    public void OnClosed()
    {
        _eyedropper = false;
        _drag = Drag.None;
        _w.EndPointerCapture();
        _hex.Show(false);
        FreeBitmaps();
        _onApply = null;
    }

    private void FreeBitmaps()
    {
        _wheel?.Dispose();
        _lum?.Dispose();
        _wheel = null;
        _lum = null;
        _lumHue = -1;
    }

    public void Paint(Canvas c)
    {
        SettingsTheme t = c.Theme;
        int border = c.S(1), pad = c.S(12);
        int wheelSize = c.S(128), lumColumn = c.S(36), swatch = c.S(19), swatchGap = c.S(6);
        int contentWidth = c.S(174);
        int hexRowHeight = c.S(30), buttonHeight = c.ControlHeight;
        int gridHeight = swatch * 2 + swatchGap;
        int width = border * 2 + pad * 2 + contentWidth;
        int height = border + pad + wheelSize + c.S(8) + hexRowHeight + c.S(7) + gridHeight + c.S(8)
            + border + c.S(8) + buttonHeight + c.S(10) + border;

        // Right edge on the color button, below it; above it when there is no room below.
        int left = Math.Clamp(_anchor.Right - width, c.S(8), Math.Max(c.S(8), c.Width - c.S(8) - width));
        int top = _anchor.Bottom + c.S(6);
        if (top + height > c.Height - c.S(8))
            top = _anchor.Top - height - c.S(6) >= c.S(8) ? _anchor.Top - height - c.S(6) : Math.Max(c.S(8), c.Height - height - c.S(8));
        RECT box = Canvas.Rect(left, top, width, height);
        c.Block(box);
        c.Box(box, t.P.Panel, t.Border2, c.S(10));

        int x0 = box.Left + border + pad;
        int y = box.Top + border + pad;

        PaintWheel(c, Canvas.Rect(x0, y, wheelSize, wheelSize));
        int barWidth = c.S(12);
        int labelHeight = c.S(13);
        int barLeft = x0 + wheelSize + c.S(10) + (lumColumn - barWidth) / 2;
        RECT bar = Canvas.Rect(barLeft, y, barWidth, wheelSize - c.S(4) - labelHeight);
        PaintLuminance(c, bar);
        c.Text(Canvas.Rect(x0 + wheelSize + c.S(10), bar.Bottom + c.S(4), lumColumn, labelHeight),
            Math.Round(_l * 100) + "%", c.Fonts.MonoSmall, t.P.Muted, DT_CENTER);
        y += wheelSize + c.S(8);

        // Previous and current color, hex field, eyedropper.
        int eyeWidth = c.S(30), splitWidth = c.S(34), rowGap = c.S(7);
        PaintSplit(c, Canvas.Rect(x0, y, splitWidth, hexRowHeight));
        RECT eye = Canvas.Rect(x0 + contentWidth - eyeWidth, y + (hexRowHeight - c.S(28)) / 2, eyeWidth, c.S(28));
        int fieldLeft = x0 + splitWidth + rowGap;
        c.TextField(Canvas.Rect(fieldLeft, y + (hexRowHeight - c.S(28)) / 2, eye.Left - rowGap - fieldLeft, c.S(28)), _hex);
        PaintEyedropper(c, eye);
        y += hexRowHeight + c.S(7);

        PaintSwatches(c, x0, y, contentWidth, swatch, swatchGap);
        y += gridHeight + c.S(8);

        c.Divider(x0, x0 + contentWidth, y);
        int buttonTop = y + border + c.S(8);
        int applyWidth = c.ButtonWidth("Apply", style: ButtonStyle.Primary);
        int cancelWidth = c.ButtonWidth("Cancel");
        int right = x0 + contentWidth;
        c.Button(Canvas.Rect(right - applyWidth, buttonTop, applyWidth, buttonHeight), "Apply", ButtonStyle.Primary, Apply, disabled: !_valid);
        c.Button(Canvas.Rect(right - applyWidth - c.S(7) - cancelWidth, buttonTop, cancelWidth, buttonHeight), "Cancel", ButtonStyle.Normal, Close);
    }

    private void PaintWheel(Canvas c, RECT r)
    {
        int size = r.Right - r.Left;
        if (_wheel is null || _wheel.Width != size)
        {
            _wheel?.Dispose();
            _wheel = PickerBitmap.Create(size, size);
            _wheel.RenderWheel(c.Theme.P.Panel, c.Theme.Border2, Math.Max(1, c.S(1)));
        }
        RECT w = c.ToWindow(r);
        _wheel.Blit(c.Dc, w.Left, w.Top);
        _wheelRect = w;

        // The thumb: a white ring around the current color, at the saturation radius.
        double rad = (_h - 90) * Math.PI / 180;
        double reach = (_s) * (size / 2.0 - c.S(6));
        int cx = r.Left + size / 2 + (int)Math.Round(Math.Cos(rad) * reach);
        int cy = r.Top + size / 2 + (int)Math.Round(Math.Sin(rad) * reach);
        int half = c.S(7);
        c.Ellipse(new RECT { Left = cx - half - 1, Top = cy - half - 1, Right = cx + half + 1, Bottom = cy + half + 1 }, null, 0x000000);
        c.Ellipse(new RECT { Left = cx - half, Top = cy - half, Right = cx + half, Bottom = cy + half }, _rgb, 0xFFFFFF, Math.Max(1, c.S(2)));
    }

    private void PaintLuminance(Canvas c, RECT r)
    {
        int hue = (int)Math.Round(_h) % 360;
        if (_lum is null || _lum.Width != r.Right - r.Left || _lum.Height != r.Bottom - r.Top || _lumHue != hue)
        {
            if (_lum is null || _lum.Width != r.Right - r.Left || _lum.Height != r.Bottom - r.Top)
            {
                _lum?.Dispose();
                _lum = PickerBitmap.Create(r.Right - r.Left, r.Bottom - r.Top);
            }
            _lum.RenderLuminance(hue, c.Theme.P.Panel, c.Theme.Border2, Math.Max(1, c.S(1)));
            _lumHue = hue;
        }
        RECT w = c.ToWindow(r);
        _lum.Blit(c.Dc, w.Left, w.Top);
        _lumRect = w;

        int thumbHeight = c.S(6);
        int mid = r.Top + (int)Math.Round((1 - _l) * (r.Bottom - r.Top));
        c.Box(new RECT { Left = r.Left - c.S(3), Top = mid - thumbHeight / 2, Right = r.Right + c.S(3), Bottom = mid + thumbHeight / 2 },
            0xE8E8EA, 0x000000, thumbHeight / 2);
    }

    /// <summary>.pal-split: the color the field had (left) and the one being picked (right) in one rounded box.</summary>
    private void PaintSplit(Canvas c, RECT r)
    {
        SettingsTheme t = c.Theme;
        int previous = _originalValid ? _original : 0;
        c.Box(r, previous, t.Border2, c.S(7));
        int saved = SaveDC(c.Dc);
        RECT right = c.ToWindow(new RECT { Left = r.Left + (r.Right - r.Left) / 2, Top = r.Top, Right = r.Right, Bottom = r.Bottom });
        IntersectClipRect(c.Dc, right.Left, right.Top, right.Right, right.Bottom);
        c.Box(r, _rgb, t.Border2, c.S(7));
        RestoreDC(c.Dc, saved);
    }

    /// <summary>The eyedropper button with a dropper glyph: the outline of a drop with a dot in its bulb, drawn in a 24-unit box.</summary>
    private void PaintEyedropper(Canvas c, RECT r)
    {
        SettingsTheme t = c.Theme;
        bool hover = c.Hit(r, StartEyedropper);
        int fill = _eyedropper ? Gdi.Blend(t.P.Control, t.P.Accent, 0.14) : hover ? Canvas.Hover(t.P.Control) : t.P.Control;
        int outline = _eyedropper ? t.P.Accent : hover ? t.P.Subtle : t.Border2;
        c.Box(r, fill, outline, c.S(8));
        int ink = _eyedropper ? t.P.Accent : hover ? t.P.Text : t.P.Muted;

        int icon = c.S(14);
        int ox = r.Left + (r.Right - r.Left - icon) / 2, oy = r.Top + (r.Bottom - r.Top - icon) / 2;
        int stroke = Math.Max(1, c.S(1));
        POINT At(double ux, double uy) => new() { X = ox + (int)Math.Round(ux * icon / 24), Y = oy + (int)Math.Round(uy * icon / 24) };

        // M12 3 c3.2 4.2 6 7.4 6 11 (right side), the bulb arc, then c0-3.6 2.8-6.8 6-11 (left side) back to the tip.
        var path = new List<POINT>(24);
        for (int i = 0; i <= 6; i++)
        {
            double u = i / 6.0, v = 1 - u;
            path.Add(At(v * v * v * 12 + 3 * v * v * u * 15.2 + 3 * v * u * u * 18 + u * u * u * 18,
                v * v * v * 3 + 3 * v * v * u * 7.2 + 3 * v * u * u * 10.4 + u * u * u * 14));
        }
        for (int i = 1; i < 12; i++)
        {
            double a = Math.PI * i / 12;
            path.Add(At(12 + 6 * Math.Cos(a), 14 + 6 * Math.Sin(a)));
        }
        for (int i = 0; i <= 6; i++)
        {
            double u = i / 6.0, v = 1 - u;
            path.Add(At(v * v * v * 6 + 3 * v * v * u * 6 + 3 * v * u * u * 8.8 + u * u * u * 12,
                v * v * v * 14 + 3 * v * v * u * 10.4 + 3 * v * u * u * 7.2 + u * u * u * 3));
        }
        for (int i = 1; i < path.Count; i++)
            c.Line(path[i - 1].X, path[i - 1].Y, path[i].X, path[i].Y, ink, stroke);
        POINT dot = At(12, 14);
        int d = Math.Max(1, c.S(1));
        c.Ellipse(new RECT { Left = dot.X - d, Top = dot.Y - d, Right = dot.X + d + 1, Bottom = dot.Y + d + 1 }, null, ink, stroke);
    }

    private void PaintSwatches(Canvas c, int left, int top, int contentWidth, int size, int gap)
    {
        SettingsTheme t = c.Theme;
        IReadOnlyList<string> swatches = ColorMath.Swatches;
        const int columns = 7;
        int column = (contentWidth - gap * (columns - 1)) / columns;
        string current = ColorMath.ToHex(_rgb);
        for (int i = 0; i < swatches.Count; i++)
        {
            ColorMath.TryParseHex(swatches[i], out int rgb);
            int x = left + (i % columns) * (column + gap) + (column - size) / 2;
            int y = top + (i / columns) * (size + gap);
            RECT r = Canvas.Rect(x, y, size, size);
            bool hover = c.Hit(r, () => SetRgb(rgb, writeText: true));
            if (hover)
                r = new RECT { Left = r.Left - 1, Top = r.Top - 1, Right = r.Right + 1, Bottom = r.Bottom + 1 };
            if (swatches[i].Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                int ring = c.S(3);
                c.Ellipse(new RECT { Left = r.Left - ring, Top = r.Top - ring, Right = r.Right + ring, Bottom = r.Bottom + ring }, null, t.P.Accent, Math.Max(1, c.S(2)));
            }
            c.Ellipse(r, rgb, Gdi.Blend(t.P.Panel, SettingsTheme.HoverTint, 0.35));
        }
    }
}
