using System.ComponentModel;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Survey;

namespace Aiutocad.Core.Tools.Survey;

[Description("Create a TIN surface from an existing COGO point group. The user sees a confirmation card first.")]
public sealed record CreateTinSurfaceParams(
    [property: Description("Name of the NEW surface (max 255 characters; must not contain < > / \\ \" : ; ? * | , = or a backtick). It must not exist yet.")] string Name,
    [property: Description("Name of an EXISTING COGO point group with at least 3 points (case-insensitive).")] string PointGroup) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        SurveyRules.CheckName(Name, "$.name", errors);
        SurveyRules.CheckName(PointGroup, "$.point_group", errors);
        return errors;
    }
}

[Description("Name of the surface to read (case-insensitive).")]
public sealed record GetSurfaceStatsParams(
    [property: Description("Name of an existing surface (case-insensitive, max 255 characters).")] string Surface) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        SurveyRules.CheckName(Surface, "$.surface", errors);
        return errors;
    }
}

[Description("Contour intervals with an explicit unit. The unit must be the drawing's length unit; nothing is converted.")]
public sealed record SetContourIntervalParams(
    [property: Description("Name of an existing surface (case-insensitive, max 255 characters).")] string Surface,
    [property: Description("Minor contour interval, greater than 0, in the given units.")] double Minor,
    [property: Description("Major contour interval in the given units; greater than minor and a whole multiple of minor (for example 0.5 and 2.5).")] double Major,
    [property: Description("Length unit of minor and major: mm, cm, m or km. Required; must equal the drawing's unit. Never guess it: read it from get_drawing_info or ask the user.")] string Units) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        SurveyRules.CheckName(Surface, "$.surface", errors);
        if (!AskUser.Units.TryResolve(Units, Quantity.Length, out _, out var unitError))
        {
            errors.Add(new ToolError("$.units", unitError!, "One of: mm, cm, m, km"));
        }
        if (!double.IsFinite(Minor) || Minor <= 0)
        {
            errors.Add(new ToolError("$.minor", "Must be a finite number greater than 0.", "A number > 0"));
        }
        else if (!double.IsFinite(Major) || Major <= Minor)
        {
            errors.Add(new ToolError("$.major", "Must be a finite number greater than minor.", "A number > minor"));
        }
        else if (!SurveyRules.IsMultiple(Minor, Major))
        {
            errors.Add(new ToolError("$.major", "Must be a whole multiple of minor (2x, 3x, 4x ...).", "An integer multiple of minor"));
        }
        return errors;
    }

    /// <summary>Canonical length symbol of <see cref="Units"/>, or null when it does not validate.</summary>
    public string? CanonicalUnits() =>
        AskUser.Units.TryResolve(Units, Quantity.Length, out var c, out _) ? c : null;
}

[Description("Export COGO points to a CSV/TXT file. The file is written outside the drawing; the drawing is not changed.")]
public sealed record ExportPointsCsvParams(
    [property: Description("Absolute path of the output file, ending in .csv or .txt. The folder must exist.")] string Path,
    [property: Description("Column order. pnezd = point number, northing (Y), easting (X), elevation (Z), description. penzd = point number, easting (X), northing (Y), elevation (Z), description; use penzd when the user asks for X,Y,Z order. Every line starts with the point number.")] PointCsvFormat Format,
    [property: Description("Optional name of an existing point group. Omit to export all points.")] string? PointGroup = null,
    [property: Description("Replace the file when it already exists. Default false; ask the user before setting it to true.")] bool Overwrite = false) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        var error = ExportFile.PathError(Path);
        if (error is not null)
        {
            errors.Add(new ToolError("$.path", error, "An absolute path ending in .csv or .txt"));
        }
        if (!Enum.IsDefined(Format))
        {
            errors.Add(new ToolError("$.format", "Must be pnezd or penzd.", "pnezd or penzd"));
        }
        if (PointGroup is not null)
        {
            SurveyRules.CheckName(PointGroup, "$.point_group", errors);
        }
        return errors;
    }
}

[Description("Measure the area and perimeter of the closed objects on one layer. Read-only.")]
public sealed record MeasureAreaParams(
    [property: Description("Name of an existing layer (case-insensitive, max 255 characters). Use list_layers when unsure.")] string Layer,
    [property: Description("Optional DXF type name to measure only that type, for example LWPOLYLINE, CIRCLE or HATCH (case-insensitive). Omit to measure every closed object on the layer.")] string? ObjectType = null) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        SurveyRules.CheckName(Layer, "$.layer", errors);
        if (ObjectType is not null && (string.IsNullOrWhiteSpace(ObjectType) || ObjectType.Length > SurveyRules.MaxNameLength))
        {
            errors.Add(new ToolError("$.object_type", "Must not be blank and at most 255 characters.", "A DXF type name such as LWPOLYLINE, or omit it"));
        }
        return errors;
    }
}

[Description("Compute cut and fill between two existing surfaces by creating a NEW TIN volume surface. The user sees a confirmation card first.")]
public sealed record ComputeVolumeParams(
    [property: Description("Name of an EXISTING TIN or grid surface used as the base, normally the existing ground (case-insensitive).")] string BaseSurface,
    [property: Description("Name of an EXISTING TIN or grid surface to compare with, normally the design surface (case-insensitive). Must differ from base_surface.")] string ComparisonSurface,
    [property: Description("Name of the NEW volume surface (max 255 characters; must not contain < > / \\ \" : ; ? * | , = or a backtick). It must not exist yet.")] string Name) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        SurveyRules.CheckName(BaseSurface, "$.base_surface", errors);
        SurveyRules.CheckName(ComparisonSurface, "$.comparison_surface", errors);
        SurveyRules.CheckName(Name, "$.name", errors);
        if (string.Equals(BaseSurface, ComparisonSurface, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new ToolError("$.comparison_surface", "Must differ from base_surface.", "The name of a different surface"));
        }
        return errors;
    }
}
