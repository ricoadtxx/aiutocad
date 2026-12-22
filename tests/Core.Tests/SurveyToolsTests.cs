using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Survey;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Survey;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class SurveyToolsTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static ParseResult Parse(ToolDefinition t, string json) => ToolCall.Parse(t, J(json));

    // --- definitions ---
    [Fact]
    public void Definitions_have_expected_names_categories_and_write_flags()
    {
        Assert.Equal(["create_tin_surface", "get_surface_stats", "set_contour_interval", "export_points_csv", "measure_area", "compute_volume"], SurveyTools.All.Select(t => t.Name).ToArray());
        Assert.All(SurveyTools.All, t => Assert.Equal(ToolCategory.Survey, t.Category));
        Assert.Equal([true, false, true, false, false, true], SurveyTools.All.Select(t => t.Writes).ToArray());
        var reg = new ToolRegistry();
        foreach (var t in SurveyTools.All)
        {
            reg.Add(t);
        }
        Assert.Equal(6, reg.InCategory(ToolCategory.Survey).Count());
    }

    [Fact]
    public void Schemas_use_snake_case_and_mark_required_fields()
    {
        string[] Props(ToolDefinition t) => ((JsonObject)t.ParametersSchema["properties"]!).Select(p => p.Key).ToArray();
        string[] Required(ToolDefinition t) => ((JsonArray)t.ParametersSchema["required"]!).Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["name", "point_group"], Props(SurveyTools.CreateTinSurface));
        Assert.Equal(["surface"], Props(SurveyTools.GetSurfaceStats));
        Assert.Equal(["surface", "minor", "major", "units"], Props(SurveyTools.SetContourInterval));
        Assert.Equal(["path", "format", "point_group", "overwrite"], Props(SurveyTools.ExportPointsCsv));
        Assert.Equal(["surface", "minor", "major", "units"], Required(SurveyTools.SetContourInterval));
        Assert.Equal(["path", "format"], Required(SurveyTools.ExportPointsCsv));
    }

    // --- create_tin_surface ---
    [Fact]
    public void Create_parses_valid_arguments()
    {
        var r = Parse(SurveyTools.CreateTinSurface, """{"name":"EG","point_group":"All Points"}""");
        var p = Assert.IsType<CreateTinSurfaceParams>(r.Parameters);
        Assert.Equal(("EG", "All Points"), (p.Name, p.PointGroup));
    }

    [Theory]
    [InlineData("""{"name":"","point_group":"G"}""")]
    [InlineData("""{"name":"  ","point_group":"G"}""")]
    [InlineData("""{"name":"EG","point_group":""}""")]
    [InlineData("""{"name":"a<b","point_group":"G"}""")]
    [InlineData("""{"name":"a/b","point_group":"G"}""")]
    [InlineData("""{"name":"a\\b","point_group":"G"}""")]
    [InlineData("""{"name":"a:b","point_group":"G"}""")]
    [InlineData("""{"name":"a,b","point_group":"G"}""")]
    [InlineData("""{"name":"a=b","point_group":"G"}""")]
    [InlineData("""{"name":"a`b","point_group":"G"}""")]
    [InlineData("""{"name":"a\nb","point_group":"G"}""")]
    [InlineData("""{"name":"EG","point_group":"g*"}""")]
    [InlineData("""{"name":"EG"}""")]
    [InlineData("""{"name":"EG","point_group":"G","extra":1}""")]
    public void Create_rejects_bad_arguments(string json) => Assert.False(Parse(SurveyTools.CreateTinSurface, json).Ok);

    [Fact]
    public void Name_length_limit_is_255()
    {
        Assert.True(Parse(SurveyTools.CreateTinSurface, $$"""{"name":"{{new string('a', 255)}}","point_group":"G"}""").Ok);
        Assert.False(Parse(SurveyTools.CreateTinSurface, $$"""{"name":"{{new string('a', 256)}}","point_group":"G"}""").Ok);
    }

    [Fact]
    public void Create_plan_has_keys_args_and_count()
    {
        var plan = SurveyRules.CreateTinPlan("EG", "All", 1234);
        Assert.Equal(1, plan.ObjectCount);
        Assert.Equal("create_tin_surface", plan.Tool);
        Assert.Equal([ActionPlanKeys.SurfaceName, ActionPlanKeys.PointGroup], plan.Facts.Select(f => f.Key).ToArray());
        Assert.Equal(["EG"], plan.Facts[0].Args);
        Assert.Equal(["All", "1234"], plan.Facts[1].Args);
        Assert.Empty(plan.Warnings);
    }

    // --- get_surface_stats ---
    [Fact]
    public void Stats_params_validate_surface()
    {
        Assert.True(Parse(SurveyTools.GetSurfaceStats, """{"surface":"EG"}""").Ok);
        Assert.False(Parse(SurveyTools.GetSurfaceStats, """{"surface":" "}""").Ok);
        Assert.False(Parse(SurveyTools.GetSurfaceStats, "{}").Ok);
    }

    [Theory]
    [InlineData(4, "mm", "mm2")]
    [InlineData(5, "cm", "cm2")]
    [InlineData(6, "m", "m2")]
    [InlineData(7, "km", "km2")]
    public void Stats_result_carries_units_when_known(int insunits, string length, string area)
    {
        var o = (JsonObject)SurveyRules.StatsResult(Stats(), insunits).Data!;
        Assert.Equal(length, o["units"]!.GetValue<string>());
        Assert.Equal(area, o["area_units"]!.GetValue<string>());
        Assert.Equal("known", o["units_status"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(21)]
    [InlineData(99)]
    public void Stats_result_never_guesses_units(int insunits)
    {
        var o = (JsonObject)SurveyRules.StatsResult(Stats(), insunits).Data!;
        Assert.Null(o["units"]);
        Assert.Null(o["area_units"]);
        Assert.Equal("unknown", o["units_status"]!.GetValue<string>());
    }

    [Fact]
    public void Stats_result_has_snake_case_values_and_null_triangles_for_grid()
    {
        var o = (JsonObject)SurveyRules.StatsResult(Stats(), 6).Data!;
        Assert.Equal(9, o["point_count"]!.GetValue<int>());
        Assert.Equal(8, o["triangle_count"]!.GetValue<int>());
        Assert.Equal(401.995, o["area_3d"]!.GetValue<double>());
        var grid = (JsonObject)SurveyRules.StatsResult(Stats() with { Type = "grid", Triangles = null }, 6).Data!;
        Assert.Null(grid["triangle_count"]);
        Assert.Equal("grid", grid["type"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(6, null, 6)] // plain AutoCAD: INSUNITS as is
    [InlineData(4, null, 4)]
    [InlineData(6, "m", 6)] // Civil 3D agrees
    [InlineData(2, "ft", 2)]
    [InlineData(4, "m", Units.InsunitsConflict)] // INSUNITS mm, Civil 3D meters
    [InlineData(6, "ft", Units.InsunitsConflict)]
    [InlineData(0, "m", Units.InsunitsConflict)]
    [InlineData(6, "unreadable", Units.InsunitsConflict)]
    public void Effective_insunits_needs_Civil_3D_to_agree(int insunits, string? civil, int expected) =>
        Assert.Equal(expected, Units.EffectiveInsunits(insunits, civil));

    [Fact]
    public void Unit_conflict_reports_no_unit_and_a_note_in_every_survey_result()
    {
        var results = new[]
        {
            (JsonObject)SurveyRules.StatsResult(Stats(), Units.InsunitsConflict).Data!,
            (JsonObject)SurveyRules.AreaResult("L", [new AreaObject("1", "CIRCLE", 1, 1)], 0, 0, Units.InsunitsConflict).Data!,
            (JsonObject)SurveyRules.VolumeResult("V", "A", "B", 0, 1, 1, Units.InsunitsConflict).Data!,
            (JsonObject)SurveyRules.ExportResult("C:\\t\\p.csv", 3, PointCsvFormat.Pnezd, Units.InsunitsConflict).Data!,
        };
        Assert.All(results, o =>
        {
            Assert.Null(o["units"]);
            Assert.Equal("conflict", o["units_status"]!.GetValue<string>());
            Assert.Contains("do not convert or guess", o["units_note"]!.GetValue<string>());
        });
        Assert.Null(((JsonObject)SurveyRules.StatsResult(Stats(), 6).Data!)["units_note"]);
    }

    [Fact]
    public void Stats_result_flags_out_of_date_surface_with_rebuild_note()
    {
        var fresh = (JsonObject)SurveyRules.StatsResult(Stats(), 6).Data!;
        Assert.False(fresh["out_of_date"]!.GetValue<bool>());
        Assert.Null(fresh["note"]);

        var stale = (JsonObject)SurveyRules.StatsResult(Stats() with { Name = "EG", OutOfDate = true }, 6).Data!;
        Assert.True(stale["out_of_date"]!.GetValue<bool>());
        var note = stale["note"]!.GetValue<string>();
        Assert.Contains("'EG' is out of date", note);
        Assert.Contains("Rebuild", note);
        Assert.Contains("does not rebuild", note); // the tool never rebuilds on its own
    }

    [Theory]
    [InlineData("TinSurface", "TIN")]
    [InlineData("GridSurface", "grid")]
    [InlineData("TinVolumeSurface", "volume")]
    [InlineData("GridVolumeSurface", "volume")]
    [InlineData("Other", "other")]
    public void Surface_kind_maps_type_names(string type, string kind) => Assert.Equal(kind, SurveyRules.SurfaceKind(type));

    private static SurfaceStats Stats() => new("EG", "TIN", 9, 100, 102, 101, 400, 401.995, 8);

    // --- set_contour_interval ---
    private static string Contour(string units, string minor = "0.5", string major = "2.5") =>
        $$"""{"surface":"EG","minor":{{minor}},"major":{{major}},"units":"{{units}}"}""";

    [Fact]
    public void Contour_parses_valid_and_canonicalizes_units()
    {
        var p = Assert.IsType<SetContourIntervalParams>(Parse(SurveyTools.SetContourInterval, Contour("M")).Parameters);
        Assert.Equal((0.5, 2.5, "m"), (p.Minor, p.Major, p.CanonicalUnits()));
        Assert.Equal("cm", ((SetContourIntervalParams)Parse(SurveyTools.SetContourInterval, Contour("cm", "5", "25")).Parameters!).CanonicalUnits());
    }

    [Theory]
    [InlineData("ft")]
    [InlineData("feet")]
    [InlineData("m2")]
    [InlineData("deg")]
    [InlineData("parsec")]
    [InlineData("")]
    [InlineData(" ")]
    public void Contour_rejects_bad_units(string units) => Assert.False(Parse(SurveyTools.SetContourInterval, Contour(units)).Ok);

    [Fact]
    public void Contour_requires_units_field()
    {
        Assert.False(Parse(SurveyTools.SetContourInterval, """{"surface":"EG","minor":1,"major":5}""").Ok);
    }

    [Theory]
    [InlineData("0", "5")]
    [InlineData("-1", "5")]
    [InlineData("5", "5")]
    [InlineData("5", "1")]
    [InlineData("2", "5")]
    [InlineData("0.5", "1.2")]
    [InlineData("1e999", "1e999")]
    public void Contour_rejects_bad_intervals(string minor, string major) =>
        Assert.False(Parse(SurveyTools.SetContourInterval, Contour("m", minor, major)).Ok);

    [Theory]
    [InlineData("0.5", "1")]
    [InlineData("0.5", "1.5")]
    [InlineData("0.5", "2.5")]
    [InlineData("0.1", "0.3")]
    [InlineData("1", "5")]
    [InlineData("0.2", "1")]
    public void Contour_accepts_integer_multiples(string minor, string major) =>
        Assert.True(Parse(SurveyTools.SetContourInterval, Contour("m", minor, major)).Ok);

    [Fact]
    public void Contour_rejects_non_finite_in_validation_and_json()
    {
        var p = new SetContourIntervalParams("EG", double.NaN, 5, "m");
        Assert.NotEmpty(p.Validate());
        Assert.NotEmpty(new SetContourIntervalParams("EG", 1, double.PositiveInfinity, "m").Validate());
        Assert.False(Parse(SurveyTools.SetContourInterval, """{"surface":"EG","minor":"NaN","major":5,"units":"m"}""").Ok);
    }

    [Property]
    public void Multiple_check_accepts_k_times_minor(int seed)
    {
        var rnd = new Random(seed);
        var minor = 0.001 + (rnd.NextDouble() * 1000);
        var k = rnd.Next(2, 1001);
        Assert.True(SurveyRules.IsMultiple(minor, k * minor));
        Assert.False(SurveyRules.IsMultiple(minor, (k + 0.5) * minor));
    }

    [Fact]
    public void Contour_bound_allows_exactly_5000()
    {
        Assert.True(SurveyRules.ContourCountOk(0, 5000, 1));
        Assert.True(SurveyRules.ContourCountOk(100, 600, 0.1));
        Assert.False(SurveyRules.ContourCountOk(0, 5000.5, 1));
        Assert.False(SurveyRules.ContourCountOk(0, 5001, 1));
        Assert.True(SurveyRules.ContourCountOk(10, 10, 1));
        Assert.False(SurveyRules.ContourCountOk(0, 10, 0));
        Assert.False(SurveyRules.ContourCountOk(0, double.PositiveInfinity, 1));
    }

    [Fact]
    public void Style_name_is_invariant_and_deterministic()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("id-ID");
            Assert.Equal("AIUTOCAD EG 0.5-2.5 m", SurveyRules.ContourStyleName("EG", 0.5, 2.5, "m"));
            Assert.Equal("AIUTOCAD EG 1-5 m", SurveyRules.ContourStyleName("EG", 1.0, 5.0, "m"));
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    [Property]
    public void Style_name_does_not_depend_on_culture(int seed)
    {
        var rnd = new Random(seed);
        var minor = Math.Round(0.01 + (rnd.NextDouble() * 10), 3);
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var a = SurveyRules.ContourStyleName("S", minor, minor * 5, "cm");
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal(a, SurveyRules.ContourStyleName("S", minor, minor * 5, "cm"));
            Assert.DoesNotContain(',', a);
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    [Fact]
    public void Contour_plan_has_keys_args_count_and_warning()
    {
        var plan = SurveyRules.ContourPlan("EG", 0.5, 2.5, "m", "AIUTOCAD EG 0.5-2.5 m", "Contours 1m and 5m (Design)");
        Assert.Equal(2, plan.ObjectCount);
        Assert.Equal([ActionPlanKeys.SurfaceName, ActionPlanKeys.ContourInterval, ActionPlanKeys.NewStyle], plan.Facts.Select(f => f.Key).ToArray());
        Assert.Equal(["0.5", "2.5", "m"], plan.Facts[1].Args);
        Assert.Equal(["AIUTOCAD EG 0.5-2.5 m"], plan.Facts[2].Args);
        var w = Assert.Single(plan.Warnings);
        Assert.Equal(ActionPlanKeys.StyleUnchanged, w.Key);
        Assert.Equal(["Contours 1m and 5m (Design)"], w.Args);
    }

    // --- export_points_csv ---
    private static string Export(string path, string rest = "") =>
        $$"""{"path":{{JsonSerializer.Serialize(path)}},"format":"pnezd"{{rest}}}""";

    [Fact]
    public void Export_parses_defaults_and_options()
    {
        var p = Assert.IsType<ExportPointsCsvParams>(Parse(SurveyTools.ExportPointsCsv, Export(@"C:\out\pts.csv")).Parameters);
        Assert.Equal((PointCsvFormat.Pnezd, null, false), (p.Format, p.PointGroup, p.Overwrite));
        var q = Assert.IsType<ExportPointsCsvParams>(Parse(SurveyTools.ExportPointsCsv,
            """{"path":"D:\\a\\b.TXT","format":"penzd","point_group":"G","overwrite":true}""").Parameters);
        Assert.Equal((PointCsvFormat.Penzd, "G", true), (q.Format, q.PointGroup, q.Overwrite));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("pts.csv")]
    [InlineData(@"out\pts.csv")]
    [InlineData(@"\pts.csv")]
    [InlineData(@"C:pts.csv")]
    [InlineData(@"C:\out\pts.xlsx")]
    [InlineData(@"C:\out\pts")]
    [InlineData(@"C:\out\pts.csv.exe")]
    [InlineData("C:\\out\\p*s.csv")]
    [InlineData("C:\\out\\p?s.csv")]
    [InlineData("C:\\out\\p\0s.csv")]
    public void Export_rejects_bad_paths(string path) => Assert.False(Parse(SurveyTools.ExportPointsCsv, Export(path)).Ok);

    [Theory]
    [InlineData("""{"path":"C:\\a.csv"}""")]
    [InlineData("""{"path":"C:\\a.csv","format":"xyz"}""")]
    [InlineData("""{"path":"C:\\a.csv","format":"pnezd","overwrite":"yes"}""")]
    [InlineData("""{"path":"C:\\a.csv","format":"pnezd","point_group":""}""")]
    public void Export_rejects_bad_fields(string json) => Assert.False(Parse(SurveyTools.ExportPointsCsv, json).Ok);

    [Fact]
    public void Overwrite_plan_has_zero_objects_file_count_and_warning()
    {
        var plan = SurveyRules.OverwritePlan(@"C:\a.csv", 12);
        Assert.Equal(0, plan.ObjectCount);
        Assert.Equal([ActionPlanKeys.FileName, ActionPlanKeys.PointCount], plan.Facts.Select(f => f.Key).ToArray());
        Assert.Equal(["12"], plan.Facts[1].Args);
        Assert.Equal(ActionPlanKeys.FileOverwrite, Assert.Single(plan.Warnings).Key);
    }

    [Fact]
    public void Export_result_has_format_count_and_units()
    {
        var o = (JsonObject)SurveyRules.ExportResult(@"C:\a.csv", 9, PointCsvFormat.Penzd, 6).Data!;
        Assert.Equal("penzd", o["format"]!.GetValue<string>());
        Assert.Equal(9, o["point_count"]!.GetValue<int>());
        Assert.Equal("m", o["units"]!.GetValue<string>());
        Assert.Equal("unknown", ((JsonObject)SurveyRules.ExportResult(@"C:\a.csv", 9, PointCsvFormat.Pnezd, 0).Data!)["units_status"]!.GetValue<string>());
    }

    // --- ExportFile ---
    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public void Target_check_handles_missing_folder_existing_file_and_overwrite()
    {
        var d = TempDir();
        try
        {
            var f = Path.Combine(d, "a.csv");
            Assert.Null(ExportFile.CheckTarget(f, false).Error);
            Assert.NotNull(ExportFile.CheckTarget(Path.Combine(d, "nope", "a.csv"), false).Error);
            File.WriteAllText(f, "old");
            Assert.NotNull(ExportFile.CheckTarget(f, false).Error);
            Assert.Equal((null, true), ExportFile.CheckTarget(f, true));
        }
        finally
        {
            Directory.Delete(d, true);
        }
    }

    [Fact]
    public void Atomic_write_creates_utf8_without_bom_and_leaves_no_temp()
    {
        var d = TempDir();
        try
        {
            var f = Path.Combine(d, "a.csv");
            Assert.Null(ExportFile.WriteAtomic(f, "1,2\n", false));
            Assert.Equal("1,2\n", File.ReadAllText(f));
            Assert.Equal((byte)'1', File.ReadAllBytes(f)[0]);
            Assert.Equal([f], Directory.GetFiles(d));
        }
        finally
        {
            Directory.Delete(d, true);
        }
    }

    [Fact]
    public void Atomic_write_refuses_existing_without_overwrite_and_keeps_old_content()
    {
        var d = TempDir();
        try
        {
            var f = Path.Combine(d, "a.csv");
            File.WriteAllText(f, "old");
            Assert.NotNull(ExportFile.WriteAtomic(f, "new", false));
            Assert.Equal("old", File.ReadAllText(f));
            Assert.Equal([f], Directory.GetFiles(d));
            Assert.Null(ExportFile.WriteAtomic(f, "new", true));
            Assert.Equal("new", File.ReadAllText(f));
        }
        finally
        {
            Directory.Delete(d, true);
        }
    }

    [Fact]
    public void Atomic_write_returns_error_for_missing_folder_instead_of_throwing()
    {
        var d = TempDir();
        try
        {
            Assert.NotNull(ExportFile.WriteAtomic(Path.Combine(d, "x", "a.csv"), "1", false));
        }
        finally
        {
            Directory.Delete(d, true);
        }
    }

    [Fact]
    public void Atomic_write_returns_error_for_any_failure_and_removes_temp()
    {
        var d = TempDir();
        try
        {
            var f = Path.Combine(d, "a.csv");
            Directory.CreateDirectory(f); // target is a folder: File.Move fails after the temp file was written
            Assert.NotNull(ExportFile.WriteAtomic(f, "1", true));
            Assert.Empty(Directory.GetFiles(d));
            Assert.NotNull(ExportFile.WriteAtomic(Path.Combine(d, "a\0b.csv"), "1", true)); // ArgumentException
        }
        finally
        {
            Directory.Delete(d, true);
        }
    }

    // --- stricter path rules ---
    [Theory]
    [InlineData(@"C:\out\a.txt:x.csv")]
    [InlineData("C:\\out\\a<b.csv")]
    [InlineData("C:\\out\\a|b.csv")]
    [InlineData("C:\\out\\a\"b.csv")]
    [InlineData(@"C:\out\CON.csv")]
    [InlineData(@"C:\out\nul.txt")]
    [InlineData(@"C:\out\Com1.csv")]
    [InlineData(@"C:\out\LPT9.csv")]
    [InlineData(@"C:\out\aux.tar.csv")]
    [InlineData(@"C:\out\a .csv ")]
    [InlineData(@"C:\out\a.csv.")]
    [InlineData(@"C:\out\..\a.csv")]
    [InlineData(@"C:\out\sub\..\..\a.csv")]
    [InlineData("C:/out/../a.csv")]
    public void Path_rules_reject_streams_reserved_names_trailing_chars_and_dotdot(string path) =>
        Assert.NotNull(ExportFile.PathError(path));

    [Theory]
    [InlineData(@"C:\out\console.csv")]
    [InlineData(@"C:\out\com10.csv")]
    [InlineData(@"C:\out\a..b.csv")]
    [InlineData(@"\\server\share\pts.txt")]
    public void Path_rules_accept_normal_names(string path) => Assert.Null(ExportFile.PathError(path));

    [Fact]
    public void Path_length_limit_is_200()
    {
        var ok = @"C:\" + new string('a', 200 - 3 - 4) + ".csv";
        Assert.Equal(200, ok.Length);
        Assert.Null(ExportFile.PathError(ok));
        Assert.NotNull(ExportFile.PathError(ok.Replace(".csv", "x.csv")));
    }

    // --- numbers and enums ---
    [Fact]
    public void Non_finite_values_become_json_null_and_serialize()
    {
        var stats = Stats() with { MinElevation = double.NaN, MeanElevation = double.PositiveInfinity, Area3D = double.NegativeInfinity };
        var json = JsonNode.Parse(SurveyRules.StatsResult(stats, 6).ToJson())!;
        Assert.Null(json["data"]!["min_elevation"]);
        Assert.Null(json["data"]!["mean_elevation"]);
        Assert.Null(json["data"]!["area_3d"]);
        Assert.Equal(102, json["data"]!["max_elevation"]!.GetValue<double>());
        var c = JsonNode.Parse(SurveyRules.ContourResult("EG", "S", double.NaN, 5, "m").ToJson())!;
        Assert.Null(c["data"]!["minor"]);
    }

    [Theory]
    [InlineData(1, 1 + 1e-10)]
    [InlineData(1, 1)]
    [InlineData(1e-300, 1e20)]
    [InlineData(double.Epsilon, double.MaxValue)]
    [InlineData(1, 1.5)]
    public void Multiple_rejects_same_value_and_overflowing_ratio(double minor, double major) =>
        Assert.False(SurveyRules.IsMultiple(minor, major));

    [Fact]
    public void Multiple_accepts_k_2()
    {
        Assert.True(SurveyRules.IsMultiple(1, 2));
        Assert.True(SurveyRules.IsMultiple(1e-300, 2e-300));
    }

    [Fact]
    public void Format_must_be_a_defined_enum_value()
    {
        // ToolJson rejects integer enum values at parse time; Validate is the second line for records built in code.
        Assert.False(Parse(SurveyTools.ExportPointsCsv, """{"path":"C:\\a.csv","format":99}""").Ok);
        Assert.False(Parse(SurveyTools.ExportPointsCsv, """{"path":"C:\\a.csv","format":0}""").Ok);
        Assert.NotEmpty(new ExportPointsCsvParams(@"C:\a.csv", (PointCsvFormat)99).Validate());
        Assert.Empty(new ExportPointsCsvParams(@"C:\a.csv", PointCsvFormat.Penzd).Validate());
    }

    [Fact]
    public void Contour_bound_rejects_inverted_and_extreme_ranges()
    {
        Assert.False(SurveyRules.ContourCountOk(10, 5, 1));
        Assert.False(SurveyRules.ContourCountOk(double.MaxValue, double.MinValue, 1));
        Assert.False(SurveyRules.ContourCountOk(double.MinValue, double.MaxValue, 1)); // range overflows to infinity
        Assert.True(SurveyRules.ContourCountOk(0, 0, 1e-300));
    }

    [Fact]
    public void Existing_style_intervals_match_within_tolerance()
    {
        Assert.True(SurveyRules.IntervalsMatch(0.5, 2.5, 0.5, 2.5));
        Assert.True(SurveyRules.IntervalsMatch(0.5, 2.5, 0.5 * (1 + 1e-9), 2.5));
        Assert.False(SurveyRules.IntervalsMatch(0.5, 5, 0.5, 2.5));
        Assert.False(SurveyRules.IntervalsMatch(1, 2.5, 0.5, 2.5));
    }

    [Fact]
    public void Contour_plan_for_reused_style_warns_and_counts_one()
    {
        var plan = SurveyRules.ContourPlan("EG", 0.5, 2.5, "m", "AIUTOCAD EG 0.5-2.5 m", "Old", reuse: true);
        Assert.Equal(1, plan.ObjectCount);
        Assert.Equal([ActionPlanKeys.StyleUnchanged, ActionPlanKeys.StyleReused], plan.Warnings.Select(w => w.Key).ToArray());
        Assert.Equal(["AIUTOCAD EG 0.5-2.5 m"], plan.Warnings[1].Args);
    }

    // --- name lookup ---
    [Fact]
    public void Resolve_matches_ignoring_case_and_lists_names_when_missing()
    {
        (string, int)[] items = [("EG", 1), ("Design", 2)];
        Assert.Null(SurveyRules.Resolve(items, "eg", "Surface", out var v));
        Assert.Equal(1, v);
        var err = SurveyRules.Resolve(items, "FG", "Surface", out _);
        Assert.Contains("'Design', 'EG'", err);
        Assert.Contains("ambiguous", SurveyRules.Resolve([("A", 1), ("a", 2)], "A", "Surface", out _));
        Assert.Contains("none", SurveyRules.Resolve(Array.Empty<(string, int)>(), "A", "Surface", out _));
    }

    [Fact]
    public void Resolve_lists_at_most_20_names()
    {
        var items = Enumerable.Range(1, 25).Select(i => ($"S{i:00}", i)).ToList();
        var err = SurveyRules.Resolve(items, "X", "Surface", out _)!;
        Assert.Contains("(and 5 more)", err);
        Assert.Contains("'S20'", err);
        Assert.DoesNotContain("'S21'", err);
        Assert.True(SurveyRules.NameTaken(["EG"], "eg"));
        Assert.False(SurveyRules.NameTaken(["EG"], "FG"));
    }
}
