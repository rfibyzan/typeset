namespace Typeset.Core.Editing;

public static class PresetNames
{
    /// <summary>Returns the error for an unusable preset name, or null. <paramref name="except"/> is the name being renamed.</summary>
    public static string? Error(string name, IReadOnlyList<string> existing, string? except = null)
    {
        name = name.Trim();
        if (name == "") return "Preset name cannot be empty";
        if (name.IndexOfAny(['=', '[', ']', '|']) >= 0 || name[0] == ';' || name.Any(c => c < 0x20 || c == 0x7F))
            return "Preset name cannot contain = [ ] |, control characters, or start with ;";
        foreach (var e in existing)
        {
            if (except != null && e.Equals(except, StringComparison.OrdinalIgnoreCase)) continue;
            if (e.Equals(name, StringComparison.OrdinalIgnoreCase)) return $"Preset name already exists: {name}";
        }
        return null;
    }
}
