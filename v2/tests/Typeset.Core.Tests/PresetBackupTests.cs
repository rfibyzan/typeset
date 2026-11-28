using System.Text;
using Typeset.Core;
using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class PresetBackupTests : IDisposable
{
    private static string Fixture =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private (TypesetStore store, IniFile ini, string path) Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var p = Path.Combine(dir, "typeset.ini");
        File.Copy(Fixture, p);
        var ini = new IniFile(p);
        var s = new TypesetStore(ini);
        s.ResolveAndPersistKeys();
        return (s, ini, p);
    }

    private static string One(string name, string pack, string tabel = "", string gambar = "", string heading = "", string? key = null) =>
        "{\"app\":\"Typeset\",\"kind\":\"presets\",\"version\":1,\"exported\":\"20261128093000\",\"presets\":{" +
        System.Text.Json.JsonSerializer.Serialize(name) +
        ":{\"pack\":\"" + pack + "\",\"tabel\":\"" + tabel + "\",\"gambar\":\"" + gambar + "\",\"heading\":\"" + heading + "\"" +
        (key == null ? "" : ",\"key\":\"" + key + "\"") + "}}}";

    private const string Good = "Arial|11|1.15|0|6|#112233|Left|11111111|none";

    [Fact]
    public void Export_ThenImportIntoEmpty_RoundTrips()
    {
        var (s, ini, _) = Make();
        var names = s.PresetNames().ToList();
        var raws = names.ToDictionary(n => n, n => s.RawPreset(n));
        var drafts = names.ToDictionary(n => n, n => s.LoadDraft(n));
        var keys = s.ReadPresetKeys().ToDictionary(k => k.Key, k => k.Value);
        var json = PresetBackup.Export(s, new DateTime(2026, 11, 28, 9, 30, 0));
        Assert.Contains("\"exported\":\"20261128093000\"", json);

        s.Reset();
        foreach (var n in s.PresetNames().ToList()) s.DeletePreset(n);
        Assert.Empty(s.PresetNames());
        var r = PresetBackup.Import(s, json);
        Assert.Equal(new ImportResult(names.Count, 0, 0), r);
        Assert.Equal(names, s.PresetNames());
        foreach (var n in names)
        {
            Assert.Equal(raws[n], s.RawPreset(n));
            Assert.True(drafts[n].SameAs(s.LoadDraft(n)), n);
            Assert.Equal(keys[n], s.ReadPresetKeys()[n]);
        }
    }

    [Fact]
    public void Export_KeepsNonAsciiReadable_AndMissingCaptionEmpty()
    {
        var (s, _, _) = Make();
        s.CreatePreset("Laporan Résumé", PresetDraft.NewDefault());
        var json = PresetBackup.Export(s, DateTime.Now);
        Assert.Contains("Laporan Résumé", json);
    }

    [Fact]
    public void Import_StripsBom()
    {
        var (s, _, _) = Make();
        var r = PresetBackup.Import(s, "\uFEFF" + One("Bom", Good));
        Assert.Equal(1, r?.Imported);
    }

    [Fact]
    public void Import_RenamesCollisions()
    {
        var (s, _, _) = Make();
        var r1 = PresetBackup.Import(s, One("laprak", Good));
        Assert.Contains("laprak (imported)", s.PresetNames());
        var r2 = PresetBackup.Import(s, One("laprak", Good));
        Assert.Contains("laprak (imported) 2", s.PresetNames());
        Assert.Equal(2, r1!.Value.Renamed + r2!.Value.Renamed);
    }

    [Fact]
    public void Import_SkipsEmptyName()
    {
        var (s, _, _) = Make();
        var before = s.PresetNames().Count;
        var r = PresetBackup.Import(s, One("  ", Good));
        Assert.Equal(new ImportResult(0, 0, 1), r);
        Assert.Equal(before, s.PresetNames().Count);
    }

    [Fact]
    public void Import_SkipsInvalidName()
    {
        var (s, _, _) = Make();
        var r = PresetBackup.Import(s, One("a=b", Good));
        Assert.Equal(new ImportResult(0, 0, 1), r);
    }

    [Fact]
    public void Import_NormalizesOldPack()
    {
        var (s, _, _) = Make();
        PresetBackup.Import(s, One("Old", "Arial|11|0|0|1.15|0|6|#112233"));
        Assert.Equal("Arial|11|1.15|0|6|#112233|Left|11111111|none", s.RawPreset("Old"));
    }

    [Fact]
    public void Import_EmptyCaption_NotWritten()
    {
        var (s, ini, _) = Make();
        PresetBackup.Import(s, One("X", Good));
        Assert.Equal("", ini.Read("Captions_X", "Tabel"));
        Assert.Equal("", ini.Read("Captions_X", "Heading"));
    }

    [Fact]
    public void Import_KeyUsedIfFree_ElseAuto()
    {
        var (s, _, _) = Make();
        var used = s.ReadPresetKeys().Values.ToHashSet();
        var free = PresetKeys.Order.First(c => !used.Contains(c));
        var taken = used.First();
        PresetBackup.Import(s, One("K1", Good, key: free.ToString()));
        Assert.Equal(free, s.ReadPresetKeys()["K1"]);
        PresetBackup.Import(s, One("K2", Good, key: taken.ToString()));
        var k2 = s.ReadPresetKeys()["K2"];
        Assert.NotEqual(taken, k2);
        Assert.NotEqual(free, k2);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("{\"app\":\"Other\",\"kind\":\"presets\",\"presets\":{}}")]
    public void Import_Rejects(string json)
    {
        var (s, _, p) = Make();
        var before = File.ReadAllBytes(p);
        Assert.Null(PresetBackup.Import(s, json));
        Assert.Equal(before, File.ReadAllBytes(p));
    }

    [Fact]
    public void Import_1017File()
    {
        var (s, _, _) = Make();
        var json = "{\"app\":\"Typeset\",\"kind\":\"presets\",\"version\":1,\"exported\":\"20260101000000\",\"presets\":{\"Lama\":{\"pack\":\"Calibri|12|1.5|0|0|#000000|Justify|11111111|none\",\"tabel\":\"Times New Roman|10|Left|6|3|#000000|1111111|1.0|none\",\"gambar\":\"\",\"heading\":\"\"}}}";
        Assert.Equal(new ImportResult(1, 0, 0), PresetBackup.Import(s, json));
        Assert.Equal("Calibri|12|1.5|0|0|#000000|Justify|11111111|none", s.RawPreset("Lama"));
    }

    [Fact]
    public void Import_SkipsControlCharName()
    {
        var (s, _, p) = Make();
        var before = File.ReadAllText(p);
        var r1 = PresetBackup.Import(s, One("Laprak\u0000x", Good));
        var r2 = PresetBackup.Import(s, One("Laprak\nx", Good));
        Assert.Equal(new ImportResult(0, 0, 1), r1);
        Assert.Equal(new ImportResult(0, 0, 1), r2);
        Assert.Equal(before, File.ReadAllText(p));
    }

    [Fact]
    public void Import_StripsNewlineInFont()
    {
        var (s, ini, p) = Make();
        var r = PresetBackup.Import(s, One("Nl", "Arial\\nKode=x|11|1.15|0|6|#112233|Left|11111111|none"));
        Assert.Equal(new ImportResult(1, 0, 0), r);
        Assert.Equal("ArialKode=x|11|1.15|0|6|#112233|Left|11111111|none", s.RawPreset("Nl"));
        Assert.DoesNotContain("\nKode=x", File.ReadAllText(p));
    }
}
