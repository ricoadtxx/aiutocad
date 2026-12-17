using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Llm;
using Aiutocad.Tools.Query;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace Aiutocad.Host;

// shortcut: only read-only query tools are wired so far; RunWriteAsync (confirmation, then WriteExecutor: DocumentLock + one Transaction) waits for the first writing tool.
// Runs on the caller's thread (the main thread); no ConfigureAwait(false), no Task.Run.
internal sealed class HostToolExecutor : IToolExecutor
{
    /// <summary>Set by Commands once the ChatViewModel exists (the view model takes this executor in its constructor).</summary>
    public IUserConfirmation? Confirmation { get; set; }

    public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct)
    {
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
        else
        {
            result = ToolResult.Failure(
                [new ToolError(tool.Name, $"Tool '{tool.Name}' is not available yet. Tell the user it cannot be done now.")]);
        }
        return Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(result));
    }

    // Used by the first write tool (plan v0.2 step 3).
    private async Task<ToolOutcome> RunWriteAsync(ActionPlan plan, Document planned, Func<Transaction, ToolResult> body, CancellationToken ct)
    {
        if (Confirmation is null)
        {
            return new ToolOutcome.Completed(ToolResult.Failure([new ToolError("$", "Confirmation is not available; nothing was written. Tell the user.")]));
        }
        if (!await Confirmation.ConfirmAsync(plan, ct))
        {
            return new ToolOutcome.UserCancelled();
        }
        return new ToolOutcome.Completed(WriteExecutor.Run(planned, body));
    }
}
