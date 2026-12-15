using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.RegularExpressions;

namespace Aiutocad.Core.Tools;

public sealed partial class ToolDefinition
{
    private ToolDefinition(string name, string description, ToolCategory category, bool writes, Type parametersType)
    {
        Name = name;
        Description = description;
        Category = category;
        Writes = writes;
        ParametersType = parametersType;
        ParametersSchema = BuildSchema(parametersType);
    }

    public string Name { get; }
    public string Description { get; }
    public ToolCategory Category { get; }
    public bool Writes { get; }
    public Type ParametersType { get; }

    /// <summary>JSON Schema (root "type":"object"), computed once. Do not mutate.</summary>
    public JsonNode ParametersSchema { get; }

    public static ToolDefinition Create<TParams>(string name, string description, ToolCategory category, bool writes)
        where TParams : IToolParameters
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException($"Tool name '{name}' must match ^[a-z][a-z0-9_]{{0,63}}$.", nameof(name));
        }
        return new ToolDefinition(name, description, category, writes, typeof(TParams));
    }

    private static JsonNode BuildSchema(Type type)
    {
        var exporter = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, schema) =>
            {
                var desc = context.PropertyInfo?.AttributeProvider?
                    .GetCustomAttributes(typeof(DescriptionAttribute), inherit: true)
                    .OfType<DescriptionAttribute>().FirstOrDefault()?.Description
                    ?? (context.PropertyInfo is null
                        ? context.TypeInfo.Type.GetCustomAttribute<DescriptionAttribute>()?.Description
                        : null);
                if (desc is not null && schema is JsonObject obj)
                {
                    obj["description"] = desc;
                }
                return schema;
            },
        };
        var node = ToolJson.Options.GetJsonSchemaAsNode(type, exporter);
        if (node is not JsonObject root || root["type"]?.GetValue<string>() != "object")
        {
            throw new ArgumentException($"{type.Name} must serialize as a JSON object.");
        }
        return node;
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]{0,63}\z")]
    private static partial Regex NamePattern();
}
