using System.Globalization;

namespace Typeset.Core;

public enum ShortcutId { Format, Switcher, CapTable, CapFig, Heading, Menu }

/// <summary>Where a caption config came from: the preset's <c>Captions_&lt;preset&gt;</c> entry or the legacy section.</summary>
public enum CaptionSource { Preset, Legacy }

/// <summary>Typed access to typeset.ini with 1.0.17 semantics. Holds no INI data: every call re-reads the file.</summary>
public sealed partial class TypesetStore(IniFile ini)
{
    private readonly IniFile _ini = ini;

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
        if (!_ini.Exists)
        {
            _ini.CreateEmptyUtf16();
            _ini.Write("Settings", "ActivePreset", "");
            _ini.Write("Settings", "Theme", "dark");
            _ini.Write("Settings", "AlwaysOnTop", "1");
            WriteCaptionDefaults("CaptionTabel", "Left");
            WriteCaptionDefaults("CaptionGambar", "Center");
        }
        else
        {
            FillColor("CaptionTabel");
            FillColor("CaptionGambar");
            if (_ini.Read("CaptionTabel", "Font") == "") WriteCaptionDefaults("CaptionTabel", "Left");
            if (_ini.Read("CaptionGambar", "Font") == "") WriteCaptionDefaults("CaptionGambar", "Center");
            if (_ini.Read("Settings", "Theme") == "") _ini.Write("Settings", "Theme", "dark");
            if (_ini.Read("Settings", "AlwaysOnTop") == "") _ini.Write("Settings", "AlwaysOnTop", "1");
        }
        foreach (var (_, key, def) in Shortcuts)
            if (_ini.Read("Shortcuts", key) == "") _ini.Write("Shortcuts", key, def);
    }

    private void FillColor(string section)
    {
        if (_ini.Read(section, "Color") == "") _ini.Write(section, "Color", "#000000");
    }

    private void WriteCaptionDefaults(string section, string align)
    {
        _ini.Write(section, "Font", "Times New Roman");
        _ini.Write(section, "Size", "10");
        _ini.Write(section, "Alignment", align);
        _ini.Write(section, "SpaceBefore", "6");
        _ini.Write(section, "SpaceAfter", "6");
        _ini.Write(section, "Color", "#000000");
    }

    private void MigrateOldIni()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(_ini.Path)) ?? "";
        var old = Path.Combine(dir, "doc_formatter.ini");
        if (!File.Exists(old)) return;
        try
        {
            if (!_ini.Exists) File.Move(old, _ini.Path);
            else File.Delete(old);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public string ActivePreset => _ini.Read("Settings", "ActivePreset");

    public void Activate(string name, DateTime now)
    {
        _ini.Write("Settings", "ActivePreset", name);
        _ini.Write("LastUsed", name, now.ToString(TimeFormat, CultureInfo.InvariantCulture));
    }

    public IReadOnlyList<string> PresetNames() => _ini.ReadSection("Presets").Select(kv => kv.Key).ToList();

    public string? RawPreset(string name)
    {
        var raw = _ini.Read("Presets", name);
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

        string raw = preset != "" ? _ini.Read("Captions_" + preset, key) : "";
        if (raw != "")
        {
            source = CaptionSource.Preset;
            return CaptionConfig.Parse(raw, defaultAlign);
        }

        source = CaptionSource.Legacy;
        return new CaptionConfig(
            _ini.Read(legacy, "Font", "Times New Roman"),
            _ini.Read(legacy, "Size", "10"),
            _ini.Read(legacy, "Alignment", defaultAlign),
            _ini.Read(legacy, "SpaceBefore", "0"),
            _ini.Read(legacy, "SpaceAfter", "0"),
            _ini.Read(legacy, "Color", "#000000"),
            "1.0", "none",
            new HashSet<string> { "font", "size", "color", "align", "before", "after", "spacing" });
    }

    public HeadingConfig GetHeading(string preset) =>
        HeadingConfig.Parse(preset != "" ? _ini.Read("Captions_" + preset, "Heading") : "");

    public string GetShortcut(ShortcutId id)
    {
        var (_, key, def) = Shortcuts.First(s => s.Id == id);
        var v = _ini.Read("Shortcuts", key);
        return v == "" ? def : v;
    }

    public bool IsDarkTheme => !_ini.Read("Settings", "Theme", "dark").Equals("light", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, char> ReadPresetKeys()
    {
        var result = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in _ini.ReadSection("PresetKeys"))
            if (v.Length > 0) result[k] = char.ToUpperInvariant(v[0]);
        return result;
    }

    public void WritePresetKey(string preset, char key) =>
        _ini.Write("PresetKeys", preset, char.ToUpperInvariant(key).ToString());

    public IReadOnlyDictionary<string, char> ResolveAndPersistKeys()
    {
        var keys = PresetKeys.Resolve(PresetNames(), ReadPresetKeys(), out var added);
        foreach (var (name, c) in added) WritePresetKey(name, c);
        return keys;
    }

    public IReadOnlyDictionary<string, DateTime> LastUsed()
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in _ini.ReadSection("LastUsed"))
        {
            if (DateTime.TryParseExact(v, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                result[k] = t;
        }
        return result;
    }
}
