using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Llm;
using Aiutocad.Tools.Query;

namespace Aiutocad.Host;

// shortcut: only read-only query tools so far; the serial write executor (DocumentLock + one Transaction, ADR-002) comes with the first writing tool.
// Runs on the caller's thread (the main thread); no ConfigureAwait(false), no Task.Run.
internal sealed class HostToolExecutor : IToolExecutor
{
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
}
