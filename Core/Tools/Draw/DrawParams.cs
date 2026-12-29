using System.ComponentModel;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Tools.Survey;

namespace Aiutocad.Core.Tools.Draw;

[Description("Draw one 2D polyline. The user sees a confirmation card first.")]
public sealed record DrawPolylineParams(
    [property: Description("2 to 1000 points, each [x, y] in the unit given by units, in drawing order. Consecutive points must differ. Do not repeat the first point to close; set closed instead.")] IReadOnlyList<double[]> Points,
    [property: Description(DrawChecks.UnitsText)] string Units,
    [property: Description("Connect the last point back to the first. Default false; needs at least 3 points.")] bool Closed = false,
    [property: Description(DrawChecks.LayerText)] string? Layer = null) : IToolParameters
{
    public const int MaxPoints = 1000;

    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        var min = Closed ? 3 : 2;
        if (Points.Count < min || Points.Count > MaxPoints)
        {
            errors.Add(new ToolError("$.points", $"Needs {min} to {MaxPoints} points.", $"{min} to {MaxPoints} [x, y] points"));
        }
        else
        {
            for (var i = 0; i < Points.Count; i++)
            {
                DrawChecks.Point(Points[i], $"$.points[{i}]", errors);
            }
            if (errors.Count == 0)
            {
                for (var i = Closed ? 0 : 1; i < Points.Count; i++)
                {
                    var previous = Points[i == 0 ? Points.Count - 1 : i - 1];
                    if (DrawGeometry.Distance(previous, Points[i]) <= Tolerance.Length)
                    {
                        errors.Add(new ToolError($"$.points[{i}]", "Coincides with the previous point of the polyline.", "A different point"));
                    }
                }
            }
        }
        DrawChecks.Common(Units, Layer, errors);
        return errors;
    }

    /// <summary>Canonical length symbol of <see cref="Units"/>, or null when it does not validate.</summary>
    public string? CanonicalUnits() => DrawChecks.Canonical(Units);
}

[Description("Draw one circle. The user sees a confirmation card first.")]
public sealed record DrawCircleParams(
    [property: Description("Center [x, y] in the unit given by units.")] double[] Center,
    [property: Description("Radius (not diameter), greater than 0, in the unit given by units.")] double Radius,
    [property: Description(DrawChecks.UnitsText)] string Units,
    [property: Description(DrawChecks.LayerText)] string? Layer = null) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        var centerOk = DrawChecks.Point(Center, "$.center", errors);
        if (DrawChecks.Positive(Radius, "$.radius", errors) && centerOk
            && !(DrawChecks.InRange(Math.Abs(Center[0]) + Radius) && DrawChecks.InRange(Math.Abs(Center[1]) + Radius)))
        {
            errors.Add(new ToolError("$.radius", "The circle leaves the coordinate limit.", DrawChecks.LimitText));
        }
        DrawChecks.Common(Units, Layer, errors);
        return errors;
    }

    public string? CanonicalUnits() => DrawChecks.Canonical(Units);
}

[Description("Add one single-line text. The user sees a confirmation card first.")]
public sealed record AddTextParams(
    [property: Description("Insertion point [x, y] (left end of the baseline) in the unit given by units.")] double[] Position,
    [property: Description("The text, 1 to 500 characters on one line.")] string Text,
    [property: Description("Text height in the unit given by units, greater than 0 and at most 100000.")] double Height,
    [property: Description(DrawChecks.UnitsText)] string Units,
    [property: Description("Rotation in degrees, counterclockwise from the X axis, -360 to 360. Default 0.")] double RotationDeg = 0,
    [property: Description(DrawChecks.LayerText)] string? Layer = null) : IToolParameters
{
    public const int MaxTextLength = 500;

    public const double MaxHeight = 1e5;

    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        DrawChecks.Point(Position, "$.position", errors);
        if (string.IsNullOrWhiteSpace(Text) || Text.Length > MaxTextLength
            || Text.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029'))
        {
            errors.Add(new ToolError("$.text", "Must be one non-blank line of at most 500 characters, without line breaks or control characters.", "1 to 500 characters"));
        }
        if (DrawChecks.Positive(Height, "$.height", errors) && Height > MaxHeight)
        {
            errors.Add(new ToolError("$.height", "Must be at most 100000.", "A number > 0 and <= 100000"));
        }
        if (!double.IsFinite(RotationDeg) || Math.Abs(RotationDeg) > 360)
        {
            errors.Add(new ToolError("$.rotation_deg", "Must be between -360 and 360 degrees.", "A number from -360 to 360"));
        }
        DrawChecks.Common(Units, Layer, errors);
        return errors;
    }

    public string? CanonicalUnits() => DrawChecks.Canonical(Units);
}

