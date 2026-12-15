namespace Aiutocad.Core.Tools;

/// <summary>Parameter records implement this for range/consistency checks run after deserialization.</summary>
public interface IToolParameters
{
    IReadOnlyList<ToolError> Validate();
}
