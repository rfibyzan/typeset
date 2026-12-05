using System.Globalization;

namespace Typeset.Core.Drawing;

public enum SvgOp { Move, Line, Cubic, Close }

/// <summary>One path segment. Move and Line use only <see cref="X"/>, <see cref="Y"/>; Cubic also has two control points.</summary>
public readonly record struct SvgSegment(SvgOp Op, double X1, double Y1, double X2, double Y2, double X, double Y);

/// <summary>
/// The subset of SVG path data that figcraft exports for outlined text: absolute M, L, C and Z. Anything else is
/// rejected, so a re-export with other commands fails loudly instead of drawing garbage.
/// </summary>
public static class SvgPath
{
    public static IReadOnlyList<SvgSegment> Parse(string d)
    {
        var result = new List<SvgSegment>();
        int i = 0;
        char command = '\0';
        while (true)
        {
            SkipSeparators(d, ref i);
            if (i >= d.Length)
                break;
            char ch = d[i];
            if (char.IsLetter(ch))
            {
                if (ch is not ('M' or 'L' or 'C' or 'Z'))
                    throw new FormatException($"Unsupported path command '{ch}' at {i}.");
                command = ch;
                i++;
                if (ch == 'Z')
                    result.Add(new SvgSegment(SvgOp.Close, 0, 0, 0, 0, 0, 0));
                continue;
            }
            switch (command)
            {
                case 'M':
                case 'L':
                {
                    double x = Number(d, ref i), y = Number(d, ref i);
                    result.Add(new SvgSegment(command == 'M' ? SvgOp.Move : SvgOp.Line, 0, 0, 0, 0, x, y));
                    // Pairs after a moveto are implicit linetos.
                    command = 'L';
                    break;
                }
                case 'C':
                {
                    double x1 = Number(d, ref i), y1 = Number(d, ref i);
                    double x2 = Number(d, ref i), y2 = Number(d, ref i);
                    double x = Number(d, ref i), y = Number(d, ref i);
                    result.Add(new SvgSegment(SvgOp.Cubic, x1, y1, x2, y2, x, y));
                    break;
                }
                default:
                    throw new FormatException($"Number without a command at {i}.");
            }
        }
        return result;
    }

    public static IReadOnlyList<SvgSegment> Transform(IReadOnlyList<SvgSegment> path, double a, double b, double c, double d, double e, double f)
    {
        (double, double) T(double x, double y) => (a * x + c * y + e, b * x + d * y + f);
        var result = new List<SvgSegment>(path.Count);
        foreach (SvgSegment s in path)
        {
            if (s.Op == SvgOp.Close)
            {
                result.Add(s);
                continue;
            }
            var (x, y) = T(s.X, s.Y);
            var (x1, y1) = s.Op == SvgOp.Cubic ? T(s.X1, s.Y1) : (0, 0);
            var (x2, y2) = s.Op == SvgOp.Cubic ? T(s.X2, s.Y2) : (0, 0);
            result.Add(new SvgSegment(s.Op, x1, y1, x2, y2, x, y));
        }
        return result;
    }

    /// <summary>The box around every end point and control point: (left, top, width, height).</summary>
    public static (double X, double Y, double W, double H) Bounds(IReadOnlyList<SvgSegment> path)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        void Add(double x, double y)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }
        foreach (SvgSegment s in path)
        {
            if (s.Op == SvgOp.Close)
                continue;
            if (s.Op == SvgOp.Cubic)
            {
                Add(s.X1, s.Y1);
                Add(s.X2, s.Y2);
            }
            Add(s.X, s.Y);
        }
        return minX > maxX ? (0, 0, 0, 0) : (minX, minY, maxX - minX, maxY - minY);
    }

    /// <summary>The uniform scale that fits content into a box, and the offsets that center it.</summary>
    public static (double Scale, double OffsetX, double OffsetY) Fit(double boxW, double boxH, double contentW, double contentH)
    {
        if (contentW <= 0 || contentH <= 0)
            return (1, 0, 0);
        double scale = Math.Min(boxW / contentW, boxH / contentH);
        return (scale, (boxW - contentW * scale) / 2, (boxH - contentH * scale) / 2);
    }

    private static void SkipSeparators(string d, ref int i)
    {
        while (i < d.Length && (char.IsWhiteSpace(d[i]) || d[i] == ','))
            i++;
    }

    private static double Number(string d, ref int i)
    {
        SkipSeparators(d, ref i);
        int start = i;
        if (i < d.Length && (d[i] == '-' || d[i] == '+'))
            i++;
        bool dot = false;
        while (i < d.Length && (char.IsDigit(d[i]) || (d[i] == '.' && !dot)))
        {
            if (d[i] == '.')
                dot = true;
            i++;
        }
        if (i < d.Length && (d[i] == 'e' || d[i] == 'E'))
        {
            i++;
            if (i < d.Length && (d[i] == '-' || d[i] == '+'))
                i++;
            while (i < d.Length && char.IsDigit(d[i]))
                i++;
        }
        if (i == start)
            throw new FormatException($"Expected a number at {start}.");
        return double.Parse(d.AsSpan(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
