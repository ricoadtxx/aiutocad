using Aiutocad.Core.Geometry;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Survey;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace Aiutocad.Tools.Survey;

/// <summary>
/// measure_area. Read-only (OpenMode.ForRead, no DocumentLock), main thread, never throws. Uses no Civil 3D type, so it also works in plain AutoCAD.
/// </summary>
public static class AreaRunner
{
    public static ToolResult MeasureArea(MeasureAreaParams p)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            return doc is null ? Fail("$", "No active drawing is open.") : Measure(doc.Database, p);
        }
        catch (Exception ex)
        {
            return Fail("$", $"Could not read the drawing: {ex.Message}");
        }
    }

    private static ToolResult Fail(string path, string message) => ToolResult.Failure([new ToolError(path, message)]);

    // A polyline whose last vertex was snapped onto the first is closed in shape but not flagged Closed.
    private static bool IsClosed(Curve c) =>
        c.Closed || (c is Polyline or Polyline2d or Spline && Tolerance.LengthEquals(c.StartPoint.DistanceTo(c.EndPoint), 0));
    private static ToolResult Measure(Database db, MeasureAreaParams p)
    {
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var layers = new List<(string Name, string Value)>();
        foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
        {
            var name = ((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
            layers.Add((name, name));
        }
        var error = SurveyRules.Resolve(layers, p.Layer, "Layer", out var layer);
        if (error is not null)
        {
            return Fail("$.layer", error);
        }
        var measured = new List<AreaObject>();
        int open = 0, failed = 0;
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
        foreach (ObjectId id in ms)
        {
            try
            {
                if (tr.GetObject(id, OpenMode.ForRead) is not Entity e
                    || !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var type = id.ObjectClass.DxfName;
                if (p.ObjectType is not null && !string.Equals(type, p.ObjectType, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                AreaObject? m = e switch
                {
                    Hatch h => new AreaObject(id.Handle.ToString(), type, h.Area, null),
                    Region r => new AreaObject(id.Handle.ToString(), type, r.Area, r.Perimeter),
                    Polyline3d => null, // not planar: no area
                    Curve c when IsClosed(c) => new AreaObject(id.Handle.ToString(), type, c.Area, c.GetDistanceAtParameter(c.EndParam)),
                    _ => null,
                };
                if (m is null)
                {
                    open += e is Curve ? 1 : 0;
                }
                else if (!double.IsFinite(m.Area) || m.Perimeter is { } per && !double.IsFinite(per))
                {
                    failed++;
                }
                else
                {
                    measured.Add(m);
                }
            }
            catch (Exception)
            {
                failed++; // AutoCAD and Civil 3D entities can throw for some hatches, self-intersecting, non-planar or custom shapes
            }
        }
        return SurveyRules.AreaResult(layer!, measured, open, failed, DrawingUnits.Insunits(db));
    }
}
