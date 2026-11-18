using Typeset.Core;

namespace Typeset.Core.Tests;

public class PresetKeysTests : IDisposable
{
    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private static Dictionary<string, char> Stored(params (string, char)[] kv) =>
        kv.ToDictionary(x => x.Item1, x => x.Item2, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Fresh_AssignsInOrder()
    {
        var r = PresetKeys.Resolve(["Laprak", "Kode", "Kode Sisipan", "TP"], Stored(), out var added);
        Assert.Equal('A', r["Laprak"]);
        Assert.Equal('S', r["Kode"]);
        Assert.Equal('D', r["Kode Sisipan"]);
        Assert.Equal('F', r["TP"]);
        Assert.Equal(4, added.Count);
    }

    [Fact]
    public void StoredLetterOutsideOrder_IsIgnored()
    {
        var r = PresetKeys.Resolve(["Kode"], Stored(("Kode", 'K')), out var added);
        Assert.Equal('A', r["Kode"]);
        Assert.Single(added);
    }

    [Fact]
    public void LettersNeverMove()
    {
        var r = PresetKeys.Resolve(["Laprak", "Kode"], Stored(("Kode", 'A')), out var added);
        Assert.Equal('A', r["Kode"]);
        Assert.Equal('S', r["Laprak"]);
        Assert.Equal([new KeyValuePair<string, char>("Laprak", 'S')], added);
    }

    [Fact]
    public void DeletedPreset_FreesLetterForNewOne()
    {
        var r = PresetKeys.Resolve(["Laprak", "TP", "X1"], Stored(("Laprak", 'A'), ("Kode", 'S'), ("TP", 'D')), out var added);
        Assert.Equal('A', r["Laprak"]);
        Assert.Equal('D', r["TP"]);
        Assert.Equal('S', r["X1"]);
        Assert.Equal([new KeyValuePair<string, char>("X1", 'S')], added);
    }

    [Fact]
    public void DuplicateStored_FirstInOrderWins()
    {
        var r = PresetKeys.Resolve(["Laprak", "TP"], Stored(("Laprak", 'A'), ("TP", 'A')), out _);
        Assert.Equal('A', r["Laprak"]);
        Assert.Equal('S', r["TP"]);
    }

    [Fact]
    public void FifteenthPreset_GetsNoLetter()
    {
        var names = Enumerable.Range(1, 15).Select(i => "P" + i).ToList();
        var r = PresetKeys.Resolve(names, Stored(), out var added);
        Assert.Equal(14, r.Count);
        Assert.False(r.ContainsKey("P15"));
        Assert.Equal(14, added.Count);
    }

    [Fact]
    public void StaleStoredName_DoesNotBlockLetter()
    {
        var r = PresetKeys.Resolve(["Laprak"], Stored(("Gone", 'A')), out _);
        Assert.Equal('A', r["Laprak"]);
    }

    private TypesetStore FixtureStore(out string path)
    {
        var d = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        _dirs.Add(d);
        path = Path.Combine(d, "typeset.ini");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini"), path);
        return new TypesetStore(new IniFile(path));
    }

    [Fact]
    public void Store_ResolveAndPersist_WritesOnlyAdded_AndIsStable()
    {
        var s = FixtureStore(out var p);
        var ini = new IniFile(p);
        ini.Write("PresetKeys", "kode", "d");
        ini.Write("PresetKeys", "Gone", "S");
        var first = s.ResolveAndPersistKeys();
        Assert.Equal('D', first["Kode"]);
        Assert.Equal('A', first["Laprak"]);
        Assert.Equal('S', first["Kode Sisipan"]);
        Assert.Equal("S", ini.Read("PresetKeys", "Gone"));
        Assert.Equal("A", ini.Read("PresetKeys", "Laprak"));
        Assert.Equal(first, s.ResolveAndPersistKeys());
        Assert.Equal('D', s.ReadPresetKeys()["KODE"]);
        s.WritePresetKey("TP", 'q');
        Assert.Equal("Q", ini.Read("PresetKeys", "TP"));
    }
}
