using System.Runtime.CompilerServices;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace Aiutocad.Tools.Query;

/// <summary>
/// Read-only query tools. Call on the main thread. No DocumentLock (read only); never throws.
/// Civil 3D types are used only in the NoInlining methods at the bottom, so plain AutoCAD can still load this class.
/// </summary>
public static class QueryRunner
{
    public static ToolResult GetDrawingInfo() => Run(doc =>
    {
        var db = doc.Database;
        var (crsStatus, crs) = ReadCrsCode();
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var (entries, min, max, skipped) = ReadModelSpace(db, tr, withExtents: true);
        var info = new DrawingInfo(
            Path.GetFileName(doc.Name), // db.Filename can be the template path for an unsaved drawing
            (int)db.Insunits,
            ExtentsBox.TryCreate(min.X, min.Y, min.Z, max.X, max.Y, max.Z),
            skipped,
            entries.Count,
            crsStatus,
            crs,
            DrawingUnits.CivilUnit(db));
        return QueryShaping.DrawingInfoResult(info);
    });

    public static ToolResult ListLayers() => Run(doc =>
    {
        var db = doc.Database;
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var (entries, _, _, _) = ReadModelSpace(db, tr, withExtents: false);
        var perLayer = entries.GroupBy(e => e.Layer, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var layers = new List<LayerInfo>();
        var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        foreach (ObjectId id in table)
        {
            var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            var c = l.Color;
            layers.Add(new LayerInfo(
                l.Name,
                c.IsByAci ? c.ColorIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) : $"{c.Red},{c.Green},{c.Blue}",
                !l.IsOff,
                l.IsFrozen,
                l.IsLocked,
                perLayer.GetValueOrDefault(l.Name)));
        }
        return QueryShaping.LayersResult(QueryShaping.ShapeLayers(layers));
    });

    public static ToolResult CountObjects(CountObjectsParams p) => Run(doc =>
    {
        var db = doc.Database;
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var (entries, _, _, _) = ReadModelSpace(db, tr, withExtents: false);
        return QueryShaping.CountsResult(QueryShaping.CountObjects(entries, p.Layer, p.ObjectType));
    });

    public static ToolResult ListCivilObjects() => Run(doc =>
    {
        try
        {
            return ReadCivilObjects(doc.Database);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return Fail("list_civil_objects", "Civil 3D is not available in this session (plain AutoCAD). Tell the user this needs Civil 3D.");
        }
    });

    private static ToolResult Run(Func<Document, ToolResult> body)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            return doc is null ? Fail("$", "No active drawing is open.") : body(doc);
        }
        catch (Exception ex)
        {
            return Fail("$", $"Could not read the drawing: {ex.Message}");
        }
    }

    private static ToolResult Fail(string path, string message) => ToolResult.Failure([new ToolError(path, message)]);

    // GeometricExtents throws for some entities; those are skipped for extents but still counted.
    private static (List<ObjectEntry> Entries, Point3d Min, Point3d Max, int Skipped) ReadModelSpace(Database db, Transaction tr, bool withExtents)
    {
        var entries = new List<ObjectEntry>();
        var skipped = 0;
        double minX = double.PositiveInfinity, minY = minX, minZ = minX, maxX = double.NegativeInfinity, maxY = maxX, maxZ = maxX;
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
        foreach (ObjectId id in ms)
        {
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity e)
            {
                continue;
            }
            entries.Add(new ObjectEntry(id.ObjectClass.DxfName, e.Layer));
            if (!withExtents)
            {
                continue;
            }
            try
            {
                var x = e.GeometricExtents;
                minX = Math.Min(minX, x.MinPoint.X);
                minY = Math.Min(minY, x.MinPoint.Y);
                minZ = Math.Min(minZ, x.MinPoint.Z);
                maxX = Math.Max(maxX, x.MaxPoint.X);
                maxY = Math.Max(maxY, x.MaxPoint.Y);
                maxZ = Math.Max(maxZ, x.MaxPoint.Z);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                skipped++;
            }
        }
        return (entries, new Point3d(minX, minY, minZ), new Point3d(maxX, maxY, maxZ), skipped);
    }

    // Status tells the model why a code is missing; never guess a CRS from "unknown".
    private static (CrsStatus Status, string? Code) ReadCrsCode()
    {
        try
        {
            var code = ReadCrsCodeCivil();
            return string.IsNullOrWhiteSpace(code) ? (CrsStatus.NotSet, null) : (CrsStatus.Set, code);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return (CrsStatus.NotCivil3d, null);
        }
        catch (Exception)
        {
            return (CrsStatus.Unreadable, null);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string? ReadCrsCodeCivil() =>
        Autodesk.Civil.ApplicationServices.CivilApplication.ActiveDocument.Settings.DrawingSettings.UnitZoneSettings.CoordinateSystemCode;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ToolResult ReadCivilObjects(Database db)
    {
        var civil = Autodesk.Civil.ApplicationServices.CivilApplication.ActiveDocument;
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var surfaces = new List<CivilSurface>();
        foreach (ObjectId id in civil.GetSurfaceIds())
        {
            var s = (Autodesk.Civil.DatabaseServices.Surface)tr.GetObject(id, OpenMode.ForRead);
            surfaces.Add(new CivilSurface(s.Name, s.GetType().Name));
        }
        var alignments = new List<string>();
        foreach (ObjectId id in civil.GetAlignmentIds())
        {
            alignments.Add(((Autodesk.Civil.DatabaseServices.Alignment)tr.GetObject(id, OpenMode.ForRead)).Name);
        }
        var groups = new List<CivilPointGroup>();
        foreach (ObjectId id in civil.PointGroups)
        {
            var g = (Autodesk.Civil.DatabaseServices.PointGroup)tr.GetObject(id, OpenMode.ForRead);
            groups.Add(new CivilPointGroup(g.Name, (int)g.PointsCount));
        }
        return QueryShaping.CivilResult(new CivilObjects(surfaces, alignments, groups));
    }
}
