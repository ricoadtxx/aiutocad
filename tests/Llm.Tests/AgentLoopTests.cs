using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Aiutocad.Core.Tools;
using FsCheck.Xunit;

namespace Aiutocad.Llm.Tests;

internal delegate IAsyncEnumerable<ChatEvent> Round(CancellationToken ct);

internal sealed class ScriptedProvider(params Round[] rounds) : ILlmProvider
{
    private readonly Queue<Round> _rounds = new(rounds);

    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];
    public List<ChatRequest> Raw { get; } = [];

    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) => throw new NotSupportedException();

    public Task<ModelInfo> GetModelInfoAsync(string model, CancellationToken ct) => throw new NotSupportedException();

    public IAsyncEnumerable<ChatEvent> ChatStreamAsync(ChatRequest request, CancellationToken ct)
    {
        Raw.Add(request);
        Requests.Add(request.Messages.ToList());
        // Script exhausted: plain answer, so loops always end.
        return (_rounds.Count > 0 ? _rounds.Dequeue() : AgentTestKit.Say("done"))(ct);
    }
}

internal sealed class FakeExecutor(Func<ToolDefinition, object, CancellationToken, Task<ToolOutcome>> run) : IToolExecutor
{
    public List<object> Calls { get; } = [];

    public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct)
    {
        Calls.Add(parameters);
        return run(tool, parameters, ct);
    }
}

internal static class AgentTestKit
{
    public static readonly ToolRegistry Registry = MakeRegistry();

    private static ToolRegistry MakeRegistry()
    {
        var r = new ToolRegistry();
        r.Add(ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true));
        return r;
    }

    public static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    public static LlmToolCall Valid(string layer = "A") => new("draw_circle", Args($$"""{"layer_name":"{{layer}}","radius":5}"""));

    public static LlmToolCall Invalid() => new("draw_circle", Args("""{"layer_name":"A","radius":"abc"}"""));

    public static LlmToolCall Unknown() => new("no_such_tool", Args("{}"));

    public static Round Say(string text) => Events(new ContentDelta(text), new ChatDone("stop", null, null, null, null));

    public static Round Calls(params LlmToolCall[] calls) => Events(new ToolCallsReceived(calls));

    public static Round Events(params ChatEvent[] events) => ct => Emit(events, ct);

    private static async IAsyncEnumerable<ChatEvent> Emit(ChatEvent[] events, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var e in events)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return e;
        }
    }

    public static Task<ToolOutcome> Ok(string data = "1") =>
        Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(ToolResult.Success(System.Text.Json.Nodes.JsonNode.Parse(data))));

    public static Task<ToolOutcome> Fail() =>
        Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(ToolResult.Failure([new ToolError("$", "boom")])));

    public static Task<ToolOutcome> Cancel() => Task.FromResult<ToolOutcome>(new ToolOutcome.UserCancelled());

    public static async Task<List<AgentEvent>> Collect(IAsyncEnumerable<AgentEvent> s)
    {
        var l = new List<AgentEvent>();
        await foreach (var e in s)
        {
            l.Add(e);
        }
        return l;
    }

    /// <summary>Every assistant message with N calls is followed by exactly N tool messages with matching names.</summary>
    public static bool HistoryWellFormed(IReadOnlyList<ChatMessage> h)
    {
        for (var i = 0; i < h.Count; i++)
        {
            var calls = h[i].Role == ChatRole.Assistant ? h[i].ToolCalls : null;
            var n = calls?.Count ?? 0;
            for (var k = 0; k < n; k++)
            {
                if (i + 1 + k >= h.Count || h[i + 1 + k].Role != ChatRole.Tool || h[i + 1 + k].ToolName != calls![k].Name)
                {
                    return false;
                }
            }
            if (i + 1 + n < h.Count && h[i + 1 + n].Role == ChatRole.Tool)
            {
                return false;
            }
            i += n;
        }
        return h.Count == 0 || h[0].Role != ChatRole.Tool;
    }
}

public sealed class AgentLoopTests
{
    private static AgentOptions Opts(int retries = 2, int rounds = 10) => new("m", MaxInvalidRetries: retries, MaxRounds: rounds);

    private static AgentLoop Loop(ScriptedProvider p, FakeExecutor e, AgentOptions? o = null) =>
        new(p, AgentTestKit.Registry, e, o ?? Opts());

