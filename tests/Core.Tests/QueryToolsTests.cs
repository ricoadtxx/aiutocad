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
    public void Layers_default_state_grouped_by_color_and_sorted()
    {
        var l = QueryShaping.ShapeLayers([Layer("b"), Layer("A"), Layer("c"), new LayerInfo("x", "92", true, false, false, 0)]);
        Assert.Empty(l.Layers);
        Assert.Equal(["7", "92"], l.DefaultByColor.Keys.ToArray());
        Assert.Equal(["A", "b", "c"], l.DefaultByColor["7"]);
        Assert.Equal(["x"], l.DefaultByColor["92"]);
        Assert.Equal(4, l.Total);
        Assert.False(l.Truncated);
    }

    [Fact]
    public void Layers_detail_only_for_non_default_ordered_by_objects_then_name()
    {
        var l = QueryShaping.ShapeLayers(
        [
            Layer("b", 2), Layer("a", 2), Layer("big", 9), Layer("plain"),
            new LayerInfo("off", "7", false, false, false, 0),
            new LayerInfo("frz", "7", true, true, false, 0),
            new LayerInfo("lck", "7", true, false, true, 0),
        ]);
        Assert.Equal(["big", "a", "b", "frz", "lck", "off"], l.Layers.Select(x => x.Name).ToArray());
        Assert.Equal(["plain"], l.DefaultByColor["7"]);
        Assert.False(l.Truncated);
    }

    [Fact]
    public void Layers_detail_capped_and_not_listed_counted()
    {
        var l = QueryShaping.ShapeLayers(Enumerable.Range(0, 300).Select(i => Layer($"L{i:000}", i + 1)));
        Assert.Equal(QueryShaping.MaxDetailedLayers, l.Layers.Count);
        Assert.Equal("L299", l.Layers[0].Name);
        Assert.Empty(l.DefaultByColor);
        Assert.Equal(300, l.Total);
        Assert.Equal(250, l.NotListed);
        var r = QueryShaping.LayersResult(l);
        Assert.True(r.Data!["truncated"]!.GetValue<bool>());
        Assert.Equal(250, r.Data["not_listed"]!.GetValue<int>());
    }

    [Fact]
    public void Layers_default_names_capped_filling_colors_in_key_order()
    {
        var l = QueryShaping.ShapeLayers(
            Enumerable.Range(0, 150).Select(i => new LayerInfo($"A{i:000}", "1", true, false, false, 0))
                .Concat(Enumerable.Range(0, 150).Select(i => new LayerInfo($"B{i:000}", "2", true, false, false, 0))));
        Assert.Equal(150, l.DefaultByColor["1"].Count);
        Assert.Equal(50, l.DefaultByColor["2"].Count);
        Assert.Equal(100, l.NotListed);
        Assert.True(l.Truncated);
    }

    [Fact]
    public void Layers_realistic_218_layers_serialize_compactly()
    {
        var colors = new[] { "7", "92", "1", "3", "30" };
        var layers = Enumerable.Range(0, 218)
            .Select(i => new LayerInfo($"C-ROAD-PROF-LABL-{i:000}", colors[i % colors.Length], true, false, false, i == 5 ? 2 : 0));
        var json = QueryShaping.LayersResult(QueryShaping.ShapeLayers(layers)).ToJson();
        Assert.True(json.Length < 7000, $"length {json.Length}"); // AgentLoop.MaxToolResultChars (Llm is not referenced here)
        Assert.Contains("\"92\"", json);
    }

    [Fact]
    public void Layers_result_fits_char_budget_and_not_listed_is_exact()
    {
        var detailed = Enumerable.Range(0, 60).Select(i => new LayerInfo($"DETAILED-LAYER-NAME-{i:000}-LONG", "92", true, false, false, i + 1));
        var defaults = Enumerable.Range(0, 300).Select(i => new LayerInfo($"DEFAULT-LAYER-NAME-{i:000}-LONG", i % 2 == 0 ? "7" : "3", true, false, false, 0));
        var l = QueryShaping.ShapeLayers(detailed.Concat(defaults));
        Assert.True(QueryShaping.LayersResult(l).ToJson().Length <= QueryShaping.MaxResultChars);
        Assert.Equal(360, l.Total);
        Assert.Equal(360 - l.Layers.Count - l.DefaultByColor.Values.Sum(v => v.Count), l.NotListed);
        Assert.True(l.Truncated);
        Assert.Equal("DETAILED-LAYER-NAME-059-LONG", l.Layers[0].Name); // detail kept before defaults are dropped
    }

    [Fact]
    public void Layers_result_json_is_snake_case()
    {
        var r = QueryShaping.LayersResult(QueryShaping.ShapeLayers([new LayerInfo("0", "255,0,0", true, false, true, 3), Layer("D")]));
        var layer = r.Data!["layers"]![0]!;
        Assert.True(layer["is_on"]!.GetValue<bool>());
        Assert.True(layer["is_locked"]!.GetValue<bool>());
        Assert.Equal(3, layer["object_count"]!.GetValue<int>());
        Assert.Equal("255,0,0", layer["color"]!.GetValue<string>());
        Assert.Equal("D", r.Data["default_layers_by_color"]!["7"]![0]!.GetValue<string>());
        Assert.Equal(2, r.Data["total"]!.GetValue<int>());
        Assert.False(r.Data["truncated"]!.GetValue<bool>());
        Assert.Null(r.Data["not_listed"]);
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
    public void Drawing_info_shows_Civil_unit_and_notes_a_conflict()
    {
        var agree = (JsonObject)QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 6, null, 0, 0, CrsStatus.NotSet, null, "m")).Data!;
        Assert.Equal("m", agree["civil_drawing_units"]!.GetValue<string>());
        Assert.Null(agree["units_note"]);
        var plain = (JsonObject)QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 4, null, 0, 0, CrsStatus.NotCivil3d, null)).Data!;
        Assert.Null(plain["civil_drawing_units"]);
        Assert.Null(plain["units_note"]);
        var conflict = (JsonObject)QueryShaping.DrawingInfoResult(new DrawingInfo("a.dwg", 4, null, 0, 0, CrsStatus.NotSet, null, "m")).Data!;
        Assert.Contains("differ", conflict["units_note"]!.GetValue<string>());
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
        // Alternate default and non-default layers so both parts are exercised.
        var l = QueryShaping.ShapeLayers(names.Select((n, i) => new LayerInfo(n, "7", true, false, false, i % 3 == 0 ? 1 : 0)));
        var defaults = l.DefaultByColor.Values.Sum(v => v.Count);
        Assert.Equal(names.Count, l.Total);
        Assert.True(l.Layers.Count <= QueryShaping.MaxDetailedLayers);
        Assert.True(defaults <= QueryShaping.MaxItems);
        Assert.Equal(names.Count - l.Layers.Count - defaults, l.NotListed);
        Assert.Equal(l.NotListed > 0, l.Truncated);
        for (var i = 1; i < l.Layers.Count; i++)
        {
            Assert.True(l.Layers[i - 1].ObjectCount >= l.Layers[i].ObjectCount);
        }
    }
}
