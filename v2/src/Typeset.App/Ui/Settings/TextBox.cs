using System.Runtime.InteropServices;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// A borderless single-line EDIT child. The parent draws the frame (<see cref="Canvas.TextField"/>), forwards
/// WM_CTLCOLOREDIT and WM_COMMAND to <see cref="HandleCtlColor"/> and <see cref="HandleCommand"/>, and the subclass
/// turns Enter and Esc into events. Ctrl+S is passed on to the parent so it saves from inside a field too, and so is
/// an Esc that no <see cref="Escape"/> handler took, so the window-wide Esc order (popover, page, revert) still applies.
/// Main thread only.
/// </summary>
internal sealed unsafe class TextBox : IDisposable
{
    private const nuint SubclassId = 1;

    private static readonly Dictionary<nint, TextBox> s_boxes = [];

    private readonly nint _parent;
    private nint _hwnd;
    private nint _brush;
    private SettingsTheme _theme;
    private RECT _placed;
    private bool _visible;
    private bool _settingText;

    public TextBox(nint parent, int id, nint font, SettingsTheme t)
    {
        _parent = parent;
        _theme = t;
        _hwnd = CreateWindowExW(0, "EDIT", "", WS_CHILD | ES_AUTOHSCROLL, 0, 0, 0, 0, parent, id, GetModuleHandleW(0), 0);
        if (_hwnd == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        s_boxes[_hwnd] = this;
        SetWindowSubclass(_hwnd, &SubclassProc, SubclassId, 0);
        SetFont(font);
        _brush = CreateSolidBrush(Palette.ToColorRef(t.P.Control));
    }

    public event Action? Changed;
    public event Action? Enter;
    /// <summary>
    /// Esc inside the field. Return true when handled (for example an inline editor cancelled). With no handler, or
    /// when it returns false, Esc goes on to the window: popover first, then the page, then revert.
    /// </summary>
    public event Func<bool>? Escape;
    /// <summary>
    /// A key press in the field, before the EDIT sees it (the font list uses Up and Down). Return true to swallow the
    /// key. Enter and Esc have their own events and are not passed here; Ctrl+S is forwarded to the window.
    /// </summary>
    public event Func<int, bool>? KeyDown;

    public nint Handle => _hwnd;

    public bool HasFocus => _hwnd != 0 && GetFocus() == _hwnd;

    public string Text
    {
        get
        {
            if (_hwnd == 0)
                return "";
            int length = GetWindowTextLengthW(_hwnd);
            if (length <= 0)
                return "";
            char[] buffer = new char[length + 1];
            fixed (char* p = buffer)
            {
                int copied = GetWindowTextW(_hwnd, p, buffer.Length);
                return new string(p, 0, Math.Max(0, copied));
            }
        }
        set
        {
            if (_hwnd == 0 || Text == value)
                return;
            // A programmatic change is not an edit; Changed is for the user's typing.
            _settingText = true;
            try
            {
                SetWindowTextW(_hwnd, value);
            }
            finally
            {
                _settingText = false;
            }
        }
    }

    /// <summary>Moves the EDIT to <paramref name="r"/> (parent client coordinates). A no-op when unchanged, so it is safe to call from WM_PAINT.</summary>
    public void Place(RECT r)
    {
        if (_hwnd == 0 || (r.Left == _placed.Left && r.Top == _placed.Top && r.Right == _placed.Right && r.Bottom == _placed.Bottom))
            return;
        _placed = r;
        SetWindowPos(_hwnd, 0, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    public void Show(bool v)
    {
        if (_hwnd == 0 || v == _visible)
            return;
        _visible = v;
        if (!v && HasFocus)
            SetFocus(_parent);
        ShowWindow(_hwnd, v ? SW_SHOWNOACTIVATE : SW_HIDE);
    }

    public void Focus()
    {
        if (_hwnd != 0)
            SetFocus(_hwnd);
    }

    public void SelectAll()
    {
        if (_hwnd != 0)
            SendMessageW(_hwnd, EM_SETSEL, 0, -1);
    }

    /// <summary>Called by the window after a DPI change recreated its fonts.</summary>
    public void SetFont(nint font)
    {
        if (_hwnd == 0)
            return;
        SendMessageW(_hwnd, WM_SETFONT, font, 1);
        SendMessageW(_hwnd, EM_SETMARGINS, EC_LEFTMARGIN | EC_RIGHTMARGIN, 0);
    }

    /// <summary>Called by the window when the theme changes.</summary>
    public void SetTheme(SettingsTheme t)
    {
        _theme = t;
        if (_brush != 0)
            DeleteObject(_brush);
        _brush = CreateSolidBrush(Palette.ToColorRef(t.P.Control));
        if (_hwnd != 0)
            InvalidateRect(_hwnd, null, 1);
    }

    /// <summary>WM_CTLCOLOREDIT on the parent. Returns the background brush, or 0 when the EDIT is not a TextBox.</summary>
    public static nint HandleCtlColor(nint dc, nint child)
    {
        if (!s_boxes.TryGetValue(child, out TextBox? box))
            return 0;
        SetTextColor(dc, Palette.ToColorRef(box._theme.P.Text));
        SetBkColor(dc, Palette.ToColorRef(box._theme.P.Control));
        return box._brush;
    }

    /// <summary>
    /// WM_COMMAND on the parent. Returns true when it came from a TextBox (EN_CHANGE, focus changes), so the parent
    /// repaints the frame; raises <see cref="Changed"/> for the user's edits.
    /// </summary>
    public static bool HandleCommand(nint wParam, nint lParam)
    {
        if (!s_boxes.TryGetValue(lParam, out TextBox? box))
            return false;
        if (((wParam >> 16) & 0xFFFF) == EN_CHANGE && !box._settingText)
            box.Changed?.Invoke();
        return true;
    }

    public void Dispose()
    {
        if (_hwnd != 0)
        {
            RemoveWindowSubclass(_hwnd, &SubclassProc, SubclassId);
            s_boxes.Remove(_hwnd);
            if (IsWindow(_hwnd) != 0)
                DestroyWindow(_hwnd);
            _hwnd = 0;
        }
        if (_brush != 0)
        {
            DeleteObject(_brush);
            _brush = 0;
        }
        Changed = null;
        Enter = null;
        Escape = null;
        KeyDown = null;
    }

    private static bool CtrlDown() => GetKeyState(VK_CONTROL) < 0;

    [UnmanagedCallersOnly]
    private static nint SubclassProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint refData)
    {
        try
        {
            if (s_boxes.TryGetValue(hwnd, out TextBox? box))
            {
                if (msg == WM_KEYDOWN)
                {
                    if ((int)wParam is not (VK_RETURN or VK_ESCAPE) && !(wParam == 'S' && CtrlDown()) && box.KeyDown?.Invoke((int)wParam) == true)
                        return 0;
                    switch ((int)wParam)
                    {
                        case VK_RETURN:
                            box.Enter?.Invoke();
                            return 0;
                        case VK_ESCAPE:
                            if (box.Escape?.Invoke() != true)
                                SendMessageW(box._parent, WM_KEYDOWN, wParam, lParam);
                            return 0;
                        case 'S' when CtrlDown():
                            SendMessageW(box._parent, WM_KEYDOWN, wParam, lParam);
                            return 0;
                    }
                }
                // The single-line EDIT beeps on these characters (Enter, Esc, Ctrl+S); they were handled above.
                else if (msg == WM_CHAR && (int)wParam is 0x0D or 0x1B or 0x13)
                {
                    return 0;
                }
                else if (msg == WM_DESTROY)
                {
                    RemoveWindowSubclass(hwnd, &SubclassProc, id);
                    s_boxes.Remove(hwnd);
                    box._hwnd = 0;
                }
            }
        }
        catch (Exception ex)
        {
            // An exception escaping an UnmanagedCallersOnly procedure ends the process; show it like the Settings WndProc does.
            try
            {
                Toast.Show("Failed: " + ex.Message, ToastKind.Error);
            }
            catch (Exception)
            {
                // Nothing may escape this frame.
            }
        }
        return DefSubclassProc(hwnd, msg, wParam, lParam);
    }
}
