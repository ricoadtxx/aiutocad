namespace Aiutocad.Core.Tools.Survey;

public static class SurveyTools
{
    public static ToolDefinition CreateTinSurface { get; } = ToolDefinition.Create<CreateTinSurfaceParams>(
        "create_tin_surface",
        "Create a NEW Civil 3D TIN surface from an existing COGO point group (at least 3 points). The name must be unused. "
        + "This writes to the drawing: the user sees a confirmation card and may cancel. Returns the same statistics as get_surface_stats. "
        + "Use list_civil_objects first to see existing surfaces and point groups.",
        ToolCategory.Survey,
        writes: true);

    public static ToolDefinition GetSurfaceStats { get; } = ToolDefinition.Create<GetSurfaceStatsParams>(
        "get_surface_stats",
        "Read statistics of a TIN or grid surface: point count, minimum/maximum/mean elevation, 2D and 3D area, triangle count (TIN only, else null). "
        + "Elevations are in the drawing's length unit and areas in its square unit; \"units\" is null with units_status \"unknown\" when the drawing unit "
        + "is not mm, cm, m or km. Read-only.",
        ToolCategory.Survey,
        writes: false);

    public static ToolDefinition SetContourInterval { get; } = ToolDefinition.Create<SetContourIntervalParams>(
        "set_contour_interval",
        "Set the minor and major contour intervals of a surface. The unit is required and must equal the drawing's length unit: nothing is converted, "
        + "so call get_drawing_info and ask the user when unsure. A NEW surface style is created for this surface; the existing style is left unchanged. "
        + "This writes to the drawing: the user sees a confirmation card and may cancel.",
        ToolCategory.Survey,
        writes: true);

    public static ToolDefinition ExportPointsCsv { get; } = ToolDefinition.Create<ExportPointsCsvParams>(
        "export_points_csv",
        "Export COGO points (all, or one point group) to a .csv or .txt file with the chosen column order. Coordinates are written in the drawing's unit, unconverted. "
        + "The drawing is not changed. An existing file is replaced only with overwrite=true, and then the user sees a confirmation card first.",
        ToolCategory.Survey,
        writes: false);

    public static IReadOnlyList<ToolDefinition> All { get; } = [CreateTinSurface, GetSurfaceStats, SetContourInterval, ExportPointsCsv];
}
