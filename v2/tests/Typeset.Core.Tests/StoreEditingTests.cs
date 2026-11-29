using Typeset.Core;
using Typeset.Core.Editing;

namespace Typeset.Core.Tests;

public class StoreEditingTests : IDisposable
{
    private static string Fixture =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private (TypesetStore store, IniFile ini, string path) Make(bool keys = true)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var p = Path.Combine(dir, "typeset.ini");
        File.Copy(Fixture, p);
        var ini = new IniFile(p);
        var s = new TypesetStore(ini);
        if (keys) s.ResolveAndPersistKeys();
        return (s, ini, p);
    }

    [Fact]
    public void SaveDraft_WritesAllFourPacks()
    {
        var (s, _, _) = Make();
        var d = s.LoadDraft("Kode");
        d.Body.Size = "13";
        d.Table.Spacing = "1.5";
        d.Heading.Align = "Center";
        d.Figure.Before = "4";
        s.SaveDraft("Kode", d);
        Assert.True(d.SameAs(s.LoadDraft("Kode")));
    }

    [Fact]
    public void SaveDraft_Active_MirrorsLegacyCaption()
    {
        var (s, ini, _) = Make();
        Assert.Equal("Laprak", s.ActivePreset);
        var d = s.LoadDraft("Laprak");
        d.Table.Font = "Arial";
        d.Figure.Font = "Calibri";
        s.SaveDraft("Laprak", d);
        Assert.Equal("Arial", ini.Read("CaptionTabel", "Font"));
        Assert.Equal("Calibri", ini.Read("CaptionGambar", "Font"));
        Assert.Equal(d.Table.Align, ini.Read("CaptionTabel", "Alignment"));
    }

    [Fact]
    public void SaveDraft_NotActive_LeavesLegacyAlone()
    {
        var (s, ini, _) = Make();
        var before = ini.Read("CaptionTabel", "Font");
        var d = s.LoadDraft("Kode");
        d.Table.Font = "Zzz Font";
        s.SaveDraft("Kode", d);
        Assert.Equal(before, ini.Read("CaptionTabel", "Font"));
    }

    [Fact]
    public void SaveDraft_KeepsExternalPreset()
    {
        var (s, _, path) = Make();
        var d = s.LoadDraft("Laprak");
        new IniFile(path).Write("Presets", "Extra", "Arial|12|1.5|0|0|#000000|Left|11111111|none");
        s.SaveDraft("Laprak", d);
        Assert.NotNull(s.RawPreset("Extra"));
    }

    [Fact]
    public void Create_RejectsDuplicateIgnoringCase()
    {
        var (s, _, _) = Make();
        Assert.Equal("Preset name already exists: laprak", s.CreatePreset("laprak", PresetDraft.NewDefault()));
    }

    [Fact]
    public void Create_ActivatesAndGivesLetter()
    {
        var (s, _, _) = Make();
        Assert.Null(s.CreatePreset("  Baru ", PresetDraft.NewDefault()));
        Assert.Equal("Baru", s.ActivePreset);
        Assert.True(s.ReadPresetKeys().ContainsKey("Baru"));
        Assert.NotNull(s.RawPreset("Baru"));
    }

    [Fact]
    public void Rename_MovesLetterAndLastUsed()
    {
        var (s, ini, _) = Make();
        Assert.Equal('S', s.ReadPresetKeys()["Kode"]);
        var lu = ini.Read("LastUsed", "Kode");
        Assert.Null(s.RenamePreset("Kode", "Kode Blok"));
        var keys = s.ReadPresetKeys();
        Assert.Equal('S', keys["Kode Blok"]);
        Assert.False(keys.ContainsKey("Kode"));
        Assert.Equal("", ini.Read("LastUsed", "Kode"));
        Assert.Equal(lu, ini.Read("LastUsed", "Kode Blok"));
        Assert.Equal("", ini.Read("Captions_Kode", "Tabel"));
        Assert.NotEqual("", ini.Read("Captions_Kode Blok", "Tabel"));
        Assert.Null(s.RawPreset("Kode"));
        Assert.NotNull(s.RawPreset("Kode Blok"));
    }

    [Fact]
    public void Rename_CaseOnly_Works()
    {
        var (s, ini, _) = Make();
        var tab = ini.Read("Captions_Kode", "Tabel");
        var gam = ini.Read("Captions_Kode", "Gambar");
        var head = ini.Read("Captions_Kode", "Heading");
        var lu = ini.Read("LastUsed", "Kode");
        Assert.Null(s.RenamePreset("Kode", "KODE"));
        Assert.Contains("KODE", s.PresetNames());
        Assert.NotNull(s.RawPreset("Kode"));
        Assert.Equal(tab, ini.Read("Captions_KODE", "Tabel"));
        Assert.Equal(gam, ini.Read("Captions_KODE", "Gambar"));
        Assert.Equal(head, ini.Read("Captions_KODE", "Heading"));
        Assert.Equal(lu, ini.Read("LastUsed", "KODE"));
        Assert.Contains(ini.ReadSection("LastUsed"), kv => kv.Key == "KODE");
        Assert.Equal('S', s.ReadPresetKeys()["KODE"]);
    }

    [Fact]
    public void Rename_CaseOnly_Active_FollowsCase()
    {
        var (s, _, _) = Make();
        Assert.Null(s.RenamePreset("Laprak", "LAPRAK"));
        Assert.Equal("LAPRAK", s.ActivePreset);
    }

    [Fact]
    public void SaveDraft_ActiveDifferentCase_MirrorsLegacy()
    {
        var (s, ini, _) = Make();
        var d = s.LoadDraft("Laprak");
        d.Table.Font = "Verdana";
        s.SaveDraft("LAPRAK", d);
        Assert.Equal("Verdana", ini.Read("CaptionTabel", "Font"));
    }

    [Fact]
    public void SetPresetKey_RejectsUnknownPreset()
    {
        var (s, _, _) = Make();
        Assert.Equal("Preset not found: Nope", s.SetPresetKey("Nope", 'B'));
    }

    [Fact]
    public void Rename_UpdatesActive()
    {
        var (s, _, _) = Make();
        Assert.Null(s.RenamePreset("Laprak", "Lap"));
        Assert.Equal("Lap", s.ActivePreset);
    }

    [Fact]
    public void Delete_FreesLetter()
    {
        var (s, _, _) = Make();
        s.DeletePreset("Kode");
        Assert.Null(s.CreatePreset("New", PresetDraft.NewDefault()));
        Assert.Equal('S', s.ReadPresetKeys()["New"]);
    }

    [Fact]
    public void Delete_Active_FallsBackToFirst()
    {
        var (s, ini, _) = Make();
        s.DeletePreset("Laprak");
        Assert.Equal("Kode", s.ActivePreset);
        Assert.Equal("", ini.Read("Captions_Laprak", "Tabel"));
        foreach (var n in s.PresetNames().ToList()) s.DeletePreset(n);
        Assert.Equal("", s.ActivePreset);
    }

    [Fact]
    public void SetPresetKey_RejectsTaken()
    {
        var (s, _, _) = Make();
        Assert.Equal("Letter S is used by Kode", s.SetPresetKey("Laprak", 'S'));
    }

    [Fact]
    public void SetPresetKey_RejectsOutsideOrder()
    {
        var (s, _, _) = Make();
        Assert.Equal("Letter Z is not available", s.SetPresetKey("Laprak", 'Z'));
    }

    [Fact]
    public void SetPresetKey_AcceptsFree()
    {
        var (s, _, _) = Make();
        Assert.Null(s.SetPresetKey("Laprak", 'b'));
        Assert.Equal('B', s.ReadPresetKeys()["Laprak"]);
    }

    [Fact]
    public void AlwaysOnTop_And_Theme_Write()
    {
        var (s, ini, _) = Make();
        s.SetAlwaysOnTop(false);
        Assert.False(s.AlwaysOnTop);
        Assert.Equal("0", ini.Read("Settings", "AlwaysOnTop"));
        s.SetAlwaysOnTop(true);
        Assert.True(s.AlwaysOnTop);
        s.SetTheme(false);
        Assert.Equal("light", ini.Read("Settings", "Theme"));
        Assert.False(s.IsDarkTheme);
    }

    [Fact]
    public void SmartInline_DefaultsOn_WithoutWritingTheKey()
    {
        var (s, ini, _) = Make();
        Assert.True(s.SmartInline);
        Assert.Equal("", ini.Read("Settings", "SmartInline"));
        s.SetSmartInline(false);
        Assert.False(s.SmartInline);
        Assert.Equal("0", ini.Read("Settings", "SmartInline"));
        s.SetSmartInline(true);
        Assert.Equal("1", ini.Read("Settings", "SmartInline"));
        Assert.True(s.SmartInline);
    }
    [Fact]
    public void Reset_RecreatesDefaults()
    {
        var (s, _, path) = Make();
        s.SetTheme(false);
        s.Reset();
        Assert.Empty(s.PresetNames());
        Assert.True(s.IsDarkTheme);
        Assert.Equal("Ctrl+Shift+F", s.GetShortcut(ShortcutId.Format));
        var b = File.ReadAllBytes(path);
        Assert.Equal(0xFF, b[0]);
        Assert.Equal(0xFE, b[1]);
    }

    [Theory]
    [InlineData("", "Preset name cannot be empty")]
    [InlineData("  ", "Preset name cannot be empty")]
    [InlineData("A=B", "Preset name cannot contain = [ ] |, control characters, or start with ;")]
    [InlineData("[x]", "Preset name cannot contain = [ ] |, control characters, or start with ;")]
    [InlineData(";x", "Preset name cannot contain = [ ] |, control characters, or start with ;")]
    [InlineData("a|b", "Preset name cannot contain = [ ] |, control characters, or start with ;")]
    [InlineData("a\nb","Preset name cannot contain = [ ] |, control characters, or start with ;")]
    public void PresetNames_Error(string name, string expected)
    {
        Assert.Equal(expected, Typeset.Core.Editing.PresetNames.Error(name, []));
    }
}
