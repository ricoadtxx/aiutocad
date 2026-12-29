using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using Aiutocad.Tools.Survey;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcPolyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace Aiutocad.Tools.Draw;

/// <summary>
/// 2D drawing tools. Prepare* is read-only (no DocumentLock, OpenMode.ForRead); the returned body runs inside WriteExecutor.
/// Coordinates are WCS with z = 0, in model space. Main thread only; never throws. Uses no Civil 3D type, so it also works in plain AutoCAD.
/// </summary>
public static class DrawRunner
{
    public static PreparedWrite PreparePolyline(DrawPolylineParams p) => Prepare(
        p.Layer,
        p.CanonicalUnits(),
        (units, layer, isNew) => DrawRules.PolylinePlan(p, units, layer, isNew),
        db => Polylines(db, p),
        (handles, layer, insunits) => DrawRules.PolylineResult(handles[0], p, layer, insunits));

    public static PreparedWrite PrepareCircle(DrawCircleParams p) => Prepare(
        p.Layer,
        p.CanonicalUnits(),
        (units, layer, isNew) => DrawRules.CirclePlan(p, units, layer, isNew),
        db => Circles(db, p),
        (handles, layer, insunits) => DrawRules.CircleResult(handles[0], p, layer, insunits));

    public static PreparedWrite PrepareText(AddTextParams p) => Prepare(
        p.Layer,
        p.CanonicalUnits(),
        (units, layer, isNew) => DrawRules.TextPlan(p, units, layer, isNew),
        db => Texts(db, p),
        (handles, layer, insunits) => DrawRules.TextResult(handles[0], p, layer, insunits));

    public static PreparedWrite PrepareGrid(DrawGridParams p) => Prepare(
        p.Layer,
        p.CanonicalUnits(),
        (units, layer, isNew) => DrawRules.GridPlan(p, units, layer, isNew),
        db => Grid(db, p),
        (handles, layer, insunits) => DrawRules.GridResult(handles, p, layer, insunits));

    public static PreparedWrite PrepareDimension(AddDimensionParams p) => Prepare(
        p.Layer,
        p.CanonicalUnits(),
        (units, layer, isNew) => DrawRules.DimensionPlan(p, units, layer, isNew),
        db => Dimensions(db, p),
        (handles, layer, insunits) => DrawRules.DimensionResult(handles[0], p, layer, insunits));

