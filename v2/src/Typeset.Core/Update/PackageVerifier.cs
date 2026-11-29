using System.Security.Cryptography;

namespace Typeset.Core.Update;

public static class PackageVerifier
{
    /// <summary>
    /// True when <paramref name="file"/> exists and matches the manifest. <paramref name="expectedSize"/> 0 skips the
    /// size check; a null <paramref name="sha256"/> skips the hash check (hex, any case).
    /// </summary>
    public static bool Verify(string file, long expectedSize, string? sha256)
    {
        try
        {
            var info = new FileInfo(file);
            if (!info.Exists) return false;
            if (expectedSize > 0 && info.Length != expectedSize) return false;
            if (sha256 is null) return true;

            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            var actual = Convert.ToHexString(SHA256.HashData(stream));
            return string.Equals(actual, sha256.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
