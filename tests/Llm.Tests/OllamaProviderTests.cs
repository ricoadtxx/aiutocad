using System.ComponentModel;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiutocad.Core.Tools;

namespace Aiutocad.Llm.Tests;

[Description("Draw a circle.")]
public sealed record CircleParams(
    [property: Description("Layer name.")] string LayerName,
    [property: Description("Radius in drawing units.")] double Radius) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate() => [];
}

internal sealed class FakeHandler(Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    public string? Method { get; private set; }
    public string? Path { get; private set; }
    public JsonNode? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Method = request.Method.Method;
        Path = request.RequestUri!.AbsolutePath;
        var text = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Body = text.Length == 0 ? null : JsonNode.Parse(text);
        return await respond(request, text, ct);
    }

    public static FakeHandler Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new((_, _, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        }));

    public static FakeHandler Lines(params string[] lines) => Json(string.Join("\n", lines) + "\n");
}

public class OllamaProviderTests
{
    private static OllamaOptions Opts => new(8192, "30m");

    private static OllamaProvider Make(FakeHandler h) => new(new HttpClient(h), Opts);

    private static ChatRequest Req(IReadOnlyList<ChatMessage>? msgs = null, IReadOnlyList<ToolDefinition>? tools = null, bool? think = null) =>
        new("qwen3:30b", msgs ?? [new ChatMessage(ChatRole.User, "hi")], tools ?? [], think);

    private static async Task<List<ChatEvent>> Collect(OllamaProvider p, ChatRequest r, CancellationToken ct = default)
    {
        var list = new List<ChatEvent>();
        await foreach (var e in p.ChatStreamAsync(r, ct))
        {
            list.Add(e);
        }
        return list;
    }

    private const string Done = """{"message":{"role":"assistant","content":""},"done":true,"done_reason":"stop"}""";

