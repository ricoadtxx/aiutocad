using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Aiutocad.Core.Tests;

public class AskUserTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // --- NumberText ---
    [Theory]
    [InlineData("2,5", 2.5)]
    [InlineData("2.5", 2.5)]
    [InlineData("-3", -3)]
    [InlineData("+4", 4)]
    [InlineData(" 7 ", 7)]
    [InlineData("1,234", 1.234)]
    [InlineData("0,5", 0.5)]
    public void NumberText_accepts(string s, double expected)
    {
        Assert.True(NumberText.TryParse(s, out var v, out var err), err);
        Assert.Equal(expected, v);
    }

    [Theory]
    [InlineData("1.234,5")]
    [InlineData("1,234,567")]
    [InlineData("1 234")]
    [InlineData("1'234")]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1e5")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData(",5")]
    [InlineData(".5")]
    [InlineData("5,")]
    [InlineData("--5")]
    [InlineData("١٢")]
    public void NumberText_rejects(string s)
    {
        Assert.False(NumberText.TryParse(s, out _, out var err));
        Assert.False(string.IsNullOrEmpty(err));
    }

    [Fact]
    public void NumberText_rejects_overflow()
    {
        Assert.False(NumberText.TryParse(new string('9', 400), out _, out _));
    }

    // --- Units ---
    [Theory]
    [InlineData("mm", "mm", Quantity.Length)]
    [InlineData("CM", "cm", Quantity.Length)]
    [InlineData("m", "m", Quantity.Length)]
    [InlineData("km", "km", Quantity.Length)]
    [InlineData("m2", "m2", Quantity.Area)]
    [InlineData("m²", "m2", Quantity.Area)]
    [InlineData("ha", "ha", Quantity.Area)]
    [InlineData("km2", "km2", Quantity.Area)]
    [InlineData("km²", "km2", Quantity.Area)]
    [InlineData("m3", "m3", Quantity.Volume)]
    [InlineData("m³", "m3", Quantity.Volume)]
    [InlineData("l", "l", Quantity.Volume)]
    [InlineData("Liter", "l", Quantity.Volume)]
    [InlineData("litre", "l", Quantity.Volume)]
    [InlineData("deg", "deg", Quantity.Angle)]
    [InlineData("°", "deg", Quantity.Angle)]
    [InlineData("derajat", "deg", Quantity.Angle)]
    [InlineData("degree", "deg", Quantity.Angle)]
    [InlineData("degrees", "deg", Quantity.Angle)]
    [InlineData("rad", "rad", Quantity.Angle)]
    [InlineData("grad", "grad", Quantity.Angle)]
    [InlineData("gon", "grad", Quantity.Angle)]
    public void Units_spellings(string s, string symbol, Quantity q)
    {
        Assert.True(Units.TryParse(s, out var u));
        Assert.Equal(new ParsedUnit(symbol, q), u);
    }

    [Theory]
    [InlineData("ft")]
    [InlineData("feet")]
    [InlineData("foot")]
    [InlineData("'")]
    [InlineData("in")]
    [InlineData("inch")]
    [InlineData("\"")]
    [InlineData("yd")]
    [InlineData("mi")]
    [InlineData("acre")]
    [InlineData("ac")]
    [InlineData("ft2")]
    [InlineData("ft3")]
    [InlineData("usft")]
    [InlineData("us survey foot")]
    public void Units_imperial_has_specific_error(string s)
    {
        Assert.False(Units.TryParse(s, out _));
        Assert.False(Units.TryResolve(s, Quantity.Length, out _, out var err));
        Assert.Contains("Imperial", err);
    }

    [Fact]
    public void Units_unknown_error_and_length_for_elevation()
    {
        Assert.False(Units.TryResolve("furlong", Quantity.Length, out _, out var err));
        Assert.Contains("Unknown unit", err);
        Assert.True(Units.TryResolve("cm", Quantity.Elevation, out var c, out _));
        Assert.Equal("cm", c);
    }

    // --- QuantityText ---
    [Theory]
    [InlineData("2,5 m", Quantity.Length, 2.5, "m")]
    [InlineData("2.5m", Quantity.Length, 2.5, "m")]
    [InlineData("30°", Quantity.Angle, 30, "deg")]
    [InlineData("30 deg", Quantity.Angle, 30, "deg")]
    [InlineData("-1,5 M", Quantity.Elevation, -1.5, "m")]
    [InlineData("12", Quantity.Dimensionless, 12, null)]
    public void QuantityText_ok(string s, Quantity q, double v, string? unit)
    {
        Assert.True(QuantityText.TryParse(s, q, false, out var a, out var err), err);
        Assert.Equal(new NumberAnswer(v, unit), a);
    }

    [Theory]
    [InlineData("10", Quantity.Length, false, "required")]
    [InlineData("10 m", Quantity.Dimensionless, false, "must not have a unit")]
    [InlineData("3 ha", Quantity.Length, false, "not a length")]
    [InlineData("5 ft", Quantity.Length, false, "Imperial")]
    [InlineData("2,5", Quantity.Dimensionless, true, "whole number")]
    [InlineData("2,5 m", Quantity.Length, false, null)]
    [InlineData("1 234 m", Quantity.Length, false, "Not a valid number")]
    [InlineData("m", Quantity.Length, false, "Enter a number")]
    public void QuantityText_errors(string s, Quantity q, bool integer, string? contains)
    {
        var ok = QuantityText.TryParse(s, q, integer, out _, out var err);
        if (contains is null)
        {
            Assert.True(ok, err);
            return;
        }
        Assert.False(ok);
        Assert.Contains(contains, err, StringComparison.OrdinalIgnoreCase);
    }

    // --- Params.Validate ---
    private static Question Num(string id = "h", Quantity? q = Quantity.Length) =>
        new(id, "Height?", QuestionType.Number, Quantity: q);

    private static Question Ch(string id = "c", params string[] opts) =>
        new(id, "Which?", QuestionType.Choice, Options: opts.Length == 0 ? ["a", "b"] : opts);

    private static AskUserParams P(params Question[] qs) => new(qs);

    private static string[] Paths(AskUserParams p) => p.Validate().Select(e => e.Path).ToArray();

    [Fact]
    public void Validate_good_params()
    {
        var p = P(Num(), Ch(), new Question("t", "Name?", QuestionType.Text), new Question("y", "Sure?", QuestionType.Confirm));
        Assert.Empty(p.Validate());
    }

    [Fact]
    public void Validate_question_count()
    {
        Assert.Equal(["$.questions"], Paths(P()));
        Assert.Equal(["$.questions"], Paths(P(Num("a"), Num("b"), Num("c"), Num("d"), Num("e"))));
        Assert.Empty(P(Num("a"), Num("b"), Num("c"), Num("d")).Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Abc")]
    [InlineData("1a")]
    [InlineData("a-b")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Validate_bad_ids(string id)
    {
        Assert.Equal(["$.questions[0].id"], Paths(P(Num(id))));
    }

    [Fact]
    public void Validate_duplicate_ids_and_blank_prompt()
    {
        Assert.Equal(["$.questions[1].id"], Paths(P(Num("a"), Num("a"))));
        Assert.Equal(["$.questions[0].prompt"], Paths(P(new Question("a", " ", QuestionType.Text))));
    }

    [Fact]
    public void Validate_options_rules()
    {
        Assert.Equal(["$.questions[0].options"], Paths(P(new Question("c", "?", QuestionType.Choice))));
        Assert.Equal(["$.questions[0].options"], Paths(P(Ch("c", "a"))));
        Assert.Equal(["$.questions[0].options"], Paths(P(Ch("c", "a", "a"))));
        Assert.Equal(["$.questions[0].options"], Paths(P(Ch("c", "a", " "))));
        Assert.Equal(["$.questions[0].options"], Paths(P(Ch("c", "a", "b", "c", "d", "e", "f", "g", "h", "i"))));
        Assert.Equal(["$.questions[0].options"], Paths(P(new Question("c", "?", QuestionType.MultiChoice, Options: ["x"]))));
        Assert.Equal(["$.questions[0].options"], Paths(P(new Question("t", "?", QuestionType.Text, Options: ["a", "b"]))));
    }

    [Fact]
    public void Validate_number_rules()
    {
        Assert.Equal(["$.questions[0].quantity"], Paths(P(Num(q: null))));
        Assert.Equal(["$.questions[0]"], Paths(P(new Question("t", "?", QuestionType.Text, Quantity: Quantity.Length))));
        Assert.Equal(["$.questions[0]"], Paths(P(new Question("t", "?", QuestionType.Confirm, Min: 1))));
        Assert.Equal(["$.questions[0]"], Paths(P(new Question("t", "?", QuestionType.Text, Integer: true))));
        Assert.Equal(["$.questions[0].integer"], Paths(P(Num() with { Integer = true })));
        Assert.Equal(["$.questions[0].min"], Paths(P(Num() with { Min = 1 })));
        Assert.Equal(["$.questions[0].min"], Paths(P(Num() with { Max = 1 })));
        var d = Num(q: Quantity.Dimensionless);
        Assert.Empty(P(d with { Min = 1, Max = 5, Integer = true }).Validate());
        Assert.Equal(["$.questions[0].min"], Paths(P(d with { Min = 5, Max = 1 })));
        Assert.Equal(["$.questions[0].min"], Paths(P(d with { Min = double.NaN })));
        Assert.Equal(["$.questions[0].min"], Paths(P(d with { Max = double.PositiveInfinity })));
    }

    // --- Definition / schema ---
    [Fact]
    public void Definition_schema()
    {
        var d = AskUserTool.Definition;
        Assert.Equal("ask_user", d.Name);
        Assert.False(d.Writes);
        Assert.Equal(ToolCategory.Util, d.Category);
        var s = (JsonObject)d.ParametersSchema;
        var q = (JsonObject)s["properties"]!["questions"]!;
        Assert.Equal("array", q["type"]!.GetValue<string>());
        Assert.Equal(1, q["minItems"]!.GetValue<int>());
        Assert.Equal(4, q["maxItems"]!.GetValue<int>());
        var json = s.ToJsonString();
        Assert.Contains("multi_choice", json);
        Assert.Contains("dimensionless", json);
        Assert.DoesNotContain("MultiChoice", json);
        Assert.Contains("pick_in_drawing", json);
        Assert.Contains("min", d.Description);
    }

    [Fact]
    public void Parse_realistic_call()
    {
        var r = ToolCall.Parse(AskUserTool.Definition, J("""
            {"questions":[
              {"id":"height","prompt":"Tinggi dinding?","type":"number","quantity":"length"},
              {"id":"layer","prompt":"Layer?","type":"choice","options":["WALL","SITE"]},
              {"id":"floors","prompt":"Jumlah lantai?","type":"number","quantity":"dimensionless","integer":true,"min":1,"max":10}
            ]}
            """));
        Assert.True(r.Ok, string.Join("; ", r.Errors.Select(e => e.Message)));
        var p = (AskUserParams)r.Parameters!;
        Assert.Equal(3, p.Questions.Count);
        Assert.Equal(Quantity.Length, p.Questions[0].Quantity);
        Assert.Equal(QuestionType.Choice, p.Questions[1].Type);
    }

    [Fact]
    public void Parse_accepts_pick_in_drawing_and_rejects_bad_calls()
    {
        var pick = J("""{"questions":[{"id":"p","prompt":"Pick","type":"pick_in_drawing"}]}""");
        Assert.True(ToolCall.Parse(AskUserTool.Definition, pick).Ok);
        var reg = new ToolRegistry();
        reg.Add(AskUserTool.Definition);
        Assert.True(reg.Parse("ask_user", pick).Ok);
        var five = J("""{"questions":[{"id":"a","prompt":"p","type":"text"},{"id":"b","prompt":"p","type":"text"},{"id":"c","prompt":"p","type":"text"},{"id":"d","prompt":"p","type":"text"},{"id":"e","prompt":"p","type":"text"}]}""");
        Assert.False(reg.Parse("ask_user", five).Ok);
    }

    // --- Answers ---
    private static AskUserParams Full() => P(
        Num("h"),
        new Question("n", "Count?", QuestionType.Number, Quantity: Quantity.Dimensionless, Min: 1, Max: 10),
        Ch("c", "a", "b"),
        new Question("m", "Many?", QuestionType.MultiChoice, Options: ["x", "y"]),
        new Question("t", "Text?", QuestionType.Text),
        new Question("y", "Sure?", QuestionType.Confirm));

    private static Dictionary<string, Answer> Good() => new()
    {
        ["h"] = new NumberAnswer(2.5, "m"),
        ["n"] = new NumberAnswer(3, null),
        ["c"] = new ChoiceAnswer("a"),
        ["m"] = new MultiChoiceAnswer(["x", "y"]),
        ["t"] = new TextAnswer("hello"),
        ["y"] = new ConfirmAnswer(true),
    };

    [Fact]
    public void Answers_ToResult_exact_shape()
    {
        var r = AskUserAnswers.ToResult(Full(), Good());
        Assert.True(r.Ok);
        Assert.Equal(
            """{"ok":true,"data":{"answers":{"h":{"value":2.5,"unit":"m"},"n":{"value":3},"c":"a","m":["x","y"],"t":"hello","y":true}}}""",
            r.ToJson());
    }

    [Fact]
    public void Answers_unit_spelling_is_canonicalized()
    {
        var a = Good();
        a["h"] = new NumberAnswer(2.5, "M");
        Assert.Contains("\"unit\":\"m\"", AskUserAnswers.ToResult(Full(), a).ToJson());
    }

    private static string[] Bad(Action<Dictionary<string, Answer>> mutate)
    {
        var a = Good();
        mutate(a);
        return AskUserAnswers.Validate(Full(), a).Select(e => e.Path).ToArray();
    }

    [Fact]
    public void Answers_rejects()
    {
        Assert.Equal(["$.answers.t"], Bad(a => a.Remove("t")));
        Assert.Equal(["$.answers.zz"], Bad(a => a["zz"] = new TextAnswer("x")));
        Assert.Equal(["$.answers.t"], Bad(a => a["t"] = new ConfirmAnswer(true)));
        Assert.Equal(["$.answers.t"], Bad(a => a["t"] = new TextAnswer("  ")));
        Assert.Equal(["$.answers.c"], Bad(a => a["c"] = new ChoiceAnswer("")));
        Assert.Equal(["$.answers.m"], Bad(a => a["m"] = new MultiChoiceAnswer([])));
        Assert.Equal(["$.answers.m"], Bad(a => a["m"] = new MultiChoiceAnswer(["x", "x"])));
        Assert.Equal(["$.answers.m"], Bad(a => a["m"] = new MultiChoiceAnswer(["x", " "])));
        Assert.Equal(["$.answers.h"], Bad(a => a["h"] = new NumberAnswer(2.5, null)));
        Assert.Equal(["$.answers.h"], Bad(a => a["h"] = new NumberAnswer(2.5, "ft")));
        Assert.Equal(["$.answers.h"], Bad(a => a["h"] = new NumberAnswer(2.5, "ha")));
        Assert.Equal(["$.answers.h"], Bad(a => a["h"] = new NumberAnswer(double.NaN, "m")));
        Assert.Equal(["$.answers.n"], Bad(a => a["n"] = new NumberAnswer(3, "m")));
        Assert.Equal(["$.answers.n"], Bad(a => a["n"] = new NumberAnswer(0, null)));
        Assert.Equal(["$.answers.n"], Bad(a => a["n"] = new NumberAnswer(11, null)));
        Assert.Empty(Bad(a => a["n"] = new NumberAnswer(10, null)));
    }

    [Fact]
    public void Answers_failure_result_and_integer()
    {
        var a = Good();
        a.Remove("t");
        var r = AskUserAnswers.ToResult(Full(), a);
        Assert.False(r.Ok);
        var q = P(new Question("i", "?", QuestionType.Number, Quantity: Quantity.Dimensionless, Integer: true));
        Assert.Single(AskUserAnswers.Validate(q, new Dictionary<string, Answer> { ["i"] = new NumberAnswer(2.5, null) }));
    }

    [Fact]
    public void Answers_free_text_choice_and_change_then_revalidate()
    {
        var a = Good();
        a["c"] = new ChoiceAnswer("something else");
        Assert.Empty(AskUserAnswers.Validate(Full(), a));
        a["h"] = new NumberAnswer(2.5, null);
        Assert.Single(AskUserAnswers.Validate(Full(), a));
        a["h"] = new NumberAnswer(250, "cm");
        Assert.Empty(AskUserAnswers.Validate(Full(), a));
    }

    // --- properties ---
    [Property]
    public void NumberText_never_throws_and_value_is_finite(string? s)
    {
        if (NumberText.TryParse(s, out var v, out var err))
        {
            Assert.True(double.IsFinite(v));
            Assert.Null(err);
        }
        else
        {
            Assert.False(string.IsNullOrEmpty(err));
        }
    }

    [Property]
    public void NumberText_dot_and_comma_agree(NonNegativeInt whole, NonNegativeInt frac, bool neg)
    {
        var sign = neg ? "-" : "";
        var w = whole.Item.ToString(CultureInfo.InvariantCulture);
        var f = frac.Item.ToString(CultureInfo.InvariantCulture);
        Assert.True(NumberText.TryParse($"{sign}{w}.{f}", out var a, out _));
        Assert.True(NumberText.TryParse($"{sign}{w},{f}", out var b, out _));
        Assert.Equal(a, b);
        Assert.Equal(double.Parse($"{sign}{w}.{f}", CultureInfo.InvariantCulture), a);
    }

    [Fact]
    public void Answers_number_without_quantity_fails_not_throws()
    {
        var q = new AskUserParams([new Question("x", "Count?", QuestionType.Number)]);
        var r = AskUserAnswers.ToResult(q, new Dictionary<string, Answer> { ["x"] = new NumberAnswer(1, null) });
        Assert.False(r.Ok);
    }

    [Fact]
    public void Answers_null_inputs_fail_not_throw()
    {
        var empty = new Dictionary<string, Answer>();
        Assert.False(AskUserAnswers.ToResult(null!, empty).Ok);
        Assert.False(AskUserAnswers.ToResult(new AskUserParams(null!), empty).Ok);
        Assert.False(AskUserAnswers.ToResult(Full(), null!).Ok);
        var withNullItem = new AskUserParams([null!]);
        Assert.False(AskUserAnswers.ToResult(withNullItem, empty).Ok);
        var nullId = new AskUserParams([new Question(null!, "p", QuestionType.Text)]);
        Assert.False(AskUserAnswers.ToResult(nullId, empty).Ok);
        Assert.NotEmpty(AskUserAnswers.Validate(null!, empty));
    }

    private static readonly string?[] Texts = [null, "", " ", "a", "b", "x", "y", "free text"];
    private static readonly string?[] Units_ = [null, "", "m", "M", "cm", "ha", "deg", "ft", "zz"];
    private static readonly double[] Nums = [0, 1, 2.5, 5, 11, -1, double.NaN, double.PositiveInfinity];

    [Property]
    public void ToResult_matches_Validate_for_random_answers(int seed)
    {
        var rnd = new Random(seed);
        T Pick<T>(T[] a) => a[rnd.Next(a.Length)];
        var q = Full();
        var d = new Dictionary<string, Answer>();
        if (rnd.Next(2) == 0)
        {
            // Mostly-valid set so the success path is exercised; later edits may still break it.
            d = Good();
            if (rnd.Next(4) == 0)
            {
                d["h"] = new NumberAnswer(Pick(Nums), Pick(Units_));
            }
        }
        foreach (var question in d.Count > 0 ? [] : q.Questions)
        {
            if (rnd.Next(10) == 0)
            {
                continue; // missing
            }
            if (rnd.Next(10) == 0)
            {
                d[question.Id] = null!;
                continue;
            }
            var wrongKind = rnd.Next(8) == 0;
            var kind = wrongKind ? (QuestionType)rnd.Next(6) : question.Type;
            d[question.Id] = kind switch
            {
                QuestionType.Choice => new ChoiceAnswer(Pick(Texts)!),
                QuestionType.MultiChoice => new MultiChoiceAnswer(Enumerable.Range(0, rnd.Next(4)).Select(_ => Pick(Texts)!).ToArray()),
                QuestionType.Number => new NumberAnswer(Pick(Nums), Pick(Units_)),
                QuestionType.Text => new TextAnswer(Pick(Texts)!),
                QuestionType.PickInDrawing => new PointAnswer(Pick(Nums), Pick(Nums)),
                _ => new ConfirmAnswer(rnd.Next(2) == 0),
            };
        }
        if (rnd.Next(5) == 0)
        {
            d["extra"] = new TextAnswer("x");
        }
        var errors = AskUserAnswers.Validate(q, d);
        var r = AskUserAnswers.ToResult(q, d);
        Assert.Equal(errors.Count == 0, r.Ok);
        if (r.Ok)
        {
            var answers = (JsonObject)r.Data!["answers"]!;
            Assert.Equal(q.Questions.Select(x => x.Id).Order(), answers.Select(x => x.Key).Order());
        }
    }

    // --- PointText / pick_in_drawing ---
    private static readonly AskUserParams Pt = new([new Question("p", "Where?", QuestionType.PickInDrawing)]);

    [Theory]
    [InlineData("1, 2", 1, 2)]
    [InlineData("1 2", 1, 2)]
    [InlineData("  -1.5 ,  +2.25 ", -1.5, 2.25)]
    [InlineData("500000.5\t9200000", 500000.5, 9200000)]
    public void PointText_accepts(string s, double x, double y)
    {
        Assert.True(PointText.TryParse(s, out var p));
        Assert.Equal(new PointAnswer(x, y), p);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1,5")]
    [InlineData("1,5 2,5")]
    [InlineData("1, 2, 3")]
    [InlineData("1;2")]
    [InlineData("1e3 2")]
    [InlineData("NaN 1")]
    [InlineData("a b")]
    public void PointText_rejects(string s) => Assert.False(PointText.TryParse(s, out _));

    [Fact]
    public void PointText_rejects_overflow_to_infinity() => Assert.False(PointText.TryParse(new string('9', 400) + ", 0", out _));

    [Property]
    public void PointText_round_trip_and_limit(int a, int b, int scale)
    {
        // Covers values inside and outside the limit, with decimals.
        var k = Math.Pow(10, -Math.Abs(scale % 9));
        var (x, y) = (a * k, b * k);
        Assert.True(PointText.TryParse(PointText.Format(x, y), out var p));
        Assert.InRange(p.X - x, -1e-8, 1e-8);
        Assert.InRange(p.Y - y, -1e-8, 1e-8);
        var inside = Math.Abs(p.X) <= DrawRules.MaxCoordinate && Math.Abs(p.Y) <= DrawRules.MaxCoordinate;
        Assert.Equal(inside, AskUserAnswers.Validate(Pt, new Dictionary<string, Answer> { ["p"] = p }).Count == 0);
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(10000001, 0)]
    [InlineData(0, -10000001)]
    public void Point_answer_out_of_range_rejected(double x, double y) =>
        Assert.False(AskUserAnswers.ToResult(Pt, new Dictionary<string, Answer> { ["p"] = new PointAnswer(x, y) }).Ok);

    [Fact]
    public void Point_answer_result_is_xy_array()
    {
        var r = AskUserAnswers.ToResult(Pt, new Dictionary<string, Answer> { ["p"] = new PointAnswer(1.5, -2) });
        Assert.Equal("""{"answers":{"p":[1.5,-2]}}""", r.Data!.ToJsonString());
    }
}
