namespace Typeset.Core.Editing;

/// <summary>Hex and HSL conversion for the Settings color picker. Mirrors hexToHsl and hslToHex in ui/index.html.</summary>
public static class ColorMath
{
    public static IReadOnlyList<string> Swatches { get; } =
    [
        "#000000", "#52525b", "#1e3a5f", "#0a9b6c", "#d70015", "#2563eb",
        "#ffffff", "#a1a1aa", "#f5c518", "#7c3aed", "#ea580c", "#0e7490",
    ];

    /// <summary>Parses #RRGGBB or RRGGBB (either case). Shorthand and other lengths are rejected.</summary>
    public static bool TryParseHex(string text, out int rgb)
    {
        rgb = 0;
        string digits = text.StartsWith('#') ? text[1..] : text;
        if (digits.Length != 6) return false;
        foreach (char c in digits)
        {
            if (!Uri.IsHexDigit(c)) return false;
        }
        rgb = Convert.ToInt32(digits, 16);
        return true;
    }

    /// <summary>Formats as lowercase #rrggbb.</summary>
    public static string ToHex(int rgb) => "#" + rgb.ToString("x6");

    /// <summary>Returns hue in degrees (0..360), saturation and lightness in 0..1.</summary>
    public static (double H, double S, double L) ToHsl(int rgb)
    {
        double r = ((rgb >> 16) & 0xFF) / 255.0;
        double g = ((rgb >> 8) & 0xFF) / 255.0;
        double b = (rgb & 0xFF) / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double h = 0, s = 0, l = (max + min) / 2;
        if (max != min)
        {
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
        }
        return (h, s, l);
    }

    /// <summary>Converts hue in degrees, saturation and lightness in 0..1 to packed RGB. Each channel is rounded to the nearest integer.</summary>
    public static int FromHsl(double h, double s, double l)
    {
        double hue = ((h % 360) + 360) % 360;
        double a = s * Math.Min(l, 1 - l);
        int r = Channel(0, hue, l, a);
        int g = Channel(8, hue, l, a);
        int b = Channel(4, hue, l, a);
        return (r << 16) | (g << 8) | b;
    }

    private static int Channel(double n, double hue, double l, double a)
    {
        double k = (n + hue / 30) % 12;
        double c = l - a * Math.Max(Math.Min(Math.Min(k - 3, 9 - k), 1), -1);
        return (int)Math.Round(255 * c, MidpointRounding.AwayFromZero);
    }
}
