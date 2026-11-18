using System.Runtime.InteropServices;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

internal enum ToastKind { Ok, Error, Info }

/// <summary>
/// The bottom-right notification, ported from 1.0.17 ShowToast. One layered window is created on first use and reused;
/// a new toast replaces the current one and restarts its timers. The fades step the window alpha from a timer so the
/// thread keeps serving hotkeys while a toast is on screen. Main thread only.
/// </summary>
internal static unsafe class Toast
{
    private const string ClassName = "Typeset.v2.Toast";
    private const string Dot = "●";
    private const nuint DismissTimer = 1;
    private const nuint FadeTimer = 2;
    private const uint FadeIntervalMs = 16;
    private const int FadeSteps = 11;

    private static bool s_classRegistered;
    private static nint s_hwnd;
    private static int s_fadeStep;
    private static bool s_fadingIn;
    private static uint s_holdMs;
    private static nint s_background;
    private static string s_message = "";
    private static ToastKind s_kind;
    private static RECT s_dotRect;
    private static RECT s_textRect;

    private static uint s_fontDpi;
    private static nint s_dotFont;
    private static nint s_textFont;
    private static string? s_textFace;

    public static void Show(string message, ToastKind kind)
    {
        if (!EnsureWindow())
            return;

        // Cancels a running fade or hold; the new toast starts again from transparent.
        KillTimer(s_hwnd, DismissTimer);
        KillTimer(s_hwnd, FadeTimer);
        SetFadeStep(0);

        s_message = message;
        s_kind = kind;
        SetWindowTextW(s_hwnd, message);

        POINT cursor;
        GetCursorPos(&cursor);
        nint monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfoW(monitor, &info);
        RECT work = info.rcWork;

        uint dpi = MonitorDpi(monitor);
        EnsureFonts(dpi);
        int Scale(int px) => (int)(px * dpi / 96);

        SIZE dot = Measure(s_dotFont, Dot);
        SIZE text = Measure(s_textFont, message);

        int marginX = Scale(16), marginY = Scale(10), gap = Scale(8);
        int lineHeight = Math.Max(dot.Cy, text.Cy);
        int maxText = Math.Max(0, work.Right - work.Left - Scale(40) - 2 * marginX - dot.Cx - gap);
        int textWidth = Math.Min(text.Cx, maxText);
        int width = marginX + dot.Cx + gap + textWidth + marginX;
        int height = marginY + lineHeight + marginY;

        s_dotRect = new RECT { Left = marginX, Top = marginY, Right = marginX + dot.Cx, Bottom = marginY + lineHeight };
        s_textRect = new RECT { Left = s_dotRect.Right + gap, Top = marginY, Right = s_dotRect.Right + gap + textWidth, Bottom = marginY + lineHeight };

        int x = work.Right - width - 20;
        int y = work.Bottom - height - 18;
        SetWindowPos(s_hwnd, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE);
        InvalidateRect(s_hwnd, null, 0);
        ShowWindow(s_hwnd, SW_SHOWNOACTIVATE);

        s_holdMs = kind == ToastKind.Error ? 3500u : 1200u;
        s_fadingIn = true;
        if (SetTimer(s_hwnd, FadeTimer, FadeIntervalMs, 0) == 0)
        {
            SetFadeStep(FadeSteps);
            SetTimer(s_hwnd, DismissTimer, s_holdMs, 0);
        }
    }

    private static bool EnsureWindow()
    {
        if (s_hwnd != 0)
            return true;
        if (!s_classRegistered)
        {
            try
            {
                RegisterWindowClass(ClassName, &WndProc);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
            s_classRegistered = true;
        }
        s_hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE | WS_EX_LAYERED, ClassName, "", WS_POPUP,
            0, 0, 0, 0, 0, 0, GetModuleHandleW(0), 0);
        if (s_hwnd == 0)
            return false;
        s_background = CreateSolidBrush(Palette.ToColorRef(Palette.ToastBackground));
        int corner = DWMWCP_ROUND;
        DwmSetWindowAttribute(s_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
        return true;
    }

    private static uint MonitorDpi(nint monitor)
    {
        uint dpiX, dpiY;
        return GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, &dpiX, &dpiY) >= 0 && dpiX > 0 ? dpiX : 96;
    }

