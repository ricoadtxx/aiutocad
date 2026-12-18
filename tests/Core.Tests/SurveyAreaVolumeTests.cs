using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Survey;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class SurveyAreaVolumeTests
{
    private static ParseResult Parse(ToolDefinition t, string json) => ToolCall.Parse(t, JsonDocument.Parse(json).RootElement.Clone());

    private static JsonObject Area(IReadOnlyList<AreaObject> m, int open = 0, int failed = 0, int insunits = 6) =>
        (JsonObject)SurveyRules.AreaResult("L", m, open, failed, insunits).Data!;

    // --- plan overlap of two surfaces ---
    [Fact]
    public void Surfaces_side_by_side_do_not_overlap_and_message_shows_extents()
    {
        // Owner's test drawing: EG moved left of FG.
        var eg = new SurveyRules.PlanBox(-15.934, -5.934, 0, 10);
        var fg = new SurveyRules.PlanBox(0, 10, 0, 10);
        var old = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("id-ID"); // decimal comma must not leak
        try
        {
            var error = SurveyRules.NoOverlapError("EG", eg, "FG", fg);
            Assert.NotNull(error);
            Assert.Contains("'EG' (X -15.934..-5.934, Y 0..10)", error);
            Assert.Contains("'FG' (X 0..10, Y 0..10)", error);
            Assert.Contains("do not overlap", error);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = old;
        }
    }

    [Theory]
    [InlineData(0, 10, 0, 10, true)] // same square
    [InlineData(5, 15, 5, 15, true)] // partial
    [InlineData(10, 20, 0, 10, false)] // edges touch: no area
    [InlineData(0, 10, 10.0000001, 20, false)] // gap
    [InlineData(10 - 2e-7, 20, 0, 10, false)] // overlap below tolerance
    public void Overlap_needs_shared_area(double minX, double maxX, double minY, double maxY, bool overlaps)
    {
        var a = new SurveyRules.PlanBox(0, 10, 0, 10);
        var b = new SurveyRules.PlanBox(minX, maxX, minY, maxY);
        Assert.Equal(overlaps, SurveyRules.NoOverlapError("A", a, "B", b) is null);
        Assert.Equal(overlaps, SurveyRules.NoOverlapError("B", b, "A", a) is null); // symmetric
    }

    [Property]
    public bool Box_overlaps_itself_when_it_has_area(int x, int y, byte w, byte h)
    {
        var box = new SurveyRules.PlanBox(x, x + w + 1, y, y + h + 1);
        return SurveyRules.NoOverlapError("A", box, "B", box) is null;
    }

    // --- definitions ---
    [Fact]
    public void Definitions_are_registered_with_snake_case_schema()
    {
        Assert.Contains(SurveyTools.MeasureArea, SurveyTools.All);
        Assert.Contains(SurveyTools.ComputeVolume, SurveyTools.All);
        Assert.False(SurveyTools.MeasureArea.Writes);
        Assert.True(SurveyTools.ComputeVolume.Writes);
        string[] Props(ToolDefinition t) => ((JsonObject)t.ParametersSchema["properties"]!).Select(p => p.Key).ToArray();
        string[] Required(ToolDefinition t) => ((JsonArray)t.ParametersSchema["required"]!).Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["layer", "object_type"], Props(SurveyTools.MeasureArea));
        Assert.Equal(["layer"], Required(SurveyTools.MeasureArea));
        Assert.Equal(["base_surface", "comparison_surface", "name"], Props(SurveyTools.ComputeVolume));
        Assert.Equal(["base_surface", "comparison_surface", "name"], Required(SurveyTools.ComputeVolume));
    }

    // --- measure_area params ---
    [Fact]
    public void Measure_parses_valid_arguments()
    {
        var p = Assert.IsType<MeasureAreaParams>(Parse(SurveyTools.MeasureArea, """{"layer":"Lahan","object_type":"LWPOLYLINE"}""").Parameters);
        Assert.Equal(("Lahan", "LWPOLYLINE"), (p.Layer, p.ObjectType));
        Assert.Null(Assert.IsType<MeasureAreaParams>(Parse(SurveyTools.MeasureArea, """{"layer":"Lahan"}""").Parameters).ObjectType);
    }

    [Theory]
    [InlineData("""{"layer":""}""")]
    [InlineData("""{"layer":"  "}""")]
    [InlineData("""{"layer":"a<b"}""")]
    [InlineData("""{"layer":"L","object_type":""}""")]
    [InlineData("""{"layer":"L","object_type":" "}""")]
    [InlineData("""{"object_type":"CIRCLE"}""")]
    public void Measure_rejects_bad_arguments(string json) => Assert.False(Parse(SurveyTools.MeasureArea, json).Ok);

    [Fact]
    public void Measure_length_limits_are_255()
    {
        Assert.True(Parse(SurveyTools.MeasureArea, $$"""{"layer":"{{new string('a', 255)}}","object_type":"{{new string('B', 255)}}"}""").Ok);
        Assert.False(Parse(SurveyTools.MeasureArea, $$"""{"layer":"{{new string('a', 256)}}"}""").Ok);
        Assert.False(Parse(SurveyTools.MeasureArea, $$"""{"layer":"L","object_type":"{{new string('B', 256)}}"}""").Ok);
    }

    // --- compute_volume params ---
    [Fact]
    public void Volume_parses_valid_arguments()
    {
        var p = Assert.IsType<ComputeVolumeParams>(Parse(SurveyTools.ComputeVolume, """{"base_surface":"EG","comparison_surface":"FG","name":"Vol"}""").Parameters);
        Assert.Equal(("EG", "FG", "Vol"), (p.BaseSurface, p.ComparisonSurface, p.Name));
    }

    [Theory]
    [InlineData("""{"base_surface":"EG","comparison_surface":"eg","name":"V"}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":"EG","name":"V"}""")]
    [InlineData("""{"base_surface":"","comparison_surface":"FG","name":"V"}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":" ","name":"V"}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":"FG","name":""}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":"FG","name":"a<b"}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":"FG","name":"a,b"}""")]
    [InlineData("""{"base_surface":"E*G","comparison_surface":"FG","name":"V"}""")]
    [InlineData("""{"base_surface":"EG","comparison_surface":"FG"}""")]
    public void Volume_rejects_bad_arguments(string json) => Assert.False(Parse(SurveyTools.ComputeVolume, json).Ok);

    [Fact]
    public void Volume_same_surface_error_points_at_comparison_surface()
    {
        var errors = new ComputeVolumeParams("EG", "eg", "V").Validate();
        Assert.Equal("$.comparison_surface", Assert.Single(errors).Path);
    }

    // --- AreaResult ---
    [Fact]
    public void Area_reference_values_rectangle_and_circle()
    {
        var o = Area([new AreaObject("1A", "LWPOLYLINE", 10 * 20, 2 * (10 + 20)), new AreaObject("1B", "CIRCLE", Math.PI * 25, 2 * Math.PI * 5)]);
        Assert.Equal(2, o["object_count"]!.GetValue<int>());
        Assert.True(Tolerance.RelativeEquals(200 + (25 * Math.PI), o["total_area"]!.GetValue<double>()));
        Assert.True(Tolerance.RelativeEquals(60 + (10 * Math.PI), o["total_perimeter"]!.GetValue<double>()));
        var first = (JsonObject)((JsonArray)o["objects"]!)[0]!;
        Assert.Equal(("1A", "LWPOLYLINE"), (first["handle"]!.GetValue<string>(), first["type"]!.GetValue<string>()));
        Assert.True(Tolerance.RelativeEquals(200, first["area"]!.GetValue<double>()));
        Assert.True(Tolerance.RelativeEquals(60, first["perimeter"]!.GetValue<double>()));
    }

    [Fact]
    public void Area_total_perimeter_ignores_null_perimeters_and_keeps_counts()
    {
        var o = Area([new AreaObject("1", "HATCH", 50, null), new AreaObject("2", "REGION", 10, 14)], open: 3, failed: 1);
        Assert.True(Tolerance.RelativeEquals(60, o["total_area"]!.GetValue<double>()));
        Assert.True(Tolerance.RelativeEquals(14, o["total_perimeter"]!.GetValue<double>()));
        Assert.Null(((JsonObject)((JsonArray)o["objects"]!)[0]!)["perimeter"]);
        Assert.Equal((3, 1), (o["skipped_open"]!.GetValue<int>(), o["skipped_error"]!.GetValue<int>()));
        Assert.False(o["truncated"]!.GetValue<bool>());
        Assert.Null(o["total_objects"]);
        Assert.Null(o["note"]);
    }

    [Fact]
    public void Area_result_with_full_list_stays_within_layer_char_budget()
    {
        var list = Enumerable.Range(0, 80).Select(i => new AreaObject((0xABCDE0 + i).ToString("X"), "LWPOLYLINE", 123456789.123456 + i, 98765.4321)).ToList();
        Assert.True(Area(list).ToJsonString().Length < Aiutocad.Core.Tools.Query.QueryShaping.MaxResultChars);
    }

    [Fact]
    public void Area_list_is_capped_at_50_but_totals_cover_all()
    {
        var list = Enumerable.Range(0, 250).Select(i => new AreaObject(i.ToString("X"), "LWPOLYLINE", 1, 4)).ToList();
        var o = Area(list);
        Assert.Equal(SurveyRules.MaxAreaObjectsListed, ((JsonArray)o["objects"]!).Count);
        Assert.True(o["truncated"]!.GetValue<bool>());
        Assert.Equal(250, o["total_objects"]!.GetValue<int>());
        Assert.Equal(250, o["object_count"]!.GetValue<int>());
        Assert.True(Tolerance.RelativeEquals(250, o["total_area"]!.GetValue<double>()));
        Assert.Equal("0", ((JsonObject)((JsonArray)o["objects"]!)[0]!)["handle"]!.GetValue<string>()); // drawing order
    }

    [Fact]
    public void Area_non_finite_values_become_null()
    {
        var o = Area([new AreaObject("1", "HATCH", double.NaN, double.PositiveInfinity), new AreaObject("2", "CIRCLE", 1, 1)]);
        Assert.Null(o["total_area"]);
        Assert.Null(o["total_perimeter"]);
        var first = (JsonObject)((JsonArray)o["objects"]!)[0]!;
        Assert.Null(first["area"]);
        Assert.Null(first["perimeter"]);
        Assert.NotNull(SurveyRules.AreaResult("L", [new AreaObject("1", "HATCH", double.NaN, null)], 0, 0, 6).Data!.ToJsonString());
    }

    [Fact]
    public void Area_zero_objects_is_success_with_note()
    {
        var r = SurveyRules.AreaResult("L", [], 2, 0, 6);
        Assert.True(r.Ok);
        var o = (JsonObject)r.Data!;
        Assert.Equal(0, o["object_count"]!.GetValue<int>());
        Assert.Equal(0, o["total_area"]!.GetValue<double>());
        Assert.NotNull(o["note"]);
        Assert.Equal(2, o["skipped_open"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(4, "mm", "mm2")]
    [InlineData(5, "cm", "cm2")]
    [InlineData(6, "m", "m2")]
    [InlineData(7, "km", "km2")]
    public void Area_units_known(int insunits, string length, string area)
    {
        var o = Area([], insunits: insunits);
        Assert.Equal((length, area, "known"), (o["units"]!.GetValue<string>(), o["area_units"]!.GetValue<string>(), o["units_status"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(99)]
    public void Area_units_unknown_are_never_guessed(int insunits)
    {
        var o = Area([], insunits: insunits);
        Assert.Null(o["units"]);
        Assert.Null(o["area_units"]);
        Assert.Equal("unknown", o["units_status"]!.GetValue<string>());
    }

    [Property]
    public void Area_total_equals_sum_and_count_equals_input(uint[] areas)
    {
        var list = areas.Select((a, i) => new AreaObject(i.ToString("X"), "LWPOLYLINE", a / 8.0, a / 16.0)).ToList();
        var o = Area(list);
        Assert.Equal(list.Count, o["object_count"]!.GetValue<int>());
        Assert.True(Tolerance.RelativeEquals(list.Sum(a => a.Area), o["total_area"]!.GetValue<double>()));
        Assert.True(Tolerance.RelativeEquals(list.Sum(a => a.Perimeter!.Value), o["total_perimeter"]!.GetValue<double>()));
    }

    // --- VolumeResult / VolumePlan ---
    [Fact]
    public void Volume_result_has_fields_and_cubic_units()
    {
        var o = (JsonObject)SurveyRules.VolumeResult("Vol", "EG", "FG", 200, 0, -200, 6).Data!;
        Assert.Equal(("Vol", "EG", "FG"), (o["name"]!.GetValue<string>(), o["base_surface"]!.GetValue<string>(), o["comparison_surface"]!.GetValue<string>()));
        Assert.Equal((200d, 0d, -200d), (o["cut_volume"]!.GetValue<double>(), o["fill_volume"]!.GetValue<double>(), o["net_volume"]!.GetValue<double>()));
        Assert.Equal(("m", "m3", "known"), (o["units"]!.GetValue<string>(), o["volume_units"]!.GetValue<string>(), o["units_status"]!.GetValue<string>()));
    }

    [Fact]
    public void Volume_result_unknown_units_and_non_finite()
    {
        var o = (JsonObject)SurveyRules.VolumeResult("V", "A", "B", double.NaN, double.PositiveInfinity, 1, 0).Data!;
        Assert.Null(o["cut_volume"]);
        Assert.Null(o["fill_volume"]);
        Assert.Null(o["volume_units"]);
        Assert.Equal("unknown", o["units_status"]!.GetValue<string>());
        Assert.Equal("m3", SurveyRules.VolumeSymbol("m"));
        Assert.Null(SurveyRules.VolumeSymbol(null));
    }

    [Fact]
    public void Volume_plan_has_valid_keys_and_one_object()
    {
        var plan = SurveyRules.VolumePlan("EG", "FG", "Vol");
        Assert.Equal(("compute_volume", 1), (plan.Tool, plan.ObjectCount));
        Assert.Equal([ActionPlanKeys.VolumeBase, ActionPlanKeys.VolumeComparison, ActionPlanKeys.VolumeName], plan.Facts.Select(f => f.Key).ToArray());
        Assert.Equal(["EG"], plan.Facts[0].Args);
        Assert.Equal(["FG"], plan.Facts[1].Args);
        Assert.Equal(["Vol"], plan.Facts[2].Args);
        Assert.Empty(plan.Warnings);
    }
}
