using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Core.Tools.Survey;
using Aiutocad.Llm;
using Aiutocad.Tools.Draw;
using Aiutocad.Tools.Query;
using Aiutocad.Tools.Survey;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace Aiutocad.Host;

// Read-only tools run directly. Writing tools are prepared read-only first (validation against the drawing), then the user confirms, then WriteExecutor runs them (DocumentLock + one Transaction).
// Runs on the caller's thread (the main thread); no ConfigureAwait(false), no Task.Run.
internal sealed class HostToolExecutor : IToolExecutor
{
    /// <summary>Set by Commands once the ChatViewModel exists (the view model takes this executor in its constructor).</summary>
    public IUserConfirmation? Confirmation { get; set; }

    public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct)
    {
        if (tool == SurveyTools.CreateTinSurface && parameters is CreateTinSurfaceParams create)
        {
            return Write(SurveyRunner.PrepareCreateTin(create), ct);
        }
        if (tool == SurveyTools.SetContourInterval && parameters is SetContourIntervalParams contour)
        {
            return Write(SurveyRunner.PrepareSetContour(contour), ct);
        }
        if (tool == SurveyTools.ComputeVolume && parameters is ComputeVolumeParams volume)
        {
            return Write(SurveyRunner.PrepareComputeVolume(volume), ct);
        }
        if (tool == SurveyTools.ExportPointsCsv && parameters is ExportPointsCsvParams export)
        {
            return Export(SurveyRunner.PrepareExport(export), ct);
        }
        if (tool == DrawTools.DrawPolyline && parameters is DrawPolylineParams polyline)
        {
            return Write(DrawRunner.PreparePolyline(polyline), ct);
        }
        if (tool == DrawTools.DrawCircle && parameters is DrawCircleParams circle)
        {
            return Write(DrawRunner.PrepareCircle(circle), ct);
        }
        if (tool == DrawTools.AddText && parameters is AddTextParams text)
        {
            return Write(DrawRunner.PrepareText(text), ct);
        }
        if (tool == DrawTools.DrawGrid && parameters is DrawGridParams grid)
        {
            return Write(DrawRunner.PrepareGrid(grid), ct);
        }
        if (tool == DrawTools.AddDimension && parameters is AddDimensionParams dimension)
        {
            return Write(DrawRunner.PrepareDimension(dimension), ct);
        }
        ToolResult result;
        if (tool == QueryTools.GetDrawingInfo)
        {
            result = QueryRunner.GetDrawingInfo();
        }
        else if (tool == QueryTools.ListLayers)
        {
            result = QueryRunner.ListLayers();
        }
        else if (tool == QueryTools.CountObjects && parameters is CountObjectsParams p)
        {
            result = QueryRunner.CountObjects(p);
        }
        else if (tool == QueryTools.ListCivilObjects)
        {
            result = QueryRunner.ListCivilObjects();
        }
        else if (tool == SurveyTools.GetSurfaceStats && parameters is GetSurfaceStatsParams stats)
        {
            result = SurveyRunner.GetSurfaceStats(stats);
        }
        else if (tool == SurveyTools.MeasureArea && parameters is MeasureAreaParams area)
        {
            result = AreaRunner.MeasureArea(area);
        }
        else
        {
            result = ToolResult.Failure(
                [new ToolError(tool.Name, $"Tool '{tool.Name}' is not available yet. Tell the user it cannot be done now.")]);
        }
        return Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(result));
    }

    private Task<ToolOutcome> Write(PreparedWrite prep, CancellationToken ct) =>
        prep.Failure is not null
            ? Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(prep.Failure))
            : RunWriteAsync(prep, ct);

    // A file export touches no drawing object, so it takes no DocumentLock; the card appears only when an existing file would be replaced.
    private Task<ToolOutcome> Export(PreparedExport prep, CancellationToken ct) =>
        prep.Failure is not null
            ? Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(prep.Failure))
            : prep.ConfirmPlan is null
                ? Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(prep.Write!()))
                : ConfirmThenAsync(prep.ConfirmPlan, prep.Write!, ct);

    private Task<ToolOutcome> RunWriteAsync(PreparedWrite prep, CancellationToken ct)
    {
        var plan = prep.Plan!;
        DrawPreview? preview = null;
        if (prep.Preview is not null)
        {
            preview = DrawPreview.TryShow(prep.Doc!, prep.Preview);
            if (preview is null)
            {
                plan = plan.WithWarning(new PlanItem(ActionPlanKeys.PreviewUnavailable, []));
            }
        }
        return ConfirmThenAsync(plan, () => WriteExecutor.Run(prep.Doc!, prep.Body!), ct, preview);
    }

    // The preview is removed on every way out of the card, and before run() so it never overlaps the real objects.
    private async Task<ToolOutcome> ConfirmThenAsync(ActionPlan plan, Func<ToolResult> run, CancellationToken ct, IDisposable? preview = null)
    {
        bool confirmed;
        using (preview)
        {
            if (Confirmation is null)
            {
                return new ToolOutcome.Completed(ToolResult.Failure([new ToolError("$", "Confirmation is not available; nothing was written. Tell the user.")]));
            }
            confirmed = await Confirmation.ConfirmAsync(plan, ct);
        }
        return confirmed ? new ToolOutcome.Completed(run()) : new ToolOutcome.UserCancelled();
    }
}
