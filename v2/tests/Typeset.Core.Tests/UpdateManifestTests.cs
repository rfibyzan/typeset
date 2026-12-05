using Typeset.Core.Update;

namespace Typeset.Core.Tests;

public class UpdateManifestTests
{
    private static readonly string[] Allowed = { UpdateEndpoints.PackagePrefix };
    private const string GoodUrl = "https://github.com/rfibyzan/typeset/releases/download/v2.0.0/T.zip";
    private static readonly string Sha = new('A', 64);

    [Fact]
    public void AppVersion_MatchesBuildProps()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
        Assert.True(dir != null, "Directory.Build.props not found above the test assembly");
        var props = File.ReadAllText(Path.Combine(dir!.FullName, "Directory.Build.props"));
        var m = System.Text.RegularExpressions.Regex.Match(props, "<Version>([^<]+)</Version>");
        Assert.True(m.Success);
        Assert.Equal(AppVersion.Current, m.Groups[1].Value);
    }

    [Theory]
    [InlineData("2.0.0", "1.0.17", 1)]
    [InlineData("1.0.17", "1.0.15", 1)]
    [InlineData("1.0.9", "1.0.10", -1)]
    [InlineData("2.0", "2.0.0", 0)]
    [InlineData("2.0.0-dev", "2.0.0", 0)]
    [InlineData("x", "0", 0)]
    public void Compare(string a, string b, int sign)
    {
        Assert.Equal(sign, Math.Sign(AppVersion.Compare(a, b)));
    }

    [Fact]
    public void Parse_Valid()
    {
        var m = UpdateManifest.Parse(
            $"{{\"version\":\" 2.0.1 \",\"url\":\"{GoodUrl}\",\"notes\":\"hi\",\"size\":1234,\"sha256\":\"{Sha}\"}}", Allowed);
        Assert.NotNull(m);
        Assert.Equal("2.0.1", m!.Version);
        Assert.Equal(GoodUrl, m.Url);
        Assert.Equal("hi", m.Notes);
        Assert.Equal(1234, m.Size);
        Assert.Equal(Sha.ToLowerInvariant(), m.Sha256);

        var bare = UpdateManifest.Parse($"{{\"version\":\"2.0.1\",\"url\":\"{GoodUrl}\",\"size\":\"abc\",\"sha256\":\"{Sha}\"}}", Allowed);
        Assert.NotNull(bare);
        Assert.Equal("", bare!.Notes);
        Assert.Equal(0, bare.Size);
        Assert.Equal(Sha.ToLowerInvariant(), bare.Sha256);
    }

    [Fact]
    public void Parse_Bom()
    {
        var m = UpdateManifest.Parse($"\uFEFF{{\"version\":\"2.0.1\",\"url\":\"{GoodUrl}\",\"sha256\":\"{Sha}\"}}", Allowed);
        Assert.NotNull(m);
    }

    [Fact]
    public void Parse_HttpsRequiresSha()
    {
        Assert.Null(UpdateManifest.Parse($"{{\"version\":\"2.0.1\",\"url\":\"{GoodUrl}\"}}", Allowed));
    }

    [Fact]
    public void Parse_FileUrlNeedsNoSha()
    {
        var m = UpdateManifest.Parse("{\"version\":\"2.0.1\",\"url\":\"file:///C:/t/T.zip\"}", new[] { "file:///" });
        Assert.NotNull(m);
        Assert.Null(m!.Sha256);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"version\":1,\"url\":\"…\"}")]
    [InlineData("{\"version\":\"2.0.0\"}")]
    public void Parse_RejectsMalformed(string json)
    {
        Assert.Null(UpdateManifest.Parse(json, Allowed));
    }

    [Theory]
    [InlineData("http://github.com/rfibyzan/typeset/releases/download/v2.0.0/T.zip")]
    [InlineData("https://github.com/someone/typeset/releases/download/v2.0.0/T.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/../../evil/T.zip")]
    [InlineData("https://github.com.evil.io/rfibyzan/typeset/releases/download/v2/T.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/v2\\..\\T.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/v2/T 1.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/%2e%2e/%2e%2e/evil/T.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/%2E%2E/evil/T.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/v2%2fT.zip")]
    [InlineData("https://github.com/rfibyzan/typeset/releases/download/v2/T\u00e9.zip")]
    public void Parse_RejectsForeignUrl(string url)
    {
        var json = "{\"version\":\"2.0.1\",\"url\":\"" + url.Replace("\\", "\\\\") + "\"}";
        Assert.Null(UpdateManifest.Parse(json, Allowed));
    }

    [Fact]
    public void Parse_RejectsBadVersion()
    {
        Assert.Null(UpdateManifest.Parse($"{{\"version\":\"1/../x\",\"url\":\"{GoodUrl}\"}}", Allowed));
    }

    [Fact]
    public void Parse_SizeStringStrict()
    {
        var m = UpdateManifest.Parse($"{{\"version\":\"2.0.1\",\"url\":\"{GoodUrl}\",\"size\":\"-5\",\"sha256\":\"{Sha}\"}}", Allowed);
        Assert.Equal(0, m!.Size);
    }

    [Fact]
    public void Parse_RejectsBadSha()
    {
        Assert.Null(UpdateManifest.Parse($"{{\"version\":\"2.0.1\",\"url\":\"{GoodUrl}\",\"sha256\":\"abc\"}}", Allowed));
    }

    [Fact]
    public void IsNewer()
    {
        var a = new UpdateManifest("2.0.0", GoodUrl, "", 0, null);
        var b = new UpdateManifest("2.0.1", GoodUrl, "", 0, null);
        var current = new UpdateManifest(AppVersion.Current, GoodUrl, "", 0, null);
        Assert.False(a.IsNewerThan("2.0.0"));
        Assert.True(b.IsNewerThan("2.0.0"));
        Assert.False(current.IsNewerThan(AppVersion.Current));
    }

    [Fact]
    public void Changelog()
    {
        Assert.Equal("https://github.com/rfibyzan/typeset/releases", UpdateEndpoints.ChangelogFor(null));
        Assert.Equal("https://github.com/rfibyzan/typeset/releases/tag/v2.0.1", UpdateEndpoints.ChangelogFor("2.0.1"));
    }
}
