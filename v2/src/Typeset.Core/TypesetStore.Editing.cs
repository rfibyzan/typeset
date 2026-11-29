using Typeset.Core.Editing;

namespace Typeset.Core;

public sealed partial class TypesetStore
{
    public bool AlwaysOnTop => _ini.Read("Settings", "AlwaysOnTop", "1") != "0";

    public void SetAlwaysOnTop(bool on) => _ini.Write("Settings", "AlwaysOnTop", on ? "1" : "0");

    /// <summary>Smart Inline Format (1.0.16+). On unless the INI says 0; a missing key is not written, as in 1.0.17.</summary>
    public bool SmartInline => _ini.Read("Settings", "SmartInline", "1") != "0";

    public void SetSmartInline(bool on) => _ini.Write("Settings", "SmartInline", on ? "1" : "0");

    public void SetTheme(bool dark) => _ini.Write("Settings", "Theme", dark ? "dark" : "light");

    public void SetShortcut(ShortcutId id, string display)
    {
        var (_, key, _) = Shortcuts.First(s => s.Id == id);
        _ini.Write("Shortcuts", key, display);
    }

    /// <summary>Compares parsed combos, not strings. Heading owns its modifiers plus Left and Right.</summary>
    public string? CheckShortcut(ShortcutId id, string display)
    {
        var mine = CombosOf(id, display);
        foreach (var (otherId, _, _) in Shortcuts)
        {
            if (otherId == id) continue;
            var theirs = CombosOf(otherId, GetShortcut(otherId));
            if (mine.Any(m => theirs.Contains(m))) return "Shortcut already in use";
        }
        return null;
    }

    private static List<HotkeySpec> CombosOf(ShortcutId id, string display)
    {
        if (id == ShortcutId.Heading)
        {
            var mods = ShortcutParser.ParseModifiers(display);
            return mods is uint m ? [new(m, 0x25), new(m, 0x27)] : [];
        }
        var spec = ShortcutParser.Parse(display);
        return spec is HotkeySpec s ? [s] : [];
    }

    public void Reset()
    {
        File.Delete(_ini.Path);
        EnsureDefaults();
    }

    public PresetDraft LoadDraft(string name)
    {
        var raw = RawPreset(name);
        var body = raw == null ? null : PresetConfig.Parse(raw);
        return new PresetDraft
        {
            Body = body == null ? PresetDraft.NewDefault().Body : StyleDraft.From(body),
            Table = StyleDraft.From(GetCaption(name, CaptionKind.Table)),
            Figure = StyleDraft.From(GetCaption(name, CaptionKind.Figure)),
            Heading = StyleDraft.From(GetHeading(name)),
        };
    }

    public void SaveDraft(string name, PresetDraft d)
    {
        _ini.Write("Presets", name, PresetPack.Body(d.Body));
        var sec = "Captions_" + name;
        _ini.Write(sec, "Tabel", PresetPack.Caption(d.Table));
        _ini.Write(sec, "Gambar", PresetPack.Caption(d.Figure));
        _ini.Write(sec, "Heading", PresetPack.Heading(d.Heading));
        if (ActivePreset.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            MirrorLegacy("CaptionTabel", d.Table);
            MirrorLegacy("CaptionGambar", d.Figure);
        }
    }

    private void MirrorLegacy(string section, StyleDraft s)
    {
        _ini.Write(section, "Font", s.Font);
        _ini.Write(section, "Size", s.Size);
        _ini.Write(section, "Alignment", s.Align);
        _ini.Write(section, "SpaceBefore", s.Before);
        _ini.Write(section, "SpaceAfter", s.After);
        _ini.Write(section, "Color", s.Color);
    }

    /// <summary>The stored <c>[Captions_&lt;preset&gt;]</c> value (<c>Tabel</c>, <c>Gambar</c> or <c>Heading</c>), "" when missing.</summary>
    public string ReadCaptionRaw(string preset, string key) => _ini.Read("Captions_" + preset, key);

    /// <summary>Writes a preset's packs as given. Empty caption values are not written, so no defaults are filled in.</summary>
    public void WriteImportedPreset(string name, string body, string tabel, string gambar, string heading)
    {
        _ini.Write("Presets", name, body);
        var sec = "Captions_" + name;
        if (tabel != "") _ini.Write(sec, "Tabel", tabel);
        if (gambar != "") _ini.Write(sec, "Gambar", gambar);
        if (heading != "") _ini.Write(sec, "Heading", heading);
    }

    public string? CreatePreset(string name, PresetDraft from)
    {
        name = name.Trim();
        var err = Editing.PresetNames.Error(name, PresetNames());
        if (err != null) return err;
        SaveDraft(name, from);
        Activate(name, DateTime.Now);
        ResolveAndPersistKeys();
        return null;
    }

    public string? RenamePreset(string oldName, string newName)
    {
        newName = newName.Trim();
        if (oldName == newName) return null;
        var err = Editing.PresetNames.Error(newName, PresetNames(), oldName);
        if (err != null) return err;
        var oldVal = RawPreset(oldName);
        if (oldVal == null) return "Preset not found: " + oldName;

        _ini.DeleteKey("Presets", oldName);
        _ini.Write("Presets", newName, oldVal);

        var caseOnly = newName.Equals(oldName, StringComparison.OrdinalIgnoreCase);
        string oldSec = "Captions_" + oldName, newSec = "Captions_" + newName;
        foreach (var key in new[] { "Tabel", "Gambar", "Heading" })
        {
            var v = _ini.Read(oldSec, key);
            if (v != "") _ini.Write(newSec, key, v);
        }
        if (!caseOnly) _ini.DeleteSection(oldSec);

        if (ActivePreset.Equals(oldName, StringComparison.OrdinalIgnoreCase))
            _ini.Write("Settings", "ActivePreset", newName);

        MoveKey("LastUsed", oldName, newName);
        MoveKey("PresetKeys", oldName, newName);
        return null;
    }

    private void MoveKey(string section, string oldName, string newName)
    {
        var v = _ini.Read(section, oldName);
        if (v == "") return;
        _ini.DeleteKey(section, oldName);
        _ini.Write(section, newName, v);
    }

    public void DeletePreset(string name)
    {
        _ini.DeleteKey("Presets", name);
        _ini.DeleteSection("Captions_" + name);
        _ini.DeleteKey("LastUsed", name);
        _ini.DeleteKey("PresetKeys", name);
        if (ActivePreset.Equals(name, StringComparison.OrdinalIgnoreCase))
            _ini.Write("Settings", "ActivePreset", PresetNames().FirstOrDefault() ?? "");
    }

    public string? SetPresetKey(string name, char letter)
    {
        letter = char.ToUpperInvariant(letter);
        if (!PresetNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return "Preset not found: " + name;
        if (!PresetKeys.Order.Contains(letter)) return $"Letter {letter} is not available";
        foreach (var (other, c) in ResolveAndPersistKeys())
            if (c == letter && !other.Equals(name, StringComparison.OrdinalIgnoreCase))
                return $"Letter {letter} is used by {other}";
        WritePresetKey(name, letter);
        return null;
    }
}
