using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using FsCheck;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class QueryToolsTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static LayerInfo Layer(string name, int count = 0) => new(name, "7", true, false, false, count);

    [Fact]
    public void Definitions_are_read_only_queries_with_object_schema()
    {
        Assert.Equal(
            ["get_drawing_info", "list_layers", "count_objects", "list_civil_objects"],
            QueryTools.All.Select(t => t.Name).ToArray());
        foreach (var t in QueryTools.All)
        {
            Assert.Equal(ToolCategory.Query, t.Category);
            Assert.False(t.Writes);
            Assert.Equal("object", ((JsonObject)t.ParametersSchema)["type"]!.GetValue<string>());
        }
        var props = (JsonObject)QueryTools.CountObjects.ParametersSchema["properties"]!;
        Assert.Equal(["layer", "object_type"], props.Select(p => p.Key).ToArray());
    }

    [Fact]
    public void Registry_accepts_all_query_tools()
    {
        var reg = new ToolRegistry();
        foreach (var t in QueryTools.All)
        {
            reg.Add(t);
        }
        Assert.Equal(4, reg.InCategory(ToolCategory.Query).Count());
    }

    [Fact]
    public void No_param_tools_accept_empty_object_and_reject_members()
    {
        Assert.True(ToolCall.Parse(QueryTools.ListLayers, J("{}")).Ok);
        Assert.False(ToolCall.Parse(QueryTools.ListLayers, J("""{"x":1}""")).Ok);
    }

    [Fact]
    public void Count_params_accept_valid_and_empty()
    {
        Assert.True(ToolCall.Parse(QueryTools.CountObjects, J("{}")).Ok);
        var r = ToolCall.Parse(QueryTools.CountObjects, J("""{"layer":"Roads","object_type":"line"}"""));
        var p = Assert.IsType<CountObjectsParams>(r.Parameters);
        Assert.Equal("Roads", p.Layer);
        Assert.Equal("line", p.ObjectType);
    }

    [Theory]
    [InlineData("""{"layer":""}""", "$.layer")]
    [InlineData("""{"layer":"   "}""", "$.layer")]
    [InlineData("""{"object_type":" "}""", "$.object_type")]
    public void Count_params_reject_blank(string json, string path)
    {
        var r = ToolCall.Parse(QueryTools.CountObjects, J(json));
        Assert.False(r.Ok);
        Assert.Equal(path, Assert.Single(r.Errors).Path);
    }

    [Fact]
    public void Count_params_reject_too_long_and_unknown_member()
    {
        Assert.True(ToolCall.Parse(QueryTools.CountObjects, J($$"""{"layer":"{{new string('a', 255)}}"}""")).Ok);
        Assert.False(ToolCall.Parse(QueryTools.CountObjects, J($$"""{"layer":"{{new string('a', 256)}}"}""")).Ok);
        Assert.False(ToolCall.Parse(QueryTools.CountObjects, J("""{"color":"red"}""")).Ok);
    }

    [Theory]
    [InlineData(0, "Unitless", "")]
    [InlineData(1, "Inches", "in")]
    [InlineData(2, "Feet", "ft")]
    [InlineData(4, "Millimeters", "mm")]
    [InlineData(5, "Centimeters", "cm")]
    [InlineData(6, "Meters", "m")]
    [InlineData(7, "Kilometers", "km")]
    [InlineData(21, "US survey feet", "ft(US)")]
    [InlineData(999, "Unknown", "")]
    [InlineData(-1, "Unknown", "")]
    public void Insunits_mapping(int code, string name, string symbol) =>
        Assert.Equal((name, symbol), QueryShaping.DescribeInsunits(code));

    [Fact]
    public void Layers_sorted_ignoring_case()
    {
        var l = QueryShaping.ShapeLayers([Layer("b"), Layer("A"), Layer("c")]);
        Assert.Equal(["A", "b", "c"], l.Layers.Select(x => x.Name).ToArray());
        Assert.Equal(3, l.Total);
        Assert.False(l.Truncated);
    }

    [Fact]
    public void Layers_truncate_at_200()
    {
        var l = QueryShaping.ShapeLayers(Enumerable.Range(0, 250).Select(i => Layer($"L{i:000}")));
        Assert.Equal(200, l.Layers.Count);
        Assert.Equal(250, l.Total);
        Assert.True(l.Truncated);
        Assert.Equal("L199", l.Layers[^1].Name);
    }

    [Fact]
    public void Layers_result_json_is_snake_case()
    {
        var r = QueryShaping.LayersResult(QueryShaping.ShapeLayers([new LayerInfo("0", "255,0,0", true, false, true, 3)]));
        var layer = r.Data!["layers"]![0]!;
        Assert.True(layer["is_on"]!.GetValue<bool>());
        Assert.True(layer["is_locked"]!.GetValue<bool>());
        Assert.Equal(3, layer["object_count"]!.GetValue<int>());
        Assert.Equal("255,0,0", layer["color"]!.GetValue<string>());
        Assert.Equal(1, r.Data["total"]!.GetValue<int>());
        Assert.False(r.Data["truncated"]!.GetValue<bool>());
    }

    private static readonly ObjectEntry[] Sample =
    [
        new("LINE", "Roads"), new("LINE", "roads"), new("CIRCLE", "Roads"), new("TEXT", "Notes"), new("LWPOLYLINE", "Notes"),
    ];

    [Fact]
    public void Count_groups_by_type_and_layer()
    {
        var c = QueryShaping.CountObjects(Sample, null, null);
        Assert.Equal(5, c.Total);
        Assert.Equal(2, c.ByType["LINE"]);
        Assert.Equal(3, c.ByLayer["Roads"]);
        Assert.Equal(2, c.ByLayer["Notes"]);
    }

    [Fact]
    public void Count_filters_are_case_insensitive_exact()
    {
        Assert.Equal(2, QueryShaping.CountObjects(Sample, "ROADS", "line").Total);
        Assert.Equal(3, QueryShaping.CountObjects(Sample, "roads", null).Total);
        Assert.Equal(0, QueryShaping.CountObjects(Sample, "Road", null).Total);
        Assert.Equal(0, QueryShaping.CountObjects([], null, null).Total);
    }

    [Fact]
    public void Count_result_keeps_key_case()
    {
        var r = QueryShaping.CountsResult(QueryShaping.CountObjects(Sample, null, null));
        Assert.Equal(2, r.Data!["by_type"]!["LINE"]!.GetValue<int>());
        Assert.Equal(5, r.Data["total"]!.GetValue<int>());
    }

    [Fact]
    public void Extents_null_for_empty_or_invalid()
    {
        Assert.Null(ExtentsBox.TryCreate(double.PositiveInfinity, 0, 0, double.NegativeInfinity, 0, 0));
        Assert.Null(ExtentsBox.TryCreate(double.NaN, 0, 0, 1, 1, 1));
        Assert.Null(ExtentsBox.TryCreate(2, 0, 0, 1, 1, 1));
        Assert.NotNull(ExtentsBox.TryCreate(0, 0, 0, 0, 0, 0));
    }

    [Fact]
    public void Drawing_info_json()
    {
        var empty = QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 6, null, 0, 0, CrsStatus.NotSet, null)).ToJson();
        var o = JsonNode.Parse(empty)!["data"]!;
        Assert.Equal("Meters", o["insertion_units"]!.GetValue<string>());
        Assert.Equal("m", o["insertion_units_symbol"]!.GetValue<string>());
        Assert.Null(o["extents"]);
        Assert.Contains("\"extents\":null", empty);
        Assert.Contains("\"coordinate_system_code\":null", empty);
        Assert.Equal("not_set", o["coordinate_system_status"]!.GetValue<string>());
        Assert.Equal(0, o["extents_skipped_objects"]!.GetValue<int>());
        Assert.Equal("not_set", o["coordinate_system_status"]!.GetValue<string>());
        Assert.Equal(0, o["extents_skipped_objects"]!.GetValue<int>());

        var full = QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 4, ExtentsBox.TryCreate(0, 1, 2, 3, 4, 5), 2, 7, CrsStatus.Set, "UTM84-48S"));
        Assert.Equal(3, full.Data!["extents"]!["max_x"]!.GetValue<double>());
        Assert.Equal("UTM84-48S", full.Data["coordinate_system_code"]!.GetValue<string>());
        Assert.Equal(7, full.Data["object_count"]!.GetValue<int>());
        Assert.Equal(2, full.Data["extents_skipped_objects"]!.GetValue<int>());
        Assert.Equal("set", full.Data["coordinate_system_status"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(CrsStatus.NotCivil3d, "not_civil3d")]
    [InlineData(CrsStatus.Unreadable, "unreadable")]
    public void Crs_code_only_when_set(CrsStatus status, string expected)
    {
        // A stray code must not reach the model when the status says it is not trustworthy.
        var r = QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 6, null, 0, 0, status, "UTM84-48S"));
        Assert.Equal(expected, r.Data!["coordinate_system_status"]!.GetValue<string>());
        Assert.Null(r.Data["coordinate_system_code"]);
    }

    [Fact]
    public void Count_by_layer_keeps_largest_and_flags_truncation()
    {
        var entries = Enumerable.Range(0, QueryShaping.MaxItems + 5)
            .SelectMany(i => Enumerable.Repeat(new ObjectEntry("LINE", $"L{i:D4}"), i + 1)).ToList();
        var c = QueryShaping.CountObjects(entries, null, null);
        Assert.Equal(QueryShaping.MaxItems, c.ByLayer.Count);
        Assert.Equal(QueryShaping.MaxItems + 5, c.LayerCount);
        Assert.True(c.ByLayerTruncated);
        Assert.False(c.ByLayer.ContainsKey("L0000")); // smallest dropped
        Assert.Equal(QueryShaping.MaxItems + 5, c.ByLayer[$"L{QueryShaping.MaxItems + 4:D4}"]);
        Assert.Equal(entries.Count, c.Total);
        Assert.False(QueryShaping.CountObjects(Sample, null, null).ByLayerTruncated);
    }

    [Fact]
    public void Civil_lists_capped_with_totals()
    {
        var many = Enumerable.Range(0, QueryShaping.MaxItems + 1).Select(i => $"A{i}").ToList();
        var r = QueryShaping.CivilResult(new CivilObjects([], many, []));
        Assert.Equal(QueryShaping.MaxItems, r.Data!["alignments"]!.AsArray().Count);
        Assert.Equal(QueryShaping.MaxItems + 1, r.Data["alignments_total"]!.GetValue<int>());
        Assert.True(r.Data["truncated"]!.GetValue<bool>());
        Assert.False(QueryShaping.CivilResult(new CivilObjects([], ["A"], [])).Data!["truncated"]!.GetValue<bool>());
    }

    [Fact]
    public void Civil_result_json()
    {
        var r = QueryShaping.CivilResult(new CivilObjects([new("EG", "TinSurface")], ["Road A"], [new("All", 12)]));
        Assert.Equal("TinSurface", r.Data!["surfaces"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("Road A", r.Data["alignments"]![0]!.GetValue<string>());
        Assert.Equal(12, r.Data["point_groups"]![0]!["point_count"]!.GetValue<int>());
    }

    [Property]
    public void Shaping_sorted_capped_and_lossless(List<string?> names)
    {
        Check(names.Select(n => n ?? "").ToList());
    }

    [Property]
    public void Shaping_large_lists(PositiveInt n)
    {
        var count = n.Item % 450;
        Check(Enumerable.Range(0, count).Select(i => i % 2 == 0 ? $"L{i * 7919 % 1000}" : $"l{i * 31 % 1000}").ToList());
    }

    private static void Check(List<string> names)
    {
        var l = QueryShaping.ShapeLayers(names.Select(n => Layer(n)));
        Assert.Equal(names.Count, l.Total);
        Assert.True(l.Layers.Count <= QueryShaping.MaxLayers);
        Assert.Equal(names.Count > QueryShaping.MaxLayers, l.Truncated);
        for (var i = 1; i < l.Layers.Count; i++)
        {
            Assert.True(StringComparer.OrdinalIgnoreCase.Compare(l.Layers[i - 1].Name, l.Layers[i].Name) <= 0);
        }
        if (names.Count <= QueryShaping.MaxLayers)
        {
            Assert.Equal(names.OrderBy(x => x, StringComparer.Ordinal), l.Layers.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        }
    }
}
