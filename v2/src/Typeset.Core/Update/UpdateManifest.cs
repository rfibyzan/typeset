using System.Globalization;
using System.Text.Json;

namespace Typeset.Core.Update;

public static class UpdateEndpoints
{
    public const string ManifestUrl = "https://raw.githubusercontent.com/rfibyzan/typeset/main/update.json";
    public const string PackagePrefix = "https://github.com/rfibyzan/typeset/releases/download/";
    public const string ChangelogBase = "https://github.com/rfibyzan/typeset/releases";

    public static string ChangelogFor(string? version) =>
        string.IsNullOrWhiteSpace(version) ? ChangelogBase : $"{ChangelogBase}/tag/v{version.Trim()}";
}

public sealed record UpdateManifest(string Version, string Url, string Notes, long Size, string? Sha256)
{
    public bool IsNewerThan(string current) => AppVersion.Compare(Version, current) > 0;

    public static UpdateManifest? Parse(string json, IReadOnlyList<string> allowedUrlPrefixes)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json.TrimStart('\uFEFF'));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            if (!root.TryGetProperty("version", out var v) || v.ValueKind != JsonValueKind.String) return null;
            if (!root.TryGetProperty("url", out var u) || u.ValueKind != JsonValueKind.String) return null;
            var version = (v.GetString() ?? "").Trim();
            var url = u.GetString() ?? "";
            if (!IsValidVersion(version) || !IsAllowedUrl(url, allowedUrlPrefixes)) return null;

            var notes = root.TryGetProperty("notes", out var n) && n.ValueKind == JsonValueKind.String
                ? n.GetString() ?? "" : "";

            long size = 0;
            if (root.TryGetProperty("size", out var s))
            {
                if (s.ValueKind == JsonValueKind.Number) { if (!s.TryGetInt64(out size)) size = 0; }
                else if (s.ValueKind == JsonValueKind.String && !long.TryParse(s.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out size)) size = 0;
                if (size < 0) size = 0;
            }

            string? sha = null;
            if (root.TryGetProperty("sha256", out var h) && h.ValueKind != JsonValueKind.Null)
            {
                if (h.ValueKind != JsonValueKind.String) return null;
                var hex = (h.GetString() ?? "").Trim();
                if (hex.Length != 64) return null;
                foreach (var c in hex)
                    if (!Uri.IsHexDigit(c)) return null;
                sha = hex.ToLowerInvariant();
            }

            // Remote packages must be pinned by hash; only the dev-only file: packages may omit it.
            if (sha is null && !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null;

            return new UpdateManifest(version, url, notes, size, sha);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsValidVersion(string v)
    {
        if (v.Length < 1 || v.Length > 32) return false;
        foreach (var c in v)
        {
            var ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '+' || c == '-';
            if (!ok) return false;
        }
        return true;
    }

    private static bool IsAllowedUrl(string url, IReadOnlyList<string> prefixes)
    {
        if (url.Length == 0 || url.Contains((char)0x5C)) return false;
        foreach (var c in url)
            if (c > 0x7E || c <= 0x20 || c == (char)0x25) return false;
        foreach (var seg in url.Split('/', '?', '#'))
            if (seg == "..") return false;
        foreach (var p in prefixes)
            if (url.StartsWith(p, StringComparison.Ordinal)) return true;
        return false;
    }
}
