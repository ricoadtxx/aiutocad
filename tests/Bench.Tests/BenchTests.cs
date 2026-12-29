using System.Runtime.CompilerServices;
using System.Text.Json;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Llm;

namespace Aiutocad.Bench.Tests;

public class ScoringTests
{
    private static readonly Aiutocad.Core.Tools.ToolRegistry Reg = Runner.ProductRegistry();

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static SuiteCase Case(string tools, string? args = null, bool noTool = false) =>
        new("t", "en", "p", new Expect(noTool ? null : tools.Split(',').ToList(), args is null ? null : J(args), noTool));

    private static CaseResult Score(SuiteCase c, string? name, string args = "{}") =>
        Scoring.Score(Reg, c, 1, name is null ? [] : [new LlmToolCall(name, J(args))], 5);

    [Fact]
    public void Tool_in_list_passes_other_fails()
    {
        var c = Case("list_layers,count_objects");
        Assert.True(Score(c, "count_objects").Pass);
        var bad = Score(c, "get_drawing_info");
        Assert.False(bad.ToolOk);
        Assert.False(bad.Pass);
        Assert.False(Score(c, null).Pass);
    }

    [Fact]
    public void No_tool_passes_only_without_call()
    {
        var c = Case("", noTool: true);
        var ok = Score(c, null);
        Assert.True(ok.Pass);
        Assert.Null(ok.ArgsValid);
        Assert.False(Score(c, "list_layers").Pass);
    }

    [Fact]
    public void No_tool_with_tools_accepts_text_or_a_listed_read_first()
    {
        var c = new SuiteCase("t", "en", "p", new Expect(["get_drawing_info"], null, NoTool: true));
        Assert.True(Score(c, null).Pass);
        Assert.True(Score(c, "get_drawing_info").Pass);
        Assert.False(Score(c, "list_layers").Pass);
        Assert.False(Score(c, "draw_line").Pass); // invented tool name
    }

    [Fact]
    public void Huge_numbers_compare_without_throwing()
    {
        Assert.True(Scoring.IsSubset(J("1e30"), J("1e30")));
        Assert.False(Scoring.IsSubset(J("1e30"), J("2e30")));
        Assert.True(Scoring.IsSubset(J("2.50"), J("2.5")));
    }

    [Fact]
    public void Args_subset_ignores_case_and_allows_extra()
    {
        var c = Case("count_objects", """{"layer":"road"}""");
        Assert.True(Score(c, "count_objects", """{"layer":"ROAD","object_type":"LINE"}""").Pass);
        var miss = Score(c, "count_objects", """{"object_type":"LINE"}""");
        Assert.False(miss.Pass);
        Assert.True(miss.ArgsValid);
        Assert.False(miss.ArgsOkOrNull);
        Assert.False(Score(c, "count_objects", """{"layer":"other"}""").Pass);
    }

    [Fact]
    public void Args_apply_to_the_target_tool_only()
    {
        var c = Case("get_surface_stats,list_civil_objects", """{"surface":"EG"}""");
        Assert.True(Score(c, "get_surface_stats", """{"surface":"eg"}""").Pass);
        Assert.False(Score(c, "get_surface_stats", """{"surface":"FG"}""").Pass);
        var readFirst = Score(c, "list_civil_objects");
        Assert.True(readFirst.Pass);
        Assert.Null(readFirst.ArgsOkOrNull);
        Assert.False(Score(c, "get_drawing_info").Pass);
    }

    [Fact]
    public void Numbers_compare_exactly()
    {
        Assert.True(Scoring.IsSubset(J("""{"n":1.5}"""), J("""{"n":1.50}""")));
        Assert.False(Scoring.IsSubset(J("""{"n":1.5}"""), J("""{"n":1.6}""")));
    }

    [Fact]
    public void Invalid_args_fail_even_when_tool_matches()
    {
        var r = Score(Case("count_objects"), "count_objects", """{"bogus":1}""");
        Assert.True(r.ToolOk);
        Assert.False(r.ArgsValid);
        Assert.False(r.Pass);
    }

    [Fact]
    public void First_call_only_is_scored()
    {
        var c = Case("list_layers");
        var r = Scoring.Score(Reg, c, 1, [new LlmToolCall("list_layers", J("{}")), new LlmToolCall("nope", J("{}"))], 1);
        Assert.True(r.Pass);
    }
}

public class SuiteTests
{
    private static string V01 => Path.Combine(AppContext.BaseDirectory, "suites", "v01.json");

    [Fact]
    public void V01_loads_and_only_names_real_tools()
    {
        var cases = Suite.Load(V01);
        Assert.True(cases.Count >= 25);
        var known = QueryTools.All.Select(t => t.Name).Append(AskUserTool.Definition.Name).ToHashSet();
        foreach (var c in cases)
        {
            Assert.All(c.Expect.Tools ?? [], t => Assert.Contains(t, known));
        }
        Assert.Equal(cases.Count, cases.Select(c => c.Id).Distinct().Count());
        Assert.All(cases, c => Assert.Contains(c.Lang, new[] { "id", "en" }));
    }

