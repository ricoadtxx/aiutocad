using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.Tools;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public enum Mode
{
    Fast,
    VerySlow,
}

[Description("Draw a circle.")]
public sealed record CircleParams(
    [property: Description("Layer name.")] string LayerName,
    [property: Description("Radius in drawing units.")] double Radius,
    Mode? Mode = null,
    int? Count = null) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate() =>
        double.IsFinite(Radius) && Radius > 0
            ? []
            : [new ToolError("$.radius", "radius must be > 0.", "A finite number greater than 0")];
}

public class ToolContractTests
{
    private static ToolDefinition Def(string name = "draw_circle", ToolCategory c = ToolCategory.Draw2d) =>
        ToolDefinition.Create<CircleParams>(name, "Draw a circle", c, writes: true);

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // --- schema ---
    [Fact]
    public void Schema_shape()
    {
        var s = (JsonObject)Def().ParametersSchema;
        Assert.Equal("object", s["type"]!.GetValue<string>());
        var required = s["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Contains("layer_name", required);
        Assert.Contains("radius", required);
        Assert.DoesNotContain("mode", required);
        Assert.DoesNotContain("count", required);
        var props = (JsonObject)s["properties"]!;
        Assert.Equal(["layer_name", "radius", "mode", "count"], props.Select(p => p.Key).ToArray());
        Assert.Equal("Layer name.", props["layer_name"]!["description"]!.GetValue<string>());
        Assert.Equal("Radius in drawing units.", props["radius"]!["description"]!.GetValue<string>());
        Assert.Equal("Draw a circle.", s["description"]!.GetValue<string>());
        Assert.Contains("very_slow", props["mode"]!.ToJsonString());
        Assert.DoesNotContain("VerySlow", props["mode"]!.ToJsonString());
        Assert.Same(Def().ParametersType, typeof(CircleParams));
    }

    [Fact]
    public void Schema_is_cached()
    {
        var d = Def();
        Assert.Same(d.ParametersSchema, d.ParametersSchema);
    }

    // --- parse ---
    [Fact]
    public void Parse_valid()
    {
        var r = ToolCall.Parse(Def(), J("""{"layer_name":"A","radius":2.5,"mode":"very_slow","count":3}"""));
        var p = Assert.IsType<CircleParams>(r.Parameters);
        Assert.Equal(new CircleParams("A", 2.5, Mode.VerySlow, 3), p);
        Assert.Empty(r.Errors);
    }

    [Fact]
    public void Parse_optional_omitted_and_null()
    {
        var r = ToolCall.Parse(Def(), J("""{"layer_name":"A","radius":1,"count":null}"""));
        Assert.Equal(new CircleParams("A", 1), r.Parameters);
    }

    [Theory]
    [InlineData("""{"radius":1}""")]
    [InlineData("""{"layer_name":"A","radius":"big"}""")]
    [InlineData("""{"layer_name":"A","radius":"1"}""")]
    [InlineData("""{"layer_name":"A","radius":1,"extra":true}""")]
    [InlineData("""{"layer_name":null,"radius":1}""")]
    [InlineData("""{"layer_name":"A","radius":1,"mode":"warp"}""")]
    [InlineData("""{"layer_name":"A","radius":1,"mode":0}""")]
    [InlineData("""{"layer_name":"A","radius":1,"count":1.5}""")]
    [InlineData("{}")]
    public void Parse_bad_object_gives_errors(string json)
    {
        var r = ToolCall.Parse(Def(), J(json));
        Assert.Null(r.Parameters);
        var e = Assert.Single(r.Errors);
        Assert.StartsWith("$", e.Path);
        Assert.False(string.IsNullOrWhiteSpace(e.Message));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"x\"")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("true")]
    public void Parse_non_object(string json)
    {
        var r = ToolCall.Parse(Def(), J(json));
        Assert.Null(r.Parameters);
        Assert.Equal("$", Assert.Single(r.Errors).Path);
    }

    [Fact]
    public void Parse_messages_are_model_friendly()
    {
        string Msg(string json) => Assert.Single(ToolCall.Parse(Def(), J(json)).Errors).Message;
        Assert.Contains("'layer_name'", Msg("""{"radius":1}"""));
        Assert.Contains("Unknown property 'extra'", Msg("""{"layer_name":"A","radius":1,"extra":1}"""));
        Assert.Contains("Null is not allowed", Msg("""{"layer_name":null,"radius":1}"""));
        var e = Assert.Single(ToolCall.Parse(Def(), J("""{"layer_name":"A","radius":1,"mode":"warp"}""")).Errors);
        Assert.Equal("$.mode", e.Path);
        Assert.Contains("very_slow", e.Expected);
        Assert.DoesNotContain("Aiutocad", e.Message);
    }

