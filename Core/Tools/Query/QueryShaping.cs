using Aiutocad.Core.AskUser;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiutocad.Core.Tools.Query;

public sealed record LayerInfo(string Name, string Color, bool IsOn, bool IsFrozen, bool IsLocked, int ObjectCount);

/// <summary>
/// Compact layer answer. Layers: full detail for non-default layers (off, frozen, locked or with objects).
/// DefaultByColor: names of default-state layers (on, thawed, unlocked, empty) grouped by color. NotListed: layers in neither part.
/// </summary>
public sealed record LayerList(
    IReadOnlyList<LayerInfo> Layers,
    IReadOnlyDictionary<string, IReadOnlyList<string>> DefaultByColor,
    int Total,
    int NotListed)
{
    public bool Truncated => NotListed > 0;
}

/// <summary>One model-space entity: DXF type name and layer name.</summary>
public sealed record ObjectEntry(string Type, string Layer);

/// <summary>ByLayer keeps the <see cref="QueryShaping.MaxItems"/> layers with most objects; LayerCount is the full number.</summary>
public sealed record ObjectCounts(int Total, IReadOnlyDictionary<string, int> ByType, IReadOnlyDictionary<string, int> ByLayer, int LayerCount, bool ByLayerTruncated);

public sealed record ExtentsBox(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ)
{
    /// <summary>Null when any value is not finite or a min exceeds its max (empty drawing: min=+inf, max=-inf).</summary>
    public static ExtentsBox? TryCreate(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        double[] v = [minX, minY, minZ, maxX, maxY, maxZ];
        return v.All(double.IsFinite) && minX <= maxX && minY <= maxY && minZ <= maxZ
            ? new ExtentsBox(minX, minY, minZ, maxX, maxY, maxZ)
            : null;
    }
}

public sealed record DrawingInfo(
    string FileName,
    int InsunitsCode,
    ExtentsBox? Extents,
    int ExtentsSkippedObjects,
    int ObjectCount,
    CrsStatus CrsStatus,
    string? CoordinateSystemCode,
    string? CivilDrawingUnits = null);

/// <summary>Why a CRS code is or is not present, so the model never treats "unknown" as "none".</summary>
public enum CrsStatus
{
    Set,
    NotSet,
    NotCivil3d,
    Unreadable,
}

public sealed record CivilSurface(string Name, string Type);

public sealed record CivilPointGroup(string Name, int PointCount);

public sealed record CivilObjects(
    IReadOnlyList<CivilSurface> Surfaces,
    IReadOnlyList<string> Alignments,
    IReadOnlyList<CivilPointGroup> PointGroups);

/// <summary>Pure shaping of drawing data into model-facing payloads. No Autodesk types.</summary>
public static class QueryShaping
{
    /// <summary>Cap for layers listed with full detail by list_layers (most objects first).</summary>
    public const int MaxDetailedLayers = 50;

    /// <summary>Size budget (characters of the list_layers JSON). Must stay below AgentLoop.MaxToolResultChars, else the agent loop drops the whole answer.</summary>
    public const int MaxResultChars = 6000;

    /// <summary>Cap for every other list in a tool result, so one answer cannot fill the model context.</summary>
    public const int MaxItems = 200;

    /// <summary>AutoCAD INSUNITS code to name and symbol. Code 0 = unitless; unknown codes are reported, not guessed.</summary>
    public static (string Name, string Symbol) DescribeInsunits(int code) => code switch
    {
        0 => ("Unitless", ""),
        1 => ("Inches", "in"),
        2 => ("Feet", "ft"),
        3 => ("Miles", "mi"),
        4 => ("Millimeters", "mm"),
        5 => ("Centimeters", "cm"),
        6 => ("Meters", "m"),
        7 => ("Kilometers", "km"),
        8 => ("Microinches", "uin"),
        9 => ("Mils", "mil"),
        10 => ("Yards", "yd"),
        11 => ("Angstroms", "A"),
        12 => ("Nanometers", "nm"),
        13 => ("Microns", "um"),
        14 => ("Decimeters", "dm"),
        15 => ("Decameters", "dam"),
        16 => ("Hectometers", "hm"),
        17 => ("Gigameters", "Gm"),
        18 => ("Astronomical units", "au"),
        19 => ("Light years", "ly"),
        20 => ("Parsecs", "pc"),
        21 => ("US survey feet", "ft(US)"),
        22 => ("US survey inches", "in(US)"),
        23 => ("US survey yards", "yd(US)"),
        24 => ("US survey miles", "mi(US)"),
        _ => ("Unknown", ""),
    };

