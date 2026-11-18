using System.Text.RegularExpressions;

namespace Typeset.Core;

/// <summary>Port of 1.0.17 ParsePresetConfig. Numeric fields stay strings; validation happens at apply time.</summary>
public sealed record PresetConfig(string Font, string Size, string Spacing, string Before, string After,
    string Color, string Align, string Style, IReadOnlySet<string> Use)
{
    private static readonly string[] FlagKeys = ["font", "size", "style", "color", "spacing", "align", "before", "after"];

    public static PresetConfig? Parse(string raw)
    {
        if (raw == "") return null;
        var d = raw.Split('|');
        if (d.Length < 7) return null;

        string font = "Times New Roman", size = "12", spacing = "1.5", before = "0", after = "0",
            color = "#000000", align = "Left", style = "none";
        var use = new HashSet<string>(FlagKeys);
        string T(int i) => d[i - 1].Trim();

        if (d.Length >= 9)
        {
            font = T(1); size = T(2); spacing = T(3); before = T(4); after = T(5);
            color = T(6) != "" ? T(6) : "#000000";
            align = T(7) != "" ? T(7) : "Left";
            string fl = T(8);
            for (int i = 0; i < 8; i++)
            {
                if (fl.Length > i)
                {
                    if (fl[i] == '1') use.Add(FlagKeys[i]); else use.Remove(FlagKeys[i]);
                }
            }
            string st = T(9).ToLowerInvariant();
            style = st is "b" or "i" or "bi" ? st : "none";
        }
        else if (d.Length >= 8)
        {
            font = T(1); size = T(2); spacing = T(5); before = T(6); after = T(7);
            color = T(8) != "" ? T(8) : "#000000";
            align = "Left";
        }
        else
        {
            if (T(6).StartsWith('#') || Regex.IsMatch(d[6], "^(Left|Center|Right|Justify)$", RegexOptions.IgnoreCase))
            {
                font = T(1); size = T(2); spacing = T(3); before = T(4); after = T(5);
                color = T(6) != "" ? T(6) : "#000000";
                align = T(7) != "" ? T(7) : "Left";
            }
            else
            {
                font = T(1); size = T(2); spacing = T(5); before = T(6); after = T(7);
                color = "#000000";
                align = "Left";
            }
        }
        return new PresetConfig(font, size, spacing, before, after, color, align, style, use);
    }
}
