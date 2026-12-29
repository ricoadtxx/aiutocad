namespace Aiutocad.Core.Tools.Draw;

/// <summary>Pure 2D geometry. Points are [x, y] in drawing units.</summary>
public static class DrawGeometry
{
    public static double Distance(double[] a, double[] b) => double.Hypot(b[0] - a[0], b[1] - a[1]);

    /// <summary>Sum of segment lengths; with <paramref name="closed"/> also the segment from the last point to the first.</summary>
    public static double PolylineLength(IReadOnlyList<double[]> points, bool closed)
    {
        var length = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            length += Distance(points[i - 1], points[i]);
        }
        return closed && points.Count > 1 ? length + Distance(points[^1], points[0]) : length;
    }

    /// <summary>Absolute shoelace area of the closed ring. A self-intersecting ring gives the net of its signed parts.</summary>
    public static double PolygonArea(IReadOnlyList<double[]> points)
    {
        var twice = 0.0;
        // Relative to the first point: large survey coordinates would otherwise cancel away the precision.
        for (var i = 2; i < points.Count; i++)
        {
            twice += ((points[i - 1][0] - points[0][0]) * (points[i][1] - points[0][1]))
                - ((points[i][0] - points[0][0]) * (points[i - 1][1] - points[0][1]));
        }
        return Math.Abs(twice) / 2;
    }

    /// <summary>(cx + 1) vertical lines (left to right), then (cy + 1) horizontal lines (bottom to top). cx and cy are cell counts.</summary>
    public static IReadOnlyList<(double[] Start, double[] End)> GridLines(double[] origin, double sx, double sy, int cx, int cy)
    {
        var lines = new List<(double[] Start, double[] End)>();
        var right = origin[0] + (cx * sx);
        var top = origin[1] + (cy * sy);
        for (var i = 0; i <= cx; i++)
        {
            var x = origin[0] + (i * sx);
            lines.Add(([x, origin[1]], [x, top]));
        }
        for (var j = 0; j <= cy; j++)
        {
            var y = origin[1] + (j * sy);
            lines.Add(([origin[0], y], [right, y]));
        }
        return lines;
    }

    /// <summary>
    /// A point on the dimension line: the midpoint of start-end shifted perpendicular by <paramref name="offset"/>.
    /// Positive offset is to the LEFT when looking from start to end (counterclockwise normal), negative to the right.
    /// start and end must differ.
    /// </summary>
    public static double[] DimensionLinePoint(double[] start, double[] end, double offset)
    {
        var dx = end[0] - start[0];
        var dy = end[1] - start[1];
        var length = double.Hypot(dx, dy);
        return [((start[0] + end[0]) / 2) - (dy / length * offset), ((start[1] + end[1]) / 2) + (dx / length * offset)];
    }
}
