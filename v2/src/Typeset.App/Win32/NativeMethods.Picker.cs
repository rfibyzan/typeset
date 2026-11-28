using System.Runtime.InteropServices;

namespace Typeset.App.Win32;

/// <summary>Entry points for the font list and the color picker: font enumeration, DIB sections, GetPixel, capture messages.</summary>
internal static unsafe partial class NativeMethods
{
    public const nint IDC_CROSS = 32515;
    public const uint WM_CAPTURECHANGED = 0x0215;
    public const uint EM_LIMITTEXT = 0x00C5;
    public const uint DIB_RGB_COLORS = 0;
    public const uint BI_RGB = 0;
    public const uint GR_GDIOBJECTS = 0;
    public const uint CLR_INVALID = 0xFFFFFFFF;

    [StructLayout(LayoutKind.Sequential)]
    public struct LOGFONTW
    {
        public int lfHeight;
        public int lfWidth;
        public int lfEscapement;
        public int lfOrientation;
        public int lfWeight;
        public byte lfItalic;
        public byte lfUnderline;
        public byte lfStrikeOut;
        public byte lfCharSet;
        public byte lfOutPrecision;
        public byte lfClipPrecision;
        public byte lfQuality;
        public byte lfPitchAndFamily;
        public fixed char lfFaceName[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ENUMLOGFONTEXW
    {
        public LOGFONTW elfLogFont;
        public fixed char elfFullName[64];
        public fixed char elfStyle[32];
        public fixed char elfScript[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [LibraryImport("gdi32.dll")]
    public static partial int EnumFontFamiliesExW(nint dc, LOGFONTW* filter, delegate* unmanaged<ENUMLOGFONTEXW*, nint, uint, nint, int> proc, nint lParam, uint flags);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateDIBSection(nint dc, BITMAPINFOHEADER* info, uint usage, void** bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    public static partial uint GetPixel(nint dc, int x, int y);

    [LibraryImport("user32.dll")]
    public static partial int ClientToScreen(nint hwnd, POINT* point);

    [LibraryImport("user32.dll")]
    public static partial uint GetGuiResources(nint process, uint flags);
}
