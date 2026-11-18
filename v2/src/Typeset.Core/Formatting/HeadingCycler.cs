namespace Typeset.Core;

public static class HeadingCycler
{
    /// <summary>Port of CycleHeading level math. outlineLevel outside 1..9 (body text is 10) counts as Normal (0).</summary>
    public static int NextLevel(int outlineLevel, int direction)
    {
        int cur = outlineLevel is >= 1 and <= 9 ? outlineLevel : 0;
        return Math.Clamp(cur + direction, 0, 9);
    }

    /// <summary>Word built-in style id: -1 is Normal, -2..-10 are Heading 1..9.</summary>
    public static int StyleFor(int level) => level is >= 1 and <= 9 ? -(level + 1) : -1;
}
