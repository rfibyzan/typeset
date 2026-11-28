namespace Typeset.Core.Update;

public static class AppVersion
{
    public const string Current = "2.0.0-dev";

    // Ports cmpVer from the 1.0.x UI: dotted parts, leading digits of each, missing parts are 0.
    public static int Compare(string a, string b)
    {
        var pa = (a ?? "").Split('.');
        var pb = (b ?? "").Split('.');
        var n = Math.Max(pa.Length, pb.Length);
        for (var i = 0; i < n; i++)
        {
            var va = i < pa.Length ? LeadingInt(pa[i]) : 0;
            var vb = i < pb.Length ? LeadingInt(pb[i]) : 0;
            if (va != vb) return va > vb ? 1 : -1;
        }
        return 0;
    }

    private static long LeadingInt(string part)
    {
        long v = 0;
        foreach (var c in part.Trim())
        {
            if (c < '0' || c > '9') break;
            v = v * 10 + (c - '0');
            if (v > int.MaxValue) return int.MaxValue;
        }
        return v;
    }
}
