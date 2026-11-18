using System.Globalization;

namespace Typeset.Core;

public static class WordColor
{
    /// <summary>"#RRGGBB" to Word's BGR integer. 0 on anything that is not 6 hex digits (port of HexToWordColor).</summary>
    public static int FromHex(string hex)
    {
        hex = hex.Replace("#", "").Replace("\"", "").Trim();
        if (hex.Length != 6) return 0;
        if (!int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)) return 0;
        int r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
        return r | (g << 8) | (b << 16);
    }
}
