using System.Runtime.InteropServices;
using Typeset.Core;
using static Typeset.App.Ui.Gdi;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>
/// The preset popup. One window is created at startup and only shown and hidden after that. A letter makes its
/// preset the active one; the popup never applies formatting. Main thread only.
/// </summary>
internal sealed unsafe class SwitcherWindow
{
    private const string ClassName = "Typeset.v2.Switcher";

    // Layout in 96-DPI pixels.
    private const int Width = 400;
    private const int HeaderHeight = 48;
    private const int RowHeight = 32;
    private const int FooterHeight = 32;
    private const int ListPad = 6;
    private const int MaxVisibleRows = 10;

    private const string SearchHint = "Search presets";
    private const string EmptyText = "No presets yet. Create one in Settings.";
    private const string NoLetter = "·";

    private static SwitcherWindow? s_instance;

    private readonly TypesetStore _store;
    private readonly Action<string, ToastKind> _toast;
    private readonly Action<string> _onActivated;
    private readonly nint _hwnd;

    private bool _visible;
    private bool _showing;
    private nint _previousForeground;

    private Palette _palette = Palette.Dark;
    private uint _dpi = 96;
    private int _width;
    private int _height;
    private int _visibleRows = 1;

    private IReadOnlyList<string> _names = [];
    private IReadOnlyDictionary<string, char> _keys = new Dictionary<string, char>();
    private IReadOnlyDictionary<string, DateTime> _lastUsed = new Dictionary<string, DateTime>();
    private string _active = "";
    private DateTime _now;
    private IReadOnlyList<SwitcherRow> _rows = [];
    private int _highlight;
    private int _scroll;
    private bool _searching;
    private string _filter = "";

    private uint _fontDpi;
    private nint _textFont;
    private nint _smallFont;
    private nint _smallMediumFont;
    private static string? s_sansFace;

