using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aiutocad.Core.Tools;

/// <summary>Exactly one of Parameters (non-null) or Errors (non-empty) is set.</summary>
public sealed class ParseResult
{
    private ParseResult(object? parameters, IReadOnlyList<ToolError> errors)
    {
        Parameters = parameters;
        Errors = errors;
    }

    public object? Parameters { get; }
    public IReadOnlyList<ToolError> Errors { get; }
    public bool Ok => Parameters is not null;

    internal static ParseResult Success(object parameters) => new(parameters, []);
    internal static ParseResult Fail(params ToolError[] errors) => new(null, errors);
    internal static ParseResult Fail(IReadOnlyList<ToolError> errors) => new(null, errors);
}

public static partial class ToolCall
{
    /// <summary>Deserializes and validates model arguments. Never throws for any input.</summary>
    public static ParseResult Parse(ToolDefinition def, JsonElement arguments)
    {
        ArgumentNullException.ThrowIfNull(def);
        if (arguments.ValueKind != JsonValueKind.Object)
        {
            return ParseResult.Fail(new ToolError("$", "Arguments must be a JSON object.",
                $"A JSON object matching the schema of '{def.Name}'"));
        }

        object? value;
        try
        {
            value = arguments.Deserialize(def.ParametersType, ToolJson.Options);
        }
        catch (JsonException ex)
        {
            var path = string.IsNullOrEmpty(ex.Path) ? "$" : ex.Path;
            return ParseResult.Fail(new ToolError(path, Friendly(ex.Message), Expected(def, path)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            return ParseResult.Fail(new ToolError("$", Friendly(ex.Message), Expected(def, "$")));
        }

        if (value is null)
        {
            return ParseResult.Fail(new ToolError("$", "Arguments must be a JSON object.", null));
        }
        if (value is IToolParameters p)
        {
            var errors = p.Validate();
            if (errors.Count > 0)
            {
                return ParseResult.Fail(errors);
            }
        }
        return ParseResult.Success(value);
    }

    // Rewrites System.Text.Json messages so they do not leak .NET type names and tell the model how to fix the call.
    private static string Friendly(string message)
    {
        if (message.Contains("missing required properties", StringComparison.Ordinal))
        {
            var names = message[(message.IndexOf("including:", StringComparison.Ordinal) + "including:".Length)..];
            return "Missing required properties:" + PathSuffix().Replace(names, "").TrimEnd('.') + ".";
        }
        if (message.Contains("could not be mapped", StringComparison.Ordinal))
        {
            var m = QuotedName().Match(message);
            return m.Success ? $"Unknown property {m.Value}. Remove it." : "Unknown property. Remove it.";
        }
        if (message.Contains("allow null", StringComparison.Ordinal))
        {
            return "Null is not allowed for this field.";
        }
        if (message.Contains("could not be converted", StringComparison.Ordinal))
        {
            return "Wrong type, or value is not allowed for this field.";
        }
        var cleaned = PathSuffix().Replace(message, "").Trim();
        return cleaned.Length == 0 ? "Invalid arguments." : cleaned;
    }

    // Top-level property schema (type/enum/description) when the path points at one, else a generic hint.
    private static string Expected(ToolDefinition def, string path)
    {
        var m = TopProperty().Match(path);
        if (m.Success && def.ParametersSchema["properties"]?[m.Groups[1].Value] is { } prop)
        {
            return prop.ToJsonString();
        }
        return $"Arguments matching the schema of '{def.Name}'";
    }

    [GeneratedRegex(@"'[^']*'")]
    private static partial Regex QuotedName();

    [GeneratedRegex(@"^\$\.([^.\[]+)")]
    private static partial Regex TopProperty();

    [GeneratedRegex(@"\s*Path:\s.*$", RegexOptions.Singleline)]
    private static partial Regex PathSuffix();
}