    private static PreparedWrite Prepare(
        string? requestedLayer,
        string? units,
        Func<string, string, bool, ActionPlan> plan,
        Func<Database, List<Entity>> build,
        Func<IReadOnlyList<string>, string, int, ToolResult> result)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return PrepFail("$", "No active drawing is open.");
            }
            var db = doc.Database;
            var unitError = DrawRules.UnitsError(units, DrawingUnits.Insunits(db));
            if (unitError is not null)
            {
                return PrepFail("$.units", unitError);
            }
            using var tr = db.TransactionManager.StartOpenCloseTransaction();
            var isCurrent = string.IsNullOrWhiteSpace(requestedLayer);
            var (layer, layerId) = FindLayer(db, tr, isCurrent ? null : requestedLayer);
            var layerError = layerId.IsNull ? null : LayerError(tr, layerId, isCurrent);
            if (layerError is not null)
            {
                return PrepFail("$.layer", layerError);
            }
            var isNew = layerId.IsNull;
            return new PreparedWrite(
                null,
                plan(units!, layer, isNew),
                doc,
                t => Write(db, t, units, layer, isCurrent, isNew, build, result),
                () => build(db));
        }
        catch (Exception ex)
        {
            return PrepFail("$", $"Could not read the drawing: {ex.Message}");
        }
    }

    // Runs inside WriteExecutor's lock and transaction. The drawing may have changed since the card was shown.
    private static ToolResult Write(
        Database db,
        Transaction tr,
        string? units,
        string layer,
        bool isCurrent,
        bool isNew,
        Func<Database, List<Entity>> build,
        Func<IReadOnlyList<string>, string, int, ToolResult> result)
    {
        var insunits = DrawingUnits.Insunits(db);
        var unitError = DrawRules.UnitsError(units, insunits);
        if (unitError is not null)
        {
            return Fail("$.units", unitError);
        }
        // Looked up by the name on the card, so switching the current layer meanwhile does not move the objects.
        var (name, layerId) = FindLayer(db, tr, layer);
        if (layerId.IsNull)
        {
            if (!isNew)
            {
                return Fail("$.layer", $"Layer '{layer}' no longer exists; nothing was written. Ask the user to run it again.");
            }
            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            var record = new LayerTableRecord { Name = layer };
            layerId = table.Add(record);
            tr.AddNewlyCreatedDBObject(record, true);
        }
        else if (LayerError(tr, layerId, isCurrent) is { } layerError)
        {
            return Fail("$.layer", layerError);
        }
        var space = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        var entities = build(db);
        try
        {
            var handles = new List<string>(entities.Count);
            foreach (var e in entities)
            {
                e.LayerId = layerId;
                space.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
                handles.Add(e.Handle.ToString());
            }
            return result(handles, name, insunits);
        }
        finally
        {
            // Entities that never reached the database are ours to free; the rest belong to the transaction.
            foreach (var e in entities.Where(e => e.ObjectId.IsNull))
            {
                e.Dispose();
            }
        }
    }

    /// <summary>The layer named <paramref name="name"/> (null = current) with the drawing's spelling, or the name and a null id when it does not exist.</summary>
    private static (string Name, ObjectId Id) FindLayer(Database db, Transaction tr, string? name)
    {
        var id = db.Clayer;
        if (name is not null)
        {
            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (!table.Has(name))
            {
                return (name, ObjectId.Null);
            }
            id = table[name];
        }
        return (((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name, id);
    }

    private static string? LayerError(Transaction tr, ObjectId id, bool isCurrent)
    {
        var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
        return DrawRules.LayerError(l.Name, l.IsLocked, l.IsFrozen, isCurrent);
    }

    private static ToolResult Fail(string path, string message) => ToolResult.Failure([new ToolError(path, message)]);

    private static PreparedWrite PrepFail(string path, string message) => new(Fail(path, message), null, null, null);

    // ---- entity builders: shared by the body and the preview, so both show the same geometry. Nothing is added to the database.

    private static List<Entity> Polylines(Database db, DrawPolylineParams p)
    {
        var line = new AcPolyline(p.Points.Count);
        line.SetDatabaseDefaults(db);
        for (var i = 0; i < p.Points.Count; i++)
        {
            line.AddVertexAt(i, new Point2d(p.Points[i][0], p.Points[i][1]), 0, 0, 0);
        }
        line.Closed = p.Closed;
        return [line];
    }

    private static List<Entity> Circles(Database db, DrawCircleParams p)
    {
        var circle = new Circle(At(p.Center), Vector3d.ZAxis, p.Radius);
        circle.SetDatabaseDefaults(db);
        return [circle];
    }

    private static List<Entity> Texts(Database db, AddTextParams p)
    {
        var text = new DBText();
        text.SetDatabaseDefaults(db);
        text.TextStyleId = db.Textstyle;
        text.Position = At(p.Position);
        text.TextString = p.Text;
        text.Height = p.Height;
        text.Rotation = p.RotationDeg * Math.PI / 180;
        return [text];
    }

    private static List<Entity> Grid(Database db, DrawGridParams p) =>
    [
        .. DrawGeometry.GridLines(p.Origin, p.SpacingX, p.SpacingY, p.CountX, p.CountY).Select(g =>
        {
            var line = new Line(At(g.Start), At(g.End));
            line.SetDatabaseDefaults(db);
            return (Entity)line;
        }),
    ];

    private static List<Entity> Dimensions(Database db, AddDimensionParams p)
    {
        var dimension = new AlignedDimension(At(p.Start), At(p.End), At(DrawGeometry.DimensionLinePoint(p.Start, p.End, p.Offset)), "", db.Dimstyle);
        dimension.SetDatabaseDefaults(db);
        return [dimension];
    }

    private static Point3d At(double[] p) => new(p[0], p[1], 0);
}
