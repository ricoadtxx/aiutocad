using System.Runtime.CompilerServices;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Survey;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Survey;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Civil = Autodesk.Civil.DatabaseServices;
using CivilStyles = Autodesk.Civil.DatabaseServices.Styles;

namespace Aiutocad.Tools.Survey;

/// <summary>A writing tool after validation against the drawing: either a failure for the model, or the plan to confirm and the body to run in one transaction. Preview builds entities that are in no database; the caller disposes them.</summary>
public sealed record PreparedWrite(ToolResult? Failure, ActionPlan? Plan, Document? Doc, Func<Transaction, ToolResult>? Body, Func<IReadOnlyList<Entity>>? Preview = null);

/// <summary>Export: ConfirmPlan is set only when an existing file would be replaced. Write needs no drawing lock (it writes a file, not the drawing).</summary>
public sealed record PreparedExport(ToolResult? Failure, ActionPlan? ConfirmPlan, Func<ToolResult>? Write);

/// <summary>
/// Survey tools. Prepare* and GetSurfaceStats are read-only (no DocumentLock, OpenMode.ForRead); the returned body runs inside WriteExecutor.
/// Main thread only; never throws. Civil 3D types are used only in the NoInlining methods, so plain AutoCAD can still load this class.
/// </summary>
public static class SurveyRunner
{
    private const string NoCivil = "Civil 3D is not available in this session (plain AutoCAD). Tell the user this needs Civil 3D.";

    public static ToolResult GetSurfaceStats(GetSurfaceStatsParams p) => Guard(doc => StatsCivil(doc, p));

    public static PreparedWrite PrepareCreateTin(CreateTinSurfaceParams p) => GuardWrite(doc => PrepareCreateTinCivil(doc, p));

    public static PreparedWrite PrepareSetContour(SetContourIntervalParams p) => GuardWrite(doc => PrepareContourCivil(doc, p));

    public static PreparedWrite PrepareComputeVolume(ComputeVolumeParams p) => GuardWrite(doc => PrepareVolumeCivil(doc, p));

