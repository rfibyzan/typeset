using System.Security.Cryptography;
using Typeset.Core.Update;

namespace Typeset.Core.Tests;

public class UpdateVerifyTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"typeset-verify-{Guid.NewGuid():N}.bin");
    private static readonly byte[] Content = "typeset update payload"u8.ToArray();

    public UpdateVerifyTests() => File.WriteAllBytes(_file, Content);

    public void Dispose()
    {
        try { File.Delete(_file); } catch (IOException) { }
    }

    private static string Sha => Convert.ToHexString(SHA256.HashData(Content)).ToLowerInvariant();

    [Fact] public void Verify_SizeMismatch_False()
        => Assert.False(PackageVerifier.Verify(_file, Content.Length + 1, null));

    [Fact] public void Verify_ShaMismatch_False()
        => Assert.False(PackageVerifier.Verify(_file, Content.Length, new string('0', 64)));

    [Fact] public void Verify_Match_True()
        => Assert.True(PackageVerifier.Verify(_file, Content.Length, Sha));

    [Fact] public void Verify_UppercaseSha_True()
        => Assert.True(PackageVerifier.Verify(_file, Content.Length, Sha.ToUpperInvariant()));

    [Fact] public void Verify_SizeZeroAndNoSha_True()
        => Assert.True(PackageVerifier.Verify(_file, 0, null));

    [Fact] public void Verify_SizeZeroChecksSha()
        => Assert.False(PackageVerifier.Verify(_file, 0, new string('a', 64)));

    [Fact] public void Verify_Missing_False()
        => Assert.False(PackageVerifier.Verify(_file + ".missing", 0, null));
}
