using System.Runtime.InteropServices;
using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>A top-down 32-bit DIB section the color picker draws its wheel and luminance bar into. Free it with <see cref="Dispose"/>.</summary>
internal sealed unsafe class PickerBitmap : IDisposable
{
    private nint _bitmap;
    private readonly uint* _bits;

    private PickerBitmap(nint bitmap, uint* bits, int width, int height)
    {
        _bitmap = bitmap;
        _bits = bits;
        Width = width;
        Height = height;
    }

    public int Width { get; }
    public int Height { get; }

    public static PickerBitmap Create(int width, int height)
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
        nint bitmap = CreateDIBSection(0, &info, DIB_RGB_COLORS, &bits, 0, 0);
        if (bitmap == 0 || bits is null)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return new PickerBitmap(bitmap, (uint*)bits, width, height);
    }

    private void Set(int x, int y, int rgb) => _bits[y * Width + x] = 0xFF000000u | (uint)rgb;

    /// <summary>Copies the bitmap to (<paramref name="x"/>, <paramref name="y"/>) of <paramref name="dc"/>.</summary>
    public void Blit(nint dc, int x, int y)
    {
        if (_bitmap == 0)
            return;
        nint mem = CreateCompatibleDC(dc);
        nint old = SelectObject(mem, _bitmap);
        BitBlt(dc, x, y, Width, Height, mem, 0, 0, SRCCOPY);
        SelectObject(mem, old);
        DeleteDC(mem);
    }

    public void Dispose()
    {
        if (_bitmap != 0)
        {
            DeleteObject(_bitmap);
            _bitmap = 0;
        }
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    /// <summary>
    /// The hue/saturation disc of #palWheel: hue is the angle clockwise from the top, saturation the radius, with the
    /// CSS overlay (white center fading out, darker rim) on top. The edge is anti-aliased over <paramref name="panel"/>
    /// and carries a <paramref name="borderWidth"/> ring in <paramref name="border"/>.
    /// </summary>
    public void RenderWheel(int panel, int border, int borderWidth)
    {
        double radius = Width / 2.0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                double dx = x + 0.5 - radius, dy = y + 0.5 - radius;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double outer = Clamp01(radius - dist);
                if (outer <= 0)
                {
                    Set(x, y, panel);
                    continue;
                }
                double hue = Math.Atan2(dy, dx) * 180 / Math.PI + 90;
                double t = Math.Min(1, dist / radius);
                int color = ColorMath.FromHsl(hue, 1, 0.5);
                if (t <= 0.22)
                    color = Gdi.Blend(color, 0xFFFFFF, 1 - t / 0.22 * 0.45);
                else if (t <= 0.72)
                    color = Gdi.Blend(color, 0xFFFFFF, 0.55 * (1 - (t - 0.22) / 0.5));
                else
                    color = Gdi.Blend(color, 0x000000, 0.6 * (t - 0.72) / 0.28);
                double inner = Clamp01(radius - borderWidth - dist);
                color = Gdi.Blend(border, color, inner);
                Set(x, y, Gdi.Blend(panel, color, outer));
            }
        }
    }

    /// <summary>The luminance bar: white at the top, the pure hue in the middle, black at the bottom, as a bordered capsule.</summary>
    public void RenderLuminance(double hue, int panel, int border, int borderWidth)
    {
        double radius = Width / 2.0;
        for (int y = 0; y < Height; y++)
        {
            int color = ColorMath.FromHsl(hue, 1, 1 - (y + 0.5) / Height);
            double cy = Math.Clamp(y + 0.5, radius, Height - radius);
            for (int x = 0; x < Width; x++)
            {
                double dx = x + 0.5 - radius, dy = y + 0.5 - cy;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double outer = Clamp01(radius - dist);
                double inner = Clamp01(radius - borderWidth - dist);
                Set(x, y, Gdi.Blend(panel, Gdi.Blend(border, color, inner), outer));
            }
        }
    }
}
