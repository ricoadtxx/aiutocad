namespace Aiutocad.Core.Tools.Query;

public static class QueryTools
{
    public static ToolDefinition GetDrawingInfo { get; } = ToolDefinition.Create<NoParams>(
        "get_drawing_info",
        "Read basic facts about the active drawing: file name, insertion units (name and symbol), model-space extents "
        + "(null when empty), model-space object count, and the Civil 3D coordinate system code (null when unavailable). "
        + "Call this first when units or the coordinate system matter.",
        ToolCategory.Query,
        writes: false);

    public static ToolDefinition ListLayers { get; } = ToolDefinition.Create<NoParams>(
        "list_layers",
        "List layers (max 200, sorted by name) with color (ACI index or \"r,g,b\"), on/frozen/locked flags and model-space object count. "
        + "The result has total and truncated.",
        ToolCategory.Query,
        writes: false);

    public static ToolDefinition CountObjects { get; } = ToolDefinition.Create<CountObjectsParams>(
        "count_objects",
        "Count model-space objects, grouped by DXF type (LINE, LWPOLYLINE, CIRCLE, TEXT, ...) and by layer. "
        + "Optional filters layer and object_type are case-insensitive exact matches.",
        ToolCategory.Query,
        writes: false);

    public static ToolDefinition ListCivilObjects { get; } = ToolDefinition.Create<NoParams>(
        "list_civil_objects",
        "List Civil 3D surfaces (name, type), alignments (name) and COGO point groups (name, point count). "
        + "Fails with a message when Civil 3D is not available.",
        ToolCategory.Query,
        writes: false);

    public static IReadOnlyList<ToolDefinition> All { get; } = [GetDrawingInfo, ListLayers, CountObjects, ListCivilObjects];
}
