namespace Typeset.Core.Update;

/// <summary>Removes leftovers of the 1.0.x AutoHotkey/WebView2 build next to the exe.</summary>
public static class LegacyCleanup
{
    private static readonly string[] Legacy = ["ui", "WebView2Loader.dll", "64bit", "WebView2.ahk"];

    public static IReadOnlyList<string> Targets(string exeDir)
    {
        if (File.Exists(Path.Combine(exeDir, "doc-formatter.ahk"))
            || Exists(Path.Combine(exeDir, ".git"))
            || File.Exists(Path.Combine(exeDir, "Typeset.sln"))
            || Directory.Exists(Path.Combine(exeDir, "v2")))
            return [];
        return Legacy.Select(n => Path.Combine(exeDir, n)).Where(Exists).ToList();
    }

    public static void Run(string exeDir)
    {
        foreach (var t in Targets(exeDir))
        {
            try
            {
                if (Directory.Exists(t))
                {
                    // Junction/symlink: remove the link only, never its target's contents.
                    var link = new DirectoryInfo(t).Attributes.HasFlag(FileAttributes.ReparsePoint);
                    Directory.Delete(t, !link);
                }
                else File.Delete(t);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool Exists(string p) => File.Exists(p) || Directory.Exists(p);
}
