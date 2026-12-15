namespace Aiutocad.Core.Tools;

/// <summary>Model-facing error (English). Path is a JSON path such as "$.radius" or "$".</summary>
public sealed record ToolError(string Path, string Message, string? Expected = null);
