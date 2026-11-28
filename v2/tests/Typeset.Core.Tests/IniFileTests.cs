using Typeset.Core;

namespace Typeset.Core.Tests;

public class IniFileTests
{
    private static string FixturePath =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private static string TempCopyOfFixture()
    {
        var p = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}.ini");
        File.Copy(FixturePath, p);
        return p;
    }

    [Fact]
    public void ReadsUserFixture()
    {
        var ini = new IniFile(FixturePath);
        Assert.Equal("Laprak", ini.Read("Settings", "ActivePreset"));
        var keys = ini.ReadSection("Presets").Select(kv => kv.Key).ToArray();
        Assert.Equal(new[] { "Laprak", "Kode", "Kode Sisipan", "TP" }, keys);
    }

    [Fact]
    public void Read_MissingKey_ReturnsFallback()
    {
        var ini = new IniFile(FixturePath);
        Assert.Equal("d", ini.Read("Nope", "X", "d"));
    }

    [Fact]
    public void Write_ThenRead_RoundTrips()
    {
        var p = TempCopyOfFixture();
        try
        {
            var ini = new IniFile(p);
            ini.Write("Settings", "ActivePreset", "Kode");
            Assert.Equal("Kode", ini.Read("Settings", "ActivePreset"));
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void NewFile_HasUtf16Bom_AndRoundTripsNonAscii()
    {
        var p = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}.ini");
        try
        {
            var ini = new IniFile(p);
            Assert.False(ini.Exists);
            ini.CreateEmptyUtf16();
            ini.Write("Presets", "Laporan Résumé", "x");
            var bytes = File.ReadAllBytes(p);
            Assert.Equal(0xFF, bytes[0]);
            Assert.Equal(0xFE, bytes[1]);
            Assert.Equal("x", ini.Read("Presets", "Laporan Résumé"));
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void DeleteKey_And_DeleteSection()
    {
        var p = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}.ini");
        try
        {
            var ini = new IniFile(p);
            ini.CreateEmptyUtf16();
            ini.Write("A", "x", "1");
            ini.Write("A", "y", "1");
            ini.Write("B", "z", "1");
            ini.DeleteKey("A", "x");
            Assert.Equal("", ini.Read("A", "x"));
            Assert.Equal("1", ini.Read("A", "y"));
            ini.DeleteSection("B");
            Assert.Empty(ini.ReadSection("B"));
        }
        finally { File.Delete(p); }
    }
}