[Description("Draw a rectangular grid of lines. The user sees a confirmation card first.")]
public sealed record DrawGridParams(
    [property: Description("Lower-left corner [x, y] in the unit given by units.")] double[] Origin,
    [property: Description("Cell width (X direction), greater than 0, in the unit given by units.")] double SpacingX,
    [property: Description("Cell height (Y direction), greater than 0, in the unit given by units.")] double SpacingY,
    [property: Description("Number of cells in X, 1 to 200.")] int CountX,
    [property: Description("Number of cells in Y, 1 to 200.")] int CountY,
    [property: Description(DrawChecks.UnitsText)] string Units,
    [property: Description(DrawChecks.LayerText)] string? Layer = null) : IToolParameters
{
    public const int MaxCells = 200;

    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        var originOk = DrawChecks.Point(Origin, "$.origin", errors);
        Axis(originOk ? Origin[0] : 0, SpacingX, CountX, "x", errors);
        Axis(originOk ? Origin[1] : 0, SpacingY, CountY, "y", errors);
        DrawChecks.Common(Units, Layer, errors);
        return errors;
    }

    private static void Axis(double origin, double spacing, int count, string axis, List<ToolError> errors)
    {
        var countOk = count is >= 1 and <= MaxCells;
        if (!countOk)
        {
            errors.Add(new ToolError($"$.count_{axis}", "Must be 1 to 200 cells.", "A whole number from 1 to 200"));
        }
        if (DrawChecks.Positive(spacing, $"$.spacing_{axis}", errors) && countOk && !DrawChecks.InRange(origin + (count * spacing)))
        {
            errors.Add(new ToolError($"$.spacing_{axis}", "The grid leaves the coordinate limit.", DrawChecks.LimitText));
        }
    }

    public string? CanonicalUnits() => DrawChecks.Canonical(Units);
}

[Description("Add one aligned dimension. The user sees a confirmation card first.")]
public sealed record AddDimensionParams(
    [property: Description("First measured point [x, y] in the unit given by units.")] double[] Start,
    [property: Description("Second measured point [x, y]; must differ from start.")] double[] End,
    [property: Description("Distance of the dimension line from the measured points, not 0. Positive = left of start to end, negative = right.")] double Offset,
    [property: Description(DrawChecks.UnitsText)] string Units,
    [property: Description(DrawChecks.LayerText)] string? Layer = null) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        var startOk = DrawChecks.Point(Start, "$.start", errors);
        var endOk = DrawChecks.Point(End, "$.end", errors);
        var pointsOk = startOk && endOk;
        if (pointsOk && DrawGeometry.Distance(Start, End) <= Tolerance.Length)
        {
            errors.Add(new ToolError("$.end", "Must differ from start.", "A different point"));
            pointsOk = false;
        }
        if (!double.IsFinite(Offset) || Math.Abs(Offset) <= Tolerance.Length)
        {
            errors.Add(new ToolError("$.offset", "Must be a finite number other than 0.", "A positive or negative distance"));
        }
        else if (pointsOk)
        {
            // Both ends of the dimension line are the measured points shifted like the midpoint.
            var middle = DrawGeometry.DimensionLinePoint(Start, End, Offset);
            var dx = middle[0] - ((Start[0] + End[0]) / 2);
            var dy = middle[1] - ((Start[1] + End[1]) / 2);
            if (!new[] { Start[0] + dx, End[0] + dx, Start[1] + dy, End[1] + dy }.All(DrawChecks.InRange))
            {
                errors.Add(new ToolError("$.offset", "The dimension line leaves the coordinate limit.", DrawChecks.LimitText));
            }
        }
        DrawChecks.Common(Units, Layer, errors);
        return errors;
    }

    public string? CanonicalUnits() => DrawChecks.Canonical(Units);
}

/// <summary>Validation shared by the draw parameter records.</summary>
internal static class DrawChecks
{
    public const string UnitsText = "Length unit of all coordinates and sizes, exactly as the user wrote it: mm, cm, m or km. Required. Never convert values to another unit: if the user said 500 mm, pass 500 with mm. The tool refuses a unit that differs from the drawing's unit; then ask the user for values in the drawing's unit. Never guess it: read it from get_drawing_info or ask the user.";

    public const string LayerText = "Optional layer name. Omit or leave empty for the current layer; a missing layer is created.";

    public const string LimitText = "Coordinates within -1e7 and 1e7";

    public static bool InRange(double v) => Math.Abs(v) <= DrawRules.MaxCoordinate;

    public static bool Point(double[]? p, string path, List<ToolError> errors)
    {
        // NaN fails InRange too.
        if (p is { Length: 2 } && InRange(p[0]) && InRange(p[1]))
        {
            return true;
        }
        errors.Add(new ToolError(path, "Must be [x, y]: exactly 2 finite numbers within -1e7 and 1e7.", "[x, y]"));
        return false;
    }

    public static bool Positive(double v, string path, List<ToolError> errors)
    {
        if (double.IsFinite(v) && v > Tolerance.Length)
        {
            return true;
        }
        errors.Add(new ToolError(path, "Must be a finite number greater than 0.", "A number > 0"));
        return false;
    }

    public static void Common(string units, string? layer, List<ToolError> errors)
    {
        if (!AskUser.Units.TryResolve(units, Quantity.Length, out _, out var unitError))
        {
            errors.Add(new ToolError("$.units", unitError!, "One of: mm, cm, m, km"));
        }
        if (!string.IsNullOrWhiteSpace(layer))
        {
            SurveyRules.CheckName(layer, "$.layer", errors);
        }
    }

    public static string? Canonical(string units) => AskUser.Units.TryResolve(units, Quantity.Length, out var c, out _) ? c : null;
}
