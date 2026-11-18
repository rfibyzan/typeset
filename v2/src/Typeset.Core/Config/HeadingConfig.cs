using System.Text.RegularExpressions;

namespace Typeset.Core;

/// <summary>Port of 1.0.17 ParseHeadingConfig. Bad or missing input yields defaults with an empty Use set.</summary>
public sealed record HeadingConfig(string Font, string Size, string Style, string Color, string Align,
    string Spacing, string Before, string After, IReadOnlySet<string> Use)
{
    private static readonly string[] Keys = ["font", "size", "style", "color", "align", "spacing", "before", "after"];

    public static HeadingConfig Parse(string raw)
    {
        var v = new string[] { "Times New Roman", "12", "b", "#000000", "Left", "1.0", "0", "0" };
        var use = new HashSet<string>();
        HeadingConfig Build() => new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], use);

        if (raw == "") return Build();
        var d = raw.Split('|');
        if (d.Length < 9 || !Regex.IsMatch(d[8].Trim(), "^[01]{8}$")) return Build();
        string fl = d[8].Trim();
        for (int i = 0; i < 8; i++)
        {
            string t = d[i].Trim();
            if (t != "") v[i] = t;
            if (fl[i] == '1') use.Add(Keys[i]);
        }
        return Build();
    }
}
