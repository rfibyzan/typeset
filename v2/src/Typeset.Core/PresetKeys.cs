namespace Typeset.Core;

/// <summary>Fixed popup letter per preset. A stored letter is never reassigned while its preset exists.</summary>
public static class PresetKeys
{
    public const string Order = "ASDFGQWERTXCVB";

    public static IReadOnlyDictionary<string, char> Resolve(IReadOnlyList<string> presetNames,
        IReadOnlyDictionary<string, char> stored, out IReadOnlyList<KeyValuePair<string, char>> added)
    {
        var result = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<char>();
        foreach (var name in presetNames)
        {
            if (!stored.TryGetValue(name, out var c)) continue;
            c = char.ToUpperInvariant(c);
            if (Order.Contains(c) && used.Add(c)) result[name] = c;
        }

        var addedList = new List<KeyValuePair<string, char>>();
        foreach (var name in presetNames)
        {
            if (result.ContainsKey(name)) continue;
            char free = '\0';
            foreach (var c in Order)
                if (!used.Contains(c)) { free = c; break; }
            if (free == '\0') break;
            used.Add(free);
            result[name] = free;
            addedList.Add(new(name, free));
        }
        added = addedList;
        return result;
    }
}
