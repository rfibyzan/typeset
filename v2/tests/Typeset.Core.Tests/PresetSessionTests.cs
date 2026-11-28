using Typeset.Core;
using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class PresetSessionTests : IDisposable
{
    private static string Fixture =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private (PresetSession session, TypesetStore store, IniFile ini) Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var p = Path.Combine(dir, "typeset.ini");
        File.Copy(Fixture, p);
        var ini = new IniFile(p);
        var store = new TypesetStore(ini);
        store.ResolveAndPersistKeys();
        return (new PresetSession(store), store, ini);
    }

    [Fact]
    public void Select_WhenClean_SwitchesAndActivates()
    {
        var (s, store, _) = Make();
        Assert.Equal("Laprak", s.Current);
        Assert.Equal(SelectResult.Switched, s.Select("Kode"));
        Assert.Equal("Kode", s.Current);
        Assert.Equal("Kode", store.ActivePreset);
        Assert.Equal("Kode", s.Active);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Select_Unknown()
    {
        var (s, _, _) = Make();
        Assert.Equal(SelectResult.Unknown, s.Select("Nope"));
        Assert.Equal("Laprak", s.Current);
    }

    [Fact]
    public void Select_WhenDirty_NeedsConfirm()
    {
        var (s, store, _) = Make();
        s.Draft.Body.Size = "99";
        Assert.True(s.IsDirty);
        Assert.Equal(SelectResult.NeedsConfirm, s.Select("Kode"));
        Assert.Equal("Laprak", s.Current);
        Assert.Equal("Laprak", store.ActivePreset);
    }

    [Fact]
    public void Select_SameNameWhenDirty_Switches()
    {
        var (s, _, _) = Make();
        s.Draft.Body.Size = "99";
        Assert.Equal(SelectResult.Switched, s.Select("Laprak"));
    }

    [Fact]
    public void Revert_ClearsDirty()
    {
        var (s, _, _) = Make();
        var before = s.Draft.Body.Size;
        s.Draft.Body.Size = "99";
        s.Revert();
        Assert.False(s.IsDirty);
        Assert.Equal(before, s.Draft.Body.Size);
    }

    [Fact]
    public void Save_ClearsDirty_AndPersists()
    {
        var (s, store, _) = Make();
        s.Draft.Body.Size = "99";
        s.Save();
        Assert.False(s.IsDirty);
        Assert.Equal("99", store.LoadDraft("Laprak").Body.Size);
    }

    [Fact]
    public void ExternalActivate_WhenDirty_KeepsDraft()
    {
        var (s, _, _) = Make();
        s.Draft.Body.Size = "99";
        s.ExternalActivate("Kode");
        Assert.Equal("Kode", s.Active);
        Assert.Equal("Laprak", s.Current);
        Assert.True(s.IsDirty);
    }

    [Fact]
    public void ExternalActivate_WhenClean_Follows()
    {
        var (s, _, _) = Make();
        s.ExternalActivate("Kode");
        Assert.Equal("Kode", s.Active);
        Assert.Equal("Kode", s.Current);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Reload_PicksUpExternalPreset()
    {
        var (s, _, ini) = Make();
        ini.Write("Presets", "Extra", PresetPack.Body(PresetDraft.NewDefault().Body));
        s.Reload();
        Assert.Contains("Extra", s.Names);
    }

    [Fact]
    public void Reload_CurrentDeletedExternally_FallsBack()
    {
        var (s, _, ini) = Make();
        s.Select("Kode");
        ini.DeleteKey("Presets", "Kode");
        ini.Write("Settings", "ActivePreset", "TP");
        s.Reload();
        Assert.Equal("TP", s.Current);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Select_SameNameWhenDirty_KeepsDraft()
    {
        var (s, _, _) = Make();
        s.Draft.Body.Size = "99";
        Assert.Equal(SelectResult.Switched, s.Select("laprak"));
        Assert.True(s.IsDirty);
        Assert.Equal("99", s.Draft.Body.Size);
    }

    [Fact]
    public void Select_CurrentWhenNotActive_ActivatesKeepsDraft()
    {
        var (s, store, _) = Make();
        s.Draft.Body.Size = "99";
        s.ExternalActivate("Kode");
        Assert.Equal(SelectResult.Switched, s.Select("Laprak"));
        Assert.Equal("Laprak", store.ActivePreset);
        Assert.Equal("Laprak", s.Active);
        Assert.True(s.IsDirty);
        Assert.Equal("99", s.Draft.Body.Size);
    }

    [Fact]
    public void Reload_WhenClean_RereadsCurrentDraft()
    {
        var (s, store, _) = Make();
        var d = store.LoadDraft("Laprak");
        d.Body.Size = "18";
        store.SaveDraft("Laprak", d);
        s.Reload();
        Assert.Equal("18", s.Draft.Body.Size);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Reload_WhenDirty_KeepsDraft()
    {
        var (s, store, _) = Make();
        var d = store.LoadDraft("Laprak");
        d.Body.Size = "18";
        store.SaveDraft("Laprak", d);
        s.Draft.Body.Size = "99";
        s.Reload();
        Assert.Equal("99", s.Draft.Body.Size);
        Assert.True(s.IsDirty);
    }

    [Fact]
    public void Reload_DirtyAndCurrentRemoved_KeepsDraftAndFlagsMissing()
    {
        var (s, _, ini) = Make();
        s.Draft.Body.Size = "99";
        ini.DeleteKey("Presets", "Laprak");
        s.Reload();
        Assert.Equal("Laprak", s.Current);
        Assert.True(s.IsDirty);
        Assert.True(s.CurrentMissing);
        Assert.Equal("99", s.Draft.Body.Size);
    }

    [Fact]
    public void Reload_CleanAndCurrentRemoved_FallsBackWithoutFlag()
    {
        var (s, _, ini) = Make();
        ini.DeleteKey("Presets", "Laprak");
        ini.Write("Settings", "ActivePreset", "Kode");
        s.Reload();
        Assert.Equal("Kode", s.Current);
        Assert.False(s.CurrentMissing);
    }

    [Fact]
    public void Save_AfterExternalDelete_RecreatesPreset()
    {
        var (s, store, ini) = Make();
        s.Draft.Body.Size = "99";
        ini.DeleteKey("Presets", "Laprak");
        s.Reload();
        s.Save();
        Assert.Contains("Laprak", store.PresetNames());
        Assert.False(s.CurrentMissing);
        Assert.False(s.IsDirty);
        Assert.Equal("Laprak", s.Current);
    }

    [Fact]
    public void ExternalActivate_UnknownToSession_ReadsNamesAndUsesCanonicalName()
    {
        var (s, _, ini) = Make();
        ini.Write("Presets", "X", PresetPack.Body(PresetDraft.NewDefault().Body));
        s.ExternalActivate("x");
        Assert.Equal("X", s.Current);
        Assert.Equal("X", s.Active);
        Assert.Contains("X", s.Names);
    }

    [Fact]
    public void Empty_HasNoCurrent()
    {
        var (s, store, _) = Make();
        store.Reset();
        s.Reload();
        Assert.Equal("", s.Current);
        Assert.Empty(s.Names);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Show_LoadsWithoutActivating()
    {
        var (s, store, _) = Make();
        Assert.Equal("Laprak", store.ActivePreset);
        s.Show("Kode");
        Assert.Equal("Kode", s.Current);
        Assert.Equal("Laprak", store.ActivePreset);
        Assert.Equal("Laprak", s.Active);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void Show_AfterRenameOfInactive_KeepsActiveAndFollowsRename()
    {
        var (s, store, _) = Make();
        s.Select("Kode");
        s.Select("Laprak");
        Assert.Null(store.RenamePreset("Kode", "Kode2"));
        s.Reload();
        s.Show("Kode2");
        Assert.Equal("Kode2", s.Current);
        Assert.Equal("Laprak", store.ActivePreset);
    }
}
