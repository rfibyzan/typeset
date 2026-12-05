using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>Painting: header, rail, preset bar, the scrolled page, dirty bar, toast and the popover on top.</summary>
internal sealed unsafe partial class SettingsWindow
{
    private const string BrandTitle = "Typeset";
    private const string DirtyText = "Unsaved changes";

    /// <summary>The rail, top to bottom: Body Text (¶), Caption &amp; Heading (§), Settings (a switch).</summary>
    private static readonly string[] RailButtons = ["Body Text", "Caption & Heading", "Settings"];

    private void Paint(nint target)
    {
        RECT client;
        GetClientRect(_hwnd, &client);
        int width = client.Right, height = client.Bottom;
        if (width <= 0 || height <= 0 || _fonts is null)
            return;

        nint dc = CreateCompatibleDC(target);
        nint bitmap = CreateCompatibleBitmap(target, width, height);
        nint oldBitmap = SelectObject(dc, bitmap);
        nint oldFont = SelectObject(dc, _fonts.Body);
        try
        {
            SetBkMode(dc, TRANSPARENT);
            _hits.Clear();
            var c = new Canvas(dc, _theme, _fonts, _hits, _mouse, 0, 0, client, width, height);

            c.Fill(client, _theme.P.Background);
            PaintHeader(c, width);
            PaintRail(c, height);

            RECT bar = PresetBarRect(width);
            PaintPresetBar(c, bar);

            // The dirty bar and toast are laid out first: an EDIT under either must stay hidden.
            RECT? dirtyBar = _session is { IsDirty: true } ? DirtyBarRect(c, width, height) : null;
            RECT? toast = _toastText is null ? null
                : ToastRect(c, width, dirtyBar is { } d ? d.Top - S(10) : height - S(18));
            var occluders = new List<RECT>(2);
            if (dirtyBar is { } db)
                occluders.Add(db);
            if (toast is { } tr)
                occluders.Add(tr);
            PaintPage(dc, width, height, bar.Bottom + S(MainGap), occluders);

            if (dirtyBar is { } dirtyRect)
                PaintDirtyBar(c, dirtyRect);
            if (toast is { } toastRect)
                PaintToast(c, toastRect);

            if (_popover is { } popover)
            {
                c.ClearHits();
                popover.Paint(c);
            }

            BitBlt(target, 0, 0, width, height, dc, 0, 0, SRCCOPY);
        }
        finally
        {
            SelectObject(dc, oldFont);
            SelectObject(dc, oldBitmap);
            DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    private int MainLeft => S(RailWidth) + S(MainPadX);

    internal RECT PresetBarRect(int width)
    {
        int top = S(HeaderHeight) + S(MainPadTop);
        return new RECT { Left = MainLeft, Top = top, Right = width - S(MainPadX), Bottom = top + S(_presetBar is { IsTall: true } ? PresetBarTallHeight : PresetBarHeight) };
    }

    // ---- header -----------------------------------------------------------------------------------------------

    private void PaintHeader(Canvas c, int width)
    {
        SettingsTheme t = _theme;
        int h = S(HeaderHeight);
        c.Fill(new RECT { Right = width, Bottom = h }, t.Panel2);
        c.Fill(new RECT { Top = h - Math.Max(1, S(1)), Right = width, Bottom = h }, t.P.Border);

        // The "typeset" wordmark in Chronos Serif, 84×26 at 96 DPI.
        int markHeight = S(26);
        int markWidth = (int)Math.Round(markHeight * Glyphs.Wordmark.Width / Glyphs.Wordmark.Height);
        c.Glyph(Canvas.Rect(S(16), (h - markHeight) / 2, markWidth, markHeight), Glyphs.Wordmark, t.P.Text);

        // Window buttons on the right: 30×24, gap 2, 8 px from the edge.
        RECT close = Canvas.Rect(width - S(8) - S(30), (h - S(24)) / 2, S(30), S(24));
        RECT minimize = Canvas.Rect(close.Left - S(2) - S(30), close.Top, S(30), S(24));
        PaintWinButton(c, minimize, isClose: false, () => ShowWindow(_hwnd, SW_MINIMIZE));
        PaintWinButton(c, close, isClose: true, Close);
    }

    private void PaintWinButton(Canvas c, RECT r, bool isClose, Action onClick)
    {
        SettingsTheme t = _theme;
        bool hover = c.Hit(r, onClick);
        if (hover)
            c.Box(r, isClose ? t.CloseHover : t.WinHover, null, S(6));
        int ink = hover ? (isClose ? 0xFFFFFF : t.P.Text) : t.Dim;
        int stroke = Math.Max(1, S(1));
        int size = S(12);
        int x = r.Left + (r.Right - r.Left - size) / 2, y = r.Top + (r.Bottom - r.Top - size) / 2;
        int Unit(double u) => (int)Math.Round(u * size / 12);
        if (isClose)
        {
            c.Line(x + Unit(2), y + Unit(2), x + Unit(10), y + Unit(10), ink, stroke);
            c.Line(x + Unit(10), y + Unit(2), x + Unit(2), y + Unit(10), ink, stroke);
        }
        else
        {
            c.Line(x + Unit(1.5), y + Unit(6), x + Unit(10.5), y + Unit(6), ink, stroke);
        }
    }

    // ---- rail -------------------------------------------------------------------------------------------------

    private void PaintRail(Canvas c, int height)
    {
        SettingsTheme t = _theme;
        int top = S(HeaderHeight);
        int w = S(RailWidth);
        c.Fill(new RECT { Top = top, Right = w, Bottom = height }, t.Panel2);
        c.Fill(new RECT { Left = w - Math.Max(1, S(1)), Top = top, Right = w, Bottom = height }, t.P.Border);

        // Three 40 px buttons stacked from the top, 4 px apart.
        int size = S(40);
        int x = (w - size) / 2;
        int y = top + S(12);
        for (int i = 0; i < RailButtons.Length; i++)
        {
            PaintRailButton(c, Canvas.Rect(x, y, size, size), i);
            y += size + S(4);
        }
    }

    private void PaintRailButton(Canvas c, RECT r, int index)
    {
        SettingsTheme t = _theme;
        bool active = index == _activePage;
        bool hover = c.Hit(r, () => ShowPage(index)) && !active;
        if (active || hover)
            c.Box(r, t.MutedFill, null, S(8));
        // Inactive icons at 60 %, as in the design.
        int ink = active || hover ? t.P.Text : Gdi.Blend(t.Panel2, t.P.Text, 0.6);
        if (index == RailButtons.Length - 1 && !active && _updates is { ShouldShowCard: true })
            PaintRailDot(c, r);

        int box = S(24);
        RECT icon = Canvas.Rect(r.Left + (r.Right - r.Left - box) / 2, r.Top + (r.Bottom - r.Top - box) / 2, box, box);
        switch (index)
        {
            case 0:
                c.Glyph(icon, Glyphs.Pilcrow, ink);
                break;
            case 1:
                c.Glyph(icon, Glyphs.Section, ink);
                break;
            default:
                PaintSwitchIcon(c, icon, ink, active || hover ? t.MutedFill : t.Panel2);
                break;
        }
    }

    /// <summary>The Settings icon: a switch outline (19×11 track, 1.75 stroke) with a 6 px knob on the right, in a 24-unit box.</summary>
    private static void PaintSwitchIcon(Canvas c, RECT box, int ink, int background)
    {
        double u = (box.Right - box.Left) / 24.0;
        int U(double v) => (int)Math.Round(v * u);
        int stroke = Math.Max(1, U(1.75));
        RECT track = new() { Left = box.Left + U(2.5), Top = box.Top + U(6.5), Right = box.Left + U(21.5), Bottom = box.Top + U(17.5) };
        int radius = (track.Bottom - track.Top) / 2;
        c.Box(track, ink, null, radius);
        RECT inner = new() { Left = track.Left + stroke, Top = track.Top + stroke, Right = track.Right - stroke, Bottom = track.Bottom - stroke };
        c.Box(inner, background, null, Math.Max(1, radius - stroke));
        c.Ellipse(new RECT { Left = box.Left + U(13), Top = box.Top + U(9), Right = box.Left + U(19), Bottom = box.Top + U(15) }, ink, null);
    }

    /// <summary>The update dot: 7 px, 4 px out past the button's top-right corner, ringed in the rail's color.</summary>
    private void PaintRailDot(Canvas c, RECT r)
    {
        int dot = S(7), ring = S(2);
        int left = r.Right + S(4) - dot, top = r.Top - S(4);
        c.Ellipse(new RECT { Left = left - ring, Top = top - ring, Right = left + dot + ring, Bottom = top + dot + ring }, _theme.Panel2, null);
        c.Ellipse(new RECT { Left = left, Top = top, Right = left + dot, Bottom = top + dot }, _theme.Danger, null);
    }

    // ---- preset bar and page ----------------------------------------------------------------------------------

    /// <summary>The .preset-card, painted by <see cref="PresetBar"/>.</summary>
    private void PaintPresetBar(Canvas c, RECT r)
    {
        if (_presetBar is null)
            c.Card(r);
        else
            _presetBar.Paint(c, r);
    }

    private void PaintPage(nint dc, int width, int height, int top, IReadOnlyList<RECT> occluders)
    {
        // The pinned part (page title, preview) stays put; the viewport for the scrolled cards starts under it.
        RECT column = new() { Left = MainLeft, Top = top, Right = width - S(MainPadX), Bottom = height - S(MainPadBottom) };
        if (column.Bottom <= column.Top || column.Right <= column.Left)
            return;
        int pinnedSaved = SaveDC(dc);
        IntersectClipRect(dc, column.Left, column.Top, column.Right, column.Bottom);
        var pinnedCanvas = new Canvas(dc, _theme, _fonts!, _hits, _mouse, column.Left, column.Top, column,
            column.Right - column.Left, column.Bottom - column.Top, occluders, hideChildren: _popover is not null,
            exemptBox: _popover?.AnchorBox);
        int pinned = _pages[_activePage].PaintPinned(pinnedCanvas, 0);
        RestoreDC(dc, pinnedSaved);
        if (pinned > 0)
            top += pinned + S(12);

        RECT viewport = new() { Left = MainLeft, Top = top, Right = width - S(MainPadX), Bottom = height - S(MainPadBottom) };
        int viewportHeight = viewport.Bottom - viewport.Top;
        if (viewportHeight <= 0 || viewport.Right <= viewport.Left)
            return;
        // Room so the last content can scroll clear of the dirty bar.
        int bottomRoom = _session is { IsDirty: true } ? S(52) : 0;
        int hitsBefore = _hits.Count;

        for (int pass = 0; pass < 2; pass++)
        {
            int saved = SaveDC(dc);
            IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
            Gdi.Fill(dc, viewport, _theme.P.Background);
            var page = new Canvas(dc, _theme, _fonts!, _hits, _mouse, viewport.Left, viewport.Top - _scroll, viewport,
                viewport.Right - viewport.Left, viewportHeight, occluders, hideChildren: _popover is not null,
                exemptBox: _popover?.AnchorBox);
            int content = _pages[_activePage].Paint(page, 0);
            RestoreDC(dc, saved);

            _maxScroll = Math.Max(0, content + bottomRoom - viewportHeight);
            if (_scroll <= _maxScroll)
            {
                PaintScrollbar(dc, viewport, content + bottomRoom);
                return;
            }
            // The content shrank under the scroll position: clamp and paint the page again.
            _scroll = _maxScroll;
            _hits.Truncate(hitsBefore);
        }
    }

    private void PaintScrollbar(nint dc, RECT viewport, int content)
    {
        int viewportHeight = viewport.Bottom - viewport.Top;
        if (_maxScroll <= 0 || content <= 0)
            return;
        int thumb = Math.Max(S(24), viewportHeight * viewportHeight / content);
        int thumbTop = viewport.Top + (viewportHeight - thumb) * _scroll / _maxScroll;
        int left = viewport.Right + S(7);
        Gdi.RoundBox(dc, new RECT { Left = left, Top = thumbTop, Right = left + S(4), Bottom = thumbTop + thumb }, _theme.Border2, null, S(4));
    }

    // ---- dirty bar and toast ----------------------------------------------------------------------------------

    /// <summary>The .dirty-bar's rect: centered on the main column, 10 px above the bottom.</summary>
    private RECT DirtyBarRect(Canvas c, int width, int height)
    {
        int barHeight = S(6) + c.ControlHeight + S(6) + S(2);
        int gap = S(10);
        int barWidth = S(14) + S(7) + gap + c.TextWidth(DirtyText, c.Fonts.Body) + gap
            + c.ButtonWidth("Save", "Ctrl S", ButtonStyle.Primary) + gap + c.ButtonWidth("Revert", "Esc") + S(8) + S(2);
        int columnLeft = S(RailWidth);
        int left = columnLeft + (width - columnLeft - barWidth) / 2;
        return Canvas.Rect(left, height - S(10) - barHeight, barWidth, barHeight);
    }

    private void PaintDirtyBar(Canvas c, RECT bar)
    {
        SettingsTheme t = _theme;
        int buttonHeight = c.ControlHeight;
        int barHeight = bar.Bottom - bar.Top;
        int textWidth = c.TextWidth(DirtyText, c.Fonts.Body);
        int saveWidth = c.ButtonWidth("Save", "Ctrl S", ButtonStyle.Primary);
        int revertWidth = c.ButtonWidth("Revert", "Esc");
        int gap = S(10);

        // Clicks on the bar's background must not reach the page under it.
        c.Block(bar);
        c.Box(bar, t.DirtyBarBg, t.Border2, barHeight / 2);

        int x = bar.Left + S(1) + S(14);
        int mid = bar.Top + barHeight / 2;
        int dot = S(7);
        c.Ellipse(Canvas.Rect(x, mid - dot / 2, dot, dot), t.P.Accent, null);
        x += dot + gap;
        c.Text(new RECT { Left = x, Top = bar.Top, Right = x + textWidth, Bottom = bar.Bottom }, DirtyText, c.Fonts.Body, t.P.Text);
        x += textWidth + gap;
        int buttonTop = mid - buttonHeight / 2;
        c.Button(Canvas.Rect(x, buttonTop, saveWidth, buttonHeight), "Save", ButtonStyle.Primary, SaveCurrent, kbd: "Ctrl S");
        x += saveWidth + gap;
        c.Button(Canvas.Rect(x, buttonTop, revertWidth, buttonHeight), "Revert", ButtonStyle.Normal, RevertCurrent, kbd: "Esc");
    }

    /// <summary>The in-window .toast pill's rect, centered over the main column with its bottom at <paramref name="bottom"/>.</summary>
    private RECT ToastRect(Canvas c, int width, int bottom)
    {
        int textWidth = c.TextWidth(_toastText!, c.Fonts.BodySemibold);
        int columnLeft = S(RailWidth);
        int maxWidth = width - columnLeft - 2 * S(MainPadX);
        int pillWidth = Math.Min(S(14) + S(7) + S(8) + textWidth + S(16) + S(2), maxWidth);
        int pillHeight = S(8) + S(16) + S(8) + S(2);
        int left = columnLeft + (width - columnLeft - pillWidth) / 2;
        return Canvas.Rect(left, bottom - pillHeight, pillWidth, pillHeight);
    }

    /// <summary>The toast pill. It records no click target (pointer-events: none in the CSS).</summary>
    private void PaintToast(Canvas c, RECT pill)
    {
        SettingsTheme t = _theme;
        int pillHeight = pill.Bottom - pill.Top;
        c.Box(pill, t.ToastBg, t.ToastBorder, pillHeight / 2);

        int dotColor = _toastKind switch
        {
            ToastKind.Error => 0xF87171,
            ToastKind.Info => 0xA1A1AA,
            _ => t.P.Accent,
        };
        int dot = S(7);
        int x = pill.Left + S(1) + S(14);
        int mid = pill.Top + pillHeight / 2;
        c.Ellipse(Canvas.Rect(x, mid - dot / 2, dot, dot), dotColor, null);
        x += dot + S(8);
        c.Text(new RECT { Left = x, Top = pill.Top, Right = pill.Right - S(16), Bottom = pill.Bottom },
            _toastText!, c.Fonts.BodySemibold, t.ToastText, DT_LEFT | DT_END_ELLIPSIS);
    }

    // ---- confirm prompt ---------------------------------------------------------------------------------------

    /// <summary>The #switchPop popover: under the preset bar, 10 px in from its sides. Cancel / Discard / Save.</summary>
    private sealed class ConfirmPopover(SettingsWindow window, string text, Action onSave, Action onDiscard) : ISettingsPopover
    {
        public void Paint(Canvas c)
        {
            SettingsTheme t = c.Theme;
            RECT bar = window.PresetBarRect(c.Width);
            int pad = c.S(12);
            int buttonHeight = c.ControlHeight;
            int textHeight = c.S(16);
            RECT box = new()
            {
                Left = bar.Left + c.S(10),
                Top = bar.Bottom + c.S(6),
                Right = bar.Right - c.S(10),
                Bottom = bar.Bottom + c.S(6) + c.S(1) + pad + textHeight + c.S(9) + buttonHeight + pad + c.S(1),
            };
            c.Block(box);
            c.Box(box, t.P.Panel, t.Border2, c.S(10));

            int inner = box.Left + c.S(1) + pad;
            int textTop = box.Top + c.S(1) + pad;
            c.Text(new RECT { Left = inner, Top = textTop, Right = box.Right - pad, Bottom = textTop + textHeight },
                text, c.Fonts.Body, t.P.Text, DT_LEFT | DT_END_ELLIPSIS);

            int buttonTop = textTop + textHeight + c.S(9);
            int gap = c.S(7);
            int x = box.Right - c.S(1) - pad;
            x = Place(c, x, buttonTop, buttonHeight, "Save", ButtonStyle.Primary, () => Finish(onSave)) - gap;
            x = Place(c, x, buttonTop, buttonHeight, "Discard", ButtonStyle.Normal, () => Finish(onDiscard)) - gap;
            Place(c, x, buttonTop, buttonHeight, "Cancel", ButtonStyle.Normal, window.ClosePopover);
        }

        /// <summary>Draws a button whose right edge is <paramref name="right"/>; returns its left edge.</summary>
        private static int Place(Canvas c, int right, int top, int height, string label, ButtonStyle style, Action onClick)
        {
            int w = c.ButtonWidth(label, style: style);
            c.Button(Canvas.Rect(right - w, top, w, height), label, style, onClick);
            return right - w;
        }

        private void Finish(Action next)
        {
            window.ClosePopover();
            next();
        }

        public void OnOutsideClick() { }

        public void OnEscape() => window.ClosePopover();
    }
}
