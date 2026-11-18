using Typeset.Core;

namespace Typeset.Core.Tests;

public class TypesetStoreTests : IDisposable
{
    private static string Fixture =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        _dirs.Add(d);
        return d;
    }

    private (TypesetStore store, string path) FixtureStore()
    {
        var p = Path.Combine(TempDir(), "typeset.ini");
        File.Copy(Fixture, p);
        return (new TypesetStore(new IniFile(p)), p);
    }

    [Fact]
    public void ReadsFixture()
    {
        var (s, _) = FixtureStore();
        Assert.Equal("Laprak", s.ActivePreset);
        Assert.Equal("1.5", s.GetCaption("Kode", CaptionKind.Figure).Spacing);
        Assert.Equal("Win+Shift+Z", s.GetShortcut(ShortcutId.Switcher));
        Assert.True(s.IsDarkTheme);
        Assert.Equal(["Laprak", "Kode", "Kode Sisipan", "TP"], s.PresetNames());
        Assert.StartsWith("Courier New|", s.RawPreset("Kode"));
        Assert.Null(s.RawPreset("Nope"));
        Assert.Equal("b", s.GetHeading("Laprak").Style);
    }

    [Fact]
    public void GetCaption_FallsBackToLegacySection()
    {
        var (s, _) = FixtureStore();
        var c = s.GetCaption("NoSuchPreset", CaptionKind.Table);
        Assert.Equal("1.0", c.Spacing);
        Assert.Equal("Left", c.Align);
        Assert.Equal("0", c.Before);
        Assert.Equal(new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing" }, c.Use);
        Assert.Equal("Center", s.GetCaption("", CaptionKind.Figure).Align);
    }

    [Fact]
    public void GetCaption_ReportsPresetSource()
    {
        var (s, _) = FixtureStore();
        var c = s.GetCaption("Laprak", CaptionKind.Figure, out var source);
        Assert.Equal(CaptionSource.Preset, source);
        Assert.Equal("1.5", c.Spacing);
    }

    [Fact]
    public void GetCaption_ReportsLegacySource_WithNoActivePreset()
    {
        var (s, _) = FixtureStore();
        s.GetCaption("", CaptionKind.Table, out var source);
        Assert.Equal(CaptionSource.Legacy, source);
    }

    [Fact]
    public void GetCaption_ReportsLegacySource_WhenPresetHasNoCaptionEntry()
    {
        var (s, p) = FixtureStore();
        new IniFile(p).Write("Captions_TP", "Tabel", "");
        s.GetCaption("TP", CaptionKind.Table, out var tableSource);
        s.GetCaption("TP", CaptionKind.Figure, out var figureSource);
        Assert.Equal(CaptionSource.Legacy, tableSource);
        Assert.Equal(CaptionSource.Preset, figureSource);
    }

    [Fact]
    public void LegacyCaptionSection_NamesThe1017Sections()
    {
        Assert.Equal("CaptionTabel", TypesetStore.LegacyCaptionSection(CaptionKind.Table));
        Assert.Equal("CaptionGambar", TypesetStore.LegacyCaptionSection(CaptionKind.Figure));
    }

    [Fact]
    public void Activate_WritesActiveAndLastUsed()
    {
        var (s, p) = FixtureStore();
        s.Activate("Kode", new DateTime(2026, 11, 18, 9, 5, 7));
        var ini = new IniFile(p);
        Assert.Equal("Kode", ini.Read("Settings", "ActivePreset"));
        Assert.Equal("20261118090507", ini.Read("LastUsed", "Kode"));
        Assert.Equal(new DateTime(2026, 11, 18, 9, 5, 7), s.LastUsed()["kode"]);
    }

    [Fact]
    public void LastUsed_SkipsUnparsable()
    {
        var (s, p) = FixtureStore();
        new IniFile(p).Write("LastUsed", "Bad", "garbage");
        var lu = s.LastUsed();
        Assert.False(lu.ContainsKey("Bad"));
        Assert.Equal(new DateTime(2026, 11, 16, 20, 21, 50), lu["LAPRAK"]);
    }

    [Fact]
    public void Store_SeesExternalWrite()
    {
        var (s, p) = FixtureStore();
        new IniFile(p).Write("Settings", "ActivePreset", "TP");
        Assert.Equal("TP", s.ActivePreset);
    }

    [Fact]
    public void IsDarkTheme_ComparesCaseInsensitively()
    {
        var (s, p) = FixtureStore();
        new IniFile(p).Write("Settings", "Theme", "Light");
        Assert.False(s.IsDarkTheme);
    }

    [Fact]
    public void EnsureDefaults_OnMissingFile()
    {
        var p = Path.Combine(TempDir(), "typeset.ini");
        var ini = new IniFile(p);
        new TypesetStore(ini).EnsureDefaults();
        var bytes = File.ReadAllBytes(p);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xFE, bytes[1]);
        Assert.Equal("", ini.Read("Settings", "ActivePreset", "x"));
        Assert.Equal("dark", ini.Read("Settings", "Theme"));
        Assert.Equal("1", ini.Read("Settings", "AlwaysOnTop"));
        foreach (var sec in new[] { "CaptionTabel", "CaptionGambar" })
        {
            Assert.Equal("Times New Roman", ini.Read(sec, "Font"));
            Assert.Equal("10", ini.Read(sec, "Size"));
            Assert.Equal("6", ini.Read(sec, "SpaceBefore"));
            Assert.Equal("6", ini.Read(sec, "SpaceAfter"));
            Assert.Equal("#000000", ini.Read(sec, "Color"));
        }
        Assert.Equal("Left", ini.Read("CaptionTabel", "Alignment"));
        Assert.Equal("Center", ini.Read("CaptionGambar", "Alignment"));
        Assert.Equal("Ctrl+Shift+F", ini.Read("Shortcuts", "Format"));
        Assert.Equal("Win+Shift+Z", ini.Read("Shortcuts", "Switcher"));
        Assert.Equal("Ctrl+Shift+T", ini.Read("Shortcuts", "CapTable"));
        Assert.Equal("Ctrl+Shift+G", ini.Read("Shortcuts", "CapFig"));
        Assert.Equal("Ctrl+Alt", ini.Read("Shortcuts", "Heading"));
        Assert.Equal("Win+Shift+X", ini.Read("Shortcuts", "Menu"));
    }

    [Fact]
    public void EnsureDefaults_OnExistingFile_NeverOverwrites()
    {
        var (s, p) = FixtureStore();
        var ini = new IniFile(p);
        ini.Write("Shortcuts", "Menu", "");
        ini.Write("Shortcuts", "Format", "Ctrl+Alt+F");
        s.EnsureDefaults();
        Assert.Equal("Ctrl+Alt+F", ini.Read("Shortcuts", "Format"));
        Assert.Equal("Win+Shift+X", ini.Read("Shortcuts", "Menu"));
        Assert.Equal("0", ini.Read("Settings", "AlwaysOnTop"));
        Assert.Equal("0", ini.Read("CaptionTabel", "SpaceBefore"));
        Assert.Equal("Laprak", ini.Read("Settings", "ActivePreset"));
    }

    [Fact]
    public void EnsureDefaults_FillsMissingCaptionSection()
    {
        var p = Path.Combine(TempDir(), "typeset.ini");
        var ini = new IniFile(p);
        ini.CreateEmptyUtf16();
        ini.Write("Settings", "ActivePreset", "X");
        new TypesetStore(ini).EnsureDefaults();
        Assert.Equal("6", ini.Read("CaptionGambar", "SpaceBefore"));
        Assert.Equal("dark", ini.Read("Settings", "Theme"));
        Assert.Equal("X", ini.Read("Settings", "ActivePreset"));
    }

    [Fact]
    public void EnsureDefaults_MigratesOldIni()
    {
        var d = TempDir();
        var old = Path.Combine(d, "doc_formatter.ini");
        File.Copy(Fixture, old);
        var p = Path.Combine(d, "typeset.ini");
        new TypesetStore(new IniFile(p)).EnsureDefaults();
        Assert.False(File.Exists(old));
        Assert.Equal("Laprak", new IniFile(p).Read("Settings", "ActivePreset"));
    }

    [Fact]
    public void EnsureDefaults_DeletesOldIniWhenBothExist()
    {
        var (s, p) = FixtureStore();
        var old = Path.Combine(Path.GetDirectoryName(p)!, "doc_formatter.ini");
        File.WriteAllText(old, "x");
        s.EnsureDefaults();
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(p));
    }
}