    /// <param name="toast">Where messages go: the Settings window while it is visible, else the desktop toast.</param>
    /// <param name="onActivated">Runs after a letter or click made a preset the active one.</param>
    public SwitcherWindow(TypesetStore store, Action<string, ToastKind> toast, Action<string> onActivated)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one SwitcherWindow may exist.");
        _store = store;
        _toast = toast;
        _onActivated = onActivated;
        RegisterWindowClass(ClassName, &WndProc, LoadCursorW(0, IDC_ARROW));
        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST, ClassName, "Typeset", WS_POPUP,
            0, 0, 0, 0, 0, 0, GetModuleHandleW(0), 0);
        if (_hwnd == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        int corner = DWMWCP_ROUND;
        DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
        s_instance = this;
    }

    public bool IsVisible => _visible;

    public void Toggle()
    {
        if (_visible)
            Hide(restoreFocus: true);
        else
            Show();
    }

    private void Show()
    {
        _previousForeground = GetForegroundWindow();

        // Every show re-reads the INI; nothing is kept from the previous one.
        _palette = Palette.For(_store.IsDarkTheme);
        _keys = _store.ResolveAndPersistKeys();
        _names = _store.PresetNames();
        _active = _store.ActivePreset;
        _lastUsed = _store.LastUsed();
        _now = DateTime.Now;
        _searching = false;
        _filter = "";
        _rows = SwitcherModel.Build(_names, _keys, _active, _lastUsed, _filter);
        _highlight = Math.Max(0, IndexOfActive());

        POINT cursor;
        GetCursorPos(&cursor);
        nint monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfoW(monitor, &info);
        RECT work = info.rcWork;

        uint dpiX, dpiY;
        _dpi = GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, &dpiX, &dpiY) >= 0 && dpiX > 0 ? dpiX : 96;
        EnsureFonts();

        _visibleRows = Math.Clamp(_rows.Count, 1, MaxVisibleRows);
        _width = Scale(Width);
        _height = Scale(HeaderHeight) + Scale(ListPad) + _visibleRows * Scale(RowHeight) + Scale(ListPad) + Scale(FooterHeight);
        _scroll = 0;
        ScrollToHighlight();

        int x = work.Left + (work.Right - work.Left - _width) / 2;
        int y = work.Top + (work.Bottom - work.Top - _height) / 2;
        uint border = Palette.ToColorRef(_palette.Border);
        DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, &border, sizeof(uint));
        SetWindowPos(_hwnd, HWND_TOPMOST, x, y, _width, _height, SWP_NOACTIVATE);
        InvalidateRect(_hwnd, null, 0);

        _visible = true;
        _showing = true;
        try
        {
            ShowWindow(_hwnd, SW_SHOW);
            ForceForeground();
        }
        finally
        {
            _showing = false;
        }

        // A popup without focus would leave the letters going to Word, so it must never stay up inactive.
        if (_visible && GetForegroundWindow() != _hwnd)
        {
            Hide(restoreFocus: false);
            _toast("Could not open the preset popup. Try again.", ToastKind.Info);
        }
    }

    /// <summary>
    /// The hotkey gives this process the right to take the foreground, so the plain call normally succeeds. The
    /// fallbacks follow Glide's SearchWindow: a zero-length mouse input makes this process the last input source,
    /// then attaching to the foreground thread. (A synthetic Alt press is avoided: in Word it shows the ribbon key tips.)
    /// </summary>
    private void ForceForeground()
    {
        if (SetForegroundWindow(_hwnd) != 0)
        {
            SetFocus(_hwnd);
            return;
        }

        INPUT nudge = new() { type = INPUT_MOUSE };
        if (SendInput(1, &nudge, sizeof(INPUT)) == 1 && SetForegroundWindow(_hwnd) != 0)
        {
            SetFocus(_hwnd);
            return;
        }

        uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), null);
        uint currentThread = GetCurrentThreadId();
        if (foregroundThread == 0 || foregroundThread == currentThread)
            return;
        if (AttachThreadInput(currentThread, foregroundThread, 1) == 0)
            return;
        try
        {
            BringWindowToTop(_hwnd);
            SetForegroundWindow(_hwnd);
            SetFocus(_hwnd);
        }
        finally
        {
            AttachThreadInput(currentThread, foregroundThread, 0);
        }
    }

    /// <summary>
    /// Hides the popup. <paramref name="restoreFocus"/> hands the foreground back to the window that had it before
    /// (Word, normally) so typing continues there. It is false when the popup lost activation because the user
    /// picked another window, which must keep the focus.
    /// </summary>
    private void Hide(bool restoreFocus)
    {
        if (!_visible)
            return;
        _visible = false;
        ShowWindow(_hwnd, SW_HIDE);

        nint previous = _previousForeground;
        _previousForeground = 0;
        if (restoreFocus && previous != 0 && previous != _hwnd && IsWindow(previous) != 0)
            SetForegroundWindow(previous);

        TrimWorkingSet();
    }

    private void Activate(string name)
    {
        _store.Activate(name, DateTime.Now);
        Hide(restoreFocus: true);
        _onActivated(name);
        _toast("Active preset: " + name, ToastKind.Ok);
    }

    private int IndexOfActive()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].IsActive)
                return i;
        }
        return -1;
    }

    private void SetFilter(string filter)
    {
        _filter = filter;
        _rows = SwitcherModel.Build(_names, _keys, _active, _lastUsed, _filter);
        _highlight = 0;
        _scroll = 0;
        Invalidate();
    }

    private void MoveHighlight(int delta)
    {
        if (_rows.Count == 0)
            return;
        _highlight = Math.Clamp(_highlight + delta, 0, _rows.Count - 1);
        ScrollToHighlight();
        Invalidate();
    }

    private void ScrollToHighlight()
    {
        if (_highlight < _scroll)
            _scroll = _highlight;
        else if (_highlight >= _scroll + _visibleRows)
            _scroll = _highlight - _visibleRows + 1;
        ClampScroll();
    }

    private void ClampScroll() => _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _rows.Count - _visibleRows));

    private void Invalidate() => InvalidateRect(_hwnd, null, 0);

    /// <summary>Letters stay with Windows while Win, Ctrl or Alt is down, so Win+S and the like never pick a preset.</summary>
    private static bool IsCommandModifierDown() =>
        IsDown(VK_LWIN) || IsDown(VK_RWIN) || IsDown(VK_CONTROL) || IsDown(VK_MENU);

    private static bool IsWinDown() => IsDown(VK_LWIN) || IsDown(VK_RWIN);

    /// <summary>
    /// GetKeyState alone can miss a key pressed before the popup took focus (the Win press of the hotkey was queued
    /// to another thread), so the physical state is checked too.
    /// </summary>
    private static bool IsDown(int key) => GetKeyState(key) < 0 || GetAsyncKeyState(key) < 0;

    private void OnKeyDown(int key)
    {
        switch (key)
        {
            case VK_ESCAPE:
                if (_searching && _filter.Length > 0)
                {
                    _searching = false;
                    SetFilter("");
                    _highlight = Math.Max(0, IndexOfActive());
                    ScrollToHighlight();
                }
                else
                {
                    Hide(restoreFocus: true);
                }
                return;
            case VK_RETURN:
                if (_highlight < _rows.Count)
                    Activate(_rows[_highlight].Name);
                return;
            case VK_UP:
                MoveHighlight(-1);
                return;
            case VK_DOWN:
                MoveHighlight(+1);
                return;
            case VK_BACK:
                if (_searching && _filter.Length > 0)
                    SetFilter(_filter[..^1]);
                return;
        }

        if (!_searching && key is >= 'A' and <= 'Z' && !IsCommandModifierDown())
        {
            if (SwitcherModel.NameForKey(_rows, (char)key) is { } name)
                Activate(name);
        }
    }

    private void OnChar(char c)
    {
        // Control characters (Enter, Esc, Backspace, Ctrl+letter) are handled as keys or ignored.
        if (c < ' ' || c == '\x7F' || IsWinDown())
            return;
        if (!_searching)
        {
            if (c == '/')
            {
                _searching = true;
                Invalidate();
            }
            return;
        }
        SetFilter(_filter + c);
    }

    private void OnClick(int y)
    {
        int top = Scale(HeaderHeight) + Scale(ListPad);
        if (y < top || y >= top + _visibleRows * Scale(RowHeight))
            return;
        int index = _scroll + (y - top) / Scale(RowHeight);
        if (index < _rows.Count)
            Activate(_rows[index].Name);
    }

    private void OnWheel(int delta)
    {
        int before = _scroll;
        _scroll -= delta / 120;
        ClampScroll();
        if (_scroll != before)
            Invalidate();
    }

    private int Scale(int px) => (int)(px * _dpi / 96);

    private void EnsureFonts()
    {
        if (_fontDpi == _dpi && _textFont != 0)
            return;
        foreach (nint font in (ReadOnlySpan<nint>)[_textFont, _smallFont, _smallMediumFont])
        {
            if (font != 0)
                DeleteObject(font);
        }

        _fontDpi = _dpi;
        s_sansFace ??= Fonts.IsInstalled("Geist") ? "Geist" : "Segoe UI";
        _textFont = Fonts.FromPixels(Scale(13), FW_NORMAL, s_sansFace);
        _smallFont = Fonts.FromPixels(Scale(12), FW_NORMAL, s_sansFace);
        _smallMediumFont = Fonts.FromPixels(Scale(12), FW_MEDIUM, s_sansFace);
    }

    private void Paint(nint target)
    {
        nint dc = CreateCompatibleDC(target);
        nint bitmap = CreateCompatibleBitmap(target, _width, _height);
        nint oldBitmap = SelectObject(dc, bitmap);
        nint oldFont = SelectObject(dc, _textFont);
        try
        {
            SetBkMode(dc, TRANSPARENT);

            Palette p = _palette;
            Fill(dc, new RECT { Right = _width, Bottom = _height }, p.Panel);

            PaintHeader(dc, p);
            PaintRows(dc, p);

            PaintFooter(dc, p);

            BitBlt(target, 0, 0, _width, _height, dc, 0, 0, SRCCOPY);
        }
        finally
        {
            SelectObject(dc, oldFont);
            SelectObject(dc, oldBitmap);
            DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    private void PaintHeader(nint dc, Palette p)
    {
        int headerHeight = Scale(HeaderHeight);
        Glyph mark = Glyphs.Wordmark;
        int markHeight = Scale(26);
        int markWidth = (int)Math.Round(markHeight * mark.Width / mark.Height);
        int markTop = (headerHeight - markHeight) / 2;
        Gdi.Glyph(dc, mark, new RECT { Left = Scale(16), Top = markTop, Right = Scale(16) + markWidth, Bottom = markTop + markHeight }, p.Text);

        // The search field: the hint and a "/" chip until "/" is pressed, then the typed text and a caret.
        int boxHeight = Scale(28);
        int boxTop = (headerHeight - boxHeight) / 2;
        RECT box = new() { Left = _width - Scale(10) - Scale(200), Top = boxTop, Right = _width - Scale(10), Bottom = boxTop + boxHeight };
        RoundBox(dc, box, p.Panel, _searching ? p.Ring : p.Border, Scale(6));
        PaintSearchIcon(dc, box.Left + Scale(10), (box.Top + box.Bottom) / 2, _searching ? p.Text : p.Muted);

        RECT inner = new() { Left = box.Left + Scale(30), Top = box.Top, Right = box.Right - Scale(8), Bottom = box.Bottom };
        if (!_searching)
        {
            DrawText(dc, _textFont, p.Muted, SearchHint, inner, DT_LEFT);
            int chip = Scale(18);
            Kbd(dc, p, "/", box.Right - Scale(5) - chip, (box.Top + box.Bottom) / 2, chip);
        }
        else
        {
            int caretWidth = Math.Max(1, Scale(1));
            int available = inner.Right - inner.Left - caretWidth - Scale(2);
            int textWidth = Measure(dc, _textFont, _filter).Cx;
            RECT textRect = inner;
            textRect.Right = inner.Left + available;
            // A long query keeps its end in view.
            DrawText(dc, _textFont, p.Text, _filter, textRect, textWidth > available ? DT_RIGHT : DT_LEFT);
            int caretX = inner.Left + Math.Min(textWidth, available) + Scale(1);
            int caretHalf = Scale(7);
            int middle = (box.Top + box.Bottom) / 2;
            Fill(dc, new RECT { Left = caretX, Top = middle - caretHalf, Right = caretX + caretWidth, Bottom = middle + caretHalf }, p.Text);
        }

        Fill(dc, new RECT { Top = headerHeight - Math.Max(1, Scale(1)), Right = _width, Bottom = headerHeight }, p.Border);
    }

    /// <summary>A 16 px magnifier whose left edge is <paramref name="x"/>.</summary>
    private void PaintSearchIcon(nint dc, int x, int cy, int rgb)
    {
        int size = Scale(16);
        Gdi.Glyph(dc, Glyphs.Search, new RECT { Left = x, Top = cy - size / 2, Right = x + size, Bottom = cy - size / 2 + size }, rgb);
    }

    /// <summary>A keyboard chip: muted fill, border, radius 4; returns its right edge.</summary>
    private int Kbd(nint dc, Palette p, string text, int x, int cy, int minWidth = 0)
    {
        int height = Scale(18);
        int width = Math.Max(minWidth, Measure(dc, _smallFont, text).Cx + Scale(12));
        RECT r = new() { Left = x, Top = cy - height / 2, Right = x + width, Bottom = cy - height / 2 + height };
        RoundBox(dc, r, p.MutedFill, p.Border, Scale(4));
        DrawText(dc, _smallFont, p.Muted, text, r, DT_CENTER);
        return r.Right;
    }

    private void PaintFooter(nint dc, Palette p)
    {
        int footerTop = _height - Scale(FooterHeight);
        Fill(dc, new RECT { Top = footerTop, Right = _width, Bottom = footerTop + Math.Max(1, Scale(1)) }, p.Border);
        int cy = (footerTop + _height) / 2;
        int x = Scale(14);
        int Label(int left, string text, nint font, int rgb)
        {
            int w = Measure(dc, font, text).Cx;
            DrawText(dc, font, rgb, text, new RECT { Left = left, Top = footerTop, Right = left + w, Bottom = _height }, DT_LEFT);
            return left + w;
        }
        x = Label(x, "Letter", _smallMediumFont, p.Text) + Scale(6);
        x = Label(x, "activate", _smallFont, p.Muted) + Scale(12);
        x = Kbd(dc, p, "/", x, cy, Scale(18)) + Scale(6);
        x = Label(x, "search", _smallFont, p.Muted) + Scale(12);
        x = Kbd(dc, p, "Esc", x, cy) + Scale(6);
        Label(x, "close", _smallFont, p.Muted);
    }

    private void PaintRows(nint dc, Palette p)
    {
        int top = Scale(HeaderHeight) + Scale(ListPad);
        int rowHeight = Scale(RowHeight);

        if (_rows.Count == 0)
        {
            string message = _names.Count == 0 ? EmptyText : $"No presets match “{_filter}”. Press Esc to clear the search.";
            DrawText(dc, _textFont, p.Muted, message,
                new RECT { Left = Scale(12), Top = top, Right = _width - Scale(12), Bottom = top + _visibleRows * rowHeight }, DT_CENTER | DT_END_ELLIPSIS);
            return;
        }

        int last = Math.Min(_rows.Count, _scroll + _visibleRows);
        for (int i = _scroll; i < last; i++)
        {
            SwitcherRow row = _rows[i];
            int y = top + (i - _scroll) * rowHeight;

            if (i == _highlight)
                RoundBox(dc, new RECT { Left = Scale(8), Top = y, Right = _width - Scale(8), Bottom = y + rowHeight }, p.MutedFill, null, Scale(6));

            int badgeSize = Scale(20);
            RECT badge = new() { Left = Scale(16), Top = y + (rowHeight - badgeSize) / 2 };
            badge.Right = badge.Left + badgeSize;
            badge.Bottom = badge.Top + badgeSize;
            if (row.Key is { } key)
            {
                RoundBox(dc, badge, p.Panel, p.Border, Scale(4));
                DrawText(dc, _smallMediumFont, p.Text, key.ToString(), badge, DT_CENTER);
            }
            else
            {
                DrawText(dc, _smallMediumFont, p.Muted, NoLetter, badge, DT_CENTER);
            }

            int x = badge.Right + Scale(10);
            if (row.IsActive)
            {
                int dot = Scale(6);
                int mid = y + rowHeight / 2;
                Gdi.Glyph(dc, Glyphs.Disc, new RECT { Left = x, Top = mid - dot / 2, Right = x + dot, Bottom = mid - dot / 2 + dot }, p.Accent);
                x += dot + Scale(8);
            }

            int right = _width - Scale(16);
            if (row.LastUsed is { } used)
            {
                string time = SwitcherModel.RelativeTime(used, _now);
                int timeWidth = Measure(dc, _smallFont, time).Cx;
                DrawText(dc, _smallFont, p.Muted, time, new RECT { Left = right - timeWidth, Top = y, Right = right, Bottom = y + rowHeight }, DT_RIGHT);
                right -= timeWidth + Scale(12);
            }

            DrawText(dc, _textFont, p.Text, row.Name,
                new RECT { Left = x, Top = y, Right = right, Bottom = y + rowHeight }, DT_LEFT | DT_END_ELLIPSIS);
        }

        if (_rows.Count > _visibleRows)
        {
            int track = _visibleRows * rowHeight;
            int thumb = Math.Max(Scale(16), track * _visibleRows / _rows.Count);
            int thumbTop = top + (track - thumb) * _scroll / (_rows.Count - _visibleRows);
            int barWidth = Math.Max(2, Scale(3));
            Fill(dc, new RECT { Left = _width - Scale(3) - barWidth, Top = thumbTop, Right = _width - Scale(3), Bottom = thumbTop + thumb }, p.Border);
        }
    }

    private nint HandleMessage(uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case WM_PAINT:
                PAINTSTRUCT ps;
                nint dc = BeginPaint(_hwnd, &ps);
                try
                {
                    if (_width > 0)
                        Paint(dc);
                }
                finally
                {
                    EndPaint(_hwnd, &ps);
                }
                return 0;
            case WM_ERASEBKGND:
                return 1;
            case WM_ACTIVATE:
                if ((wParam & 0xFFFF) == WA_INACTIVE && _visible && !_showing)
                    Hide(restoreFocus: false);
                // DefWindowProc gives the window keyboard focus when it is activated.
                break;
            case WM_KEYDOWN:
                OnKeyDown((int)wParam);
                return 0;
            case WM_CHAR:
                OnChar((char)wParam);
                return 0;
            case WM_LBUTTONDOWN:
                OnClick((short)((lParam >> 16) & 0xFFFF));
                return 0;
            case WM_MOUSEWHEEL:
                OnWheel((short)((wParam >> 16) & 0xFFFF));
                return 0;
            case WM_CLOSE:
                // Alt+F4 must not destroy the window; it is reused for the life of the process.
                Hide(restoreFocus: true);
                return 0;
        }
        return DefWindowProcW(_hwnd, msg, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (s_instance is not { } window || window._hwnd != hwnd)
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        try
        {
            return window.HandleMessage(msg, wParam, lParam);
        }
        catch (Exception ex)
        {
            // An exception escaping an UnmanagedCallersOnly window procedure would end the process.
            try
            {
                window.Hide(restoreFocus: true);
                window._toast("Failed: " + ex.Message, ToastKind.Error);
            }
            catch (Exception)
            {
                // Nothing may escape this frame; the popup is best left as it is.
            }
            return 0;
        }
    }
}
