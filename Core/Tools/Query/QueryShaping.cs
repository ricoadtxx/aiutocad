using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiutocad.Core.Tools.Query;

public sealed record LayerInfo(string Name, string Color, bool IsOn, bool IsFrozen, bool IsLocked, int ObjectCount);

public sealed record LayerList(IReadOnlyList<LayerInfo> Layers, int Total, bool Truncated);

/// <summary>One model-space entity: DXF type name and layer name.</summary>
public sealed record ObjectEntry(string Type, string Layer);

public sealed record ObjectCounts(int Total, IReadOnlyDictionary<string, int> ByType, IReadOnlyDictionary<string, int> ByLayer);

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
    int ObjectCount,
    string? CoordinateSystemCode);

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
        return new ObjectCounts(total, byType, byLayer);
    }

    public static ToolResult LayersResult(LayerList list) => Ok(list);

    public static ToolResult CountsResult(ObjectCounts counts) => Ok(counts);

    public static ToolResult CivilResult(CivilObjects civil) => Ok(civil);

    public static ToolResult DrawingInfoResult(DrawingInfo info)
    {
        var (name, symbol) = DescribeInsunits(info.InsunitsCode);
        var o = new JsonObject
        {
            ["file_name"] = info.FileName,
            ["insertion_units"] = name,
            ["insertion_units_symbol"] = symbol,
            ["extents"] = info.Extents is null ? null : JsonSerializer.SerializeToNode(info.Extents, ToolJson.Options),
            ["object_count"] = info.ObjectCount,
            ["coordinate_system_code"] = info.CoordinateSystemCode,
        };
        return ToolResult.Success(o);
    }

    private static ToolResult Ok<T>(T value) => ToolResult.Success(JsonSerializer.SerializeToNode(value, ToolJson.Options));
}
