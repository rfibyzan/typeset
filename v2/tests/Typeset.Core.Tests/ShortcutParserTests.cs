using Typeset.Core;

namespace Typeset.Core.Tests;

public class ShortcutParserTests
{
    [Theory]
    [InlineData("Ctrl+Shift+F", 6u, 0x46u)]
    [InlineData("Win+Shift+Z", 12u, 0x5Au)]
    [InlineData("Ctrl+Alt+F5", 3u, 0x74u)]
    [InlineData("Ctrl+PgDn", 2u, 0x22u)]
    [InlineData("Ctrl+PgUp", 2u, 0x21u)]
    [InlineData("Ctrl+Space", 2u, 0x20u)]
    [InlineData("Alt+Delete", 1u, 0x2Eu)]
    [InlineData("Alt+Insert", 1u, 0x2Du)]
    [InlineData("Alt+Home", 1u, 0x24u)]
    [InlineData("Alt+End", 1u, 0x23u)]
    [InlineData("Ctrl+Left", 2u, 0x25u)]
    [InlineData("Ctrl+Up", 2u, 0x26u)]
    [InlineData("Ctrl+Right", 2u, 0x27u)]
    [InlineData("Ctrl+Down", 2u, 0x28u)]
    [InlineData("Ctrl+F24", 2u, 0x87u)]
    [InlineData("Ctrl+F1", 2u, 0x70u)]
    [InlineData("Ctrl+7", 2u, 0x37u)]
    [InlineData("Ctrl + shift + f", 6u, 0x46u)]
    public void Parse_valid(string s, uint mods, uint vk)
    {
        Assert.Equal(new HotkeySpec(mods, vk), ShortcutParser.Parse(s));
    }

    [Theory]
    [InlineData("F")]
    [InlineData("Hyper+F")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+;")]
    [InlineData("Ctrl+Foo")]
    [InlineData("Ctrl+")]
    [InlineData("")]
    public void Parse_invalid(string s)
    {
        Assert.Null(ShortcutParser.Parse(s));
    }

    [Fact]
    public void ParseModifiers_works()
    {
        Assert.Equal(3u, ShortcutParser.ParseModifiers("Ctrl+Alt"));
        Assert.Equal(8u, ShortcutParser.ParseModifiers("Win"));
        Assert.Null(ShortcutParser.ParseModifiers("Ctrl+Hyper"));
        Assert.Null(ShortcutParser.ParseModifiers(""));
    }
}
