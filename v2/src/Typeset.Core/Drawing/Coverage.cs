namespace Typeset.Core.Drawing;

/// <summary>
/// Antialiasing for GDI paths, which GDI fills without it: a shape is filled white on black at <c>k</c> times the
/// size, each k×k block is averaged into a coverage value, and the ink is mixed over the destination by that value.
/// Pixels are DIB pixels, 0x00RRGGBB.
/// </summary>
public static class Coverage
{
    /// <summary>Coverage (0..255) of a <paramref name="width"/>×<paramref name="height"/> image from a white-on-black source k times larger, read from the green channel.</summary>
    public static byte[] Downsample(ReadOnlySpan<uint> source, int width, int height, int k)
    {
        var result = new byte[width * height];
        int sourceWidth = width * k;
        int n = k * k;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sum = 0;
                for (int dy = 0; dy < k; dy++)
                {
                    int row = (y * k + dy) * sourceWidth + x * k;
                    for (int dx = 0; dx < k; dx++)
                        sum += (int)((source[row + dx] >> 8) & 0xFF);
                }
                result[y * width + x] = (byte)((sum + n / 2) / n);
            }
        }
        return result;
    }

    /// <summary><paramref name="ink"/> (0xRRGGBB) over <paramref name="destination"/> at <paramref name="coverage"/>/255.</summary>
    public static uint Blend(uint destination, int ink, byte coverage)
    {
        if (coverage == 0)
            return destination;
        int a = coverage;
        uint Channel(int shift)
        {
            int d = (int)(destination >> shift) & 0xFF, i = (ink >> shift) & 0xFF;
            return (uint)((d * (255 - a) + i * a + 127) / 255) << shift;
        }
        return Channel(16) | Channel(8) | Channel(0);
    }
}
