using Typeset.Core;

namespace Typeset.Core.Tests;

public class ShortcutCaptureTests : IDisposable
{
    private static string Fixture =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "typeset-2026-11-18.ini");

    private readonly List<string> _dirs = [];

    public void Dispose()
    {
        foreach (var d in _dirs)
            try { Directory.Delete(d, true); } catch (IOException) { }
    }

    private TypesetStore Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"typeset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var p = Path.Combine(dir, "typeset.ini");
        File.Copy(Fixture, p);
        return new TypesetStore(new IniFile(p));
    }

    [Theory]
    [InlineData(2 | 4, 0x46u, false, "Ctrl+Shift+F", null)]
    [InlineData(8 | 4, 0x5Au, false, "Shift+Win+Z", null)]
    [InlineData(2, 0x70u, false, "Ctrl+F1", null)]
    [InlineData(1, 0x20u, false, "Alt+Space", null)]
    [InlineData(2 | 1, 0x27u, true, "Ctrl+Alt", null)]
    [InlineData(2, 0x27u, false, null, "Arrow keys are reserved for Heading")]
    [InlineData(2, 0x46u, true, null, "Heading requires an arrow key")]
    [InlineData(0, 0x46u, false, null, "Include Ctrl/Shift/Alt/Win")]
    [InlineData(2, 0x0Du, false, null, "Key not supported")]
    [InlineData(2, 0x09u, false, null, "Key not supported")]
    [InlineData(2, 0x08u, false, null, "Key not supported")]
    [InlineData(2, 0xBAu, false, null, "Key not supported")]
    public void FromKey(uint mods, uint vk, bool heading, string? display, string? error)
    {
        var r = ShortcutCapture.FromKey(mods, vk, heading);
        Assert.Equal(display, r.Display);
        Assert.Equal(error, r.Error);
    }

    [Fact]
    public void Every_Display_Parses()
    {
        var keys = new List<uint>();
        for (uint k = 'A'; k <= 'Z'; k++) keys.Add(k);
        for (uint k = '0'; k <= '9'; k++) keys.Add(k);
        for (uint k = 0x70; k <= 0x87; k++) keys.Add(k);
        keys.AddRange([0x20u, 0x21, 0x22, 0x23, 0x24, 0x2D, 0x2E]);
        foreach (var k in keys)
            for (uint m = 1; m < 16; m++)
            {
                var r = ShortcutCapture.FromKey(m, k, false);
                Assert.NotNull(r.Display);
                var spec = ShortcutParser.Parse(r.Display!);
                Assert.NotNull(spec);
                Assert.Equal(new HotkeySpec(m, k), spec!.Value);
            }
    }

    [Fact]
    public void Check_RejectsSameAsOther() =>
        Assert.Equal("Shortcut already in use", Make().CheckShortcut(ShortcutId.CapFig, "ctrl+shift+f"));

    [Fact]
    public void Check_RejectsSameComboDifferentOrder() =>
        Assert.Equal("Shortcut already in use", Make().CheckShortcut(ShortcutId.CapFig, "Shift+Win+Z"));

    [Fact]
    public void Check_RejectsHeadingArrow() =>
        Assert.Equal("Shortcut already in use", Make().CheckShortcut(ShortcutId.Format, "Ctrl+Alt+Right"));

    [Fact]
    public void Check_HeadingAgainstOthers()
    {
        var s = Make();
        s.SetShortcut(ShortcutId.Format, "Ctrl+Alt+Left");
        Assert.Equal("Shortcut already in use", s.CheckShortcut(ShortcutId.Heading, "Ctrl+Alt"));
    }

    [Fact]
    public void Check_SameIdIsFine() =>
        Assert.Null(Make().CheckShortcut(ShortcutId.Format, "Ctrl+Shift+F"));

    [Fact]
    public void Check_FreeComboIsFine() =>
        Assert.Null(Make().CheckShortcut(ShortcutId.Format, "Ctrl+Shift+K"));

    [Fact]
    public void SetShortcut_Persists()
    {
        var s = Make();
        s.SetShortcut(ShortcutId.Format, "Ctrl+F1");
        Assert.Equal("Ctrl+F1", s.GetShortcut(ShortcutId.Format));
    }

    [Theory]
    [InlineData(0x10u)] [InlineData(0x11u)] [InlineData(0x12u)] [InlineData(0x5Bu)] [InlineData(0x5Cu)]
    [InlineData(0xA0u)] [InlineData(0xA1u)] [InlineData(0xA2u)] [InlineData(0xA3u)] [InlineData(0xA4u)] [InlineData(0xA5u)]
    public void ModifierKeys_ArePending(uint vk)
    {
        foreach (var heading in new[] { false, true })
            foreach (var mods in new uint[] { 0, 2, 2 | 4 })
                Assert.True(ShortcutCapture.FromKey(mods, vk, heading).IsPending);
    }

    [Fact]
    public void Rejections_AreNotPending() =>
        Assert.False(ShortcutCapture.FromKey(0, 0x46, false).IsPending);

    [Fact]
    public void Check_HeadingIgnoresNonArrowOverlap()
    {
        var s = Make();
        s.SetShortcut(ShortcutId.Format, "Ctrl+Alt+K");
        Assert.Null(s.CheckShortcut(ShortcutId.Heading, "Ctrl+Alt"));
    }

    [Fact]
    public void FromKey_HeadingAcceptsUpArrow()
    {
        var r = ShortcutCapture.FromKey(2 | 1, 0x26, true);
        Assert.Equal("Ctrl+Alt", r.Display);
        Assert.Null(r.Error);
    }
}
