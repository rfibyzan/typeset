using System.Runtime.InteropServices;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>The installed font families, as the font list shows them.</summary>
internal static unsafe class FontCatalog
{
    // The enumeration callback is a plain function pointer; it fills these on the UI thread.
    private static List<string>? s_collect;
    private static HashSet<string>? s_seen;

    /// <summary>Every family name once (case-insensitive), without the vertical "@" duplicates, sorted.</summary>
    public static List<string> Enumerate()
    {
        s_collect = [];
        s_seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        nint dc = GetDC(0);
        try
        {
            LOGFONTW filter = default;
            filter.lfCharSet = (byte)DEFAULT_CHARSET;
            EnumFontFamiliesExW(dc, &filter, &Callback, 0, 0);
            List<string> names = s_collect;
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }
        finally
        {
            ReleaseDC(0, dc);
            s_collect = null;
            s_seen = null;
        }
    }

    [UnmanagedCallersOnly]
    private static int Callback(ENUMLOGFONTEXW* font, nint metric, uint fontType, nint lParam)
    {
        try
        {
            string name = new((char*)font->elfLogFont.lfFaceName);
            if (name.Length > 0 && name[0] != '@' && s_seen!.Add(name))
                s_collect!.Add(name);
            return 1;
        }
        catch
        {
            // An exception must not cross the native frame; stop the enumeration instead.
            return 0;
        }
    }
}