    [Fact]
    public void Parse_default_JsonElement_does_not_throw()
    {
        var r = ToolCall.Parse(Def(), default);
        Assert.NotEmpty(r.Errors);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    public void Parse_validate_failure(string radius)
    {
        var r = ToolCall.Parse(Def(), J($$"""{"layer_name":"A","radius":{{radius}}}"""));
        Assert.Null(r.Parameters);
        Assert.Equal("$.radius", Assert.Single(r.Errors).Path);
    }

    [Fact]
    public void Registry_parse_unknown_tool_lists_names()
    {
        var reg = new ToolRegistry();
        reg.Add(Def("draw_circle"));
        reg.Add(Def("draw_ring"));
        var r = reg.Parse("nope", J("{}"));
        var e = Assert.Single(r.Errors);
        Assert.Contains("draw_circle", e.Expected);
        Assert.Contains("draw_ring", e.Expected);
        Assert.NotNull(reg.Parse("draw_ring", J("""{"layer_name":"A","radius":1}""")).Parameters);
    }

    // --- registry ---
    [Fact]
    public void Registry_duplicate_throws() =>
        Assert.Throws<ArgumentException>(() =>
        {
            var reg = new ToolRegistry();
            reg.Add(Def("a"));
            reg.Add(Def("a"));
        });

    [Theory]
    [InlineData("")]
    [InlineData("Draw")]
    [InlineData("1abc")]
    [InlineData("has-dash")]
    [InlineData("has space")]
    [InlineData("trailing_newline\n")]
    public void Invalid_name_throws(string name) => Assert.Throws<ArgumentException>(() => Def(name));

    [Fact]
    public void Name_max_length_64()
    {
        Def("a" + new string('b', 63));
        Assert.Throws<ArgumentException>(() => Def("a" + new string('b', 64)));
    }

    [Fact]
    public void Registry_category_and_order()
    {
        var reg = new ToolRegistry();
        reg.Add(Def("z_one", ToolCategory.Query));
        reg.Add(Def("a_two", ToolCategory.Draw2d));
        reg.Add(Def("m_three", ToolCategory.Query));
        Assert.Equal(["z_one", "a_two", "m_three"], reg.All.Select(t => t.Name).ToArray());
        Assert.Equal(["z_one", "m_three"], reg.InCategory(ToolCategory.Query).Select(t => t.Name).ToArray());
        Assert.Empty(reg.InCategory(ToolCategory.Survey));
        Assert.True(reg.TryGet("a_two", out var d));
        Assert.Equal("a_two", d.Name);
        Assert.False(reg.TryGet("nope", out _));
    }

    // --- result ---
    [Fact]
    public void Result_success_json()
    {
        var json = ToolResult.Success(new JsonObject { ["area"] = 12.5 }).ToJson();
        Assert.Equal("""{"ok":true,"data":{"area":12.5}}""", json);
    }

    [Fact]
    public void Result_failure_json()
    {
        var json = ToolResult.Failure([new ToolError("$.radius", "bad", "x"), new ToolError("$", "m")]).ToJson();
        Assert.Equal(
            """{"ok":false,"errors":[{"path":"$.radius","message":"bad","expected":"x"},{"path":"$","message":"m"}]}""",
            json);
    }

    // --- properties ---
    private static void AssertExactlyOne(ParseResult r) =>
        Assert.True((r.Parameters is not null) ^ (r.Errors.Count > 0));


    private static Gen<JsonNode?> Value(int depth)
    {
        var leaf = Gen.OneOf(
            Gen.Constant<JsonNode?>(null),
            ArbMap.Default.GeneratorFor<bool>().Select(b => (JsonNode?)JsonValue.Create(b)),
            ArbMap.Default.GeneratorFor<NormalFloat>().Select(f => (JsonNode?)JsonValue.Create(f.Item)),
            ArbMap.Default.GeneratorFor<int>().Select(i => (JsonNode?)JsonValue.Create(i)),
            ArbMap.Default.GeneratorFor<string>().Select(s => (JsonNode?)JsonValue.Create(s ?? "")),
            Gen.Elements("fast", "very_slow", "A", "layer_name").Select(s => (JsonNode?)JsonValue.Create(s)));
        if (depth <= 0)
        {
            return leaf;
        }
        return Gen.OneOf(leaf, leaf, Obj(depth - 1), Arr(depth - 1));
    }

    private static Gen<JsonNode?> Obj(int depth)
    {
        var key = Gen.OneOf(
            Gen.Elements("layer_name", "radius", "mode", "count", "extra"),
            ArbMap.Default.GeneratorFor<string>().Select(s => s ?? ""));
        var pair = key.SelectMany(k => Value(depth).Select(v => (k, v)));
        return Gen.ListOf(pair).Select(ps =>
        {
            var o = new JsonObject();
            foreach (var (k, v) in ps)
            {
                o[k] = v;
            }
            return (JsonNode?)o;
        });
    }

    private static Gen<JsonNode?> Arr(int depth) =>
        Gen.ListOf(Value(depth)).Select(vs => (JsonNode?)new JsonArray([.. vs]));

    [Fact]
    public void Parse_never_throws_on_generated_values_of_any_kind()
    {
        var prop = Prop.ForAll(Arb.From(Value(2)), node =>
        {
            var el = JsonDocument.Parse(node?.ToJsonString() ?? "null").RootElement;
            AssertExactlyOne(ToolCall.Parse(Def(), el));
            return true;
        });
        Check.One(Config.Default.WithMaxTest(500).WithQuietOnSuccess(true), prop);
    }
    [Fact]
    public void Parse_never_throws_on_generated_objects()
    {
        var prop = Prop.ForAll(Arb.From(Obj(2)), node =>
        {
            var el = JsonDocument.Parse(node!.ToJsonString()).RootElement;
            AssertExactlyOne(ToolCall.Parse(Def(), el));
            return true;
        });
        Check.One(Config.Default.WithMaxTest(500).WithQuietOnSuccess(true), prop);
    }

    [Property]
    public void Valid_radius_roundtrips(PositiveInt r)
    {
        var res = ToolCall.Parse(Def(), J($$"""{"layer_name":"L","radius":{{r.Item}}}"""));
        Assert.Equal(r.Item, ((CircleParams)res.Parameters!).Radius);
    }
}
