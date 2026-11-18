using System.Globalization;

namespace Typeset.Core;

public enum ShortcutId { Format, Switcher, CapTable, CapFig, Heading, Menu }

/// <summary>Where a caption config came from: the preset's <c>Captions_&lt;preset&gt;</c> entry or the legacy section.</summary>
public enum CaptionSource { Preset, Legacy }

/// <summary>Typed access to typeset.ini with 1.0.17 semantics. Holds no INI data: every call re-reads the file.</summary>
public sealed class TypesetStore(IniFile ini)
{
    private const string TimeFormat = "yyyyMMddHHmmss";

    private static readonly (ShortcutId Id, string Key, string Default)[] Shortcuts =
    [
        (ShortcutId.Format, "Format", "Ctrl+Shift+F"),
        (ShortcutId.Switcher, "Switcher", "Win+Shift+Z"),
        (ShortcutId.CapTable, "CapTable", "Ctrl+Shift+T"),
        (ShortcutId.CapFig, "CapFig", "Ctrl+Shift+G"),
        (ShortcutId.Heading, "Heading", "Ctrl+Alt"),
        (ShortcutId.Menu, "Menu", "Win+Shift+X"),
    ];

    public void EnsureDefaults()
    {
        MigrateOldIni();
        if (!ini.Exists)
        {
            ini.CreateEmptyUtf16();
            ini.Write("Settings", "ActivePreset", "");
            ini.Write("Settings", "Theme", "dark");
            ini.Write("Settings", "AlwaysOnTop", "1");
            WriteCaptionDefaults("CaptionTabel", "Left");
            WriteCaptionDefaults("CaptionGambar", "Center");
        }
        else
        {
            FillColor("CaptionTabel");
            FillColor("CaptionGambar");
            if (ini.Read("CaptionTabel", "Font") == "") WriteCaptionDefaults("CaptionTabel", "Left");
            if (ini.Read("CaptionGambar", "Font") == "") WriteCaptionDefaults("CaptionGambar", "Center");
            if (ini.Read("Settings", "Theme") == "") ini.Write("Settings", "Theme", "dark");
            if (ini.Read("Settings", "AlwaysOnTop") == "") ini.Write("Settings", "AlwaysOnTop", "1");
        }
        foreach (var (_, key, def) in Shortcuts)
            if (ini.Read("Shortcuts", key) == "") ini.Write("Shortcuts", key, def);
    }

    private void FillColor(string section)
    {
        if (ini.Read(section, "Color") == "") ini.Write(section, "Color", "#000000");
    }

    private void WriteCaptionDefaults(string section, string align)
    {
        ini.Write(section, "Font", "Times New Roman");
        ini.Write(section, "Size", "10");
        ini.Write(section, "Alignment", align);
        ini.Write(section, "SpaceBefore", "6");
        ini.Write(section, "SpaceAfter", "6");
        ini.Write(section, "Color", "#000000");
    }

    private void MigrateOldIni()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(ini.Path)) ?? "";
        var old = Path.Combine(dir, "doc_formatter.ini");
        if (!File.Exists(old)) return;
        try
        {
            if (!ini.Exists) File.Move(old, ini.Path);
            else File.Delete(old);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public string ActivePreset => ini.Read("Settings", "ActivePreset");

    public void Activate(string name, DateTime now)
    {
        ini.Write("Settings", "ActivePreset", name);
        ini.Write("LastUsed", name, now.ToString(TimeFormat, CultureInfo.InvariantCulture));
    }

    public IReadOnlyList<string> PresetNames() => ini.ReadSection("Presets").Select(kv => kv.Key).ToList();

    public string? RawPreset(string name)
    {
        var raw = ini.Read("Presets", name);
        return raw == "" ? null : raw;
    }

    /// <summary>The 1.0.17 section that holds the caption settings used when the preset has none.</summary>
    public static string LegacyCaptionSection(CaptionKind kind) => kind == CaptionKind.Table ? "CaptionTabel" : "CaptionGambar";

    public CaptionConfig GetCaption(string preset, CaptionKind kind) => GetCaption(preset, kind, out _);

    public CaptionConfig GetCaption(string preset, CaptionKind kind, out CaptionSource source)
    {
        string key = kind == CaptionKind.Table ? "Tabel" : "Gambar";
        string legacy = LegacyCaptionSection(kind);
        string defaultAlign = kind == CaptionKind.Table ? "Left" : "Center";

        string raw = preset != "" ? ini.Read("Captions_" + preset, key) : "";
        if (raw != "")
        {
            source = CaptionSource.Preset;
            return CaptionConfig.Parse(raw, defaultAlign);
        }

        source = CaptionSource.Legacy;
        return new CaptionConfig(
            ini.Read(legacy, "Font", "Times New Roman"),
            ini.Read(legacy, "Size", "10"),
            ini.Read(legacy, "Alignment", defaultAlign),
            ini.Read(legacy, "SpaceBefore", "0"),
            ini.Read(legacy, "SpaceAfter", "0"),
            ini.Read(legacy, "Color", "#000000"),
            "1.0", "none",
            new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing" });
    }

    public HeadingConfig GetHeading(string preset) =>
        HeadingConfig.Parse(preset != "" ? ini.Read("Captions_" + preset, "Heading") : "");

    public string GetShortcut(ShortcutId id)
    {
        var (_, key, def) = Shortcuts.First(s => s.Id == id);
        var v = ini.Read("Shortcuts", key);
        return v == "" ? def : v;
    }

    public bool IsDarkTheme => !ini.Read("Settings", "Theme", "dark").Equals("light", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, char> ReadPresetKeys()
    {
        var result = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in ini.ReadSection("PresetKeys"))
            if (v.Length > 0) result[k] = char.ToUpperInvariant(v[0]);
        return result;
    }

    public void WritePresetKey(string preset, char key) =>
        ini.Write("PresetKeys", preset, char.ToUpperInvariant(key).ToString());

    public IReadOnlyDictionary<string, char> ResolveAndPersistKeys()
    {
        var keys = PresetKeys.Resolve(PresetNames(), ReadPresetKeys(), out var added);
        foreach (var (name, c) in added) WritePresetKey(name, c);
        return keys;
    }

    public IReadOnlyDictionary<string, DateTime> LastUsed()
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in ini.ReadSection("LastUsed"))
        {
            if (DateTime.TryParseExact(v, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                result[k] = t;
        }
        return result;
    }
}
