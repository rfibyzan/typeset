using System.Runtime.InteropServices;
using Typeset.App.Update;
using Typeset.Core;
using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The native Settings window. It is created on <see cref="Open"/> and fully destroyed on close (window, GDI objects,
/// fonts, EDIT children, session), then the working set is trimmed. While it exists it owns a
/// <see cref="PresetSession"/>, re-read from the INI each time the window is activated. Main thread only.
/// </summary>
internal sealed unsafe partial class SettingsWindow
{
    private const string ClassName = "Typeset.v2.Settings";

    // Layout in 96-DPI pixels, from ui/index.html.
    private const int WindowWidth = 860;
    private const int WindowHeight = 640;
    private const int HeaderHeight = 40;
    private const int RailWidth = 60;
    private const int MainPadTop = 10;
    private const int MainPadX = 18;
    private const int MainPadBottom = 12;
    private const int MainGap = 8;
    private const int PresetBarHeight = 46;
    private const int PresetBarTallHeight = 96;
    private const int WheelStep = 48;

    private const nuint ToastTimer = 1;
    private const nuint PulseTimer = 2;
    private const nuint UpdateTimer = 3;
    private const int FirstTextBoxId = 100;

    private static SettingsWindow? s_instance;
    private static bool s_classRegistered;

    private readonly TypesetStore _store;
    private readonly HotkeyHost _hotkeys;
    private readonly Action _openPopup;
    private UpdateService? _updates;

    private nint _hwnd;
    private bool _creating;
    private bool _ready;
    private uint _dpi = 96;
    private SettingsTheme _theme = SettingsTheme.Dark;
    private SettingsFonts? _fonts;
    private PresetSession? _session;
    private nint _bigIcon;
    private nint _smallIcon;

    private PresetBar? _presetBar;
    private ISettingsPage[] _pages = [];
    private int _activePage;
    private int _scroll;
    private int _maxScroll;
    private ISettingsPopover? _popover;
    private readonly List<TextBox> _boxes = [];
    private int _nextBoxId = FirstTextBoxId;

    private readonly HitTargets _hits = new();
    private POINT? _mouse;
    private bool _trackingLeave;
    private RECT? _hoverRect;
    private RECT? _pressedRect;

    private string? _toastText;
    private ToastKind _toastKind;

    public SettingsWindow(TypesetStore store, HotkeyHost hotkeys, Action openPopup)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one SettingsWindow may exist.");
        _store = store;
        _hotkeys = hotkeys;
        _openPopup = openPopup;
        s_instance = this;
    }

    // ---- what pages and Program use -------------------------------------------------------------------------

    public TypesetStore Store => _store;
    public HotkeyHost Hotkeys => _hotkeys;
    /// <summary>The editing session. Only valid while the window exists; read <c>Session.Draft</c> fresh every time.</summary>
    public PresetSession Session => _session ?? throw new InvalidOperationException("Settings is not open.");
    public SettingsTheme Theme => _theme;
    public SettingsFonts Fonts => _fonts ?? throw new InvalidOperationException("Settings is not open.");
    public nint Hwnd => _hwnd;
    public uint Dpi => _dpi;
    public int ActivePage => _activePage;
    public ISettingsPopover? Popover => _popover;

    /// <summary>
    /// While set, every key press (WM_KEYDOWN and WM_SYSKEYDOWN, with the virtual key) goes here first, and Alt
    /// system-menu handling is suppressed. Return true when the key was used. The shortcut recorder owns it.
    /// </summary>
    public Func<int, bool>? KeyCapture { get; set; }

    /// <summary>Called when the window is deactivated or minimized, so an open key capture can end.</summary>
    public Action? CaptureLost { get; set; }

    /// <summary>Repaints about 15 times a second while true (the recording row pulse).</summary>
    public void SetPulse(bool on)
    {
        if (_hwnd == 0)
            return;
        if (on)
            SetTimer(_hwnd, PulseTimer, 66, 0);
        else
            KillTimer(_hwnd, PulseTimer);
    }

    /// <summary>The update service the card, rail dot and version line read. Set once by Program; null when updates are unavailable.</summary>
    public UpdateService? Updates
    {
        get => _updates;
        set => _updates = value;
    }

    /// <summary>True from creation until destruction, including while minimized or hidden.</summary>
    public bool IsOpen => _hwnd != 0;

    /// <summary>Ends an active shortcut recording (restoring the hotkeys). A no-op when not recording.</summary>
    public void StopRecording() => CaptureLost?.Invoke();

    /// <summary>
    /// Runs the update animation timer only while the window exists and a download or install is in progress.
    /// It has its own timer id so the shortcut recorder's pulse cannot stop it.
    /// </summary>
    public void SyncUpdateTimer()
    {
        if (_hwnd == 0)
            return;
        if (_updates is { Phase: UpdatePhase.Downloading or UpdatePhase.Installing })
            SetTimer(_hwnd, UpdateTimer, 66, 0);
        else
            KillTimer(_hwnd, UpdateTimer);
    }

    /// <summary>True while the window exists, is shown and is not minimized.</summary>
    public bool IsOpenAndVisible => _hwnd != 0 && IsWindowVisible(_hwnd) != 0 && IsIconic(_hwnd) == 0;

    /// <summary>
    /// True while Settings is the foreground window (and not minimized). Toasts go in the window only then; with
    /// Settings open behind Word, hotkey feedback must use the desktop toast or it would not be seen.
    /// </summary>
    public bool IsForeground => IsOpenAndVisible && GetForegroundWindow() == _hwnd;

    /// <summary>96-DPI design pixels to device pixels at the window's DPI.</summary>
    public int S(int px) => (int)Math.Round(px * _dpi / 96.0);

    public void Invalidate()
    {
        if (_hwnd != 0)
            InvalidateRect(_hwnd, null, 0);
    }

    /// <summary>Creates the window, or restores it and brings it to the front.</summary>
    public void Open()
    {
        if (_hwnd != 0)
        {
            ShowWindow(_hwnd, IsIconic(_hwnd) != 0 ? SW_RESTORE : SW_SHOW);
            SetForegroundWindow(_hwnd);
            return;
        }
        Create();
    }

    /// <summary>The close button, Alt+F4 and WM_CLOSE: asks first when the preset has unsaved changes.</summary>
    public void Close()
    {
        if (_hwnd != 0)
            ConfirmUnsaved(() => DestroyWindow(_hwnd));
    }

    public void ShowToast(string text, ToastKind kind)
    {
        if (!IsForeground)
        {
            Toast.Show(text, kind);
            return;
        }
        _toastText = text;
        _toastKind = kind;
        SetTimer(_hwnd, ToastTimer, kind == ToastKind.Error ? 3500u : 1200u, 0);
        Invalidate();
    }

    /// <summary>The popup activated a preset. The open draft follows unless it has unsaved edits.</summary>
    public void OnExternalActivate(string name)
    {
        if (_session is null)
            return;
        (string Name, PresetDraft Draft) before = (_session.Current, _session.Draft);
        _session.ExternalActivate(name);
        // A color or font popover edits the old draft; once the draft is replaced, Apply would write into another preset.
        if (_popover is ColorPopup or FontPopup && DraftReplaced(before, _session))
            ClosePopover();
        NotifySessionChanged();
    }

    /// <summary>True when the session now holds another preset, or the same one with different contents.</summary>
    private static bool DraftReplaced((string Name, PresetDraft Draft) before, PresetSession now) =>
        before.Name != now.Current || !before.Draft.SameAs(now.Draft);

    /// <summary>Tells every page the Draft was replaced, then repaints. Call after Session.Select, Reload, Save or Revert.</summary>
    public void NotifySessionChanged()
    {
        foreach (ISettingsPage page in _pages)
            page.OnSessionChanged();
        Invalidate();
    }

    /// <summary>Saves the open preset and shows <c>Preset "&lt;n&gt;" saved!</c>.</summary>
    public void SaveCurrent()
    {
        if (_session is null || _session.Current == "")
            return;
        string name = _session.Current;
        _session.Save();
        NotifySessionChanged();
        ShowToast($"Preset \"{name}\" saved!", ToastKind.Ok);
    }

    /// <summary>Drops the unsaved edits and shows <c>Changes reverted</c>.</summary>
    public void RevertCurrent()
    {
        if (_session is null)
            return;
        _session.Revert();
        NotifySessionChanged();
        ShowToast("Changes reverted", ToastKind.Ok);
    }

    /// <summary>The Cancel / Discard / Save prompt with any text. Cancel only closes it.</summary>
    public void Confirm(string text, Action onSave, Action onDiscard) =>
        ShowPopover(new ConfirmPopover(this, text, onSave, onDiscard));

    /// <summary>
    /// Runs <paramref name="proceed"/> now when the preset is clean. Otherwise asks
    /// <c>Preset "&lt;n&gt;" has unsaved changes. Save first?</c>: Discard reverts then proceeds, Save saves then proceeds.
    /// </summary>
    public void ConfirmUnsaved(Action proceed)
    {
        if (_session is not { IsDirty: true } session)
        {
            proceed();
            return;
        }
        Confirm($"Preset \"{session.Current}\" has unsaved changes. Save first?",
            () => { SaveCurrent(); proceed(); },
            () => { RevertCurrent(); proceed(); });
    }

    public void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Length || index == _activePage)
            return;
        _pages[_activePage].OnActivated(false);
        _activePage = index;
        _scroll = 0;
        _pages[_activePage].OnActivated(true);
        Invalidate();
    }

    /// <summary>An EDIT owned by this window. It is disposed with the window; pages may dispose it earlier.</summary>
    public TextBox CreateTextBox()
    {
        var box = new TextBox(_hwnd, _nextBoxId++, Fonts.Body, _theme);
        _boxes.Add(box);
        return box;
    }

    /// <summary>Re-reads Theme and AlwaysOnTop from the INI and applies them.</summary>
    public void ApplyAppearance()
    {
        if (_hwnd == 0)
            return;
        _theme = SettingsTheme.For(_store.IsDarkTheme);
        foreach (TextBox box in _boxes)
            box.SetTheme(_theme);
        uint border = Palette.ToColorRef(_theme.P.Border);
        DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, &border, sizeof(uint));
        SetWindowPos(_hwnd, _store.AlwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        Invalidate();
    }

    /// <summary>The three pages. Tasks 8 to 11 swap the placeholders for the real pages here.</summary>
    private ISettingsPage[] CreatePages() =>
    [
        new BodyPage(this),
        new CaptionPage(this),
        new AppSettingsPage(this),
    ];

    // ---- lifecycle --------------------------------------------------------------------------------------------

    private void Create()
    {
        if (!s_classRegistered)
        {
            RegisterWindowClass(ClassName, &WndProc, LoadCursorW(0, IDC_ARROW));
            s_classRegistered = true;
        }

        _theme = SettingsTheme.For(_store.IsDarkTheme);
        _session = new PresetSession(_store);

        POINT cursor;
        GetCursorPos(&cursor);
        nint monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfoW(monitor, &info);
        uint dpiX, dpiY;
        _dpi = GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, &dpiX, &dpiY) >= 0 && dpiX > 0 ? dpiX : 96;
        RECT bounds = Centered(info.rcWork);

        uint exStyle = WS_EX_APPWINDOW | (_store.AlwaysOnTop ? WS_EX_TOPMOST : 0);
        _creating = true;
        try
        {
            nint hwnd = CreateWindowExW(exStyle, ClassName, "Typeset", WS_POPUP | WS_CLIPCHILDREN | WS_MINIMIZEBOX | WS_SYSMENU,
                bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, 0, 0, GetModuleHandleW(0), 0);
            if (hwnd == 0)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
            _hwnd = hwnd;
        }
        catch
        {
            _session = null;
            throw;
        }
        finally
        {
            _creating = false;
        }

        try
        {
            FinishCreate(info.rcWork);
        }
        catch
        {
            // A half-made window must not survive: a later Open() starts from scratch.
            _ready = false;
            nint hwnd = _hwnd;
            if (IsWindow(hwnd) != 0)
                DestroyWindow(hwnd);
            ReleaseResources();
            throw;
        }
    }

    private void FinishCreate(RECT work)
    {
        // The window takes the DPI of the monitor it landed on; normally the one just measured.
        uint actual = GetDpiForWindow(_hwnd);
        if (actual != 0 && actual != _dpi)
        {
            _dpi = actual;
            RECT bounds = Centered(work);
            SetWindowPos(_hwnd, 0, bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        int corner = DWMWCP_ROUND;
        DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
        uint border = Palette.ToColorRef(_theme.P.Border);
        DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, &border, sizeof(uint));

        _bigIcon = LoadImageW(GetModuleHandleW(0), APP_ICON_RESOURCE, IMAGE_ICON, GetSystemMetrics(SM_CXICON), GetSystemMetrics(SM_CXICON), 0);
        _smallIcon = LoadImageW(GetModuleHandleW(0), APP_ICON_RESOURCE, IMAGE_ICON, GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CXSMICON), 0);
        SendMessageW(_hwnd, WM_SETICON, ICON_BIG, _bigIcon);
        SendMessageW(_hwnd, WM_SETICON, ICON_SMALL, _smallIcon);

        _fonts = new SettingsFonts(_dpi);
        _activePage = 0;
        _scroll = 0;
        _presetBar = new PresetBar(this);
        _pages = CreatePages();
        _pages[_activePage].OnActivated(true);
        _ready = true;
        SyncUpdateTimer();

        ShowWindow(_hwnd, SW_SHOW);
        SetForegroundWindow(_hwnd);
    }

    private RECT Centered(RECT work)
    {
        int width = S(WindowWidth), height = S(WindowHeight);
        int x = work.Left + Math.Max(0, (work.Right - work.Left - width) / 2);
        int y = work.Top + Math.Max(0, (work.Bottom - work.Top - height) / 2);
        return new RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
    }

    /// <summary>WM_DESTROY: frees everything the window owned, then trims.</summary>
    private void Destroyed()
    {
        KillTimer(_hwnd, ToastTimer);
        string? toast = _toastText;
        ToastKind toastKind = _toastKind;

        ReleaseResources();

        // A toast raised just before closing (Save from the close prompt) moves to the desktop toast.
        if (toast is not null)
            Toast.Show(toast, toastKind);

        GC.Collect();
        TrimWorkingSet();
    }

    /// <summary>Frees pages, EDITs, fonts, icons and the session, and forgets the window handle.</summary>
    private void ReleaseResources()
    {
        _ready = false;
        try
        {
            // The popover goes first: it may hold the mouse capture, bitmaps or fonts, and hides TextBoxes it owns.
            ISettingsPopover? popover = _popover;
            _popover = null;
            popover?.OnClosed();
            EndPointerCapture();
            _fontNames = null;
            foreach (ISettingsPage page in _pages)
                page.Dispose();
            _pages = [];
            foreach (TextBox box in _boxes)
                box.Dispose();
            _boxes.Clear();
            _presetBar = null;
            _nextBoxId = FirstTextBoxId;
            _fonts?.Dispose();
            _fonts = null;
            if (_bigIcon != 0)
                DestroyIcon(_bigIcon);
            if (_smallIcon != 0)
                DestroyIcon(_smallIcon);
            _bigIcon = _smallIcon = 0;
        }
        finally
        {
            // The window is gone even if a Dispose above threw; a stale handle would make Open() skip creating a new one.
            _session = null;
            _popover = null;
            _hits.Clear();
            _mouse = null;
            _hoverRect = _pressedRect = null;
            _trackingLeave = false;
            _toastText = null;
            _hwnd = 0;
        }
    }

    private void OnDpiChanged(uint dpi, RECT* suggested)
    {
        _dpi = dpi;
        _fonts?.Dispose();
        _fonts = new SettingsFonts(dpi);
        foreach (TextBox box in _boxes)
            box.SetFont(_fonts.Body);
        SetWindowPos(_hwnd, 0, suggested->Left, suggested->Top, suggested->Right - suggested->Left, suggested->Bottom - suggested->Top,
            SWP_NOZORDER | SWP_NOACTIVATE);
        Invalidate();
    }

    // ---- input ------------------------------------------------------------------------------------------------

    private static bool IsDown(int key) => GetKeyState(key) < 0;

    private void OnKeyDown(int vk)
    {
        if (vk == 'S' && IsDown(VK_CONTROL))
        {
            if (_popover is null && _session is { IsDirty: true })
                SaveCurrent();
            return;
        }
        if (_popover is { } popover)
        {
            if (vk == VK_ESCAPE)
                popover.OnEscape();
            Invalidate();
            return;
        }
        if (_presetBar?.OnKey(vk) == true || _pages[_activePage].OnKey(vk))
        {
            Invalidate();
            return;
        }
        // Esc with nothing open and nothing to revert does nothing; it never closes the window.
        if (vk == VK_ESCAPE && _session is { IsDirty: true })
            RevertCurrent();
    }

    private static POINT PointFrom(nint lParam) =>
        new() { X = (short)(lParam & 0xFFFF), Y = (short)((lParam >> 16) & 0xFFFF) };

    private void OnMouseMove(POINT p)
    {
        _mouse = p;
        if (PointerMove(p))
            return;
        if (!_trackingLeave)
        {
            TRACKMOUSEEVENT track = new() { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TME_LEAVE, hwndTrack = _hwnd };
            _trackingLeave = TrackMouseEvent(&track) != 0;
        }
        // A blocking target (no action) stops clicks falling through but is not a hover target.
        RECT? hover = _hits.Find(p) is { OnClick: not null } t ? t.Rect : null;
        if (!SameRect(hover, _hoverRect))
        {
            _hoverRect = hover;
            Invalidate();
        }
    }

    private void OnMouseLeave()
    {
        _trackingLeave = false;
        _mouse = null;
        if (_hoverRect is not null)
        {
            _hoverRect = null;
            Invalidate();
        }
    }

    private void OnButtonDown(POINT p)
    {
        if (GetFocus() != _hwnd)
            SetFocus(_hwnd);
        if (PointerDown(p))
        {
            _pressedRect = null;
            Invalidate();
            return;
        }
        var target = _hits.Find(p);
        if (target is null)
        {
            _pressedRect = null;
            if (_popover is { } popover)
            {
                popover.OnOutsideClick();
                Invalidate();
            }
            return;
        }
        _pressedRect = target.Value.Rect;
        SetCapture(_hwnd);
    }

    private void OnButtonUp(POINT p)
    {
        if (PointerUp(p))
            return;
        if (GetCapture() == _hwnd)
            ReleaseCapture();
        RECT? pressed = _pressedRect;
        _pressedRect = null;
        if (pressed is null || _hits.Find(p) is not { OnClick: { } onClick } target || !SameRect(target.Rect, pressed))
            return;
        onClick();
        Invalidate();
    }

    private void OnWheel(int delta)
    {
        if (_popover is IWheelPopover wheel)
        {
            wheel.OnWheel(delta);
            Invalidate();
            return;
        }
        int before = _scroll;
        _scroll = Math.Clamp(_scroll - delta * S(WheelStep) / 120, 0, _maxScroll);
        if (_scroll != before)
            Invalidate();
    }

    private static bool SameRect(RECT? a, RECT? b) =>
        a is { } x && b is { } y
            ? x.Left == y.Left && x.Top == y.Top && x.Right == y.Right && x.Bottom == y.Bottom
            : a is null && b is null;

    private int HitTest(nint lParam)
    {
        POINT p = PointFrom(lParam);
        ScreenToClient(_hwnd, &p);
        return p.Y >= 0 && p.Y < S(HeaderHeight) && _hits.Find(p) is null ? HTCAPTION : HTCLIENT;
    }

    // ---- message dispatch -------------------------------------------------------------------------------------

    private nint HandleMessage(uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case WM_PAINT:
                PAINTSTRUCT ps;
                nint dc = BeginPaint(_hwnd, &ps);
                try
                {
                    Paint(dc);
                }
                finally
                {
                    EndPaint(_hwnd, &ps);
                }
                return 0;
            case WM_ERASEBKGND:
                return 1;
            case WM_NCHITTEST:
                return HitTest(lParam);
            case WM_SETCURSOR:
                // While a pointer popover holds the capture the cursor may be over any window; the hit-test code is not ours then.
                if (_pointerCapture ? SetPopoverCursor() : (lParam & 0xFFFF) == HTCLIENT && SetPopoverCursor())
                    return 1;
                if ((lParam & 0xFFFF) == HTCLIENT && (nint)wParam == _hwnd && _hoverRect is not null)
                {
                    SetCursor(LoadCursorW(0, IDC_HAND));
                    return 1;
                }
                break;
            case WM_MOUSEMOVE:
                OnMouseMove(PointFrom(lParam));
                return 0;
            case WM_CAPTURECHANGED:
                if (lParam != _hwnd)
                    PointerCaptureLost();
                return 0;
            case WM_MOUSELEAVE:
                OnMouseLeave();
                return 0;
            case WM_LBUTTONDOWN:
                OnButtonDown(PointFrom(lParam));
                return 0;
            case WM_LBUTTONUP:
                OnButtonUp(PointFrom(lParam));
                return 0;
            case WM_MOUSEWHEEL:
                OnWheel((short)((wParam >> 16) & 0xFFFF));
                return 0;
            case WM_KEYDOWN:
            case WM_SYSKEYDOWN:
                // Alt combos arrive as SYSKEYDOWN (F10 too). While a capture is active they must not open the system menu.
                if (KeyCapture is { } capture)
                {
                    capture((int)wParam);
                    Invalidate();
                    return 0;
                }
                if (msg == WM_SYSKEYDOWN)
                    break;
                OnKeyDown((int)wParam);
                return 0;
            case WM_SYSKEYUP or WM_SYSCHAR when KeyCapture is not null:
                return 0;
            case WM_CHAR:
                return 0;
            case WM_COMMAND:
                if (TextBox.HandleCommand(wParam, lParam))
                {
                    Invalidate();
                    return 0;
                }
                break;
            case WM_CTLCOLOREDIT:
                nint brush = TextBox.HandleCtlColor(wParam, lParam);
                if (brush != 0)
                    return brush;
                break;
            case WM_ACTIVATE:
                if ((wParam & 0xFFFF) == WA_INACTIVE)
                    CaptureLost?.Invoke();
                // Typeset AHK or the popup may have changed the INI while another window had the focus.
                if ((wParam & 0xFFFF) != WA_INACTIVE && _session is { } session)
                {
                    (string Name, PresetDraft Draft) before = (session.Current, session.Draft);
                    session.Reload();
                    if (_popover is ColorPopup or FontPopup && DraftReplaced(before, session))
                        ClosePopover();
                    NotifySessionChanged();
                }
                break;
            case WM_TIMER when (nuint)wParam == PulseTimer || (nuint)wParam == UpdateTimer:
                Invalidate();
                return 0;
            case WM_TIMER when (nuint)wParam == ToastTimer:
                KillTimer(_hwnd, ToastTimer);
                _toastText = null;
                Invalidate();
                return 0;
            case WM_DPICHANGED:
                OnDpiChanged((uint)(wParam & 0xFFFF), (RECT*)lParam);
                return 0;
            case WM_CLOSE:
                Close();
                return 0;
            case WM_DESTROY:
                Destroyed();
                return 0;
        }
        return DefWindowProcW(_hwnd, msg, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (s_instance is not { } window)
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        if (window._creating && window._hwnd == 0)
            window._hwnd = hwnd;
        if (window._hwnd != hwnd || !window._ready)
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
                Toast.Show("Failed: " + ex.Message, ToastKind.Error);
            }
            catch (Exception)
            {
                // Nothing may escape this frame.
            }
            return 0;
        }
    }
}
