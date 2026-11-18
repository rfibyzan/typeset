using System.Text.RegularExpressions;

namespace Typeset.Core;

public enum CaptionKind { Table, Figure }

/// <summary>Port of 1.0.17 ParseCaptionConfig. Branch order matters: 8-flag, 7-flag, 6-flag, legacy &gt;=7, legacy &gt;=6.</summary>
public sealed record CaptionConfig(string Font, string Size, string Align, string Before, string After,
    string Color, string Spacing, string Style, IReadOnlySet<string> Use)
{
    private static readonly string[] Keys8 = ["font", "size", "color", "align", "before", "after", "spacing", "style"];

    public static CaptionConfig Parse(string raw, string defaultAlign)
    {
        string font = "Times New Roman", size = "10", align = defaultAlign, before = "0", after = "0",
            color = "#000000", spacing = "1.0", style = "none";
        var use = new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing" };
        CaptionConfig Build() => new(font, size, align, before, after, color, spacing, style, use);

        if (raw == "") return Build();
        var d = raw.Split('|');
        string T(int i) => d[i - 1].Trim();

        void Common()
        {
            font = T(1); size = T(2); align = T(3); before = T(4); after = T(5);
            if (T(6) != "") color = T(6);
        }
        void Flags(string fl, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (fl.Length > i)
                {
                    if (fl[i] == '1') use.Add(Keys8[i]); else use.Remove(Keys8[i]);
                }
            }
        }

        if (d.Length >= 9 && Regex.IsMatch(T(7), "^[01]{8}$"))
        {
            Common();
            Flags(T(7), 8);
            if (T(8) != "") spacing = T(8);
            string st = T(9).ToLowerInvariant();
            style = st is "b" or "i" or "bi" ? st : "none";
            return Build();
        }
        if (d.Length >= 8 && Regex.IsMatch(T(7), "^[01]{7}$"))
        {
            Common();
            Flags(T(7), 7);
            if (T(8) != "") spacing = T(8);
            return Build();
        }
        if (d.Length >= 7 && Regex.IsMatch(T(7), "^[01]{6}$"))
        {
            Common();
            Flags(T(7), 6);
            return Build();
        }
        if (d.Length >= 7)
        {
            font = T(1); size = T(2); align = T(5); before = T(6); after = T(7);
            if (d.Length >= 8 && T(8) != "") color = T(8);
            return Build();
        }
        if (d.Length >= 6)
        {
            Common();
            return Build();
        }
        return Build();
    }
}
