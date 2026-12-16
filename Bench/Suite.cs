using System.Text.Json;

namespace Aiutocad.Bench;

/// <summary>
/// Expect: Tools (acceptable first tool names) with optional Args (subset match), and/or NoTool (answering in text is
/// acceptable). NoTool with Tools: either no call or one of Tools passes (e.g. reading units before refusing to draw).
/// </summary>
public sealed record Expect(List<string>? Tools = null, JsonElement? Args = null, bool NoTool = false);

public sealed record SuiteCase(string Id, string Lang, string Prompt, Expect Expect);

public static class Suite
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Throws InvalidDataException for a malformed suite (bad lang, duplicate id, missing expectation).</summary>
    public static IReadOnlyList<SuiteCase> Load(string path)
    {
        List<SuiteCase>? cases;
        try
        {
            cases = JsonSerializer.Deserialize<List<SuiteCase>>(File.ReadAllText(path), Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Suite '{path}' is not valid: {ex.Message}", ex);
        }
        if (cases is not { Count: > 0 })
        {
            throw new InvalidDataException($"Suite '{path}' has no cases.");
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            if (string.IsNullOrWhiteSpace(c.Id) || !ids.Add(c.Id))
            {
                throw new InvalidDataException($"Missing or duplicate case id '{c.Id}'.");
            }
            if (c.Lang is not ("id" or "en"))
            {
                throw new InvalidDataException($"Case '{c.Id}': lang must be id or en.");
            }
            if (string.IsNullOrWhiteSpace(c.Prompt))
            {
                throw new InvalidDataException($"Case '{c.Id}': empty prompt.");
            }
            var hasTools = c.Expect.Tools is { Count: > 0 };
            if (!hasTools && !c.Expect.NoTool)
            {
                throw new InvalidDataException($"Case '{c.Id}': expect needs tools, no_tool, or both.");
            }
            if (c.Expect.NoTool && c.Expect.Args is not null)
            {
                throw new InvalidDataException($"Case '{c.Id}': args is not allowed with no_tool.");
            }
        }
        return cases;
    }
}
