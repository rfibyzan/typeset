using System.Globalization;

namespace Typeset.Core.Editing;

/// <summary>Value lists and step rules behind the Settings window's +/- steppers. Mirrors stepField and stepCapField in ui/index.html.</summary>
public static class FieldSteps
{
    public static IReadOnlyList<string> BodySizes { get; } = ["9", "10", "11", "12", "14", "16", "18", "20"];
    public static IReadOnlyList<string> CaptionSizes { get; } = ["9", "10", "11", "12"];
    public static IReadOnlyList<string> HeadingSizes { get; } = ["10", "11", "12", "13", "14", "16", "18", "20"];
    public static IReadOnlyList<string> Spacings { get; } = ["1.0", "1.15", "1.5", "2.0"];
    public static IReadOnlyList<string> Aligns { get; } = ["Left", "Center", "Right", "Justify"];

    /// <summary>Moves <paramref name="current"/> one step through <paramref name="list"/>, clamped to its ends. A value not in the list starts from <paramref name="fallback"/>.</summary>
    public static string StepSize(string current, int dir, IReadOnlyList<string> list, string fallback)
    {
        int idx = IndexOf(list, current);
        if (idx < 0) idx = IndexOf(list, fallback);
        idx = Math.Clamp(idx + dir, 0, list.Count - 1);
        return list[idx];
    }

    /// <summary>Adds <paramref name="dir"/> points to a before/after value, clamped to 0..72. Unparseable input counts as 0.</summary>
    public static string StepPoints(string current, int dir)
    {
        double v = double.TryParse(current, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0;
        v = Math.Clamp(v + dir, 0, 72);
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Toggles bold ('b') or italic ('i') in a style value of none, b, i or bi. An empty result becomes "none".</summary>
    public static string ToggleStyle(string style, char which)
    {
        bool hasB = style.Contains('b');
        bool hasI = style.Contains('i');
        if (which == 'b') hasB = !hasB;
        else hasI = !hasI;
        string result = (hasB ? "b" : "") + (hasI ? "i" : "");
        return result.Length == 0 ? "none" : result;
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == value) return i;
        }
        return -1;
    }
}
