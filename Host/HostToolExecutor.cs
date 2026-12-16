using Aiutocad.Core.Tools;
using Aiutocad.Llm;

namespace Aiutocad.Host;

// shortcut: no drawing tools yet; the serial write executor (DocumentLock + one Transaction, ADR-002) comes with the first tool in step 6.
internal sealed class HostToolExecutor : IToolExecutor
{
    public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct) =>
        Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(ToolResult.Failure(
            [new ToolError(tool.Name, $"Tool '{tool.Name}' is not available yet. Tell the user it cannot be done now.")])));
}
