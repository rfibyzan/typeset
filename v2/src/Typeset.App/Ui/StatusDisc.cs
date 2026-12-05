using Typeset.App.Ui.Settings;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>
/// The toast's status mark: an antialiased disc (success, destructive or muted-foreground) with a white check, cross or "i".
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
    public static void Paint(nint dc, RECT r, ToastKind kind, Palette p)
    {
        Gdi.Glyph(dc, Glyphs.Disc, r, Color(kind, p));
        Glyph mark = kind switch
        {
            ToastKind.Error => Glyphs.Cross,
            ToastKind.Info => Glyphs.Info,
            _ => Glyphs.Check,
        };
        Gdi.Glyph(dc, mark, r, 0xFFFFFF);
    }

    /// <summary>Draws the disc on a Settings canvas at the local rect <paramref name="r"/>.</summary>
    public static void Paint(Canvas c, RECT r, ToastKind kind) => Paint(c.Dc, c.ToWindow(r), kind, c.Theme.P);
}