    // --- models ---
    [Fact]
    public async Task ListModels_reads_tags()
    {
        var h = FakeHandler.Json("""{"models":[{"name":"qwen3:30b"},{"name":"llama3:8b"}]}""");
        var names = await Make(h).ListModelsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["qwen3:30b", "llama3:8b"], names);
        Assert.Equal("GET", h.Method);
        Assert.Equal("/api/tags", h.Path);
    }

    [Fact]
    public async Task GetModelInfo_reads_capabilities_via_show()
    {
        var h = FakeHandler.Json("""{"capabilities":["completion","tools","thinking"]}""");
        var info = await Make(h).GetModelInfoAsync("qwen3:30b", TestContext.Current.CancellationToken);
        Assert.Equal("POST", h.Method);
        Assert.Equal("/api/show", h.Path);
        Assert.Equal("qwen3:30b", h.Body!["model"]!.GetValue<string>());
        Assert.Equal(["completion", "tools", "thinking"], info.Capabilities);
        Assert.True(info.SupportsTools);
    }

    [Fact]
    public async Task GetModelInfo_without_tools()
    {
        var info = await Make(FakeHandler.Json("""{"capabilities":["completion","vision"]}""")).GetModelInfoAsync("m", TestContext.Current.CancellationToken);
        Assert.False(info.SupportsTools);
        var none = await Make(FakeHandler.Json("{}")).GetModelInfoAsync("m", TestContext.Current.CancellationToken);
        Assert.False(none.SupportsTools);
    }

    // --- stream ---
    [Fact]
    public async Task Stream_thinking_then_content_then_done_with_stats()
    {
        var h = FakeHandler.Lines(
            """{"message":{"role":"assistant","content":"","thinking":"hm"},"done":false}""",
            """{"message":{"role":"assistant","content":"","thinking":"ok"},"done":false}""",
            """{"message":{"role":"assistant","content":"Hel"},"done":false}""",
            """{"message":{"role":"assistant","content":"lo"},"done":false}""",
            """{"message":{"role":"assistant","content":""},"done":true,"done_reason":"stop","load_duration":1500000000,"total_duration":2000000000,"prompt_eval_count":149,"eval_count":238}""");
        var ev = await Collect(Make(h), Req(), TestContext.Current.CancellationToken);
        Assert.Equal(
            [new ThinkingDelta("hm"), new ThinkingDelta("ok"), new ContentDelta("Hel"), new ContentDelta("lo")],
            ev.Take(4));
        var done = Assert.IsType<ChatDone>(Assert.Single(ev.Skip(4)));
        Assert.Equal("stop", done.DoneReason);
        Assert.Equal(149, done.PromptEvalCount);
        Assert.Equal(238, done.EvalCount);
        Assert.Equal(TimeSpan.FromSeconds(1.5), done.LoadDuration);
        Assert.Equal(TimeSpan.FromSeconds(2), done.TotalDuration);
    }

    [Fact]
    public async Task Stream_tool_calls_keep_object_arguments()
    {
        var h = FakeHandler.Lines(
            """{"message":{"role":"assistant","content":"","tool_calls":[{"id":"call_1","function":{"index":0,"name":"get_area","arguments":{"layer":"PARCEL","n":2.5,"tags":["a"]}}},{"function":{"index":1,"name":"other","arguments":{}}}]},"done":false}""",
            Done);
        var ev = await Collect(Make(h), Req(), TestContext.Current.CancellationToken);
        var calls = Assert.IsType<ToolCallsReceived>(ev[0]).Calls;
        Assert.Equal(2, calls.Count);
        Assert.Equal("get_area", calls[0].Name);
        Assert.Equal(JsonValueKind.Object, calls[0].Arguments.ValueKind);
        Assert.Equal("PARCEL", calls[0].Arguments.GetProperty("layer").GetString());
        Assert.Equal(2.5, calls[0].Arguments.GetProperty("n").GetDouble());
        Assert.Equal("other", calls[1].Name);
        Assert.IsType<ChatDone>(ev[1]);
    }

    [Fact]
    public async Task Stream_stops_at_done()
    {
        var h = FakeHandler.Lines(Done, "this line is garbage and must not be read");
        var ev = await Collect(Make(h), Req(), TestContext.Current.CancellationToken);
        Assert.IsType<ChatDone>(Assert.Single(ev));
    }

    // --- request body ---
    [Fact]
    public async Task Body_has_stream_options_keep_alive_and_no_tools_or_think_by_default()
    {
        var h = FakeHandler.Lines(Done);
        await Collect(Make(h), Req(), TestContext.Current.CancellationToken);
        Assert.Equal("/api/chat", h.Path);
        var b = h.Body!.AsObject();
        Assert.True(b["stream"]!.GetValue<bool>());
        Assert.Equal(8192, b["options"]!["num_ctx"]!.GetValue<int>());
        Assert.Equal("30m", b["keep_alive"]!.GetValue<string>());
        Assert.Equal("qwen3:30b", b["model"]!.GetValue<string>());
        Assert.False(b.ContainsKey("tools"));
        Assert.False(b.ContainsKey("think"));
        Assert.Equal("user", b["messages"]![0]!["role"]!.GetValue<string>());
    }

    [Fact]
    public async Task Body_think_and_tools_shape()
    {
        var def = ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true);
        var h = FakeHandler.Lines(Done);
        await Collect(Make(h), Req(tools: [def], think: false), TestContext.Current.CancellationToken);
        var b = h.Body!.AsObject();
        Assert.False(b["think"]!.GetValue<bool>());
        var tool = b["tools"]![0]!;
        Assert.Equal("function", tool["type"]!.GetValue<string>());
        Assert.Equal("draw_circle", tool["function"]!["name"]!.GetValue<string>());
        Assert.Equal("Draw a circle", tool["function"]!["description"]!.GetValue<string>());
        var schema = Assert.IsType<JsonObject>(tool["function"]!["parameters"]);
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.NotNull(schema["properties"]!["layer_name"]);
    }

    [Fact]
    public async Task Body_assistant_tool_calls_and_tool_result_messages()
    {
        var args = JsonDocument.Parse("""{"layer":"PARCEL"}""").RootElement.Clone();
        var msgs = new ChatMessage[]
        {
            new(ChatRole.System, "sys"),
            new(ChatRole.User, "area?"),
            new(ChatRole.Assistant, "", [new LlmToolCall("get_area", args)]),
            new(ChatRole.Tool, """{"area":12.5}""", ToolName: "get_area"),
        };
        var h = FakeHandler.Lines(Done);
        await Collect(Make(h), Req(msgs), TestContext.Current.CancellationToken);
        var m = h.Body!["messages"]!.AsArray();
        Assert.Equal("system", m[0]!["role"]!.GetValue<string>());
        var call = m[2]!["tool_calls"]![0]!["function"]!;
        Assert.Equal("get_area", call["name"]!.GetValue<string>());
        Assert.IsType<JsonObject>(call["arguments"]);
        Assert.Equal("PARCEL", call["arguments"]!["layer"]!.GetValue<string>());
        Assert.Equal("tool", m[3]!["role"]!.GetValue<string>());
        Assert.Equal("get_area", m[3]!["tool_name"]!.GetValue<string>());
        Assert.False(m[1]!.AsObject().ContainsKey("tool_name"));
    }

    // --- errors ---
    private static async Task<LlmException> Fails(OllamaProvider p) =>
        await Assert.ThrowsAsync<LlmException>(() => Collect(p, Req()));

    [Fact]
    public async Task Http_404_is_ModelNotFound()
    {
        var ex = await Fails(Make(FakeHandler.Json("""{"error":"model 'nope:1b' not found"}""", HttpStatusCode.NotFound)));
        Assert.Equal(LlmErrorKind.ModelNotFound, ex.Kind);
        Assert.Contains("nope:1b", ex.Message);
    }

    [Fact]
    public async Task Http_500_is_ServerError()
    {
        var ex = await Fails(Make(FakeHandler.Json("""{"error":"boom"}""", HttpStatusCode.InternalServerError)));
        Assert.Equal(LlmErrorKind.ServerError, ex.Kind);
        Assert.Contains("boom", ex.Message);
    }

    [Theory]
    [InlineData("""["bad"]""")]
    [InlineData("\"not found\"")]
    [InlineData("plain text")]
    public async Task Http_error_with_non_object_body_is_still_LlmException(string body)
    {
        var ex = await Fails(Make(FakeHandler.Json(body, HttpStatusCode.InternalServerError)));
        Assert.Equal(LlmErrorKind.ServerError, ex.Kind);
    }

    [Fact]
    public async Task Connection_failure_is_Unreachable()
    {
        var h = new FakeHandler((_, _, _) => throw new HttpRequestException("refused"));
        var ex = await Fails(Make(h));
        Assert.Equal(LlmErrorKind.Unreachable, ex.Kind);
        var ex2 = await Assert.ThrowsAsync<LlmException>(() => Make(h).ListModelsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(LlmErrorKind.Unreachable, ex2.Kind);
    }

    [Fact]
    public async Task Http_timeout_is_Timeout()
    {
        var h = new FakeHandler((_, _, _) => throw new TaskCanceledException("timeout"));
        Assert.Equal(LlmErrorKind.Timeout, (await Fails(Make(h))).Kind);
    }

    [Fact]
    public async Task Error_line_mid_stream_is_ServerError_with_message()
    {
        var h = FakeHandler.Lines(
            """{"message":{"role":"assistant","content":"a"},"done":false}""",
            """{"error":"out of memory"}""");
        var got = new List<ChatEvent>();
        var ex = await Assert.ThrowsAsync<LlmException>(async () =>
        {
            await foreach (var e in Make(h).ChatStreamAsync(Req(), TestContext.Current.CancellationToken))
            {
                got.Add(e);
            }
        });
        Assert.Equal(LlmErrorKind.ServerError, ex.Kind);
        Assert.Equal("out of memory", ex.Message);
        Assert.Equal(new ContentDelta("a"), Assert.Single(got));
    }

    [Fact]
    public async Task Garbage_line_is_BadResponse()
    {
        var ex = await Fails(Make(FakeHandler.Lines("not json")));
        Assert.Equal(LlmErrorKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Tool_call_with_string_arguments_is_BadResponse()
    {
        var ex = await Fails(Make(FakeHandler.Lines(
            """{"message":{"tool_calls":[{"function":{"name":"x","arguments":"{}"}}]},"done":false}""")));
        Assert.Equal(LlmErrorKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Stream_without_done_is_BadResponse()
    {
        var ex = await Fails(Make(FakeHandler.Lines("""{"message":{"role":"assistant","content":"a"},"done":false}""")));
        Assert.Equal(LlmErrorKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Bad_tags_shape_is_BadResponse()
    {
        var ex = await Assert.ThrowsAsync<LlmException>(() => Make(FakeHandler.Json("""{"nope":1}""")).ListModelsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(LlmErrorKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_wrapped()
    {
        using var cts = new CancellationTokenSource();
        var h = new FakeHandler(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        var task = Collect(Make(h), Req(), cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task Cancellation_mid_stream_is_not_wrapped()
    {
        using var cts = new CancellationTokenSource();
        var h = new FakeHandler((_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new HangingStream("""{"message":{"content":"a"},"done":false}""" + "\n")),
        }));
        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var e in Make(h).ChatStreamAsync(Req(), cts.Token))
            {
                cts.Cancel();
            }
        });
        Assert.IsNotType<LlmException>(ex);
    }

    // --- options ---
    [Theory]
    [InlineData("http://example.com:11434")]
    [InlineData("http://192.168.1.5:11434")]
    public void Options_reject_non_loopback(string url) =>
        Assert.Throws<ArgumentException>(() => new OllamaOptions(4096, "5m", new Uri(url)));

    [Theory]
    [InlineData("http://localhost:11434")]
    [InlineData("http://127.0.0.1:11434/")]
    public void Options_accept_loopback(string url) =>
        Assert.EndsWith("/", new OllamaOptions(4096, "5m", new Uri(url)).BaseUrl.AbsoluteUri);

    [Fact]
    public void Options_default_url_is_localhost() =>
        Assert.Equal("http://localhost:11434/", new OllamaOptions(4096, "5m").BaseUrl.AbsoluteUri);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Options_reject_non_positive_num_ctx(int n) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new OllamaOptions(n, "5m"));

    [Fact]
    public void Options_reject_blank_keep_alive() =>
        Assert.Throws<ArgumentException>(() => new OllamaOptions(4096, " "));

    // --- live (local Ollama only) ---
    [Fact]
    public async Task Live_smoke()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("AIUTOCAD_OLLAMA_LIVE") == "1",
            "Set AIUTOCAD_OLLAMA_LIVE=1 to run against local Ollama.");
        var model = Environment.GetEnvironmentVariable("AIUTOCAD_OLLAMA_MODEL") ?? "qwen3:30b";
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        var p = new OllamaProvider(http, new OllamaOptions(4096, "5m"));
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));

        Assert.Contains(model, await p.ListModelsAsync(cts.Token));
        Assert.True((await p.GetModelInfoAsync(model, cts.Token)).SupportsTools);

        var ev = await Collect(p, new ChatRequest(model, [new ChatMessage(ChatRole.User, "Say hi in one word.")], [], Think: false), cts.Token);
        Assert.Contains(ev, e => e is ContentDelta);
        Assert.IsType<ChatDone>(ev[^1]);
    }
}

/// <summary>Yields one buffer, then blocks until the read is cancelled.</summary>
internal sealed class HangingStream(string first) : Stream
{
    private byte[]? _data = Encoding.UTF8.GetBytes(first);

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        if (_data is { } d)
        {
            d.CopyTo(buffer);
            _data = null;
            return d.Length;
        }
        await Task.Delay(Timeout.Infinite, ct);
        return 0;
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
