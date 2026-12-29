namespace Aiutocad.Core.Tools.Draw;

public static class DrawTools
{
    private const string Common =
        " Coordinates and sizes keep the unit the user wrote, given in \"units\" (required). Never convert values yourself: "
        + "the tool refuses a unit that differs from the drawing unit, and then you ask the user. Call get_drawing_info and ask the user when the unit is unknown. \"layer\" is optional (empty = current layer; a missing layer is created). "
        + "This writes to the drawing: the user sees a confirmation card with a preview and may cancel. Never invent coordinates or sizes the user did not give; ask instead.";

    public static ToolDefinition DrawPolyline { get; } = ToolDefinition.Create<DrawPolylineParams>(
        "draw_polyline",
        "Draw ONE 2D polyline through 2 to 1000 points, open or closed (closed needs at least 3 points)." + Common,
        ToolCategory.Draw2d,
        writes: true);

    public static ToolDefinition DrawCircle { get; } = ToolDefinition.Create<DrawCircleParams>(
        "draw_circle",
        "Draw ONE circle from its center and radius (not diameter)." + Common,
        ToolCategory.Draw2d,
        writes: true);

    public static ToolDefinition AddText { get; } = ToolDefinition.Create<AddTextParams>(
        "add_text",
        "Add ONE single-line text in the current text style at a position, with a text height and optional rotation in degrees." + Common,
        ToolCategory.Draw2d,
        writes: true);

    public static ToolDefinition DrawGrid { get; } = ToolDefinition.Create<DrawGridParams>(
        "draw_grid",
        "Draw a rectangular grid of lines (not axis labels) from its lower-left origin: count_x and count_y are numbers of CELLS (1 to 200), "
        + "spacing_x and spacing_y the cell sizes." + Common,
        ToolCategory.Draw2d,
        writes: true);

    public static ToolDefinition AddDimension { get; } = ToolDefinition.Create<AddDimensionParams>(
        "add_dimension",
        "Add ONE aligned dimension between two points in the current dimension style. \"offset\" is the distance of the dimension line from the measured points: "
        + "positive = to the left when looking from start to end, negative = to the right." + Common,
        ToolCategory.Draw2d,
        writes: true);

    public static IReadOnlyList<ToolDefinition> All { get; } = [DrawPolyline, DrawCircle, AddText, DrawGrid, AddDimension];
}
