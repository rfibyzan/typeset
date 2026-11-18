using Typeset.Core;

namespace Typeset.Core.Tests;

public class SwitcherModelTests
{
    private static readonly string[] Names = ["Zeta", "Kode", "Alpha", "Kode Sisipan", "Beta"];

    private static Dictionary<string, char> Keys() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kode"] = 'S', ["Kode Sisipan"] = 'A', ["Beta"] = 'D',
    };

    private static IReadOnlyList<SwitcherRow> Rows(string filter = "") =>
        SwitcherModel.Build(Names, Keys(), "kode", new Dictionary<string, DateTime>(), filter);

    [Fact]
    public void Build_orders_lettered_first_then_alpha()
    {
        var names = new List<string>();
        foreach (var r in Rows()) names.Add(r.Name);
        Assert.Equal(["Kode Sisipan", "Kode", "Beta", "Alpha", "Zeta"], names);
    }

    [Fact]
    public void Build_marks_active_case_insensitive()
    {
        var rows = Rows();
        foreach (var r in rows) Assert.Equal(r.Name == "Kode", r.IsActive);
    }

    [Fact]
    public void Build_filter_keeps_letters()
    {
        var rows = SwitcherModel.Build(Names, Keys(), "", new Dictionary<string, DateTime>(), "kode");
        Assert.Equal(2, rows.Count);
        Assert.Equal("Kode Sisipan", rows[0].Name);
        Assert.Equal('A', rows[0].Key);
        Assert.Equal("Kode", rows[1].Name);
        Assert.Equal('S', rows[1].Key);
    }

    [Fact]
    public void Build_carries_last_used()
    {
        var t = new DateTime(2026, 1, 2, 3, 4, 5);
        var lu = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase) { ["Kode"] = t };
        var rows = SwitcherModel.Build(Names, Keys(), "", lu, "");
        Assert.Equal(t, rows[1].LastUsed);
        Assert.Null(rows[0].LastUsed);
    }

    [Fact]
    public void NameForKey_case_insensitive_and_missing()
    {
        var rows = Rows();
        Assert.Equal("Kode", SwitcherModel.NameForKey(rows, 's'));
        Assert.Equal("Kode", SwitcherModel.NameForKey(rows, 'S'));
        Assert.Null(SwitcherModel.NameForKey(rows, 'Q'));
    }

    [Theory]
    [InlineData(-5, "just now")]
    [InlineData(30, "just now")]
    [InlineData(5 * 60, "5 min ago")]
    [InlineData(3 * 3600, "3 hr ago")]
    [InlineData(30 * 3600, "yesterday")]
    [InlineData(4 * 86400, "4 days ago")]
    [InlineData(15 * 86400, "2 wk ago")]
    [InlineData(95 * 86400, "3 mo ago")]
    public void RelativeTime_matches_js(int secondsAgo, string expected)
    {
        var now = new DateTime(2026, 11, 18, 12, 0, 0);
        Assert.Equal(expected, SwitcherModel.RelativeTime(now.AddSeconds(-secondsAgo), now));
    }
}
