using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Survey;

namespace Aiutocad.Core.Tools.Survey;

/// <summary>Statistics read from a surface. Triangles is null for non-TIN surfaces. OutOfDate: its source data changed and it was not rebuilt.</summary>
public sealed record SurfaceStats(
    string Name,
    string Type,
    int PointCount,
    double MinElevation,
    double MaxElevation,
    double MeanElevation,
    double Area2D,
    double Area3D,
    int? Triangles,
    bool OutOfDate = false);

/// <summary>One measured closed object. Perimeter is null when the type has none (hatch).</summary>
public sealed record AreaObject(string Handle, string Type, double Area, double? Perimeter);

/// <summary>Pure survey rules, plan builders and result shaping. No Autodesk types.</summary>
public static class SurveyRules
{
    public const int MaxNameLength = 255;

    /// <summary>Contour count bound ((Zmax - Zmin) / minor): more would freeze the drawing while Civil 3D draws them.</summary>
    public const int MaxContours = 5000;

    // asumsi: Civil 3D object names reject these characters (AutoCAD symbol-table rule plus the comma); a single place to change it.
    private const string BadNameChars = "<>/\\\":;?*|,=`";

    /// <summary>Null when valid. Names of surfaces, point groups and styles.</summary>
    public static string? NameError(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Must not be blank.";
        }
        if (name.Length > MaxNameLength)
        {
            return $"Too long (max {MaxNameLength} characters).";
        }
        if (name.Any(c => char.IsControl(c) || BadNameChars.Contains(c)))
        {
            return "Must not contain control characters or any of < > / \\ \" : ; ? * | , = ` .";
        }
        return null;
    }

    internal static void CheckName(string? name, string path, List<ToolError> errors)
    {
        var e = NameError(name);
        if (e is not null)
        {
            errors.Add(new ToolError(path, e, "A non-blank name without special characters, max 255 characters"));
        }
    }

    /// <summary>True when major is k x minor for a whole k >= 2, within <see cref="Tolerance.Relative"/> (keeps minor and major contours aligned).</summary>
    public static bool IsMultiple(double minor, double major)
    {
        if (!double.IsFinite(minor) || !double.IsFinite(major) || minor <= 0 || major <= 0)
        {
            return false;
        }
        var ratio = major / minor;
        if (!double.IsFinite(ratio))
        {
            return false;
        }
        var k = Math.Round(ratio);
        return k >= 2 && Tolerance.RelativeEquals(ratio, k);
    }

    /// <summary>True when the contour count (zMax - zMin) / minor is at most <see cref="MaxContours"/> (within <see cref="Tolerance.Relative"/>).</summary>
    public static bool ContourCountOk(double zMin, double zMax, double minor)
    {
        if (!double.IsFinite(zMin) || !double.IsFinite(zMax) || !double.IsFinite(minor) || minor <= 0)
        {
            return false;
        }
        if (zMax < zMin)
        {
            return false;
        }
        var count = (zMax - zMin) / minor;
        if (!double.IsFinite(count))
        {
            return false;
        }
        return count <= MaxContours || Tolerance.RelativeEquals(count, MaxContours);
    }

    private const int MaxListedNames = 20;

    /// <summary>Case-insensitive unique match of <paramref name="wanted"/>. Returns null and the value, or an error that lists up to 20 existing names.</summary>
    public static string? Resolve<T>(IReadOnlyList<(string Name, T Value)> items, string wanted, string kind, out T? value)
    {
        var hits = items.Where(i => string.Equals(i.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count == 1)
        {
            value = hits[0].Value;
            return null;
        }
        value = default;
        if (hits.Count > 1)
        {
            return $"{kind} name '{wanted}' is ambiguous: {hits.Count} match it ignoring case. Ask the user which one.";
        }
        var names = items.Select(i => i.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        var shown = string.Join(", ", names.Take(MaxListedNames).Select(n => $"'{n}'"));
        var more = names.Count > MaxListedNames ? $" (and {names.Count - MaxListedNames} more)" : "";
        return names.Count == 0
            ? $"{kind} '{wanted}' not found: the drawing has none."
            : $"{kind} '{wanted}' not found. Existing: {shown}{more}.";
    }

    /// <summary>True when a name already exists, ignoring case.</summary>
    public static bool NameTaken(IEnumerable<string> existing, string name) =>
        existing.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>"AIUTOCAD {surface} {minor}-{major} {units}", numbers invariant and exact (round-trip format).</summary>
    public static string ContourStyleName(string surface, double minor, double major, string units) =>
        string.Create(CultureInfo.InvariantCulture, $"AIUTOCAD {surface} {minor:R}-{major:R} {units}");

    /// <summary>Area unit symbol for a known length symbol (mm2, cm2, m2, km2); null when the length unit is not known.</summary>
    public static string? AreaSymbol(string? lengthSymbol) => lengthSymbol is null ? null : lengthSymbol + "2";

    /// <summary>Maps the Civil 3D .NET type name to a model-facing kind.</summary>
    public static string SurfaceKind(string typeName) => typeName switch
    {
        "TinSurface" => "TIN",
        "GridSurface" => "grid",
        "TinVolumeSurface" or "GridVolumeSurface" => "volume",
        _ => "other",
    };

    /// <summary>Volume unit symbol for a known length symbol (mm3, cm3, m3, km3); null when the length unit is not known.</summary>
    public static string? VolumeSymbol(string? lengthSymbol) => lengthSymbol is null ? null : lengthSymbol + "3";

    /// <summary>Plan extent of a surface (drawing X/Y).</summary>
    public readonly record struct PlanBox(double MinX, double MaxX, double MinY, double MaxY);

    /// <summary>The surface's source data changed and it was not rebuilt: its values are those of the last build.</summary>
    public static string OutOfDateNote(string surface) =>
        $"Surface '{surface}' is out of date: its source data changed and it was not rebuilt, so its values are from the last build. "
        + "Tell the user to rebuild it in Civil 3D (right-click the surface, Rebuild), then ask again. This tool does not rebuild surfaces.";

    /// <summary>Why a surface can stay where it was: Civil 3D copies drawing-object data into the surface definition.</summary>
    public const string KeepsData = "A surface keeps the data it was built from: moving, deleting or redrawing its drawing objects does not change it until the objects are added to its definition again and it is rebuilt.";

    /// <summary>
    /// Error when two surfaces cannot give a volume because their plan extents share no area (touching edges count as no area);
    /// null when they may overlap. Civil 3D then builds an empty volume surface ("The surface has no point or triangle").
    /// Boxes overlapping does not prove the triangles overlap, so the volume step still handles an empty result.
    /// </summary>
    public static string? NoOverlapError(string baseName, PlanBox a, string comparisonName, PlanBox b)
    {
        var dx = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
        var dy = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
        return dx > Tolerance.Length && dy > Tolerance.Length
            ? null
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Surfaces '{baseName}' (X {a.MinX:0.###}..{a.MaxX:0.###}, Y {a.MinY:0.###}..{a.MaxY:0.###}) and '{comparisonName}' (X {b.MinX:0.###}..{b.MaxX:0.###}, Y {b.MinY:0.###}..{b.MaxY:0.###}) do not overlap in plan, so there is no volume between them. Nothing was created. {KeepsData} Explain this to the user with these extents; do not ask for other surface names and do not retry.");
    }

    public static ActionPlan VolumePlan(string baseSurface, string comparison, string name) => new(
        "compute_volume",
        1,
        [
            new PlanItem(ActionPlanKeys.VolumeBase, [baseSurface]),
            new PlanItem(ActionPlanKeys.VolumeComparison, [comparison]),
            new PlanItem(ActionPlanKeys.VolumeName, [name]),
        ],
        []);

    public static ToolResult VolumeResult(string name, string baseSurface, string comparison, double cut, double fill, double net, int insunits)
    {
        var length = Units.LengthSymbolForInsunits(insunits);
        var o = new JsonObject
        {
            ["name"] = name,
            ["base_surface"] = baseSurface,
            ["comparison_surface"] = comparison,
            ["cut_volume"] = D(cut),
            ["fill_volume"] = D(fill),
            ["net_volume"] = D(net),
        };
        AddUnits(o, length, insunits);
        o["volume_units"] = VolumeSymbol(length);
        return ToolResult.Success(o);
    }

    /// <summary>Objects listed by measure_area; smaller than the generic cap to keep the answer inside the model context.</summary>
    public const int MaxAreaObjectsListed = 50;

    /// <summary>Shaped answer of measure_area. Objects keep drawing order; only the first <see cref="MaxAreaObjectsListed"/> are listed.</summary>
    public static ToolResult AreaResult(string layer, IReadOnlyList<AreaObject> measured, int skippedOpen, int skippedError, int insunits)
    {
        var length = Units.LengthSymbolForInsunits(insunits);
        var listed = new JsonArray();
        foreach (var m in measured.Take(MaxAreaObjectsListed))
        {
            listed.Add(new JsonObject
            {
                ["handle"] = m.Handle,
                ["type"] = m.Type,
                ["area"] = D(m.Area),
                ["perimeter"] = m.Perimeter is { } p ? D(p) : null,
            });
        }
        var o = new JsonObject
        {
            ["layer"] = layer,
            ["object_count"] = measured.Count,
            ["total_area"] = D(measured.Sum(m => m.Area)),
            ["total_perimeter"] = D(measured.Where(m => m.Perimeter is not null).Sum(m => m.Perimeter!.Value)),
            ["objects"] = listed,
            ["truncated"] = measured.Count > MaxAreaObjectsListed,
            ["skipped_open"] = skippedOpen,
            ["skipped_error"] = skippedError,
        };
        if (measured.Count > MaxAreaObjectsListed)
        {
            o["total_objects"] = measured.Count;
        }
        if (measured.Count == 0)
        {
            o["note"] = "No closed object was measured on this layer (matching type filter, if any). Open curves and unsupported types are not measured; check the layer and object_type.";
        }
        AddUnits(o, length, insunits);
        o["area_units"] = AreaSymbol(length);
        return ToolResult.Success(o);
    }

    public static ActionPlan CreateTinPlan(string name, string pointGroup, int pointCount) => new(
        "create_tin_surface",
        1,
        [new PlanItem(ActionPlanKeys.SurfaceName, [name]), new PlanItem(ActionPlanKeys.PointGroup, [pointGroup, pointCount.ToString(CultureInfo.InvariantCulture)])],
        []);

    /// <summary>True when an existing style already holds the requested intervals (it is then reused as it is, never edited).</summary>
    public static bool IntervalsMatch(double existingMinor, double existingMajor, double minor, double major) =>
        Tolerance.RelativeEquals(existingMinor, minor) && Tolerance.RelativeEquals(existingMajor, major);

    /// <summary>With <paramref name="reuse"/> the style exists already: count is 1 (only the surface changes) and a PlanStyleReused warning is added.</summary>
    public static ActionPlan ContourPlan(string surface, double minor, double major, string units, string newStyle, string oldStyle, bool reuse = false)
    {
        List<PlanItem> warnings = [new PlanItem(ActionPlanKeys.StyleUnchanged, [oldStyle])];
        if (reuse)
        {
            warnings.Add(new PlanItem(ActionPlanKeys.StyleReused, [newStyle]));
        }
        return new ActionPlan(
            "set_contour_interval",
            reuse ? 1 : 2,
            [
                new PlanItem(ActionPlanKeys.SurfaceName, [surface]),
                new PlanItem(ActionPlanKeys.ContourInterval, [Num(minor), Num(major), units]),
                new PlanItem(ActionPlanKeys.NewStyle, [newStyle]),
            ],
            warnings);
    }

    /// <summary>JSON number, or null for NaN/Infinity (System.Text.Json cannot write them).</summary>
    private static JsonNode? D(double v) => double.IsFinite(v) ? JsonValue.Create(v) : null;

    /// <summary>Only built when an existing file would be replaced (data loss); no drawing object is touched.</summary>
    public static ActionPlan OverwritePlan(string path, int pointCount) => new(
        "export_points_csv",
        0,
        [new PlanItem(ActionPlanKeys.FileName, [path]), new PlanItem(ActionPlanKeys.PointCount, [pointCount.ToString(CultureInfo.InvariantCulture)])],
        [new PlanItem(ActionPlanKeys.FileOverwrite, [path])]);

    private static string Num(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Same JSON for get_surface_stats and create_tin_surface. Unit symbols only when the drawing's length symbol is known.</summary>
    public static ToolResult StatsResult(SurfaceStats s, int insunits)
    {
        var length = Units.LengthSymbolForInsunits(insunits);
        var o = new JsonObject
        {
            ["name"] = s.Name,
            ["type"] = s.Type,
            ["point_count"] = s.PointCount,
            ["min_elevation"] = D(s.MinElevation),
            ["max_elevation"] = D(s.MaxElevation),
            ["mean_elevation"] = D(s.MeanElevation),
            ["area_2d"] = D(s.Area2D),
            ["area_3d"] = D(s.Area3D),
            ["triangle_count"] = s.Triangles,
            ["out_of_date"] = s.OutOfDate,
        };
        if (s.OutOfDate)
        {
            o["note"] = OutOfDateNote(s.Name);
        }
        AddUnits(o, length, insunits);
        o["area_units"] = AreaSymbol(length);
        return ToolResult.Success(o);
    }

    public static ToolResult ContourResult(string surface, string style, double minor, double major, string units) => ToolResult.Success(new JsonObject
    {
        ["surface"] = surface,
        ["style"] = style,
        ["minor"] = D(minor),
        ["major"] = D(major),
        ["units"] = units,
    });

    public static ToolResult ExportResult(string path, int count, PointCsvFormat format, int insunits)
    {
        var o = new JsonObject
        {
            ["path"] = path,
            ["point_count"] = count,
            ["format"] = JsonSerializer.SerializeToNode(format, ToolJson.Options),
        };
        AddUnits(o, Units.LengthSymbolForInsunits(insunits), insunits);
        return ToolResult.Success(o);
    }

    internal static void AddUnits(JsonObject o, string? length, int insunits)
    {
        o["units"] = length;
        o["units_status"] = insunits == Units.InsunitsConflict ? "conflict" : length is null ? "unknown" : "known";
        if (insunits == Units.InsunitsConflict)
        {
            o["units_note"] = Units.ConflictNote;
        }
    }
}
