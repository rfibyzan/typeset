using Typeset.Core.Drawing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui;

/// <summary>GDI drawing helpers shared by the popup and the Settings window. Colors are 0xRRGGBB.</summary>
internal static unsafe class Gdi
{
    /// <summary>Mixes <paramref name="tint"/> over <paramref name="background"/> at <paramref name="alpha"/> (0..1).</summary>
    public static int Blend(int background, int tint, double alpha)
    {
        static int Channel(int bg, int fg, int shift, double a) =>
            (int)Math.Round(((bg >> shift) & 0xFF) * (1 - a) + ((fg >> shift) & 0xFF) * a) << shift;
        return Channel(background, tint, 16, alpha) | Channel(background, tint, 8, alpha) | Channel(background, tint, 0, alpha);
    }

    public static void Fill(nint dc, RECT rect, int rgb)
    {
        nint brush = CreateSolidBrush(Palette.ToColorRef(rgb));
        FillRect(dc, &rect, brush);
        DeleteObject(brush);
    }

    /// <summary>A rounded rectangle. <paramref name="radius"/> is passed to RoundRect as the corner ellipse size.</summary>
    public static void RoundBox(nint dc, RECT rect, int fill, int? border, int radius)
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

    public static void DrawText(nint dc, nint font, int rgb, string text, RECT rect, uint align)
    {
        SelectObject(dc, font);
        SetTextColor(dc, Palette.ToColorRef(rgb));
        fixed (char* p = text)
            DrawTextW(dc, p, text.Length, &rect, align | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
    }

    public static SIZE Measure(nint dc, nint font, string text)
    {
        SIZE size = default;
        SelectObject(dc, font);
        fixed (char* p = text)
            GetTextExtentPoint32W(dc, p, text.Length, &size);
        return size;
    }

    /// <summary>A line with round caps, <paramref name="width"/> device pixels thick.</summary>
    public static void Line(nint dc, int x1, int y1, int x2, int y2, int rgb, int width)
    {
        nint pen = GeometricPen(rgb, width);
        nint old = SelectObject(dc, pen);
        MoveToEx(dc, x1, y1, null);
        LineTo(dc, x2, y2);
        SelectObject(dc, old);
        DeleteObject(pen);
    }

    /// <summary>An ellipse inside <paramref name="rect"/>: filled when <paramref name="fill"/> is set, outlined when <paramref name="border"/> is.</summary>
    public static void Ellipse(nint dc, RECT rect, int? fill, int? border, int borderWidth = 1)
    {
        nint brush = fill is { } f ? CreateSolidBrush(Palette.ToColorRef(f)) : 0;
        nint pen = border is { } b ? GeometricPen(b, borderWidth) : 0;
        nint oldBrush = SelectObject(dc, brush != 0 ? brush : GetStockObject(NULL_BRUSH));
        nint oldPen = SelectObject(dc, pen != 0 ? pen : GetStockObject(NULL_PEN));
        int grow = pen != 0 ? 0 : 1;
        NativeEllipse(dc, rect.Left, rect.Top, rect.Right + grow, rect.Bottom + grow);
        SelectObject(dc, oldPen);
        SelectObject(dc, oldBrush);
        if (pen != 0)
            DeleteObject(pen);
        if (brush != 0)
            DeleteObject(brush);
    }

    /// <summary>A filled polygon without an outline.</summary>
    public static void Polygon(nint dc, ReadOnlySpan<POINT> points, int rgb)
    {
        nint brush = CreateSolidBrush(Palette.ToColorRef(rgb));
        nint oldBrush = SelectObject(dc, brush);
        nint oldPen = SelectObject(dc, GetStockObject(NULL_PEN));
        fixed (POINT* p = points)
            NativePolygon(dc, p, points.Length);
        SelectObject(dc, oldPen);
        SelectObject(dc, oldBrush);
        DeleteObject(brush);
    }

    private const int GlyphSupersample = 4;
    private static readonly Dictionary<(Glyph, int, int), byte[]> s_glyphMasks = [];

    /// <summary>
    /// Draws <paramref name="glyph"/> fitted and centered in <paramref name="box"/> in one color, antialiased: GDI
    /// paths have no antialiasing, so the coverage is rendered 4× larger, averaged down and mixed over what is there.
    /// </summary>
    public static void Glyph(nint dc, Glyph glyph, RECT box, int rgb)
    {
        int width = box.Right - box.Left, height = box.Bottom - box.Top;
        if (width <= 0 || height <= 0)
            return;
        if (!s_glyphMasks.TryGetValue((glyph, width, height), out byte[]? mask))
        {
            mask = RenderGlyphMask(dc, glyph, width, height);
            s_glyphMasks[(glyph, width, height)] = mask;
        }

        using var target = Dib.Create(dc, width, height);
        if (target is null)
            return;
        nint mem = CreateCompatibleDC(dc);
        nint old = SelectObject(mem, target.Bitmap);
        BitBlt(mem, 0, 0, width, height, dc, box.Left, box.Top, SRCCOPY);
        for (int i = 0; i < mask.Length; i++)
            target.Bits[i] = Coverage.Blend(target.Bits[i], rgb, mask[i]);
        BitBlt(dc, box.Left, box.Top, width, height, mem, 0, 0, SRCCOPY);
        SelectObject(mem, old);
        DeleteDC(mem);
    }

    private static byte[] RenderGlyphMask(nint dc, Glyph glyph, int width, int height)
    {
        const int k = GlyphSupersample;
        using var big = Dib.Create(dc, width * k, height * k);
        if (big is null)
            return new byte[width * height];
        nint mem = CreateCompatibleDC(dc);
        nint old = SelectObject(mem, big.Bitmap);
        SetPolyFillMode(mem, WINDING);
        var (scale, offsetX, offsetY) = SvgPath.Fit(width, height, glyph.Width, glyph.Height);
        int X(double x) => (int)Math.Round((offsetX + x * scale) * k);
        int Y(double y) => (int)Math.Round((offsetY + y * scale) * k);

        POINT* points = stackalloc POINT[3];
        foreach (GlyphPart part in glyph.Parts)
        {
            BeginPath(mem);
            foreach (SvgSegment s in part.Path)
            {
                switch (s.Op)
                {
                    case SvgOp.Move:
                        MoveToEx(mem, X(s.X), Y(s.Y), null);
                        break;
                    case SvgOp.Line:
                        LineTo(mem, X(s.X), Y(s.Y));
                        break;
                    case SvgOp.Cubic:
                        points[0] = new POINT { X = X(s.X1), Y = Y(s.Y1) };
                        points[1] = new POINT { X = X(s.X2), Y = Y(s.Y2) };
                        points[2] = new POINT { X = X(s.X), Y = Y(s.Y) };
                        PolyBezierTo(mem, points, 3);
                        break;
                    default:
                        CloseFigure(mem);
                        break;
                }
            }
            EndPath(mem);
            if (part.StrokeWidth > 0)
            {
                nint pen = GeometricPen(0xFFFFFF, (int)Math.Round(part.StrokeWidth * scale * k));
                nint oldPen = SelectObject(mem, pen);
                StrokePath(mem);
                SelectObject(mem, oldPen);
                DeleteObject(pen);
            }
            else
            {
                nint brush = CreateSolidBrush(0xFFFFFF);
                nint oldBrush = SelectObject(mem, brush);
                nint oldPen = SelectObject(mem, GetStockObject(NULL_PEN));
                FillPath(mem);
                SelectObject(mem, oldPen);
                SelectObject(mem, oldBrush);
                DeleteObject(brush);
            }
        }
        SelectObject(mem, old);
        DeleteDC(mem);
        return Coverage.Downsample(new ReadOnlySpan<uint>(big.Bits, width * k * height * k), width, height, k);
    }

    /// <summary>A top-down 32-bit DIB section, 0x00RRGGBB pixels, zeroed on creation.</summary>
    private sealed class Dib : IDisposable
    {
        private Dib(nint bitmap, uint* bits)
        {
            Bitmap = bitmap;
            Bits = bits;
        }

        public nint Bitmap { get; private set; }
        public uint* Bits { get; }

        public static Dib? Create(nint dc, int width, int height)
        {
            BITMAPINFOHEADER info = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = BI_RGB,
            };
            void* bits;
            nint bitmap = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &bits, 0, 0);
            return bitmap == 0 || bits is null ? null : new Dib(bitmap, (uint*)bits);
        }

        public void Dispose()
        {
            if (Bitmap != 0)
                DeleteObject(Bitmap);
            Bitmap = 0;
        }
    }

    private static nint GeometricPen(int rgb, int width)
    {
        LOGBRUSH brush = new() { lbStyle = BS_SOLID, lbColor = Palette.ToColorRef(rgb) };
        return ExtCreatePen(PS_GEOMETRIC | PS_ENDCAP_ROUND | PS_JOIN_ROUND, (uint)Math.Max(1, width), &brush, 0, null);
    }
}