    private static FakeExecutor AlwaysOk() => new((_, _, _) => AgentTestKit.Ok());

    [Fact]
    public async Task PlainAnswer()
    {
        var p = new ScriptedProvider(AgentTestKit.Say("hi"));
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(h, "yo", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentEvent[] { new AgentContent("hi"), new AgentFinished(AgentStopReason.Completed) }, ev);
        Assert.Equal([ChatRole.User, ChatRole.Assistant], h.Select(m => m.Role));
        Assert.Equal("hi", h[1].Content);
        Assert.Null(h[1].ToolCalls);
        Assert.Equal("m", p.Raw[0].Model);
        Assert.Same(AgentTestKit.Registry.All, p.Raw[0].Tools);
    }

    [Fact]
    public async Task ThinkingIsForwardedNotStored()
    {
        var p = new ScriptedProvider(AgentTestKit.Events(new ThinkingDelta("hmm"), new ContentDelta("a"), new ContentDelta("b")));
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentThinking("hmm"), ev[0]);
        Assert.Equal("ab", h[1].Content);
    }

    [Fact]
    public async Task OneValidCall()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(h, "draw", TestContext.Current.CancellationToken));

        var started = Assert.IsType<ToolStarted>(ev[0]);
        Assert.Equal("draw_circle", started.Tool.Name);
        Assert.Equal(new CircleParams("A", 5), started.Parameters);
        var finished = Assert.IsType<ToolFinished>(ev[1]);
        Assert.True(finished.Result.Ok);
        Assert.Equal(new AgentFinished(AgentStopReason.Completed), ev[^1]);

        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant], h.Select(m => m.Role));
        Assert.Equal("draw_circle", h[2].ToolName);
        Assert.Equal(finished.Result.ToJson(), h[2].Content);
        // Round 2 = history (3) + a language reminder quoting the user's text; the reminder is never stored in history.
        Assert.Equal(4, p.Requests[1].Count);
        Assert.Equal(ChatRole.System, p.Requests[1][^1].Role);
        Assert.Contains("\"draw\"", p.Requests[1][^1].Content);
        Assert.Equal(ChatRole.User, p.Requests[0][^1].Role); // no reminder before any tool result
    }

    [Fact]
    public async Task LanguageReminderQuotesLongUserTextTruncated()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var text = new string('a', AgentLoop.ReminderQuoteChars + 50);
        await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(new List<ChatMessage>(), text, TestContext.Current.CancellationToken));

        var reminder = p.Requests[1][^1];
        Assert.Equal(ChatRole.System, reminder.Role);
        Assert.Contains("\"" + new string('a', AgentLoop.ReminderQuoteChars) + "\"", reminder.Content);
        Assert.DoesNotContain(new string('a', AgentLoop.ReminderQuoteChars + 1), reminder.Content);
    }
    [Fact]
    public async Task LanguageReminderQuotesTheEndAndEarlierTextForShortReplies()
    {
        // Long pasted English first, the Indonesian question last: the end is quoted.
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var pasted = new string('e', 300) + "\nkenapa ini error?";
        await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(new List<ChatMessage>(), pasted, TestContext.Current.CancellationToken));
        var reminder = p.Requests[1][^1].Content;
        Assert.Contains("kenapa ini error?", reminder);
        Assert.Contains("\\n", reminder); // newline escaped inside the JSON-encoded quote
        Assert.DoesNotContain("\n", reminder);

        // A short reply ("ok") also quotes the earlier user message, which carries the language.
        var history = new List<ChatMessage> { new(ChatRole.User, "tolong ukur luas semua objek di layer UJI-LUAS"), new(ChatRole.Assistant, "Lanjutkan?") };
        var q = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        await AgentTestKit.Collect(Loop(q, AlwaysOk()).RunAsync(history, "ok", TestContext.Current.CancellationToken));
        Assert.Contains("tolong ukur luas", q.Requests[1][^1].Content);
        Assert.DoesNotContain(history, m => m.Content.StartsWith("Tool results are in English", StringComparison.Ordinal));
    }
    [Fact]
    public async Task EarlierReadOnlyResultsAreRemovedOnANewTurn()
    {
        var reg = new ToolRegistry();
        reg.Add(ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true));
        reg.Add(ToolDefinition.Create<CircleParams>("read_circle", "Read a circle", ToolCategory.Query, writes: false));
        reg.Add(Aiutocad.Core.AskUser.AskUserTool.Definition);
        LlmToolCall Call(string name) => new(name, AgentTestKit.Args("{}"));
        var h = new List<ChatMessage>
        {
            new(ChatRole.User, "q1"),
            new(ChatRole.Assistant, "", [Call("read_circle"), Call("draw_circle"), Call("ask_user")]),
            new(ChatRole.Tool, "{\"area\":200}", ToolName: "read_circle"),
            new(ChatRole.Tool, "{\"drawn\":1}", ToolName: "draw_circle"),
            new(ChatRole.Tool, "{\"answer\":\"5 m\"}", ToolName: "ask_user"),
            new(ChatRole.Assistant, "a1"),
        };
        var read = new LlmToolCall("read_circle", AgentTestKit.Args("""{"layer_name":"A","radius":5}"""));
        var p = new ScriptedProvider(AgentTestKit.Calls(read), AgentTestKit.Say("ok"));
        await AgentTestKit.Collect(new AgentLoop(p, reg, AlwaysOk(), Opts()).RunAsync(h, "q2", TestContext.Current.CancellationToken));

        Assert.Equal(AgentLoop.StaleJson, h[2].Content); // drawing may have changed: read again
        Assert.Equal("{\"drawn\":1}", h[3].Content); // what was written stays
        Assert.Equal("{\"answer\":\"5 m\"}", h[4].Content); // what the user answered stays
        Assert.Equal(new ChatMessage(ChatRole.System, AgentLoop.StaleReminder), p.Requests[0][^1]);
        Assert.NotEqual(AgentLoop.StaleJson, h[^2].Content); // this turn's own result is kept
        Assert.DoesNotContain(p.Requests[1], m => m.Content == AgentLoop.StaleReminder);
        Assert.DoesNotContain(h, m => m.Content == AgentLoop.StaleReminder);
        Assert.True(AgentTestKit.HistoryWellFormed(h));

        // Next turn: this turn's result becomes stale too.
        var p2 = new ScriptedProvider(AgentTestKit.Say("ok"));
        await AgentTestKit.Collect(new AgentLoop(p2, reg, AlwaysOk(), Opts()).RunAsync(h, "q3", TestContext.Current.CancellationToken));
        Assert.Equal(AgentLoop.StaleJson, h[^4].Content);
        Assert.Equal(AgentLoop.StaleReminder, p2.Requests[0][^1].Content);

        // Nothing new to remove (only stale, written and answered results left): no reminder.
        var p3 = new ScriptedProvider(AgentTestKit.Say("ok"));
        await AgentTestKit.Collect(new AgentLoop(p3, reg, AlwaysOk(), Opts()).RunAsync(h, "q4", TestContext.Current.CancellationToken));
        Assert.Equal(ChatRole.User, p3.Requests[0][^1].Role);
    }

    [Fact]
    public async Task HugeToolResultIsReplacedByFailureForModel()
    {
        var huge = "\"" + new string('x', AgentLoop.MaxToolResultChars) + "\"";
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, new FakeExecutor((_, _, _) => AgentTestKit.Ok(huge))).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentFinished(AgentStopReason.Completed), ev[^1]);
        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant], h.Select(m => m.Role));
        Assert.True(h[2].Content.Length < AgentLoop.MaxToolResultChars);
        Assert.Contains("\"ok\":false", h[2].Content);
        Assert.Contains("too large to read", h[2].Content);
        Assert.Contains("draw_circle", h[2].Content);
        Assert.DoesNotContain("xxxx", h[2].Content);
    }

    [Fact]
    public async Task ToolResultAtLimitPassesUnchanged()
    {
        var overhead = ToolResult.Success(System.Text.Json.Nodes.JsonNode.Parse("\"\"")).ToJson().Length;
        var data = "\"" + new string('x', AgentLoop.MaxToolResultChars - overhead) + "\"";
        var result = ToolResult.Success(System.Text.Json.Nodes.JsonNode.Parse(data));
        Assert.Equal(AgentLoop.MaxToolResultChars, result.ToJson().Length);
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var h = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p, new FakeExecutor((_, _, _) => AgentTestKit.Ok(data))).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(result.ToJson(), h[2].Content);
    }

    [Fact]
    public void LayerBudgetIsBelowToolResultGuard() =>
        Assert.True(AgentLoop.MaxToolResultChars > Aiutocad.Core.Tools.Query.QueryShaping.MaxResultChars);

    private static string Big(int n) => "\"" + new string('y', n) + "\"";

    [Fact]
    public async Task OlderToolResultCompactedWhenHistoryTooLarge()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A")), AgentTestKit.Calls(AgentTestKit.Valid("B")), AgentTestKit.Say("ok"));
        var h = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p, new FakeExecutor((_, _, _) => AgentTestKit.Ok(Big(5000)))).RunAsync(h, "x", TestContext.Current.CancellationToken));

        var third = p.Requests[2].Where(m => m.Role == ChatRole.Tool).ToList();
        Assert.Contains("omitted", third[0].Content);
        Assert.Contains("yyyy", third[1].Content);
        Assert.Equal(5000, third[1].Content.Count(c => c == 'y'));
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task HistoryUnderBudgetIsUnchangedAndLastToolResultNeverReplaced()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A")), AgentTestKit.Calls(AgentTestKit.Valid("B")), AgentTestKit.Say("ok"));
        var h = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p, new FakeExecutor((_, _, _) => AgentTestKit.Ok(Big(1000)))).RunAsync(h, "x", TestContext.Current.CancellationToken));
        Assert.DoesNotContain(p.Requests[2], m => m.Content.Contains("omitted"));

        // Long user text pushes the history over budget: the only (last) tool result stays.
        var p2 = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A")), AgentTestKit.Say("ok"));
        var h2 = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p2, new FakeExecutor((_, _, _) => AgentTestKit.Ok(Big(6000)))).RunAsync(h2, new string('u', 3000), TestContext.Current.CancellationToken));
        Assert.DoesNotContain("omitted", p2.Requests[1].Single(m => m.Role == ChatRole.Tool).Content);
        Assert.Equal(3000, p2.Requests[1][0].Content.Length);
    }

    [Fact]
    public async Task MultipleCallsSequentialAndChunksConcatenated()
    {
        var p = new ScriptedProvider(
            AgentTestKit.Events(
                new ToolCallsReceived([AgentTestKit.Valid("L1")]),
                new ToolCallsReceived([AgentTestKit.Valid("L2"), AgentTestKit.Valid("L3")])),
            AgentTestKit.Say("ok"));
        var running = 0;
        var maxRunning = 0;
        var e = new FakeExecutor(async (_, _, _) =>
        {
            maxRunning = Math.Max(maxRunning, Interlocked.Increment(ref running));
            await Task.Delay(5);
            Interlocked.Decrement(ref running);
            return await AgentTestKit.Ok();
        });
        var h = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(["L1", "L2", "L3"], e.Calls.Cast<CircleParams>().Select(c => c.LayerName));
        Assert.Equal(1, maxRunning);
        Assert.Equal(3, h[1].ToolCalls!.Count);
        Assert.Equal(3, h.Count(m => m.Role == ChatRole.Tool));
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task InvalidThenFixed()
    {
        var p = new ScriptedProvider(
            AgentTestKit.Calls(AgentTestKit.Invalid()), AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var e = AlwaysOk();
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        var rej = Assert.IsType<ToolRejected>(ev[0]);
        Assert.Equal("draw_circle", rej.Name);
        Assert.NotEmpty(rej.Errors);
        Assert.Equal(new AgentFinished(AgentStopReason.Completed), ev[^1]);
        Assert.Single(e.Calls);
        // Error JSON went back to the model in round 2.
        var toolMsg = p.Requests[1][^2]; // [^1] is the language reminder
        Assert.Equal(ChatRole.Tool, toolMsg.Role);
        Assert.Equal("draw_circle", toolMsg.ToolName);
        Assert.Contains("\"ok\":false", toolMsg.Content);
        Assert.Contains("errors", toolMsg.Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThreeInvalidRoundsHitRetryLimit(bool unknownName)
    {
        LlmToolCall Bad() => unknownName ? AgentTestKit.Unknown() : AgentTestKit.Invalid();
        var p = new ScriptedProvider(
            AgentTestKit.Calls(Bad()), AgentTestKit.Calls(Bad()), AgentTestKit.Calls(Bad()), AgentTestKit.Calls(Bad()));
        var e = AlwaysOk();
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentFinished(AgentStopReason.RetryLimitReached), ev[^1]);
        Assert.Equal(3, p.Requests.Count);
        Assert.Empty(e.Calls);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task ValidRoundResetsRetryCounter()
    {
        var p = new ScriptedProvider(
            AgentTestKit.Calls(AgentTestKit.Invalid()), AgentTestKit.Calls(AgentTestKit.Invalid()),
            AgentTestKit.Calls(AgentTestKit.Valid()),
            AgentTestKit.Calls(AgentTestKit.Invalid()), AgentTestKit.Calls(AgentTestKit.Invalid()),
            AgentTestKit.Say("ok"));
        var ev = await AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync([], "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentFinished(AgentStopReason.Completed), ev[^1]);
        Assert.Equal(6, p.Requests.Count);
    }

    [Fact]
    public async Task RejectedCallSkipsRest()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Invalid(), AgentTestKit.Valid()), AgentTestKit.Say("ok"));
        var e = AlwaysOk();
        var h = new List<ChatMessage>();
        await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Empty(e.Calls);
        Assert.Contains("\"skipped\":true", h[3].Content);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task ExecutorFailureSkipsRestAndLoopContinues()
    {
        var p = new ScriptedProvider(
            AgentTestKit.Calls(AgentTestKit.Valid("A"), AgentTestKit.Valid("B")), AgentTestKit.Say("sorry"));
        var e = new FakeExecutor((_, _, _) => AgentTestKit.Fail());
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Single(e.Calls);
        Assert.Contains("boom", h[2].Content);
        Assert.Contains("\"skipped\":true", h[3].Content);
        Assert.Equal(2, p.Requests.Count);
        Assert.Equal(new AgentFinished(AgentStopReason.Completed), ev[^1]);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task UserCancelledStopsWithoutAnotherRound()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A"), AgentTestKit.Valid("B")), AgentTestKit.Say("never"));
        var e = new FakeExecutor((_, _, _) => AgentTestKit.Cancel());
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentFinished(AgentStopReason.UserCancelled), ev[^1]);
        Assert.Single(p.Requests);
        Assert.Single(e.Calls);
        Assert.Equal("""{"ok":false,"cancelled":true}""", h[2].Content);
        Assert.Contains("\"skipped\":true", h[3].Content);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task RoundLimit()
    {
        var p = new ScriptedProvider(
            AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Calls(AgentTestKit.Valid()), AgentTestKit.Calls(AgentTestKit.Valid()));
        var h = new List<ChatMessage>();
        var ev = await AgentTestKit.Collect(Loop(p, AlwaysOk(), Opts(rounds: 2)).RunAsync(h, "x", TestContext.Current.CancellationToken));

        Assert.Equal(new AgentFinished(AgentStopReason.RoundLimitReached), ev[^1]);
        Assert.Equal(2, p.Requests.Count);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task CancelDuringStreamingClosesTurnWithPartialReply()
    {
        using var cts = new CancellationTokenSource();
        var p = new ScriptedProvider(
            AgentTestKit.Calls(AgentTestKit.Valid()),
            ct => HangAfterContent(ct),
            AgentTestKit.Say("never"));
        var h = new List<ChatMessage>();
        var e = AlwaysOk();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var ev in Loop(p, e).RunAsync(h, "x", cts.Token))
            {
                if (ev is AgentContent)
                {
                    await cts.CancelAsync();
                }
            }
        });

        // Round 2 was interrupted mid-stream: the partial reply closes the turn, marked as interrupted.
        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant], h.Select(m => m.Role));
        Assert.Equal("partial" + AgentLoop.InterruptedNote, h[^1].Content);
        Assert.Null(h[^1].ToolCalls);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task CancelDuringFirstStreamClosesTurn_NextTurnDoesNotEndWithOldUser()
    {
        using var cts = new CancellationTokenSource();
        var p = new ScriptedProvider(ct => HangAfterContent(ct));
        var h = new List<ChatMessage>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var ev in Loop(p, AlwaysOk()).RunAsync(h, "x", cts.Token))
            {
                await cts.CancelAsync();
            }
        });

        Assert.Equal([ChatRole.User, ChatRole.Assistant], h.Select(m => m.Role));
        Assert.Equal("partial" + AgentLoop.InterruptedNote, h[1].Content);

        // Owner bug (Civil 3D, step 4): the next prompt was answered as a continuation of the stopped one.
        var next = new ScriptedProvider(AgentTestKit.Say("ok"));
        await AgentTestKit.Collect(Loop(next, AlwaysOk()).RunAsync(h, "second", TestContext.Current.CancellationToken));
        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.User], next.Requests[0].Select(m => m.Role));
    }

    private static async IAsyncEnumerable<ChatEvent> HangAfterContent([EnumeratorCancellation] CancellationToken ct)
    {
        yield return new ContentDelta("partial");
        await Task.Delay(Timeout.Infinite, ct);
    }

    [Fact]
    public async Task CancelDuringExecutorKeepsHistoryWellFormed()
    {
        using var cts = new CancellationTokenSource();
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A"), AgentTestKit.Valid("B")));
        var e = new FakeExecutor(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return await AgentTestKit.Ok();
        });
        var h = new List<ChatMessage>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var ev in Loop(p, e).RunAsync(h, "x", cts.Token))
            {
                if (ev is ToolStarted)
                {
                    await cts.CancelAsync();
                }
            }
        });

        Assert.Equal(2, h.Count(m => m.Role == ChatRole.Tool));
        Assert.Contains("cancelled", h[2].Content);
        Assert.Contains("skipped", h[3].Content);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task LlmExceptionPropagatesUnchanged()
    {
        var ex = new LlmException(LlmErrorKind.Unreachable, "down");
        var p = new ScriptedProvider(_ => Throw(ex));
        var h = new List<ChatMessage>();

        var caught = await Assert.ThrowsAsync<LlmException>(() => AgentTestKit.Collect(Loop(p, AlwaysOk()).RunAsync(h, "x", TestContext.Current.CancellationToken)));

        Assert.Same(ex, caught);
        Assert.Equal([ChatRole.User, ChatRole.Assistant], h.Select(m => m.Role)); // turn closed, so the next prompt is not a continuation
    }

    private static async IAsyncEnumerable<ChatEvent> Throw(Exception ex)
    {
        await Task.Yield();
        throw ex;
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    [Fact]
    public async Task ExecutorExceptionPropagatesHistoryWellFormed()
    {
        var p = new ScriptedProvider(AgentTestKit.Calls(AgentTestKit.Valid("A"), AgentTestKit.Valid("B")));
        var e = new FakeExecutor((_, _, _) => throw new InvalidOperationException("bug"));
        var h = new List<ChatMessage>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => AgentTestKit.Collect(Loop(p, e).RunAsync(h, "x", TestContext.Current.CancellationToken)));

        Assert.Contains("internal", h[2].Content);
        Assert.Contains("skipped", h[3].Content);
        Assert.True(AgentTestKit.HistoryWellFormed(h));
    }

    [Fact]
    public async Task ExecutorRunsOnCallerContext()
    {
        using var pump = new PumpContext();
        var p = new ScriptedProvider(
            ct => OffThread(new ToolCallsReceived([AgentTestKit.Valid("A"), AgentTestKit.Valid("B")])),
            ct => OffThread(new ToolCallsReceived([AgentTestKit.Valid("C")])),
            ct => OffThread(new ContentDelta("ok")));
        var entries = new List<(int Thread, SynchronizationContext? Ctx)>();
        var e = new FakeExecutor(async (_, _, _) =>
        {
            entries.Add((Environment.CurrentManagedThreadId, SynchronizationContext.Current));
            // Leave the pump thread: the loop must still resume on the pump for the next call.
            await Task.Delay(1).ConfigureAwait(false);
            return await AgentTestKit.Ok();
        });

        await pump.Run(async () =>
        {
            // Consumer does not capture the context, so only the loop itself can bring execution back to the pump.
            await foreach (var _ in Loop(p, e).RunAsync([], "x", TestContext.Current.CancellationToken).ConfigureAwait(false))
            {
            }
        });

        Assert.Equal(3, entries.Count);
        Assert.All(entries, x =>
        {
            Assert.Equal(pump.ThreadId, x.Thread);
            Assert.Same(pump, x.Ctx);
        });
    }

    private static async IAsyncEnumerable<ChatEvent> OffThread(ChatEvent ev)
    {
        await Task.Delay(1).ConfigureAwait(false);
        yield return ev;
        await Task.Delay(1).ConfigureAwait(false);
    }

    [Fact]
    public void OptionsValidation()
    {
        Assert.Throws<ArgumentException>(() => new AgentOptions(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AgentOptions("m", MaxInvalidRetries: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AgentOptions("m", MaxRounds: 0));
        var o = new AgentOptions("m");
        Assert.Equal(2, o.MaxInvalidRetries);
        Assert.Equal(10, o.MaxRounds);
        Assert.Null(o.Think);
        Assert.Equal(0, new AgentOptions("m", MaxInvalidRetries: 0).MaxInvalidRetries);
    }

    // Call kinds: 0 valid ok, 1 valid fail, 2 valid cancel, 3 invalid, 4 unknown tool.
    [Property]
    public bool RandomScriptsKeepHistoryWellFormedAndBounded(int[][] script, int rounds, int retries)
    {
        var maxRounds = Math.Abs(rounds % 6) + 1;
        var maxRetries = Math.Abs(retries % 4);
        var kinds = (script ?? []).Take(6).Select(r => (r ?? []).Take(4).Select(k => Math.Abs(k % 5)).ToArray()).ToArray();
        var rs = kinds.Select(r => AgentTestKit.Calls(r.Select(Make).ToArray())).ToArray();
        var p = new ScriptedProvider(rs);
        var e = new FakeExecutor((_, prm, _) => ((CircleParams)prm).LayerName switch
        {
            "fail" => AgentTestKit.Fail(),
            "cancel" => AgentTestKit.Cancel(),
            _ => AgentTestKit.Ok(),
        });
        var h = new List<ChatMessage>();

        var ev = AgentTestKit.Collect(Loop(p, e, Opts(maxRetries, maxRounds)).RunAsync(h, "x", TestContext.Current.CancellationToken))
            .GetAwaiter().GetResult();

        var requests = p.Requests.Count;
        if (!AgentTestKit.HistoryWellFormed(h) || requests > maxRounds)
        {
            return false;
        }

        // (d) exactly one AgentFinished, and it is last.
        if (ev.OfType<AgentFinished>().Count() != 1 || ev[^1] is not AgentFinished fin)
        {
            return false;
        }

        // Expected executor calls, independent of the loop: run until the first call that is not a plain success.
        var ran = Math.Min(requests, kinds.Length);
        var expected = new List<string>();
        var run = 0;
        var cancelRound = 0;
        for (var r = 1; r <= ran; r++)
        {
            var stop = -1;
            foreach (var k in kinds[r - 1])
            {
                if (k is 3 or 4)
                {
                    stop = k;
                    break;
                }
                expected.Add(k switch { 1 => "fail", 2 => "cancel", _ => "ok" });
                if (k != 0)
                {
                    stop = k;
                    break;
                }
            }

            // (a) consecutive rounds with a rejected call.
            run = stop is 3 or 4 ? run + 1 : 0;
            if (run > maxRetries + 1 || (run == maxRetries + 1 && requests != r))
            {
                return false;
            }

            // (b) cancel stops everything.
            if (stop == 2)
            {
                cancelRound = r;
                break;
            }
        }

        // (c) no executor call after the first rejected, failed or cancelled call in a round.
        if (!e.Calls.Cast<CircleParams>().Select(c => c.LayerName).SequenceEqual(expected))
        {
            return false;
        }

        return cancelRound > 0
            ? requests == cancelRound && fin.Reason == AgentStopReason.UserCancelled
            : fin.Reason != AgentStopReason.UserCancelled;

        static LlmToolCall Make(int k) => k switch
        {
            0 => AgentTestKit.Valid("ok"),
            1 => AgentTestKit.Valid("fail"),
            2 => AgentTestKit.Valid("cancel"),
            3 => AgentTestKit.Invalid(),
            _ => AgentTestKit.Unknown(),
        };
    }
}

/// <summary>Single dedicated thread with a SynchronizationContext, like the AutoCAD main thread.</summary>
internal sealed class PumpContext : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<(SendOrPostCallback Cb, object? State)> _queue = [];
    private readonly Thread _thread;

    public PumpContext()
    {
        _thread = new Thread(() =>
        {
            SetSynchronizationContext(this);
            foreach (var (cb, state) in _queue.GetConsumingEnumerable())
            {
                cb(state);
            }
        })
        { IsBackground = true };
        _thread.Start();
    }

    public int ThreadId => _thread.ManagedThreadId;

    public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

    public Task Run(Func<Task> work)
    {
        var tcs = new TaskCompletionSource();
        Post(async _ =>
        {
            try
            {
                await work();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        }, null);
        return tcs.Task;
    }

    public void Dispose() => _queue.CompleteAdding();
}
