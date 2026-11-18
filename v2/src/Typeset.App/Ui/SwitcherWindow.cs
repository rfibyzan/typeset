using System.Runtime.InteropServices;
using Typeset.Core;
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
    private const int HeaderHeight = 44;
    private const int RowHeight = 34;
    private const int FooterHeight = 32;
    private const int MaxVisibleRows = 10;

    private const string Title = "Typeset";
    private const string SearchHint = "/ search";
    private const string FooterText = "letter: activate · / search · Esc cancel";
    private const string EmptyText = "No presets yet. Create one in Typeset AHK.";
    private const string NoMatchText = "No matching presets";
    private const string ActiveDot = "●";
    private const string NoLetter = "·";

    // .sw-row:hover / .hi in ui/switcher.html: rgba(127, 127, 140, 0.14) over the panel.
    private const int HighlightTint = 0x7F7F8C;
    private const double HighlightAlpha = 0.14;

    private static SwitcherWindow? s_instance;

    private readonly TypesetStore _store;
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
    private nint _titleFont;
    private nint _textFont;
    private nint _textBoldFont;
    private nint _smallFont;
    private nint _monoFont;
    private nint _monoBoldFont;
    private nint _symbolFont;
    private static string? s_sansFace;
    private static string? s_monoFace;

    public SwitcherWindow(TypesetStore store)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one SwitcherWindow may exist.");
        _store = store;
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
        _height = Scale(HeaderHeight) + _visibleRows * Scale(RowHeight) + Scale(FooterHeight);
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
            Toast.Show("Could not open the preset popup. Try again.", ToastKind.Info);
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

        SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    }

    private void Activate(string name)
    {
        _store.Activate(name, DateTime.Now);
        Hide(restoreFocus: true);
        Toast.Show("Active preset: " + name, ToastKind.Ok);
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
        int top = Scale(HeaderHeight);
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
        foreach (nint font in (ReadOnlySpan<nint>)[_titleFont, _textFont, _textBoldFont, _smallFont, _monoFont, _monoBoldFont, _symbolFont])
        {
            if (font != 0)
                DeleteObject(font);
        }

        _fontDpi = _dpi;
        s_sansFace ??= Fonts.IsInstalled("Geist") ? "Geist" : "Segoe UI";
        s_monoFace ??= Fonts.IsInstalled("JetBrains Mono") ? "JetBrains Mono" : "Consolas";
        _titleFont = Fonts.FromPixels(Scale(14), FW_SEMIBOLD, s_sansFace);
        _textFont = Fonts.FromPixels(Scale(13), FW_NORMAL, s_sansFace);
        _textBoldFont = Fonts.FromPixels(Scale(13), FW_SEMIBOLD, s_sansFace);
        _smallFont = Fonts.FromPixels(Scale(11), FW_NORMAL, s_sansFace);
        _monoFont = Fonts.FromPixels(Scale(11), FW_NORMAL, s_monoFace);
        _monoBoldFont = Fonts.FromPixels(Scale(11), FW_SEMIBOLD, s_monoFace);
        _symbolFont = Fonts.FromPixels(Scale(10), FW_NORMAL, "Segoe UI Symbol");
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

            int footerTop = _height - Scale(FooterHeight);
            Fill(dc, new RECT { Top = footerTop, Right = _width, Bottom = footerTop + Math.Max(1, Scale(1)) }, p.Border);
            DrawText(dc, _smallFont, p.Muted, FooterText,
                new RECT { Left = Scale(14), Top = footerTop, Right = _width - Scale(14), Bottom = _height }, DT_LEFT);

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
        DrawText(dc, _titleFont, p.Text, Title,
            new RECT { Left = Scale(16), Top = 0, Right = Scale(120), Bottom = headerHeight }, DT_LEFT);

        // The search field: the hint until "/" is pressed, then the typed text and a caret.
        RECT box = new()
        {
            Left = _width - Scale(12) - Scale(200),
            Top = Scale(8),
            Right = _width - Scale(12),
            Bottom = headerHeight - Scale(8),
        };
        RoundBox(dc, box, p.Control, _searching ? p.Accent : p.Border, Scale(8));

        RECT inner = new() { Left = box.Left + Scale(10), Top = box.Top, Right = box.Right - Scale(10), Bottom = box.Bottom };
        if (!_searching)
        {
            DrawText(dc, _textFont, p.Subtle, SearchHint, inner, DT_LEFT);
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
            int caretHalf = Scale(8);
            int middle = (box.Top + box.Bottom) / 2;
            Fill(dc, new RECT { Left = caretX, Top = middle - caretHalf, Right = caretX + caretWidth, Bottom = middle + caretHalf }, p.Accent);
        }

        Fill(dc, new RECT { Top = headerHeight - Math.Max(1, Scale(1)), Right = _width, Bottom = headerHeight }, p.Border);
    }

    private void PaintRows(nint dc, Palette p)
    {
        int top = Scale(HeaderHeight);
        int rowHeight = Scale(RowHeight);

        if (_rows.Count == 0)
        {
            string message = _names.Count == 0 ? EmptyText : NoMatchText;
            DrawText(dc, _textFont, p.Subtle, message,
                new RECT { Left = Scale(12), Top = top, Right = _width - Scale(12), Bottom = top + _visibleRows * rowHeight }, DT_CENTER);
            return;
        }

        int highlight = Blend(p.Panel, HighlightTint, HighlightAlpha);
        int last = Math.Min(_rows.Count, _scroll + _visibleRows);
        for (int i = _scroll; i < last; i++)
        {
            SwitcherRow row = _rows[i];
            int y = top + (i - _scroll) * rowHeight;

            if (i == _highlight)
            {
                RoundBox(dc, new RECT { Left = Scale(8), Top = y + Scale(2), Right = _width - Scale(8), Bottom = y + rowHeight - Scale(2) },
                    highlight, null, Scale(8));
            }

            int badgeSize = Scale(20);
            RECT badge = new() { Left = Scale(17), Top = y + (rowHeight - badgeSize) / 2 };
            badge.Right = badge.Left + badgeSize;
            badge.Bottom = badge.Top + badgeSize;
            if (row.Key is { } key)
            {
                RoundBox(dc, badge, p.Control, p.Border, Scale(6));
                DrawText(dc, _monoBoldFont, p.Text, key.ToString(), badge, DT_CENTER);
            }
            else
            {
                DrawText(dc, _monoBoldFont, p.Subtle, NoLetter, badge, DT_CENTER);
            }

            int x = badge.Right + Scale(10);
            if (row.IsActive)
            {
                int dotWidth = Measure(dc, _symbolFont, ActiveDot).Cx;
                DrawText(dc, _symbolFont, p.Accent, ActiveDot, new RECT { Left = x, Top = y, Right = x + dotWidth, Bottom = y + rowHeight }, DT_LEFT);
                x += dotWidth + Scale(6);
            }

            int right = _width - Scale(17);
            if (row.LastUsed is { } used)
            {
                string time = SwitcherModel.RelativeTime(used, _now);
                int timeWidth = Measure(dc, _monoFont, time).Cx;
                DrawText(dc, _monoFont, p.Subtle, time, new RECT { Left = right - timeWidth, Top = y, Right = right, Bottom = y + rowHeight }, DT_RIGHT);
                right -= timeWidth + Scale(10);
            }

            DrawText(dc, row.IsActive ? _textBoldFont : _textFont, p.Text, row.Name,
                new RECT { Left = x, Top = y, Right = right, Bottom = y + rowHeight }, DT_LEFT | DT_END_ELLIPSIS);
        }

        if (_rows.Count > _visibleRows)
        {
            int track = _visibleRows * rowHeight;
            int thumb = Math.Max(Scale(16), track * _visibleRows / _rows.Count);
            int thumbTop = top + (track - thumb) * _scroll / (_rows.Count - _visibleRows);
            int barWidth = Math.Max(2, Scale(3));
            Fill(dc, new RECT { Left = _width - Scale(4) - barWidth, Top = thumbTop, Right = _width - Scale(4), Bottom = thumbTop + thumb }, p.Subtle);
        }
    }

    private static int Blend(int background, int tint, double alpha)
    {
        static int Channel(int bg, int fg, int shift, double a) =>
            (int)Math.Round(((bg >> shift) & 0xFF) * (1 - a) + ((fg >> shift) & 0xFF) * a) << shift;
        return Channel(background, tint, 16, alpha) | Channel(background, tint, 8, alpha) | Channel(background, tint, 0, alpha);
    }

    private static void Fill(nint dc, RECT rect, int rgb)
    {
        nint brush = CreateSolidBrush(Palette.ToColorRef(rgb));
        FillRect(dc, &rect, brush);
        DeleteObject(brush);
    }

    private static void RoundBox(nint dc, RECT rect, int fill, int? border, int radius)
    {
        nint brush = CreateSolidBrush(Palette.ToColorRef(fill));
        nint pen = border is { } b ? CreatePen(PS_SOLID, 1, Palette.ToColorRef(b)) : 0;
        nint oldBrush = SelectObject(dc, brush);
        nint oldPen = SelectObject(dc, pen != 0 ? pen : GetStockObject(NULL_PEN));
        // A null pen leaves the right and bottom edge unpainted, so the fill grows by one pixel to match.
        int grow = pen != 0 ? 0 : 1;
        RoundRect(dc, rect.Left, rect.Top, rect.Right + grow, rect.Bottom + grow, radius, radius);
        SelectObject(dc, oldPen);
        SelectObject(dc, oldBrush);
        if (pen != 0)
            DeleteObject(pen);
        DeleteObject(brush);
    }

    private static void DrawText(nint dc, nint font, int rgb, string text, RECT rect, uint align)
    {
        SelectObject(dc, font);
        SetTextColor(dc, Palette.ToColorRef(rgb));
        fixed (char* p = text)
            DrawTextW(dc, p, text.Length, &rect, align | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
    }

    private static SIZE Measure(nint dc, nint font, string text)
    {
        SIZE size = default;
        SelectObject(dc, font);
        fixed (char* p = text)
            GetTextExtentPoint32W(dc, p, text.Length, &size);
        return size;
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
                Toast.Show("Failed: " + ex.Message, ToastKind.Error);
            }
            catch (Exception)
            {
                // Nothing may escape this frame; the popup is best left as it is.
            }
            return 0;
        }
    }
}
