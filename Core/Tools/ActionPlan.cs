using System.Text.RegularExpressions;

namespace Aiutocad.Core.Tools;

/// <summary>Plan keys that tools use; the Ui looks them up in its resources (Core holds no UI text).</summary>
public static class ActionPlanKeys
{
    public const string FileName = "PlanFileName";
    public const string SurfaceName = "PlanSurfaceName";
    public const string PointGroup = "PlanPointGroup";
    public const string ContourInterval = "PlanContourInterval";
    public const string NewStyle = "PlanNewStyle";
    public const string StyleUnchanged = "PlanStyleUnchanged";
    public const string PointCount = "PlanPointCount";
    public const string StyleReused = "PlanStyleReused";
    public const string FileOverwrite = "PlanFileOverwrite";
    public const string VolumeBase = "PlanVolumeBase";
    public const string VolumeComparison = "PlanVolumeComparison";
    public const string VolumeName = "PlanVolumeName";
    public const string Polyline = "PlanPolyline";
    public const string PolylinePoints = "PlanPolylinePoints";
    public const string PolylineArea = "PlanPolylineArea";
    public const string Circle = "PlanCircle";
    public const string Text = "PlanText";
    public const string TextPlacement = "PlanTextPlacement";
    public const string GridSize = "PlanGridSize";
    public const string GridOrigin = "PlanGridOrigin";
    public const string GridLines = "PlanGridLines";
    public const string Dimension = "PlanDimension";
    public const string DimensionPoints = "PlanDimensionPoints";
    public const string Layer = "PlanLayer";
    public const string NewLayer = "PlanNewLayer";
    public const string PreviewUnavailable = "PlanPreviewUnavailable";
}

/// <summary>One line of a plan. Key is a resource key (starts with "Plan"); Args are already formatted (invariant) strings.</summary>
public sealed record PlanItem
{
    private static readonly Regex KeyPattern = new(@"^Plan[A-Za-z0-9]+\z", RegexOptions.CultureInvariant);

    public PlanItem(string key, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (key is null || !KeyPattern.IsMatch(key))
        {
            throw new ArgumentException($"Plan key must match Plan[A-Za-z0-9]+: '{key}'.", nameof(key));
        }
        Key = key;
        Args = args;
    }

    public string Key { get; }

    public IReadOnlyList<string> Args { get; }
}

/// <summary>What a writing tool will do, shown to the user before it runs (preview + confirmation, AGENTS.md section 6).</summary>
public sealed record ActionPlan
{
    public ActionPlan(string tool, int objectCount, IReadOnlyList<PlanItem> facts, IReadOnlyList<PlanItem> warnings)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(warnings);
        if (string.IsNullOrWhiteSpace(tool))
        {
            throw new ArgumentException("Tool name is empty.", nameof(tool));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(objectCount);
        Tool = tool;
        ObjectCount = objectCount;
        Facts = facts;
        Warnings = warnings;
    }

    public string Tool { get; }

    public int ObjectCount { get; }

    public IReadOnlyList<PlanItem> Facts { get; }

    public IReadOnlyList<PlanItem> Warnings { get; }

    /// <summary>A copy with one more warning, for what is only known after the tool prepared the plan.</summary>
    public ActionPlan WithWarning(PlanItem warning) => new(Tool, ObjectCount, Facts, [.. Warnings, warning]);
}
