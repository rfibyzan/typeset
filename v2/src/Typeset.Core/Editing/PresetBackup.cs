using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Typeset.Core.Editing;

public readonly record struct ImportResult(int Imported, int Renamed, int Skipped);

/// <summary>The JSON preset backup shared with Typeset 1.0.17 (it ignores the optional "key").</summary>
public static class PresetBackup
{
    public static string Export(TypesetStore store, DateTime now)
    {
        var keys = store.ReadPresetKeys();
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteString("app", "Typeset");
            w.WriteString("kind", "presets");
            w.WriteNumber("version", 1);
            w.WriteString("exported", now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture));
            w.WriteStartObject("presets");
            foreach (var name in store.PresetNames())
            {
                w.WriteStartObject(name);
                w.WriteString("pack", store.RawPreset(name) ?? "");
                w.WriteString("tabel", store.ReadCaptionRaw(name, "Tabel"));
                w.WriteString("gambar", store.ReadCaptionRaw(name, "Gambar"));
                w.WriteString("heading", store.ReadCaptionRaw(name, "Heading"));
                if (keys.TryGetValue(name, out var k)) w.WriteString("key", k.ToString());
                w.WriteEndObject();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>Null when <paramref name="json"/> is not a Typeset preset backup; nothing is written then.</summary>
    public static ImportResult? Import(TypesetStore store, string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json.TrimStart('\uFEFF')); }
        catch (JsonException) { return null; }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || Str(root, "app") != "Typeset" || Str(root, "kind") != "presets"
                || !root.TryGetProperty("presets", out var presets) || presets.ValueKind != JsonValueKind.Object)
                return null;

            var names = store.PresetNames().ToList();
            var used = new HashSet<char>();
            foreach (var n in names)
                if (store.ReadPresetKeys().TryGetValue(n, out var c)) used.Add(c);

            int imported = 0, renamed = 0, skipped = 0;
            foreach (var p in presets.EnumerateObject())
            {
                var name = p.Name.Trim();
                if (p.Value.ValueKind != JsonValueKind.Object || PresetNames.Error(name, []) != null) { skipped++; continue; }

                var target = name;
                if (Exists(names, target))
                {
                    target = name + " (imported)";
                    for (int i = 2; Exists(names, target); i++) target = $"{name} (imported) {i}";
                    renamed++;
                }

                var e = p.Value;
                var body = PresetConfig.Parse(Str(e, "pack"));
                var bodyDraft = body == null ? PresetDraft.NewDefault().Body : StyleDraft.From(body);
                store.WriteImportedPreset(target, PresetPack.Body(bodyDraft),
                    Repack(Str(e, "tabel"), r => PresetPack.Caption(StyleDraft.From(CaptionConfig.Parse(r, "Left")))),
                    Repack(Str(e, "gambar"), r => PresetPack.Caption(StyleDraft.From(CaptionConfig.Parse(r, "Center")))),
                    Repack(Str(e, "heading"), r => PresetPack.Heading(StyleDraft.From(HeadingConfig.Parse(r)))));
                names.Add(target);
                imported++;

                var key = Str(e, "key");
                if (key.Length > 0)
                {
                    var c = char.ToUpperInvariant(key[0]);
                    if (PresetKeys.Order.Contains(c) && used.Add(c)) store.WritePresetKey(target, c);
                }
            }
            store.ResolveAndPersistKeys();
            return new ImportResult(imported, renamed, skipped);
        }
    }

    private static bool Exists(List<string> names, string n) => names.Contains(n, StringComparer.OrdinalIgnoreCase);

    private static string Repack(string raw, Func<string, string> pack) => raw.Trim() == "" ? "" : pack(raw);

    private static string Str(JsonElement o, string prop) =>
        o.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
