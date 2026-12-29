using System.Globalization;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools.Survey;

namespace Aiutocad.Core.Tools.Draw;

/// <summary>Unit rule, plan builders and result shaping of the draw tools. No Autodesk types.</summary>
public static class DrawRules
{
    /// <summary>Largest absolute coordinate, in drawing units (the range the tolerances in Core assume).</summary>
    public const double MaxCoordinate = 1e7;

    /// <summary>Polyline vertices spelled out on the confirmation card; the rest are only counted.</summary>
    public const int MaxPlanPoints = 10;

    public const int MaxListedHandles = 50;

    /// <summary>Null when the requested unit is the drawing's unit; otherwise the message for the model. Nothing is converted.</summary>
    public static string? UnitsError(string? canonicalUnits, int effectiveInsunits)
    {
        if (effectiveInsunits == Units.InsunitsConflict)
        {
            return Units.ConflictNote + " Nothing can be drawn until they match.";
        }
        var drawing = Units.LengthSymbolForInsunits(effectiveInsunits);
        if (drawing is null)
        {
            return "The drawing's length unit is unknown (not mm, cm, m or km, or unitless), so nothing can be drawn. "
                + "Do not convert or guess; tell the user to set the drawing unit.";
        }
        return drawing == canonicalUnits
            ? null
            : $"The drawing's length unit is '{drawing}', not '{canonicalUnits}'. Nothing is converted: ask the user for coordinates in '{drawing}'.";
    }

    /// <summary>Null when objects may be drawn on the layer; otherwise the message for the model.</summary>
    public static string? LayerError(string name, bool locked, bool frozen, bool isCurrent)
    {
        if (!locked && !frozen)
        {
            return null;
        }
        var state = locked && frozen ? "locked and frozen" : locked ? "locked" : "frozen";
        return $"{(isCurrent ? "The current layer" : "Layer")} '{name}' is {state}, so nothing was drawn. "
            + "Ask the user whether to use another layer or to unlock/thaw it themselves.";
    }

    public static ActionPlan PolylinePlan(DrawPolylineParams p, string units, string layer, bool newLayer)
    {
        var vertices = string.Join(", ", p.Points.Take(MaxPlanPoints).Select(v => $"({Num(v[0])}; {Num(v[1])})"));
        if (p.Points.Count > MaxPlanPoints)
        {
            vertices += $" (+{Num(p.Points.Count - MaxPlanPoints)})";
        }
        List<PlanItem> facts =
        [
            new(ActionPlanKeys.Polyline, [Num(p.Points.Count), Num(DrawGeometry.PolylineLength(p.Points, p.Closed)), units]),
            new(ActionPlanKeys.PolylinePoints, [vertices]),
        ];
        if (p.Closed)
        {
            facts.Add(new(ActionPlanKeys.PolylineArea, [Num(DrawGeometry.PolygonArea(p.Points)), SurveyRules.AreaSymbol(units)!]));
        }
        return Plan("draw_polyline", 1, facts, layer, newLayer);
    }

    public static ActionPlan CirclePlan(DrawCircleParams p, string units, string layer, bool newLayer) => Plan(
        "draw_circle",
        1,
        [new(ActionPlanKeys.Circle, [Num(p.Center[0]), Num(p.Center[1]), Num(p.Radius), units])],
        layer,
        newLayer);

    public static ActionPlan TextPlan(AddTextParams p, string units, string layer, bool newLayer) => Plan(
        "add_text",
        1,
        [
            new(ActionPlanKeys.Text, [p.Text]),
            new(ActionPlanKeys.TextPlacement, [Num(p.Position[0]), Num(p.Position[1]), Num(p.Height), units, Num(p.RotationDeg)]),
        ],
        layer,
        newLayer);

    public static ActionPlan GridPlan(DrawGridParams p, string units, string layer, bool newLayer)
    {
        var lines = p.CountX + p.CountY + 2;
        return Plan(
            "draw_grid",
            lines,
            [
                new(ActionPlanKeys.GridSize, [Num(p.CountX), Num(p.CountY), Num(p.SpacingX), Num(p.SpacingY), units]),
                new(ActionPlanKeys.GridOrigin, [Num(p.Origin[0]), Num(p.Origin[1])]),
                new(ActionPlanKeys.GridLines, [Num(lines)]),
            ],
            layer,
            newLayer);
    }

