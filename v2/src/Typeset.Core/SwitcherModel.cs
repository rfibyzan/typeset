namespace Typeset.Core;

public sealed record SwitcherRow(string Name, char? Key, bool IsActive, DateTime? LastUsed);

/// <summary>Row model for the preset popup: letter-assigned presets first, then the rest A-Z.</summary>
public static class SwitcherModel
{
    public static IReadOnlyList<SwitcherRow> Build(IReadOnlyList<string> names, IReadOnlyDictionary<string, char> keys,
        string active, IReadOnlyDictionary<string, DateTime> lastUsed, string filter)
    {
        var lettered = new SwitcherRow?[PresetKeys.Order.Length];
        var rest = new List<SwitcherRow>();

        foreach (var name in names)
        {
            if (!string.IsNullOrEmpty(filter) && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            char? key = keys.TryGetValue(name, out var k) ? char.ToUpperInvariant(k) : null;
            DateTime? used = lastUsed.TryGetValue(name, out var t) ? t : null;
            bool isActive = string.Equals(name, active, StringComparison.OrdinalIgnoreCase);
            var row = new SwitcherRow(name, key, isActive, used);

            int slot = key is { } kc ? PresetKeys.Order.IndexOf(kc) : -1;
            if (slot >= 0 && lettered[slot] is null) lettered[slot] = row;
            else rest.Add(row with { Key = slot >= 0 ? null : key });
        }

        rest.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        var result = new List<SwitcherRow>(names.Count);
        foreach (var r in lettered)
            if (r is not null) result.Add(r);
        result.AddRange(rest);
        return result;
    }

    public static string? NameForKey(IReadOnlyList<SwitcherRow> rows, char key)
    {
        foreach (var r in rows)
            if (r.Key is { } k && char.ToUpperInvariant(k) == char.ToUpperInvariant(key))
                return r.Name;
        return null;
    }

    public static string RelativeTime(DateTime then, DateTime now)
    {
        var diff = now - then;
        if (diff < TimeSpan.Zero) diff = TimeSpan.Zero;
        long mins = (long)diff.TotalMinutes;
        if (mins < 1) return "just now";
        if (mins < 60) return mins + " min ago";
        long hrs = mins / 60;
        if (hrs < 24) return hrs + " hr ago";
        long days = hrs / 24;
        if (days == 1) return "yesterday";
        if (days < 7) return days + " days ago";
        if (days < 30) return days / 7 + " wk ago";
        return days / 30 + " mo ago";
    }
}