    /// <summary>Segoe UI Symbol 8pt for the dot, Geist 9pt semibold for the text (Segoe UI when Geist is missing).</summary>
    private static void EnsureFonts(uint dpi)
    {
        if (dpi == s_fontDpi && s_textFont != 0)
            return;
        if (s_dotFont != 0)
            DeleteObject(s_dotFont);
        if (s_textFont != 0)
            DeleteObject(s_textFont);

        s_fontDpi = dpi;
        s_dotFont = Fonts.FromPoints(8, FW_NORMAL, "Segoe UI Symbol", dpi);
        s_textFace ??= Fonts.IsInstalled("Geist") ? "Geist" : "Segoe UI";
        s_textFont = Fonts.FromPoints(9, FW_SEMIBOLD, s_textFace, dpi);
    }

    private static SIZE Measure(nint font, string text)
    {
        SIZE size = default;
        nint dc = GetDC(s_hwnd);
        nint old = SelectObject(dc, font);
        fixed (char* p = text)
            GetTextExtentPoint32W(dc, p, text.Length, &size);
        SelectObject(dc, old);
        ReleaseDC(s_hwnd, dc);
        return size;
    }

    private static void Paint(nint dc)
    {
        RECT client = new() { Right = s_textRect.Right + s_dotRect.Left, Bottom = s_textRect.Bottom + s_dotRect.Top };
        FillRect(dc, &client, s_background);
        SetBkMode(dc, TRANSPARENT);

        int dotColor = s_kind switch
        {
            ToastKind.Error => Palette.ToastError,
            ToastKind.Info => Palette.ToastInfo,
            _ => Palette.ToastOk,
        };
        nint old = SelectObject(dc, s_dotFont);
        SetTextColor(dc, Palette.ToColorRef(dotColor));
        RECT dotRect = s_dotRect;
        fixed (char* p = Dot)
            DrawTextW(dc, p, Dot.Length, &dotRect, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);

        SelectObject(dc, s_textFont);
        SetTextColor(dc, Palette.ToColorRef(Palette.ToastText));
        RECT textRect = s_textRect;
        fixed (char* p = s_message)
            DrawTextW(dc, p, s_message.Length, &textRect, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
        SelectObject(dc, old);
    }

    private static void SetFadeStep(int step)
    {
        s_fadeStep = step;
        SetLayeredWindowAttributes(s_hwnd, 0, (byte)(step * 255 / FadeSteps), LWA_ALPHA);
    }

    private static void Dismiss()
    {
        KillTimer(s_hwnd, DismissTimer);
        s_fadingIn = false;
        if (SetTimer(s_hwnd, FadeTimer, FadeIntervalMs, 0) == 0)
            Hidden();
    }

    private static void FadeTick()
    {
        if (s_fadingIn)
        {
            SetFadeStep(Math.Min(s_fadeStep + 1, FadeSteps));
            if (s_fadeStep == FadeSteps)
            {
                KillTimer(s_hwnd, FadeTimer);
                SetTimer(s_hwnd, DismissTimer, s_holdMs, 0);
            }
        }
        else
        {
            SetFadeStep(Math.Max(s_fadeStep - 1, 0));
            if (s_fadeStep == 0)
                Hidden();
        }
    }

    /// <summary>End of every toast, so also the end of every action and letter pick: a good moment to trim.</summary>
    private static void Hidden()
    {
        KillTimer(s_hwnd, FadeTimer);
        ShowWindow(s_hwnd, SW_HIDE);
        TrimWorkingSet();
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case WM_PAINT:
                PAINTSTRUCT ps;
                nint dc = BeginPaint(hwnd, &ps);
                Paint(dc);
                EndPaint(hwnd, &ps);
                return 0;

            case WM_ERASEBKGND:
                return 1;
            case WM_MOUSEACTIVATE:
                return MA_NOACTIVATE;
            case WM_TIMER when (nuint)wParam == DismissTimer:
                Dismiss();
                return 0;
            case WM_TIMER when (nuint)wParam == FadeTimer:
                FadeTick();
                return 0;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
