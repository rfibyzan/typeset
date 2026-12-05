using Typeset.App.Ui.Settings;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>
/// The toast's status mark: a filled disc (success, destructive or muted-foreground) with a white check, cross or "i".
/// Shared by the in-window toast and the desktop toast.
/// </summary>
internal static class StatusDisc
{
    public static int Color(ToastKind kind, Palette p) => kind switch
    {
        ToastKind.Error => p.Destructive,
        ToastKind.Info => p.Muted,
        _ => p.Accent,
    };

    /// <summary>Draws the disc in <paramref name="r"/> (device pixels of <paramref name="dc"/>).</summary>
    public static void Paint(nint dc, RECT r, ToastKind kind, Palette p, uint dpi)
    {
        Gdi.Ellipse(dc, r, Color(kind, p), null);
        int size = r.Right - r.Left;
        int stroke = Math.Max(1, (int)Math.Round(1.5 * dpi / 96.0));
        int X(double u) => r.Left + (int)Math.Round(u * size / 16);
        int Y(double u) => r.Top + (int)Math.Round(u * size / 16);
        const int ink = 0xFFFFFF;
        switch (kind)
        {
            case ToastKind.Error:
                Gdi.Line(dc, X(5.5), Y(5.5), X(10.5), Y(10.5), ink, stroke);
                Gdi.Line(dc, X(10.5), Y(5.5), X(5.5), Y(10.5), ink, stroke);
                break;
            case ToastKind.Info:
                Gdi.Line(dc, X(8), Y(7.5), X(8), Y(11.5), ink, stroke);
                Gdi.Line(dc, X(8), Y(4.8), X(8), Y(4.9), ink, stroke + 1);
                break;
            default:
                Gdi.Line(dc, X(4.8), Y(8.4), X(7), Y(10.6), ink, stroke);
                Gdi.Line(dc, X(7), Y(10.6), X(11.2), Y(5.6), ink, stroke);
                break;
        }
    }

    /// <summary>Draws the disc on a Settings canvas at the local rect <paramref name="r"/>.</summary>
    public static void Paint(Canvas c, RECT r, ToastKind kind) => Paint(c.Dc, c.ToWindow(r), kind, c.Theme.P, c.Fonts.Dpi);
}
