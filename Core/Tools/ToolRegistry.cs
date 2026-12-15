using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Aiutocad.Core.Tools;

/// <summary>Built once at startup, then read-only. Not thread-safe for concurrent Add.</summary>
public sealed class ToolRegistry
{
    private readonly List<ToolDefinition> _tools = [];
    private readonly Dictionary<string, ToolDefinition> _byName = new(StringComparer.Ordinal);

    public IReadOnlyList<ToolDefinition> All => _tools;

    public void Add(ToolDefinition tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (!_byName.TryAdd(tool.Name, tool))
        {
            throw new ArgumentException($"Tool '{tool.Name}' is already registered.", nameof(tool));
        }
        _tools.Add(tool);
    }

    public bool TryGet(string name, [NotNullWhen(true)] out ToolDefinition? tool)
    {
        if (name is null)
        {
            tool = null;
            return false;
        }
        return _byName.TryGetValue(name, out tool);
    }

    public IEnumerable<ToolDefinition> InCategory(ToolCategory category) => _tools.Where(t => t.Category == category);

    /// <summary>Looks up the tool and parses its arguments. Never throws for model input.</summary>
    public ParseResult Parse(string name, JsonElement arguments)
    {
        if (!TryGet(name, out var def))
        {
            var available = string.Join(", ", _tools.Select(t => t.Name));
            return ParseResult.Fail(new ToolError("$", $"Unknown tool '{name}'.", $"One of: {available}"));
        }
        return ToolCall.Parse(def, arguments);
    }
}