    public static ActionPlan DimensionPlan(AddDimensionParams p, string units, string layer, bool newLayer) => Plan(
        "add_dimension",
        1,
        [
            new(ActionPlanKeys.Dimension, [Num(DrawGeometry.Distance(p.Start, p.End)), Num(p.Offset), units]),
            new(ActionPlanKeys.DimensionPoints, [Num(p.Start[0]), Num(p.Start[1]), Num(p.End[0]), Num(p.End[1])]),
        ],
        layer,
        newLayer);

    public static ToolResult PolylineResult(string handle, DrawPolylineParams p, string layer, int insunits)
    {
        var o = Base(handle, layer);
        o["point_count"] = p.Points.Count;
        o["closed"] = p.Closed;
        o["length"] = D(DrawGeometry.PolylineLength(p.Points, p.Closed));
        if (p.Closed)
        {
            o["area"] = D(DrawGeometry.PolygonArea(p.Points));
            o["area_units"] = SurveyRules.AreaSymbol(Units.LengthSymbolForInsunits(insunits));
        }
        return Done(o, insunits);
    }

    public static ToolResult CircleResult(string handle, DrawCircleParams p, string layer, int insunits)
    {
        var o = Base(handle, layer);
        o["center"] = XY(p.Center);
        o["radius"] = D(p.Radius);
        o["area"] = D(Math.PI * p.Radius * p.Radius);
        o["circumference"] = D(2 * Math.PI * p.Radius);
        o["area_units"] = SurveyRules.AreaSymbol(Units.LengthSymbolForInsunits(insunits));
        return Done(o, insunits);
    }

    public static ToolResult TextResult(string handle, AddTextParams p, string layer, int insunits)
    {
        var o = Base(handle, layer);
        o["position"] = XY(p.Position);
        o["text"] = p.Text;
        o["height"] = D(p.Height);
        o["rotation_deg"] = D(p.RotationDeg);
        return Done(o, insunits);
    }

    /// <summary>Lists at most <see cref="MaxListedHandles"/> handles; line_count is always the full number.</summary>
    public static ToolResult GridResult(IReadOnlyList<string> handles, DrawGridParams p, string layer, int insunits)
    {
        var o = new JsonObject
        {
            ["layer"] = layer,
            ["line_count"] = handles.Count,
            ["handles"] = new JsonArray([.. handles.Take(MaxListedHandles).Select(h => (JsonNode?)JsonValue.Create(h))]),
            ["truncated"] = handles.Count > MaxListedHandles,
            ["min"] = XY(p.Origin),
            ["max"] = XY([p.Origin[0] + (p.CountX * p.SpacingX), p.Origin[1] + (p.CountY * p.SpacingY)]),
        };
        return Done(o, insunits);
    }

    public static ToolResult DimensionResult(string handle, AddDimensionParams p, string layer, int insunits)
    {
        var o = Base(handle, layer);
        o["start"] = XY(p.Start);
        o["end"] = XY(p.End);
        o["offset"] = D(p.Offset);
        o["length"] = D(DrawGeometry.Distance(p.Start, p.End));
        return Done(o, insunits);
    }

    private static ActionPlan Plan(string tool, int count, List<PlanItem> facts, string layer, bool newLayer)
    {
        facts.Add(new(ActionPlanKeys.Layer, [layer]));
        return new ActionPlan(tool, count, facts, newLayer ? [new(ActionPlanKeys.NewLayer, [layer])] : []);
    }

    private static JsonObject Base(string handle, string layer) => new() { ["handle"] = handle, ["layer"] = layer };

    private static ToolResult Done(JsonObject o, int insunits)
    {
        SurveyRules.AddUnits(o, Units.LengthSymbolForInsunits(insunits), insunits);
        return ToolResult.Success(o);
    }

    private static JsonNode? D(double v) => double.IsFinite(v) ? JsonValue.Create(v) : null;

    private static JsonArray XY(double[] p) => new(D(p[0]), D(p[1]));

    private static string Num(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
}
