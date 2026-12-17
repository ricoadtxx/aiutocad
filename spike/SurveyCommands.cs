// Spike only (branch spike/civil3d-survei, never merged). Answers the open Civil 3D API questions of plan v0.2 step 0.
using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(Aiutocad.Spike.SurveyCommands))]

namespace Aiutocad.Spike;

public sealed class SurveyCommands
{
    private const string Group = "AIUS_SPIKE";
    private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "aiutocad-survei-spike.log");

    private static void Log(string msg)
    {
        string line = $"{DateTime.Now:HH:mm:ss} {msg}";
        AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[AIUS] " + line);
        File.AppendAllText(LogPath, line + Environment.NewLine);
    }

    private static void Run(string name, Action<Document, CivilDocument> body)
    {
        Document doc = AcApp.DocumentManager.MdiActiveDocument;
        Log($"--- {name} start, drawing={doc.Name}, INSUNITS={doc.Database.Insunits}, log={LogPath}");
        try
        {
            body(doc, CivilApplication.ActiveDocument);
            Log($"--- {name} OK");
        }
        catch (System.Exception ex)
        {
            Log($"--- {name} FAILED: {ex.GetType().Name}: {ex.Message}");
        }
    }

    // 1. Bulk add 9 points (3x3 grid, z = 100 + 0.1*x), numbers from 9001, raw description, point group. One transaction.
    [CommandMethod(Group, "AIUS_POINTS", CommandFlags.Modal)]
    public void AddPoints() => Run("AIUS_POINTS", (doc, civ) =>
    {
        var sw = Stopwatch.StartNew();
        using Transaction tr = doc.Database.TransactionManager.StartTransaction();
        var pts = new Point3dCollection();
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                pts.Add(new Point3d(1000 + 10 * i, 2000 + 10 * j, 100 + 0.1 * (10 * i)));
        ObjectIdCollection ids = civ.CogoPoints.Add(pts, false);
        Log($"CogoPoints.Add(Point3dCollection) -> {ids.Count} ids");
        uint number = 9001;
        foreach (ObjectId id in ids)
        {
            civ.CogoPoints.SetPointNumber(id, number);
            var p = (CogoPoint)tr.GetObject(id, OpenMode.ForWrite);
            p.RawDescription = "AIUS";
            Log($"point {p.PointNumber} E={p.Easting:F3} N={p.Northing:F3} Z={p.Elevation:F3} desc={p.RawDescription}");
            number++;
        }
        ObjectId pgId = civ.PointGroups.Contains("AIUS_PG") ? civ.PointGroups["AIUS_PG"] : civ.PointGroups.Add("AIUS_PG");
        var pg = (PointGroup)tr.GetObject(pgId, OpenMode.ForWrite);
        pg.SetQuery(new StandardPointGroupQuery { IncludeNumbers = "9001-9009" });
        pg.Update();
        Log($"point group AIUS_PG points={pg.PointsCount}");
        tr.Commit();
        Log($"elapsed {sw.ElapsedMilliseconds} ms. Now type U once and check that all 9 points and the group are gone.");
    });

    // 2. Same as 1 but the transaction is aborted: do CogoPoints obey the transaction?
    [CommandMethod(Group, "AIUS_ABORT", CommandFlags.Modal)]
    public void AbortPoints() => Run("AIUS_ABORT", (doc, civ) =>
    {
        uint before = civ.CogoPoints.Count;
        using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
        {
            civ.CogoPoints.Add(new Point3d(5000, 5000, 50), "AIUS_ABORT", false);
            Log($"inside tr: count {before} -> {civ.CogoPoints.Count}");
            tr.Abort();
        }
        Log($"after Abort: count={civ.CogoPoints.Count} (expected {before})");
    });

    // 3. TIN surface from AIUS_PG; read general, terrain and TIN properties.
    [CommandMethod(Group, "AIUS_SURF", CommandFlags.Modal)]
    public void Surface() => Run("AIUS_SURF", (doc, civ) =>
    {
        using Transaction tr = doc.Database.TransactionManager.StartTransaction();
        ObjectId sid = TinSurface.Create(doc.Database, "AIUS_TIN");
        var s = (TinSurface)tr.GetObject(sid, OpenMode.ForWrite);
        s.PointGroupsDefinition.AddPointGroup(civ.PointGroups["AIUS_PG"]);
        s.Rebuild();
        LogStats(s);
        tr.Commit();
        Log("expected: 9 points, 8 triangles, Zmin 100, Zmax 102, Zmean 101, area2D 400, area3D 400*sqrt(1.01)=401.995");
    });

    private static void LogStats(TinSurface s)
    {
        GeneralSurfaceProperties g = s.GetGeneralProperties();
        TerrainSurfaceProperties t = s.GetTerrainProperties();
        TinSurfaceProperties tin = s.GetTinProperties();
        Log($"{s.Name}: points={g.NumberOfPoints} Zmin={g.MinimumElevation:F4} Zmax={g.MaximumElevation:F4} Zmean={g.MeanElevation:F4}");
        Log($"{s.Name}: area2D={t.SurfaceArea2D:F4} area3D={t.SurfaceArea3D:F4} triangles={tin.NumberOfTriangles}");
    }

    // 4. Contour interval lives on the surface style (shared by every surface using it).
    [CommandMethod(Group, "AIUS_CONTOUR", CommandFlags.Modal)]
    public void Contour() => Run("AIUS_CONTOUR", (doc, civ) =>
    {
        using Transaction tr = doc.Database.TransactionManager.StartTransaction();
        var s = (TinSurface)tr.GetObject(FindSurface(doc.Database, tr, "AIUS_TIN"), OpenMode.ForRead);
        var style = (SurfaceStyle)tr.GetObject(s.StyleId, OpenMode.ForWrite);
        int users = 0;
        foreach (ObjectId id in civ.GetSurfaceIds())
            if (((Autodesk.Civil.DatabaseServices.Surface)tr.GetObject(id, OpenMode.ForRead)).StyleId == s.StyleId) users++;
        Log($"style '{style.Name}' used by {users} surface(s); minor={style.ContourStyle.MinorContourInterval} major={style.ContourStyle.MajorContourInterval}");
        style.ContourStyle.MinorContourInterval = 0.5;
        style.ContourStyle.MajorContourInterval = 2.5;
        style.GetDisplayStylePlan(SurfaceDisplayStyleType.MinorContour).Visible = true;
        style.GetDisplayStylePlan(SurfaceDisplayStyleType.MajorContour).Visible = true;
        Log($"set minor={style.ContourStyle.MinorContourInterval} major={style.ContourStyle.MajorContourInterval}; contours visible in plan");
        tr.Commit();
    });

    // 5. Volume between two flat TIN surfaces (z=10 and z=12 over a 10x10 square): expected fill 200, cut 0.
    [CommandMethod(Group, "AIUS_VOL", CommandFlags.Modal)]
    public void Volume() => Run("AIUS_VOL", (doc, civ) =>
    {
        using Transaction tr = doc.Database.TransactionManager.StartTransaction();
        ObjectId baseId = FlatSurface(doc.Database, tr, "AIUS_BASE", 10);
        ObjectId compId = FlatSurface(doc.Database, tr, "AIUS_COMP", 12);
        ObjectId vid = TinVolumeSurface.Create("AIUS_VOL", baseId, compId);
        var v = (TinVolumeSurface)tr.GetObject(vid, OpenMode.ForRead);
        VolumeSurfaceProperties vp = v.GetVolumeProperties();
        Log($"cut={vp.UnadjustedCutVolume:F4} fill={vp.UnadjustedFillVolume:F4} net={vp.UnadjustedNetVolume:F4} (expected cut 0, fill 200, net 200 in drawing units^3)");
        tr.Commit();
    });

    private static ObjectId FlatSurface(Database db, Transaction tr, string name, double z)
    {
        ObjectId id = TinSurface.Create(db, name);
        var s = (TinSurface)tr.GetObject(id, OpenMode.ForWrite);
        s.AddVertices(new Point3dCollection
        {
            new Point3d(3000, 3000, z), new Point3d(3010, 3000, z), new Point3d(3010, 3010, z), new Point3d(3000, 3010, z),
        });
        return id;
    }

    // 6. Read all points back (export path), report the drawing's built-in point file formats.
    [CommandMethod(Group, "AIUS_EXPORT", CommandFlags.Modal)]
    public void Export() => Run("AIUS_EXPORT", (doc, civ) =>
    {
        using Transaction tr = doc.Database.TransactionManager.StartTransaction();
        int n = 0;
        foreach (ObjectId id in civ.CogoPoints)
        {
            var p = (CogoPoint)tr.GetObject(id, OpenMode.ForRead);
            if (n++ < 20) Log($"{p.PointNumber},{p.Northing:F4},{p.Easting:F4},{p.Elevation:F4},{p.RawDescription}");
        }
        Log($"total points {n}");
        var formats = PointFileFormatCollection.GetPointFileFormats(doc.Database);
        var names = new List<string>();
        foreach (PointFileFormat fmt in formats) names.Add(fmt.Name);
        Log($"built-in point file formats ({names.Count}): {string.Join(" | ", names.Take(15))}");
        tr.Commit();
    });

    private static ObjectId FindSurface(Database db, Transaction tr, string name)
    {
        foreach (ObjectId id in CivilApplication.ActiveDocument.GetSurfaceIds())
            if (((Autodesk.Civil.DatabaseServices.Surface)tr.GetObject(id, OpenMode.ForRead)).Name == name) return id;
        throw new InvalidOperationException($"surface {name} not found; run AIUS_SURF first");
    }
}