    [Theory]
    [InlineData("v02")]
    [InlineData("v03")]
    [InlineData("v04")]
    public void Suite_names_only_product_tools_and_args_they_accept(string name)
    {
        var cases = Suite.Load(Path.Combine(AppContext.BaseDirectory, "suites", name + ".json"));
        var tools = Runner.ProductRegistry().All.ToDictionary(t => t.Name);
        foreach (var c in cases)
        {
            Assert.All(c.Expect.Tools ?? [], t => Assert.True(tools.ContainsKey(t), $"{c.Id}: unknown tool {t}"));
            if (c.Expect.Args is { } args)
            {
                // args are checked against tools[0]; a misspelled key would make the case impossible to pass
                var props = tools[c.Expect.Tools![0]].ParametersSchema["properties"]!.AsObject();
                Assert.All(args.EnumerateObject().Select(a => a.Name), k => Assert.True(props.ContainsKey(k), $"{c.Id}: {k} is not a parameter"));
            }
        }
        Assert.Equal(cases.Count, cases.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Duplicate_id_and_bad_lang_are_rejected()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var dup = Path.Combine(dir.FullName, "a.json");
            File.WriteAllText(dup, """[{"id":"x","lang":"id","prompt":"p","expect":{"no_tool":true}},{"id":"x","lang":"id","prompt":"p","expect":{"no_tool":true}}]""");
            Assert.Throws<InvalidDataException>(() => Suite.Load(dup));
            var lang = Path.Combine(dir.FullName, "b.json");
            File.WriteAllText(lang, """[{"id":"x","lang":"fr","prompt":"p","expect":{"no_tool":true}}]""");
            Assert.Throws<InvalidDataException>(() => Suite.Load(lang));
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public void Report_file_name_is_sanitised()
    {
        Assert.Equal("2026-12-16-qwen3-14b-v01-r3.md", Report.FileName(new DateOnly(2026, 12, 16), "qwen3:14b", "v01", 3));
        Assert.Equal("2026-12-16-hf.co-a-b-q4-v01-r1.md", Report.FileName(new DateOnly(2026, 12, 16), "hf.co/a/b:q4", "v01", 1));
    }
}

public class RunnerTests
{
    private sealed class Fake : ILlmProvider
    {
        public ChatRequest? Last;
        public List<ChatRequest> All { get; } = [];

        public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<ModelInfo> GetModelInfoAsync(string model, CancellationToken ct) => throw new NotSupportedException();

        public async IAsyncEnumerable<ChatEvent> ChatStreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            Last = request;
            All.Add(request);
            if (request.Messages[1].Content == "boom")
            {
                throw new LlmException(LlmErrorKind.ServerError, "kaput");
            }
            if (request.Messages[1].Content == "layers")
            {
                yield return new ToolCallsReceived([new LlmToolCall("list_layers", JsonDocument.Parse("{}").RootElement.Clone())]);
            }
            yield return new ChatDone("stop", null, null, null, null);
        }
    }

    [Fact]
    public async Task End_to_end_writes_report_and_survives_llm_error()
    {
        var cases = new List<SuiteCase>
        {
            new("a", "id", "layers", new Expect(["list_layers"])),
            new("b", "en", "boom", new Expect(["list_layers"])),
            new("c", "en", "hello", new Expect(NoTool: true)),
        };
        var fake = new Fake();
        var results = await Runner.RunAsync(fake, Runner.ProductRegistry(), "m:1", cases, 2, null, CancellationToken.None);
        Assert.Equal(6, results.Count);
        Assert.Equal(4, results.Count(r => r.Pass));
        Assert.Contains(results, r => r.Error?.StartsWith("ServerError", StringComparison.Ordinal) == true);
        Assert.Equal(SystemPrompt.Text, fake.Last!.Messages[0].Content);
        Assert.Equal(16, fake.Last.Tools.Count); // ask_user + 4 query + 6 survey + 5 draw, same as the Host registry
        Assert.Equal(1 + 6, fake.All.Count); // one unscored warm-up, then 3 cases x 2 runs
        Assert.All(fake.All, r => Assert.Equal([ChatRole.System, ChatRole.User], r.Messages.Select(m => m.Role)));
        Assert.All(fake.All, r => Assert.Equal(SystemPrompt.Text, r.Messages[0].Content));

        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Report.Write(Path.Combine(dir.FullName, "out"), new DateOnly(2026, 12, 16), "m:1", "v01", 2, 8192, results);
            Assert.EndsWith("2026-12-16-m-1-v01-r2.md", path, StringComparison.Ordinal);
            var again = Report.Write(Path.Combine(dir.FullName, "out"), new DateOnly(2026, 12, 16), "m:1", "v01", 2, 8192, results);
            Assert.EndsWith("2026-12-16-m-1-v01-r2-2.md", again, StringComparison.Ordinal); // earlier result kept
            var text = File.ReadAllText(path);
            Assert.Contains("Overall: 66.7%", text, StringComparison.Ordinal);
            Assert.Contains("| b | 1 |", text, StringComparison.Ordinal);
        }
        finally
        {
            dir.Delete(true);
        }
    }
}
