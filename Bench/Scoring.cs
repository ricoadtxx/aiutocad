using System.Text.Json;
using Aiutocad.Core.Tools;
using Aiutocad.Llm;

namespace Aiutocad.Bench;

/// <summary>ToolOk/ArgsValid/ArgsOk are null when not applicable. Pass = every applicable check is true and there is no error.</summary>
public sealed record CaseResult(
    SuiteCase Case,
    int Run,
    bool ToolOk,
    bool? ArgsValid,
    bool? ArgsOkOrNull,
    string Got,
    double LatencyMs,
    string? Error = null)
{
    public bool Pass => Error is null && ToolOk && ArgsValid != false && ArgsOkOrNull != false;
}

public static class Scoring
{
    /// <summary>Scores the first call only. calls empty = the model answered in text.</summary>
    public static CaseResult Score(ToolRegistry registry, SuiteCase c, int run, IReadOnlyList<LlmToolCall> calls, double latencyMs)
    {
        if (calls.Count == 0)
        {
            return new CaseResult(c, run, c.Expect.NoTool, null, null, "(no tool)", latencyMs);
        }
        var first = calls[0];
        var toolOk = c.Expect.Tools?.Contains(first.Name, StringComparer.Ordinal) == true;
        var valid = registry.Parse(first.Name, first.Arguments).Ok;
        // Args belong to the target tool (tools[0]); a read-first tool also listed passes without them.
        bool? argsOk = c.Expect.Args is { } want && first.Name == c.Expect.Tools![0] ? IsSubset(want, first.Arguments) : null;
        return new CaseResult(c, run, toolOk, valid, argsOk, $"{first.Name} {first.Arguments.GetRawText()}", latencyMs);
    }

    public static CaseResult Failure(SuiteCase c, int run, string error, double latencyMs) =>
        new(c, run, false, null, null, "error: " + error, latencyMs, error);

    /// <summary>Every property of expected must exist in actual: strings case-insensitive, numbers exact, objects recursive.</summary>
    public static bool IsSubset(JsonElement expected, JsonElement actual)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                return actual.ValueKind == JsonValueKind.Object
                    && expected.EnumerateObject().All(p => actual.TryGetProperty(p.Name, out var a) && IsSubset(p.Value, a));
            case JsonValueKind.String:
                return actual.ValueKind == JsonValueKind.String
                    && string.Equals(expected.GetString(), actual.GetString(), StringComparison.OrdinalIgnoreCase);
            case JsonValueKind.Number:
                // Out-of-decimal-range numbers (e.g. 1e30) fall back to exact text instead of throwing.
                return actual.ValueKind == JsonValueKind.Number
                    && (expected.TryGetDecimal(out var e) && actual.TryGetDecimal(out var a) ? e == a : expected.GetRawText() == actual.GetRawText());
            default:
                return expected.ValueKind == actual.ValueKind && expected.GetRawText() == actual.GetRawText();
        }
    }
}
