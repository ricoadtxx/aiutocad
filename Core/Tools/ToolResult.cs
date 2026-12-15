using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiutocad.Core.Tools;

public sealed record ToolResult(bool Ok, JsonNode? Data, IReadOnlyList<ToolError> Errors)
{
    public static ToolResult Success(JsonNode? data) => new(true, data, []);

    public static ToolResult Failure(IReadOnlyList<ToolError> errors) => new(false, null, errors);

    /// <summary>Compact snake_case JSON, sent back to the model as the role:"tool" message content.</summary>
    public string ToJson()
    {
        var o = new JsonObject { ["ok"] = Ok };
        if (Ok)
        {
            o["data"] = Data?.DeepClone();
        }
        else
        {
            o["errors"] = JsonSerializer.SerializeToNode(Errors, ToolJson.Options);
        }
        return o.ToJsonString(ToolJson.Options);
    }
}