    public static PreparedExport PrepareExport(ExportPointsCsvParams p)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return new PreparedExport(Fail("$", "No active drawing is open."), null, null);
            }
            var (error, replace) = ExportFile.CheckTarget(p.Path, p.Overwrite);
            return error is not null ? new PreparedExport(Fail("$.path", error), null, null) : PrepareExportCivil(doc, p, replace);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return new PreparedExport(Fail("$", NoCivil), null, null);
        }
        catch (Exception ex)
        {
            return new PreparedExport(Fail("$", $"Could not read the drawing: {ex.Message}"), null, null);
        }
    }

    private static ToolResult Guard(Func<Document, ToolResult> body)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            return doc is null ? Fail("$", "No active drawing is open.") : body(doc);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return Fail("$", NoCivil);
        }
        catch (Exception ex)
        {
            return Fail("$", $"Could not read the drawing: {ex.Message}");
        }
    }

    private static PreparedWrite GuardWrite(Func<Document, PreparedWrite> prepare)
    {
        PreparedWrite? result = null;
        var failure = Guard(doc =>
        {
            result = prepare(doc);
            return result.Failure ?? ToolResult.Success(null);
        });
        return result ?? new PreparedWrite(failure, null, null, null);
    }

    private static ToolResult Fail(string path, string message) => ToolResult.Failure([new ToolError(path, message)]);

    private static PreparedWrite PrepFail(string path, string message) => new(Fail(path, message), null, null, null);

    // ---- get_surface_stats

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ToolResult StatsCivil(Document doc, GetSurfaceStatsParams p)
    {
        var db = doc.Database;
        using var tr = db.TransactionManager.StartOpenCloseTransaction();
        var error = FindSurface(CivilDocument.GetCivilDocument(db), tr, p.Surface, out var id);
        if (error is not null)
        {
            return Fail("$.surface", error);
        }
        var s = (Civil.Surface)tr.GetObject(id, OpenMode.ForRead);
        return s is Civil.TinSurface or Civil.GridSurface
            ? SurveyRules.StatsResult(ReadStats(s), DrawingUnits.Insunits(db))
            : Fail("$.surface", $"Surface '{s.Name}' is a {SurveyRules.SurfaceKind(s.GetType().Name)} surface; statistics are supported for TIN and grid surfaces only.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static SurfaceStats ReadStats(Civil.Surface s)
    {
        var g = s.GetGeneralProperties();
        var t = s is Civil.TinSurface tt ? tt.GetTerrainProperties() : ((Civil.GridSurface)s).GetTerrainProperties();
        int? triangles = s is Civil.TinSurface tin ? tin.GetTinProperties().NumberOfTriangles : null;
        return new SurfaceStats(
            s.Name,
            SurveyRules.SurfaceKind(s.GetType().Name),
            g.NumberOfPoints,
            g.MinimumElevation,
            g.MaximumElevation,
            g.MeanElevation,
            t.SurfaceArea2D,
            t.SurfaceArea3D,
            triangles,
            s.IsOutOfDate);
    }

    // Case-insensitive unique match over all surfaces of the active drawing.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string? FindSurface(CivilDocument civil, Transaction tr, string name, out ObjectId id)
    {
        var items = new List<(string Name, ObjectId Value)>();
        foreach (ObjectId sid in civil.GetSurfaceIds())
        {
            items.Add((((Civil.Surface)tr.GetObject(sid, OpenMode.ForRead)).Name, sid));
        }
        return SurveyRules.Resolve(items, name, "Surface", out id);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<(string Name, ObjectId Value)> PointGroups(CivilDocument civil, Transaction tr)
    {
        var items = new List<(string Name, ObjectId Value)>();
        foreach (ObjectId gid in civil.PointGroups)
        {
            items.Add((((Civil.PointGroup)tr.GetObject(gid, OpenMode.ForRead)).Name, gid));
        }
        return items;
    }

    // ---- create_tin_surface

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PreparedWrite PrepareCreateTinCivil(Document doc, CreateTinSurfaceParams p)
    {
        using var tr = doc.Database.TransactionManager.StartOpenCloseTransaction();
        var check = CheckTin(CivilDocument.GetCivilDocument(doc.Database), tr, p.Name, p.PointGroup, out _, out var count);
        return check is not null
            ? PrepFail("$", check)
            : new PreparedWrite(null, SurveyRules.CreateTinPlan(p.Name, p.PointGroup, count), doc, t => CreateTin(doc, t, p));
    }

    // Shared by prepare and execute: the name must be free, the group must exist and hold at least 3 points.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string? CheckTin(CivilDocument civil, Transaction tr, string name, string group, out ObjectId groupId, out int count)
    {
        count = 0;
        groupId = ObjectId.Null;
        var names = new List<string>();
        foreach (ObjectId sid in civil.GetSurfaceIds())
        {
            names.Add(((Civil.Surface)tr.GetObject(sid, OpenMode.ForRead)).Name);
        }
        if (SurveyRules.NameTaken(names, name))
        {
            return $"A surface named '{name}' already exists. Ask the user for another name. Existing surfaces: {string.Join(", ", names.Take(20).Select(n => $"'{n}'"))}.";
        }
        var error = SurveyRules.Resolve(PointGroups(civil, tr), group, "Point group", out groupId);
        if (error is not null)
        {
            return error;
        }
        count = (int)((Civil.PointGroup)tr.GetObject(groupId, OpenMode.ForRead)).PointsCount;
        return count < 3 ? $"Point group '{group}' has {count} point(s); a TIN surface needs at least 3." : null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ToolResult CreateTin(Document doc, Transaction tr, CreateTinSurfaceParams p)
    {
        var check = CheckTin(CivilDocument.GetCivilDocument(doc.Database), tr, p.Name, p.PointGroup, out var groupId, out _); // state may have changed since the preview
        if (check is not null)
        {
            return Fail("$", check);
        }
        var sid = Civil.TinSurface.Create(doc.Database, p.Name);
        var s = (Civil.TinSurface)tr.GetObject(sid, OpenMode.ForWrite);
        s.PointGroupsDefinition.AddPointGroup(groupId);
        s.Rebuild();
        return SurveyRules.StatsResult(ReadStats(s), DrawingUnits.Insunits(doc.Database));
    }

    // ---- compute_volume

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PreparedWrite PrepareVolumeCivil(Document doc, ComputeVolumeParams p)
    {
        using var tr = doc.Database.TransactionManager.StartOpenCloseTransaction();
        var check = CheckVolume(CivilDocument.GetCivilDocument(doc.Database), tr, p, out _, out _);
        return check is not null
            ? PrepFail("$", check)
            : new PreparedWrite(null, SurveyRules.VolumePlan(p.BaseSurface, p.ComparisonSurface, p.Name), doc, t => ComputeVolume(doc, t, p));
    }

    // Shared by prepare and execute: both surfaces exist and are TIN or grid, the new name is free.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string? CheckVolume(CivilDocument civil, Transaction tr, ComputeVolumeParams p, out ObjectId baseId, out ObjectId comparisonId)
    {
        comparisonId = ObjectId.Null;
        var error = FindSurface(civil, tr, p.BaseSurface, out baseId);
        if (error is not null)
        {
            return error;
        }
        error = FindSurface(civil, tr, p.ComparisonSurface, out comparisonId);
        if (error is not null)
        {
            return error;
        }
        if (baseId == comparisonId)
        {
            return "base_surface and comparison_surface name the same surface; a volume needs two different surfaces.";
        }
        var boxes = new List<(string Name, SurveyRules.PlanBox Box)>();
        foreach (var id in new[] { baseId, comparisonId })
        {
            var s = (Civil.Surface)tr.GetObject(id, OpenMode.ForRead);
            if (s is not (Civil.TinSurface or Civil.GridSurface))
            {
                return $"Surface '{s.Name}' is a {SurveyRules.SurfaceKind(s.GetType().Name)} surface; a volume needs TIN or grid surfaces.";
            }
            if (s.IsOutOfDate)
            {
                return SurveyRules.OutOfDateNote(s.Name); // a volume from stale data would be wrong
            }
            var g = s.GetGeneralProperties();
            boxes.Add((s.Name, new SurveyRules.PlanBox(g.MinimumCoordinateX, g.MaximumCoordinateX, g.MinimumCoordinateY, g.MaximumCoordinateY)));
        }
        var overlap = SurveyRules.NoOverlapError(boxes[0].Name, boxes[0].Box, boxes[1].Name, boxes[1].Box);
        if (overlap is not null)
        {
            return overlap;
        }
        var names = new List<string>();
        foreach (ObjectId sid in civil.GetSurfaceIds())
        {
            names.Add(((Civil.Surface)tr.GetObject(sid, OpenMode.ForRead)).Name);
        }
        return SurveyRules.NameTaken(names, p.Name)
            ? $"A surface named '{p.Name}' already exists. Ask the user for another name. Existing surfaces: {string.Join(", ", names.Take(20).Select(n => $"'{n}'"))}."
            : null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ToolResult ComputeVolume(Document doc, Transaction tr, ComputeVolumeParams p)
    {
        var check = CheckVolume(CivilDocument.GetCivilDocument(doc.Database), tr, p, out var baseId, out var comparisonId); // state may have changed since the preview
        if (check is not null)
        {
            return Fail("$", check);
        }
        var vid = Civil.TinVolumeSurface.Create(p.Name, baseId, comparisonId);
        var v = (Civil.TinVolumeSurface)tr.GetObject(vid, OpenMode.ForRead);
        Civil.VolumeSurfaceProperties props;
        try
        {
            props = v.GetVolumeProperties();
        }
        catch (InvalidOperationException)
        {
            // Proven in Civil 3D 2025: surfaces with no shared area give an empty volume surface that throws "The surface has no point or triangle".
            return Fail("$", $"Surfaces '{p.BaseSurface}' and '{p.ComparisonSurface}' share no area in plan, so there is no volume between them. Nothing was created. {SurveyRules.KeepsData} Explain this to the user; do not ask for other surface names and do not retry.");
        }
        if (!double.IsFinite(props.UnadjustedCutVolume) || !double.IsFinite(props.UnadjustedFillVolume) || !double.IsFinite(props.UnadjustedNetVolume))
        {
            return Fail("$", "Civil 3D returned no valid volume for these surfaces (do they overlap?). Nothing was created.");
        }
        return SurveyRules.VolumeResult(p.Name, p.BaseSurface, p.ComparisonSurface, props.UnadjustedCutVolume, props.UnadjustedFillVolume, props.UnadjustedNetVolume, DrawingUnits.Insunits(doc.Database));
    }

    // ---- set_contour_interval

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PreparedWrite PrepareContourCivil(Document doc, SetContourIntervalParams p)
    {
        var units = p.CanonicalUnits();
        var unitError = UnitError(doc, units);
        if (unitError is not null)
        {
            return PrepFail("$.units", unitError);
        }
        var civil = CivilDocument.GetCivilDocument(doc.Database);
        using var tr = doc.Database.TransactionManager.StartOpenCloseTransaction();
        var error = FindSurface(civil, tr, p.Surface, out var sid);
        if (error is not null)
        {
            return PrepFail("$.surface", error);
        }
        var s = (Civil.Surface)tr.GetObject(sid, OpenMode.ForRead);
        var rangeError = RangeError(s, p.Minor, units!);
        if (rangeError is not null)
        {
            return PrepFail("$.minor", rangeError);
        }
        var style = SurveyRules.ContourStyleName(s.Name, p.Minor, p.Major, units!);
        if (style.Length > SurveyRules.MaxNameLength)
        {
            return PrepFail("$.surface", $"The surface name is too long to build a style name (max {SurveyRules.MaxNameLength} characters).");
        }
        var (hitId, styleError) = FindStyle(civil, tr, style, p.Minor, p.Major);
        if (styleError is not null)
        {
            return PrepFail("$.surface", styleError);
        }
        var old = ((CivilStyles.StyleBase)tr.GetObject(s.StyleId, OpenMode.ForRead)).Name;
        var plan = SurveyRules.ContourPlan(s.Name, p.Minor, p.Major, units!, style, old, reuse: !hitId.IsNull);
        return new PreparedWrite(null, plan, doc, t => SetContour(doc, t, p, units!, style));
    }

    // The drawing's length unit must be known and equal to the requested one: nothing is converted.
    private static string? UnitError(Document doc, string? units)
    {
        var insunits = DrawingUnits.Insunits(doc.Database);
        if (insunits == Aiutocad.Core.AskUser.Units.InsunitsConflict)
        {
            return Aiutocad.Core.AskUser.Units.ConflictNote + " The contour interval cannot be checked until they match.";
        }
        var drawing = Aiutocad.Core.AskUser.Units.LengthSymbolForInsunits(insunits);
        if (units is null || drawing is null || drawing != units)
        {
            return drawing is null
                ? "The drawing's length unit is not mm, cm, m or km (or is unitless), so the interval cannot be checked. Do not convert or guess; tell the user and ask which unit the drawing uses."
                : $"The drawing's length unit is '{drawing}', not '{units}'. Nothing is converted: ask the user for the interval in '{drawing}'.";
        }
        return null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string? RangeError(Civil.Surface s, double minor, string units)
    {
        var g = s.GetGeneralProperties();
        return SurveyRules.ContourCountOk(g.MinimumElevation, g.MaximumElevation, minor)
            ? null
            : $"Elevation range {g.MinimumElevation}..{g.MaximumElevation} {units} with minor {minor} gives more than {SurveyRules.MaxContours} contours; use a larger minor interval.";
    }

    // An existing style with the computed name is never edited: it is reused only when it already has these intervals.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (ObjectId Id, string? Error) FindStyle(CivilDocument civil, Transaction tr, string name, double minor, double major)
    {
        foreach (ObjectId id in civil.Styles.SurfaceStyles)
        {
            var st = (CivilStyles.SurfaceStyle)tr.GetObject(id, OpenMode.ForRead);
            if (!string.Equals(st.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var a = st.ContourStyle.MinorContourInterval;
            var b = st.ContourStyle.MajorContourInterval;
            return SurveyRules.IntervalsMatch(a, b, minor, major)
                ? (id, null)
                : (ObjectId.Null, $"A surface style named '{st.Name}' already exists with intervals {a}/{b}; ask the user to rename or delete it, or to choose other intervals.");
        }
        return (ObjectId.Null, null);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ToolResult SetContour(Document doc, Transaction tr, SetContourIntervalParams p, string units, string styleName)
    {
        // State may have changed since the preview: repeat every check of prepare.
        var unitError = UnitError(doc, units);
        if (unitError is not null)
        {
            return Fail("$.units", unitError);
        }
        var civil = CivilDocument.GetCivilDocument(doc.Database);
        var error = FindSurface(civil, tr, p.Surface, out var sid);
        if (error is not null)
        {
            return Fail("$.surface", error);
        }
        var s = (Civil.Surface)tr.GetObject(sid, OpenMode.ForWrite);
        var rangeError = RangeError(s, p.Minor, units);
        if (rangeError is not null)
        {
            return Fail("$.minor", rangeError);
        }
        var (styleId, styleError) = FindStyle(civil, tr, styleName, p.Minor, p.Major);
        if (styleError is not null)
        {
            return Fail("$.surface", styleError);
        }
        if (styleId.IsNull)
        {
            // The current style is shared and its name holds its interval: copy it, never edit it.
            styleId = ((CivilStyles.StyleBase)tr.GetObject(s.StyleId, OpenMode.ForRead)).CopyAsSibling(styleName);
            var created = (CivilStyles.SurfaceStyle)tr.GetObject(styleId, OpenMode.ForWrite);
            created.ContourStyle.MinorContourInterval = p.Minor;
            created.ContourStyle.MajorContourInterval = p.Major;
            created.GetDisplayStylePlan(CivilStyles.SurfaceDisplayStyleType.MinorContour).Visible = true;
            created.GetDisplayStylePlan(CivilStyles.SurfaceDisplayStyleType.MajorContour).Visible = true;
        }
        s.StyleId = styleId;
        return SurveyRules.ContourResult(s.Name, styleName, p.Minor, p.Major, units);
    }

    // ---- export_points_csv

    // Replace only what the user confirmed: a file created after the preview is never overwritten silently. Never throws.
    private static ToolResult SafeWrite(ExportPointsCsvParams p, string text, bool replace, int count, int insunits)
    {
        try
        {
            return ExportFile.WriteAtomic(p.Path, text, replace) is { } err
                ? Fail("$.path", err)
                : SurveyRules.ExportResult(p.Path, count, p.Format, insunits);
        }
        catch (Exception ex)
        {
            return Fail("$.path", $"Could not write the file: {ex.Message}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PreparedExport PrepareExportCivil(Document doc, ExportPointsCsvParams p, bool replace)
    {
        var civil = CivilDocument.GetCivilDocument(doc.Database);
        var points = new List<SurveyPoint>();
        using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
        {
            IEnumerable<ObjectId> ids;
            if (p.PointGroup is null)
            {
                ids = civil.CogoPoints.Cast<ObjectId>().ToList();
            }
            else
            {
                var error = SurveyRules.Resolve(PointGroups(civil, tr), p.PointGroup, "Point group", out var gid);
                if (error is not null)
                {
                    return new PreparedExport(Fail("$.point_group", error), null, null);
                }
                var group = (Civil.PointGroup)tr.GetObject(gid, OpenMode.ForRead);
                ids = group.GetPointNumbers().Select(n => civil.CogoPoints.GetPointByPointNumber(n)).ToList();
            }
            foreach (var id in ids)
            {
                var c = (Civil.CogoPoint)tr.GetObject(id, OpenMode.ForRead);
                points.Add(new SurveyPoint(c.PointNumber, c.Northing, c.Easting, c.Elevation, c.RawDescription ?? ""));
            }
        }
        if (points.Count == 0)
        {
            return new PreparedExport(Fail("$", "There are no points to export."), null, null);
        }
        var insunits = DrawingUnits.Insunits(doc.Database);
        var text = PointCsv.Write(points, p.Format);
        return new PreparedExport(
            null,
            replace ? SurveyRules.OverwritePlan(p.Path, points.Count) : null,
            () => SafeWrite(p, text, replace, points.Count, insunits));
    }
}
