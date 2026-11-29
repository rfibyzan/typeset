using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>GDI font helpers shared by the toast and the popup.</summary>
internal static unsafe class Fonts
{
    public static nint FromPoints(int points, int weight, string face, uint dpi) =>
        FromPixels((int)Math.Round(points * dpi / 72.0), weight, face);

    /// <summary>A font whose character height is <paramref name="pixels"/> device pixels.</summary>
    public static nint FromPixels(int pixels, int weight, string face, bool italic = false, bool underline = false) =>
        CreateFontW(-pixels, 0, 0, 0, weight, italic ? 1u : 0u, underline ? 1u : 0u, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, face);

    /// <summary>GDI substitutes a missing face silently, so ask the DC which face it actually selected.</summary>
    public static bool IsInstalled(string face)
    {
        nint font = FromPixels(12, FW_NORMAL, face);
        nint dc = GetDC(0);
        nint old = SelectObject(dc, font);
        char* buffer = stackalloc char[64];
        int length = GetTextFaceW(dc, 64, buffer);
        SelectObject(dc, old);
        ReleaseDC(0, dc);
        DeleteObject(font);
        return length > 0 && new string(buffer).Equals(face, StringComparison.OrdinalIgnoreCase);
    }
}