    public static LayerList ShapeLayers(IEnumerable<LayerInfo> layers)
    {
        var all = layers.ToList();
        var detailed = all.Where(l => !l.IsOn || l.IsFrozen || l.IsLocked || l.ObjectCount > 0)
            .OrderByDescending(l => l.ObjectCount).ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxDetailedLayers).ToList();
        var byColor = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var listedDefaults = 0;
        foreach (var g in all.Where(l => l.IsOn && !l.IsFrozen && !l.IsLocked && l.ObjectCount == 0)
                     .GroupBy(l => l.Color).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var names = g.Select(l => l.Name).Order(StringComparer.OrdinalIgnoreCase).Take(MaxItems - listedDefaults).ToList();
            if (names.Count > 0)
            {
                byColor[g.Key] = names;
                listedDefaults += names.Count;
            }
        }

        LayerList Build() => new(
            detailed,
            byColor.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value),
            all.Count,
            all.Count - detailed.Count - byColor.Values.Sum(v => v.Count));

        // Fit the size budget: drop default names from the end (last color backwards), then detailed layers from the end.
        var result = Build();
        while (LayersResult(result).ToJson().Length > MaxResultChars && (byColor.Count > 0 || detailed.Count > 0))
        {
            if (byColor.Count > 0)
            {
                var last = byColor.Keys.Last();
                byColor[last].RemoveAt(byColor[last].Count - 1);
                if (byColor[last].Count == 0)
                {
                    byColor.Remove(last);
                }
            }
            else
            {
                detailed.RemoveAt(detailed.Count - 1);
            }
            result = Build();
        }
        return result;
    }

    /// <summary>Applies the case-insensitive filters, then groups by type and by layer.</summary>
    public static ObjectCounts CountObjects(IEnumerable<ObjectEntry> entries, string? layer, string? objectType)
    {
        var byType = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var byLayer = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var total = 0;
        foreach (var e in entries)
        {
            if ((layer is not null && !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase))
                || (objectType is not null && !string.Equals(e.Type, objectType, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            total++;
            byType[e.Type] = byType.GetValueOrDefault(e.Type) + 1;
            byLayer[e.Layer] = byLayer.GetValueOrDefault(e.Layer) + 1;
        }
        var top = byLayer.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Take(MaxItems)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        return new ObjectCounts(total, byType, top, byLayer.Count, byLayer.Count > MaxItems);
    }

    public static ToolResult LayersResult(LayerList list)
    {
        var o = new JsonObject
        {
            ["total"] = list.Total,
            ["layers"] = JsonSerializer.SerializeToNode(list.Layers, ToolJson.Options),
            ["default_layers_by_color"] = JsonSerializer.SerializeToNode(list.DefaultByColor, ToolJson.Options),
            ["truncated"] = list.Truncated,
        };
        if (list.Truncated)
        {
            o["not_listed"] = list.NotListed;
        }
        return ToolResult.Success(o);
    }

    public static ToolResult CountsResult(ObjectCounts counts) => Ok(counts);

    public static ToolResult CivilResult(CivilObjects civil) => ToolResult.Success(new JsonObject
    {
        ["surfaces"] = JsonSerializer.SerializeToNode(civil.Surfaces.Take(MaxItems), ToolJson.Options),
        ["surfaces_total"] = civil.Surfaces.Count,
        ["alignments"] = JsonSerializer.SerializeToNode(civil.Alignments.Take(MaxItems), ToolJson.Options),
        ["alignments_total"] = civil.Alignments.Count,
        ["point_groups"] = JsonSerializer.SerializeToNode(civil.PointGroups.Take(MaxItems), ToolJson.Options),
        ["point_groups_total"] = civil.PointGroups.Count,
        ["truncated"] = civil.Surfaces.Count > MaxItems || civil.Alignments.Count > MaxItems || civil.PointGroups.Count > MaxItems,
    });

    public static ToolResult DrawingInfoResult(DrawingInfo info)
    {
        var (name, symbol) = DescribeInsunits(info.InsunitsCode);
        var o = new JsonObject
        {
            ["file_name"] = info.FileName,
            ["insertion_units"] = name,
            ["insertion_units_symbol"] = symbol,
            ["extents"] = info.Extents is null ? null : JsonSerializer.SerializeToNode(info.Extents, ToolJson.Options),
            // Objects whose bounding box could not be read are not inside "extents".
            ["extents_skipped_objects"] = info.ExtentsSkippedObjects,
            ["object_count"] = info.ObjectCount,
            ["coordinate_system_status"] = info.CrsStatus switch
            {
                CrsStatus.Set => "set",
                CrsStatus.NotSet => "not_set",
                CrsStatus.NotCivil3d => "not_civil3d",
                _ => "unreadable",
            },
            ["coordinate_system_code"] = info.CrsStatus == CrsStatus.Set ? info.CoordinateSystemCode : null,
            ["civil_drawing_units"] = info.CivilDrawingUnits,
        };
        if (Units.EffectiveInsunits(info.InsunitsCode, info.CivilDrawingUnits) == Units.InsunitsConflict)
        {
            o["units_note"] = Units.ConflictNote;
        }
        return ToolResult.Success(o);
    }

    private static ToolResult Ok<T>(T value) => ToolResult.Success(JsonSerializer.SerializeToNode(value, ToolJson.Options));
}
