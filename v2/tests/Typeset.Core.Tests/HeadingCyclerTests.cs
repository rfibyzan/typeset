using Typeset.Core;

namespace Typeset.Core.Tests;

public class HeadingCyclerTests
{
    [Fact]
    public void NextLevel()
    {
        Assert.Equal(1, HeadingCycler.NextLevel(10, 1));
        Assert.Equal(2, HeadingCycler.NextLevel(3, -1));
        Assert.Equal(9, HeadingCycler.NextLevel(9, 1));
        Assert.Equal(0, HeadingCycler.NextLevel(10, -1));
    }

    [Fact]
    public void StyleFor()
    {
        Assert.Equal(-1, HeadingCycler.StyleFor(0));
        Assert.Equal(-3, HeadingCycler.StyleFor(2));
    }
}
