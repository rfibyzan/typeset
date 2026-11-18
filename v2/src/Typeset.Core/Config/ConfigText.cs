namespace Typeset.Core;

/// <summary>Plain string checks used instead of Regex to keep the NativeAOT image small.</summary>
internal static class ConfigText
{
    public static bool IsBits(string s, int n)
    {
        if (s.Length != n) return false;
        foreach (char c in s) if (c != '0' && c != '1') return false;
        return true;
    }

    public static bool IsAlign(string s) =>
        s.Equals("Left", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("Center", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("Right", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("Justify", StringComparison.OrdinalIgnoreCase);
}
