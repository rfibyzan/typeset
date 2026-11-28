using System.Runtime.InteropServices;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>
/// The notification-area icon: the exe's own icon, tooltip "Typeset", left click runs a callback, right click shows
/// an Exit menu. It owns a hidden top-level window (a message-only window never receives the TaskbarCreated
/// broadcast) and re-adds the icon when Explorer restarts. Main thread only.
/// </summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    private const string ClassName = "Typeset.v2.Tray";
    private const string Tip = "Typeset";
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4;
    private const uint IconId = 1;
    private const nuint ExitCommand = 1;
    private const uint CallbackMessage = WM_APP + 1;
    private const string OpenSettingsMessage = "Typeset.v2.OpenSettings";

    private static TrayIcon? s_instance;
    private static uint s_taskbarCreated;
    private static uint s_openSettings;

    private readonly Action _onLeftClick;
    private readonly Action _onExit;
    private readonly nint _hwnd;
    private nint _icon;
    private bool _added;
    private bool _menuOpen;

    public TrayIcon(Action onLeftClick, Action onExit)
    {
        if (s_instance is not null)
            throw new InvalidOperationException("Only one TrayIcon may exist.");
        _onLeftClick = onLeftClick;
        _onExit = onExit;
        s_taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        s_openSettings = RegisterWindowMessageW(OpenSettingsMessage);

        RegisterWindowClass(ClassName, &WndProc);
        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW, ClassName, "Typeset", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandleW(0), 0);
        if (_hwnd == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        s_instance = this;

        // ApplicationIcon is stored by the compiler as resource 32512.
        int size = Math.Max(16, GetSystemMetrics(SM_CXSMICON));
        _icon = LoadImageW(GetModuleHandleW(0), APP_ICON_RESOURCE, IMAGE_ICON, size, size, 0);
        Show();
    }

    /// <summary>True once Explorer accepted the icon.</summary>
    public bool IsAdded => _added;

    /// <summary>
    /// Asks the instance that already runs to open Settings (a second launch). False when its tray window is not
    /// there yet, for example while it is still starting.
    /// </summary>
    public static bool SignalRunningInstance()
    {
        nint target = FindWindowW(ClassName, null);
        uint message = RegisterWindowMessageW(OpenSettingsMessage);
        if (target == 0 || message == 0)
            return false;
        // Without this the running instance may not be allowed to bring Settings to the front.
        AllowSetForegroundWindow(uint.MaxValue);
        return PostMessageW(target, message, 0, 0) != 0;
    }

    /// <summary>Adds the icon; called again after TaskbarCreated.</summary>
    private void Show()
    {
        NOTIFYICONDATAW data = Data();
        _added = Shell_NotifyIconW(NIM_ADD, &data) != 0 || Shell_NotifyIconW(NIM_MODIFY, &data) != 0;
    }

    private NOTIFYICONDATAW Data()
    {
        NOTIFYICONDATAW data = default;
        data.cbSize = (uint)sizeof(NOTIFYICONDATAW);
        data.hWnd = _hwnd;
        data.uID = IconId;
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        for (int i = 0; i < Tip.Length; i++)
            data.szTip[i] = Tip[i];
        return data;
    }

    private void ShowMenu()
    {
        if (_menuOpen)
            return;
        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;
        _menuOpen = true;
        try
        {
            AppendMenuW(menu, MF_STRING, ExitCommand, "Exit");
            POINT cursor;
            GetCursorPos(&cursor);
            // The owner must be foreground or the menu will not close when the user clicks elsewhere.
            SetForegroundWindow(_hwnd);
            int command = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, cursor.X, cursor.Y, 0, _hwnd, null);
            PostMessageW(_hwnd, WM_NULL, 0, 0);
            if (command == (int)ExitCommand)
                _onExit();
        }
        finally
        {
            _menuOpen = false;
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            NOTIFYICONDATAW data = Data();
            Shell_NotifyIconW(NIM_DELETE, &data);
            _added = false;
        }
        if (_icon != 0)
        {
            DestroyIcon(_icon);
            _icon = 0;
        }
        if (_hwnd != 0)
            DestroyWindow(_hwnd);
        s_instance = null;
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            if (s_instance is { } tray)
            {
                if (msg == CallbackMessage)
                {
                    uint mouse = (uint)(lParam & 0xFFFF);
                    if (mouse == WM_LBUTTONUP)
                        tray._onLeftClick();
                    else if (mouse == WM_RBUTTONUP)
                        tray.ShowMenu();
                    return 0;
                }
                if (msg == s_openSettings && s_openSettings != 0)
                {
                    tray._onLeftClick();
                    return 0;
                }
                if (msg == s_taskbarCreated && s_taskbarCreated != 0)
                {
                    tray.Show();
                    return 0;
                }
            }
        }
        catch
        {
            // An exception escaping an UnmanagedCallersOnly procedure ends the process.
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
