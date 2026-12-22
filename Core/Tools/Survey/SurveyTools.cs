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
        + "is not mm, cm, m or km, or \"conflict\" when it disagrees with the Civil 3D drawing unit. Read-only.",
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

    public static ToolDefinition MeasureArea { get; } = ToolDefinition.Create<MeasureAreaParams>(
        "measure_area",
        "Measure the area and perimeter of the closed objects on ONE layer: closed polylines (LWPOLYLINE, POLYLINE), CIRCLE, ELLIPSE, closed SPLINE, HATCH and REGION. "
        + "Areas are in the drawing's square unit and perimeters in its length unit (\"units\" is null when the unit is unknown or conflicts with the Civil 3D drawing unit; see units_status). "
        + "Open curves are skipped and counted; overlapping objects are summed as they are (no union); a hatch has no perimeter. "
        + "When the user names an object type (for example hatch, circle or polyline), set object_type to its DXF name. "
        + "Use list_layers first when unsure of the layer name. Read-only.",
        ToolCategory.Survey,
        writes: false);

    public static ToolDefinition ComputeVolume { get; } = ToolDefinition.Create<ComputeVolumeParams>(
        "compute_volume",
        "Create a NEW Civil 3D TIN volume surface named \"name\" from a base surface (existing ground) and a comparison surface (design), and return cut, fill and net volume "
        + "in the drawing's cubic unit. Net = fill - cut, as Civil 3D reports it: positive means more fill than cut. "
        + "Both surfaces must be TIN or grid surfaces. This writes to the drawing: the user sees a confirmation card and may cancel. Use list_civil_objects first to see the surfaces.",
        ToolCategory.Survey,
        writes: true);

    public static IReadOnlyList<ToolDefinition> All { get; } = [CreateTinSurface, GetSurfaceStats, SetContourInterval, ExportPointsCsv, MeasureArea, ComputeVolume];
}
