using Typeset.Core.Update;

namespace Typeset.Core.Tests;

public class UpdatePackageTests : IDisposable
{
    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private string Tmp()
    {
        var d = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        _dirs.Add(d);
        return d;
    }

    private static void Touch(string dir, string rel)
    {
        var p = Path.Combine(dir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "x");
    }

    [Fact] public void FindPayload_Root()
    {
        var d = Tmp(); Touch(d, "Typeset.exe");
        Assert.Equal(d, UpdatePackage.FindPayload(d));
    }

    [Fact] public void FindPayload_SingleInnerFolder()
    {
        var d = Tmp(); Touch(d, "Typeset-2.0.0/Typeset.exe");
        Assert.Equal(Path.Combine(d, "Typeset-2.0.0"), UpdatePackage.FindPayload(d));
    }

    [Fact] public void FindPayload_RejectsZipWithoutExe()
    {
        var d = Tmp(); Touch(d, "ui/index.html");
        Assert.Null(UpdatePackage.FindPayload(d));
    }

    [Fact] public void FindPayload_RejectsSeveralChildDirs()
    {
        var d = Tmp(); Touch(d, "a/Typeset.exe"); Touch(d, "b/other.txt");
        Assert.Null(UpdatePackage.FindPayload(d));
    }

    [Fact] public void FindPayload_RejectsIni()
    {
        var d = Tmp(); Touch(d, "Typeset.exe"); Touch(d, "typeset.ini");
        Assert.Null(UpdatePackage.FindPayload(d));
    }

    [Fact] public void FindPayload_RejectsNestedIni()
    {
        var d = Tmp(); Touch(d, "Typeset.exe"); Touch(d, "assets/sub/x.INI");
        Assert.Null(UpdatePackage.FindPayload(d));
    }

    [Fact] public void Cleanup_ListsOnlyExisting()
    {
        var d = Tmp(); Touch(d, "ui/a.html"); Touch(d, "WebView2Loader.dll"); Touch(d, "typeset.ini");
        var t = LegacyCleanup.Targets(d).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "WebView2Loader.dll", "ui" }, t);
    }

    [Theory]
    [InlineData("doc-formatter.ahk", false)]
    [InlineData(".git", true)]
    [InlineData(".git", false)]
    [InlineData("Typeset.sln", false)]
    [InlineData("v2", true)]
    public void Cleanup_SkipsDevFolder(string marker, bool dir)
    {
        var d = Tmp(); Touch(d, "ui/a.html"); Touch(d, "WebView2Loader.dll");
        if (dir) Directory.CreateDirectory(Path.Combine(d, marker)); else Touch(d, marker);
        Assert.Empty(LegacyCleanup.Targets(d));
    }

    [Fact] public void Cleanup_Run_DeletesTargets_KeepsIni()
    {
        var d = Tmp(); Touch(d, "ui/a.html"); Touch(d, "64bit/x.dll"); Touch(d, "WebView2.ahk");
        Touch(d, "WebView2Loader.dll"); Touch(d, "typeset.ini"); Touch(d, "assets/f.ttf");
        LegacyCleanup.Run(d);
        Assert.False(Directory.Exists(Path.Combine(d, "ui")));
        Assert.False(Directory.Exists(Path.Combine(d, "64bit")));
        Assert.False(File.Exists(Path.Combine(d, "WebView2.ahk")));
        Assert.False(File.Exists(Path.Combine(d, "WebView2Loader.dll")));
        Assert.True(File.Exists(Path.Combine(d, "typeset.ini")));
        Assert.True(File.Exists(Path.Combine(d, "assets", "f.ttf")));
    }

    [Fact] public void Script_ExcludesIni_AndRelaunches()
    {
        var s = ApplyScript.Build(1234, @"C:\Temp\stage", @"C:\T", @"C:\T\Typeset.exe");
        Assert.Contains("/XF *.ini", s);
        Assert.Contains("PID eq 1234", s);
        Assert.Contains("start \"\" \"C:\\T\\Typeset.exe\"", s);
        Assert.Contains("robocopy \"C:\\Temp\\stage\" \"C:\\T\" /E /XF *.ini", s);
        Assert.Contains("(goto) 2>nul & del \"%~f0\"", s);
        Assert.Contains("chcp 65001>nul", s);
        Assert.Contains("\r\n", s);
        Assert.DoesNotContain("\n", s.Replace("\r\n", ""));
    }

    [Theory]
    [InlineData("a\"b")] [InlineData("a%b")] [InlineData("a&b")] [InlineData("a^b")]
    [InlineData("a|b")] [InlineData("a<b")] [InlineData("a>b")] [InlineData("a!b")]
    public void Script_RejectsQuoteOrPercent(string bad)
    {
        var ok = @"C:\T";
        Assert.Throws<ArgumentException>(() => ApplyScript.Build(1, @"C:\" + bad, ok, @"C:\T\Typeset.exe"));
        Assert.Throws<ArgumentException>(() => ApplyScript.Build(1, ok, @"C:\" + bad, @"C:\T\Typeset.exe"));
        Assert.Throws<ArgumentException>(() => ApplyScript.Build(1, ok, ok, @"C:\" + bad + ".exe"));
    }

    [Fact] public void Script_RejectsRelativePaths()
    {
        Assert.Throws<ArgumentException>(() => ApplyScript.Build(1, "stage", @"C:\T", @"C:\T\Typeset.exe"));
    }
}
