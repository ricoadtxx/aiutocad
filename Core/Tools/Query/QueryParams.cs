using System.ComponentModel;

namespace Aiutocad.Core.Tools.Query;

[Description("This tool takes no parameters. Pass an empty object.")]
public sealed record NoParams : IToolParameters
{
    public IReadOnlyList<ToolError> Validate() => [];
}

[Description("Optional filters; both are case-insensitive exact matches. Omit both to count everything.")]
public sealed record CountObjectsParams(
    [property: Description("Layer name to count objects on (exact match, case-insensitive, max 255 characters).")] string? Layer = null,
    [property: Description("DXF object type name such as LINE, LWPOLYLINE, CIRCLE, TEXT (exact match, case-insensitive, max 255 characters).")] string? ObjectType = null) : IToolParameters
{
    public const int MaxLength = 255;

    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        Check(Layer, "$.layer", errors);
        Check(ObjectType, "$.object_type", errors);
        return errors;
    }

    private static void Check(string? value, string path, List<ToolError> errors)
    {
        if (value is null)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new ToolError(path, "Must not be blank. Omit the field to skip this filter.", "A non-blank string, or omit"));
        }
        else if (value.Length > MaxLength)
        {
            errors.Add(new ToolError(path, $"Too long (max {MaxLength} characters).", $"At most {MaxLength} characters"));
        }
    }
}
