using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Geometry;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class DrawToolsTests
{
    private static ParseResult Parse(ToolDefinition t, string json) => ToolCall.Parse(t, JsonDocument.Parse(json).RootElement.Clone());

    private static double[][] Zigzag(int n) => [.. Enumerable.Range(0, n).Select(i => new double[] { i, i % 2 })];

    private static string[] Paths(IToolParameters p) => [.. p.Validate().Select(e => e.Path)];

    private static void Check(IToolParameters p, string? errorPath)
    {
        if (errorPath is null)
        {
            Assert.Empty(p.Validate());
        }
        else
        {
            Assert.Contains(errorPath, Paths(p));
        }
    }

    // --- definitions ---
    [Fact]
    public void Definitions_are_draw2d_writers_with_unique_names()
    {
        Assert.Equal(["draw_polyline", "draw_circle", "add_text", "draw_grid", "add_dimension"], DrawTools.All.Select(t => t.Name).ToArray());
        var reg = new ToolRegistry();
        foreach (var t in DrawTools.All)
        {
            Assert.True(t.Writes);
            Assert.Equal(ToolCategory.Draw2d, t.Category);
            reg.Add(t);
        }
        Assert.Equal(5, reg.InCategory(ToolCategory.Draw2d).Count());
    }

    [Fact]
    public void Schemas_use_snake_case_and_mark_required_fields()
    {
        static string[] Required(ToolDefinition t) => [.. ((JsonArray)t.ParametersSchema["required"]!).Select(n => n!.GetValue<string>())];
        Assert.Equal(["points", "units"], Required(DrawTools.DrawPolyline));
        Assert.Equal(["center", "radius", "units"], Required(DrawTools.DrawCircle));
        Assert.Equal(["position", "text", "height", "units"], Required(DrawTools.AddText));
        Assert.Equal(["origin", "spacing_x", "spacing_y", "count_x", "count_y", "units"], Required(DrawTools.DrawGrid));
        Assert.Equal(["start", "end", "offset", "units"], Required(DrawTools.AddDimension));
        Assert.NotNull(DrawTools.AddText.ParametersSchema["properties"]!["rotation_deg"]);
    }

    [Theory]
    [InlineData("draw_polyline", """{"points":[[0,0],[1,0]],"units":"m","layer":""}""")]
    [InlineData("draw_circle", """{"center":[0,0],"radius":2,"units":"mm","layer":"A-1"}""")]
    [InlineData("add_text", """{"position":[0,0],"text":"BM 1","height":2.5,"units":"m","rotation_deg":-90}""")]
    [InlineData("draw_grid", """{"origin":[0,0],"spacing_x":10,"spacing_y":5,"count_x":3,"count_y":2,"units":"m"}""")]
    [InlineData("add_dimension", """{"start":[0,0],"end":[10,0],"offset":-2,"units":"m"}""")]
    public void Parses_valid_json_and_rejects_unknown_property(string tool, string json)
    {
        var def = DrawTools.All.Single(t => t.Name == tool);
        Assert.True(Parse(def, json).Ok);
        Assert.False(Parse(def, json[..^1] + ",\"color\":1}").Ok);
    }

    [Theory]
    [InlineData("""{"points":[[0,0],[1]],"units":"m"}""")]
    [InlineData("""{"points":[[0,0],[1,0,5]],"units":"m"}""")]
    [InlineData("""{"points":[[0,0],null],"units":"m"}""")]
    [InlineData("""{"points":[[0,0],[1,null]],"units":"m"}""")]
    [InlineData("""{"points":[[0,0],["1","0"]],"units":"m"}""")]
    [InlineData("""{"points":null,"units":"m"}""")]
    [InlineData("""{"points":[[0,0],[1,0]]}""")]
    [InlineData("""{"points":[[0,0],[1,0]],"units":null}""")]
    public void Rejects_malformed_polyline_json(string json) => Assert.False(Parse(DrawTools.DrawPolyline, json).Ok);

    // --- validation tables ---
    [Theory]
    [InlineData(1, false, "$.points")]
    [InlineData(2, false, null)]
    [InlineData(2, true, "$.points")]
    [InlineData(3, true, null)]
    [InlineData(1000, false, null)]
    [InlineData(1001, false, "$.points")]
    public void Polyline_point_count(int n, bool closed, string? path) => Check(new DrawPolylineParams(Zigzag(n), "m", closed), path);

    [Fact]
    public void Polyline_points_must_be_finite_distinct_and_in_range()
    {
        DrawPolylineParams P(bool closed, params double[][] pts) => new(pts, "m", closed);
        Check(P(false, [0, 0], [0, 0]), "$.points[1]");
        Check(P(false, [0, 0], [Tolerance.Length, 0]), "$.points[1]");
        Check(P(false, [0, 0], [2 * Tolerance.Length, 0]), null);
        Check(P(false, [0, 0], [1, 0], [0, 0]), null);
        Check(P(true, [0, 0], [1, 0], [0, 0]), "$.points[0]");
        Check(P(false, [0, 0], [double.NaN, 0]), "$.points[1]");
        Check(P(false, [0, double.PositiveInfinity], [1, 0]), "$.points[0]");
        Check(P(false, [-1e7, 0], [1e7, 0]), null);
        Check(P(false, [0, 0], [1.0000001e7, 0]), "$.points[1]");
        Check(P(false, [0, 0], [0, -1.0000001e7]), "$.points[1]");
    }

    [Theory]
    [InlineData(0, 1, null)]
    [InlineData(0, 0, "$.radius")]
    [InlineData(0, -1, "$.radius")]
    [InlineData(0, 1e-6, "$.radius")]
    [InlineData(0, 2e-6, null)]
    [InlineData(0, double.NaN, "$.radius")]
    [InlineData(0, double.PositiveInfinity, "$.radius")]
    [InlineData(9999999, 1, null)]
    [InlineData(9999999, 2, "$.radius")]
    [InlineData(-9999999, 2, "$.radius")]
    [InlineData(2e7, 1, "$.center")]
    public void Circle_limits(double x, double radius, string? path) => Check(new DrawCircleParams([x, 0], radius, "m"), path);

    [Fact]
    public void Text_limits()
    {
        AddTextParams T(string text = "a", double height = 1, double rotation = 0) => new([0, 0], text, height, "m", rotation);
        Check(T(), null);
        Check(T(text: ""), "$.text");
        Check(T(text: "  "), "$.text");
        Check(T(text: "a\nb"), "$.text");
        Check(T(text: "a\tb"), "$.text");
        Check(T(text: "a\u2028b"), "$.text");
        Check(T(text: new string('a', 500)), null);
        Check(T(text: new string('a', 501)), "$.text");
        Check(T(height: 0), "$.height");
        Check(T(height: 1e5), null);
        Check(T(height: 100001), "$.height");
        Check(T(height: double.NaN), "$.height");
        Check(T(rotation: 360), null);
        Check(T(rotation: -360), null);
        Check(T(rotation: 360.001), "$.rotation_deg");
        Check(T(rotation: double.NaN), "$.rotation_deg");
    }

    [Theory]
    [InlineData(0, 1, 1, "$.count_x")]
    [InlineData(1, 1, 1, null)]
    [InlineData(200, 200, 1, null)]
    [InlineData(201, 1, 1, "$.count_x")]
    [InlineData(1, 0, 1, "$.count_y")]
    [InlineData(1, 201, 1, "$.count_y")]
    [InlineData(1, 1, 0, "$.spacing_x")]
    [InlineData(1, 1, double.NaN, "$.spacing_x")]
    [InlineData(1, 1, 1e7, null)]
    [InlineData(2, 1, 1e7, "$.spacing_x")]
    public void Grid_limits(int cx, int cy, double spacing, string? path) => Check(new DrawGridParams([0, 0], spacing, 1, cx, cy, "m"), path);

    [Theory]
    [InlineData(10, 2, null)]
    [InlineData(10, -2, null)]
    [InlineData(10, 0, "$.offset")]
    [InlineData(10, 1e-6, "$.offset")]
    [InlineData(10, double.NaN, "$.offset")]
    [InlineData(10, double.NegativeInfinity, "$.offset")]
    [InlineData(10, 2e7, "$.offset")]
    [InlineData(0, 2, "$.end")]
    public void Dimension_limits(double endX, double offset, string? path) => Check(new AddDimensionParams([0, 0], [endX, 0], offset, "m"), path);

    [Theory]
    [InlineData("m", null, null)]
    [InlineData("MM", null, null)]
    [InlineData("ft", null, "$.units")]
    [InlineData("", null, "$.units")]
    [InlineData("m2", null, "$.units")]
    [InlineData("m", "", null)]
    [InlineData("m", "Jalan 1", null)]
    [InlineData("m", "a<b", "$.layer")]
    [InlineData("m", "a=b", "$.layer")]
    [InlineData("m", "a`b", "$.layer")]
    [InlineData("m", "a\nb", "$.layer")]
    public void Units_and_layer(string units, string? layer, string? path) => Check(new DrawCircleParams([0, 0], 1, units, layer), path);

    [Fact]
    public void Layer_length_limit_is_255()
    {
        Check(new DrawCircleParams([0, 0], 1, "m", new string('a', 255)), null);
        Check(new DrawCircleParams([0, 0], 1, "m", new string('a', 256)), "$.layer");
    }

    // --- unit rule ---
    [Theory]
    [InlineData("m", 6, null)]
    [InlineData("mm", 4, null)]
    [InlineData("mm", 6, "is 'm', not 'mm'")]
    [InlineData("m", 0, "unknown")]
    [InlineData("m", 2, "unknown")]
    [InlineData(null, 6, "is 'm', not ''")]
    [InlineData("m", Units.InsunitsConflict, "until they match")]
    public void Units_error(string? requested, int insunits, string? expected)
    {
        var error = DrawRules.UnitsError(requested, insunits);
        if (expected is null)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.Contains(expected, error);
        }
    }

    // --- plans and results ---
    [Fact]
    public void Polyline_plan_lists_values_layer_and_new_layer_warning()
    {
        var p = new DrawPolylineParams([[0, 0], [4, 0], [4, 3]], "m", Closed: true);
        var plan = DrawRules.PolylinePlan(p, "m", "JALAN", newLayer: true);
        Assert.Equal(("draw_polyline", 1), (plan.Tool, plan.ObjectCount));
        Assert.Equal([ActionPlanKeys.Polyline, ActionPlanKeys.PolylinePoints, ActionPlanKeys.PolylineArea, ActionPlanKeys.Layer], plan.Facts.Select(f => f.Key).ToArray());
        Assert.Equal(["3", "12", "m"], plan.Facts[0].Args);
        Assert.Equal(["(0; 0), (4; 0), (4; 3)"], plan.Facts[1].Args);
        Assert.Equal(["6", "m2"], plan.Facts[2].Args);
        Assert.Equal(ActionPlanKeys.NewLayer, Assert.Single(plan.Warnings).Key);

        var open = DrawRules.PolylinePlan(new DrawPolylineParams(Zigzag(12), "m"), "m", "0", newLayer: false);
        Assert.DoesNotContain(open.Facts, f => f.Key == ActionPlanKeys.PolylineArea);
        Assert.EndsWith(" (+2)", open.Facts[1].Args[0]);
        Assert.Empty(open.Warnings);
    }

    [Fact]
    public void Other_plans_have_expected_counts_and_invariant_args()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("id-ID");
            var circle = DrawRules.CirclePlan(new([1.5, 2], 0.25, "m"), "m", "0", false);
            Assert.Equal(["1.5", "2", "0.25", "m"], circle.Facts[0].Args);
            var text = DrawRules.TextPlan(new([1, 2], "BM {1}", 2.5, "m"), "m", "0", false);
            Assert.Equal(["BM {1}"], text.Facts[0].Args);
            Assert.Equal(["1", "2", "2.5", "m", "0"], text.Facts[1].Args);
            var grid = DrawRules.GridPlan(new([0, 0], 10, 5, 3, 2, "m"), "m", "0", false);
            Assert.Equal(7, grid.ObjectCount);
            Assert.Equal(["7"], grid.Facts[2].Args);
            var dim = DrawRules.DimensionPlan(new([0, 0], [3, 4], -1.5, "m"), "m", "0", false);
            Assert.Equal(["5", "-1.5", "m"], dim.Facts[0].Args);
            Assert.All(new[] { circle, text, grid, dim }, p => Assert.Equal(ActionPlanKeys.Layer, p.Facts[^1].Key));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = old;
        }
    }

    [Fact]
    public void Results_carry_handles_geometry_and_units()
    {
        var line = DrawRules.PolylineResult("A1", new([[0, 0], [4, 0], [4, 3]], "m", Closed: true), "0", 6).Data!;
        Assert.Equal("A1", (string)line["handle"]!);
        Assert.Equal(12, (double)line["length"]!);
        Assert.Equal(6, (double)line["area"]!);
        Assert.Equal("m2", (string)line["area_units"]!);
        Assert.Equal("known", (string)line["units_status"]!);

        var circle = DrawRules.CircleResult("A2", new([0, 0], 2, "m"), "0", 6).Data!;
        Assert.Equal(4 * Math.PI, (double)circle["circumference"]!);

        var text = DrawRules.TextResult("A3", new([1, 2], "x", 2, "m"), "L", 6).Data!;
        Assert.Equal("L", (string)text["layer"]!);
        Assert.Equal(0, (double)text["rotation_deg"]!);

        var grid = DrawRules.GridResult([.. Enumerable.Range(0, 60).Select(i => $"H{i}")], new([1, 2], 10, 5, 29, 29, "m"), "0", 6).Data!;
        Assert.Equal(60, (int)grid["line_count"]!);
        Assert.Equal(DrawRules.MaxListedHandles, grid["handles"]!.AsArray().Count);
        Assert.True((bool)grid["truncated"]!);
        Assert.Equal(291, (double)grid["max"]![0]!);

        var dim = DrawRules.DimensionResult("A4", new([0, 0], [3, 4], 1, "m"), "0", 6).Data!;
        Assert.Equal(5, (double)dim["length"]!);
        Assert.Equal("m", (string)dim["units"]!);
    }

    // --- properties ---
    [Property]
    public void Rectangle_area_and_perimeter(int seed)
    {
        var r = new Random(seed);
        var (x, y) = ((r.NextDouble() - 0.5) * 2e6, (r.NextDouble() - 0.5) * 2e6);
        var (w, h) = (1 + (r.NextDouble() * 1e4), 1 + (r.NextDouble() * 1e4));
        double[][] ring = [[x, y], [x + w, y], [x + w, y + h], [x, y + h]];
        Assert.True(Tolerance.RelativeEquals(w * h, DrawGeometry.PolygonArea(ring)));
        Assert.True(Tolerance.RelativeEquals(2 * (w + h), DrawGeometry.PolylineLength(ring, closed: true)));
        Assert.True(Tolerance.RelativeEquals((2 * w) + h, DrawGeometry.PolylineLength(ring, closed: false)));
    }

    [Property]
    public void Grid_lines_count_and_stay_in_the_box(int seed)
    {
        var r = new Random(seed);
        double[] origin = [(r.NextDouble() - 0.5) * 1e6, (r.NextDouble() - 0.5) * 1e6];
        var (sx, sy) = (0.01 + (r.NextDouble() * 100), 0.01 + (r.NextDouble() * 100));
        var (cx, cy) = (r.Next(1, 201), r.Next(1, 201));
        var lines = DrawGeometry.GridLines(origin, sx, sy, cx, cy);
        Assert.Equal(cx + cy + 2, lines.Count);
        var (right, top) = (origin[0] + (cx * sx), origin[1] + (cy * sy));
        Assert.All(lines.SelectMany(l => new[] { l.Start, l.End }), p =>
        {
            Assert.InRange(p[0], origin[0], right);
            Assert.InRange(p[1], origin[1], top);
        });
    }

    [Property]
    public void Dimension_line_point_is_perpendicular_at_offset(int seed)
    {
        var r = new Random(seed);
        double Next() => (r.NextDouble() - 0.5) * 2e4;
        double[] a = [Next(), Next()];
        double[] b = [a[0] + 1 + Math.Abs(Next()), a[1] + Next()];
        var offset = (r.Next(2) == 0 ? -1 : 1) * (1 + Math.Abs(Next()));
        var p = DrawGeometry.DimensionLinePoint(a, b, offset);
        double[] mid = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2];
        var distance = DrawGeometry.Distance(mid, p);
        Assert.True(Tolerance.RelativeEquals(Math.Abs(offset), distance));
        var (dx, dy) = (b[0] - a[0], b[1] - a[1]);
        var dot = (dx * (p[0] - mid[0])) + (dy * (p[1] - mid[1]));
        Assert.True(Math.Abs(dot) <= Tolerance.Relative * DrawGeometry.Distance(a, b) * distance);
        // Positive offset is on the left of start -> end.
        var cross = (dx * (p[1] - mid[1])) - (dy * (p[0] - mid[0]));
        Assert.Equal(Math.Sign(offset), Math.Sign(cross));
    }

    [Theory]
    [InlineData(false, false, false, null)]
    [InlineData(true, false, false, "Layer 'A' is locked,")]
    [InlineData(false, true, false, "Layer 'A' is frozen,")]
    [InlineData(true, true, false, "Layer 'A' is locked and frozen,")]
    [InlineData(true, false, true, "The current layer 'A' is locked,")]
    public void Layer_error_refuses_locked_or_frozen(bool locked, bool frozen, bool current, string? start)
    {
        var error = DrawRules.LayerError("A", locked, frozen, current);
        if (start is null)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.StartsWith(start, error);
        }
    }

    [Property]
    public void Results_never_contain_NaN_for_finite_input(double a, double b, double c)
    {
        static double F(double v) => double.IsFinite(v) ? v : double.MaxValue;
        var (x, y, z) = (F(a), F(b), F(c));
        ToolResult[] results =
        [
            DrawRules.PolylineResult("1", new([[x, y], [y, z], [-x, -z]], "m", Closed: true), "0", 6),
            DrawRules.CircleResult("1", new([x, y], z, "m"), "0", 6),
            DrawRules.TextResult("1", new([x, y], "t", z, "m"), "0", 6),
            DrawRules.GridResult(["1"], new([x, y], z, x, 200, 200, "m"), "0", 6),
            DrawRules.DimensionResult("1", new([x, y], [z, x], y, "m"), "0", 6),
        ];
        // ToJson throws on NaN or Infinity.
        Assert.All(results, r => Assert.DoesNotContain("NaN", r.ToJson()));
    }
}
