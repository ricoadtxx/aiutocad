using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiutocad.Core.Tools.Query;

public sealed record LayerInfo(string Name, string Color, bool IsOn, bool IsFrozen, bool IsLocked, int ObjectCount);

public sealed record LayerList(IReadOnlyList<LayerInfo> Layers, int Total, bool Truncated);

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
    string? CoordinateSystemCode);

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
    public const int MaxLayers = 200;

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
        var sorted = layers.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return new LayerList(sorted.Take(MaxLayers).ToList(), sorted.Count, sorted.Count > MaxLayers);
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

    public static ToolResult LayersResult(LayerList list) => Ok(list);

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
        };
        return ToolResult.Success(o);
    }

    private static ToolResult Ok<T>(T value) => ToolResult.Success(JsonSerializer.SerializeToNode(value, ToolJson.Options));
}
