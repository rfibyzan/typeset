namespace Typeset.Core.Update;

public static class UpdatePackage
{
    private const string Exe = "Typeset.exe";

    /// <summary>Folder holding Typeset.exe (the root, or its only child directory), or null if absent or the payload contains an .ini.</summary>
    public static string? FindPayload(string extractedDir)
    {
        string? payload = null;
        if (File.Exists(Path.Combine(extractedDir, Exe)))
            payload = extractedDir;
        else
        {
            var kids = Directory.GetDirectories(extractedDir);
            if (kids.Length == 1 && File.Exists(Path.Combine(kids[0], Exe)))
                payload = kids[0];
        }
        if (payload is null) return null;

        var opts = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive };
        return Directory.EnumerateFiles(payload, "*.ini", opts).Any() ? null : payload;
    }
}
