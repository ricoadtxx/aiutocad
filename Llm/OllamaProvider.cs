using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiutocad.Llm;

/// <summary>NumCtx and KeepAlive have no default on purpose: values come from the benchmark (ADR-003). Both are always sent.</summary>
public sealed record OllamaOptions
{
    public OllamaOptions(int numCtx, string keepAlive, Uri? baseUrl = null)
    {
        if (numCtx <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numCtx), "NumCtx must be > 0.");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(keepAlive);
        baseUrl ??= new Uri("http://localhost:11434/");
        if (!baseUrl.IsAbsoluteUri || baseUrl.Scheme is not ("http" or "https") || !baseUrl.IsLoopback)
        {
            throw new ArgumentException("BaseUrl must be an absolute http(s) loopback URL (local inference only).", nameof(baseUrl));
        }
        NumCtx = numCtx;
        KeepAlive = keepAlive;
        BaseUrl = baseUrl.AbsoluteUri.EndsWith('/') ? baseUrl : new Uri(baseUrl.AbsoluteUri + "/");
    }

    public Uri BaseUrl { get; }
    public int NumCtx { get; }
    public string KeepAlive { get; }
}

/// <summary>
/// Ollama native /api provider. The caller owns the HttpClient and its Timeout: the first request can take
/// minutes while the model loads, so do not set a short one. A timeout surfaces as LlmErrorKind.Timeout.
/// </summary>
public sealed class OllamaProvider(HttpClient http, OllamaOptions options) : ILlmProvider
{
    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(options.BaseUrl, "api/tags"));
        var root = await SendJsonAsync(req, ct);
        return Shape(() => root["models"]!.AsArray().Select(m => m!["name"]!.GetValue<string>()).ToList());
    }

    public async Task<ModelInfo> GetModelInfoAsync(string model, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseUrl, "api/show"))
        {
            Content = JsonContent(new JsonObject { ["model"] = model }),
        };
        var root = await SendJsonAsync(req, ct);
        var caps = Shape(() => root["capabilities"] is JsonArray a
            ? a.Select(c => c!.GetValue<string>()).ToList()
            : []);
        return new ModelInfo(model, caps);
    }

    public async IAsyncEnumerable<ChatEvent> ChatStreamAsync(
        ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseUrl, "api/chat"))
        {
            Content = JsonContent(BuildChatBody(request)),
        };
        using var resp = await SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        using var reader = new StreamReader(await Mapped(() => resp.Content.ReadAsStreamAsync(ct), ct), Encoding.UTF8);

        while (true)
        {
            var line = await Mapped(() => reader.ReadLineAsync(ct).AsTask(), ct);
            if (line is null)
            {
                throw new LlmException(LlmErrorKind.BadResponse, "Stream ended without a done chunk.");
            }
            if (line.Length == 0)
            {
                continue;
            }

            var chunk = ParseChunk(line);
            foreach (var ev in chunk.Events)
            {
                yield return ev;
            }
            if (chunk.Done is not null)
            {
                yield return chunk.Done;
                yield break;
            }
        }
    }

    private static (List<ChatEvent> Events, ChatDone? Done) ParseChunk(string line)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(line);
        }
        catch (JsonException ex)
        {
            throw new LlmException(LlmErrorKind.BadResponse, $"Invalid JSON line: {Trim(line)}", ex);
        }
        if (node is not JsonObject obj)
        {
            throw new LlmException(LlmErrorKind.BadResponse, $"Unexpected line: {Trim(line)}");
        }
        if (obj["error"] is JsonValue err)
        {
            throw new LlmException(LlmErrorKind.ServerError, err.ToString());
        }

        return Shape(() =>
        {
            var events = new List<ChatEvent>();
            if (obj["message"] is JsonObject msg)
            {
                if (msg["thinking"]?.GetValue<string>() is { Length: > 0 } t)
                {
                    events.Add(new ThinkingDelta(t));
                }
                if (msg["content"]?.GetValue<string>() is { Length: > 0 } c)
                {
                    events.Add(new ContentDelta(c));
                }
                if (msg["tool_calls"] is JsonArray calls && calls.Count > 0)
                {
                    events.Add(new ToolCallsReceived(calls.Select(ParseCall).ToList()));
                }
            }
            ChatDone? done = null;
            if (obj["done"]?.GetValue<bool>() == true)
            {
                done = new ChatDone(
                    obj["done_reason"]?.GetValue<string>(),
                    obj["prompt_eval_count"]?.GetValue<long>(),
                    obj["eval_count"]?.GetValue<long>(),
                    Ns(obj["load_duration"]),
                    Ns(obj["total_duration"]));
            }
            return (events, done);
        });
    }

    private static LlmToolCall ParseCall(JsonNode? call)
    {
        var fn = call!["function"]!;
        if (fn["arguments"] is not JsonObject args)
        {
            throw new FormatException("tool call arguments must be an object");
        }
        using var doc = JsonDocument.Parse(args.ToJsonString());
        return new LlmToolCall(fn["name"]!.GetValue<string>(), doc.RootElement.Clone());
    }

    private static TimeSpan? Ns(JsonNode? n) => n is null ? null : TimeSpan.FromTicks(n.GetValue<long>() / 100);

    private JsonObject BuildChatBody(ChatRequest r)
    {
        var body = new JsonObject
        {
            ["model"] = r.Model,
            ["messages"] = new JsonArray(r.Messages.Select(MessageToJson).ToArray<JsonNode?>()),
            ["stream"] = true,
            ["options"] = new JsonObject { ["num_ctx"] = options.NumCtx },
            ["keep_alive"] = options.KeepAlive,
        };
        if (r.Tools.Count > 0)
        {
            body["tools"] = new JsonArray(r.Tools.Select(d => (JsonNode?)new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = d.Name,
                    ["description"] = d.Description,
                    ["parameters"] = d.ParametersSchema.DeepClone(),
                },
            }).ToArray());
        }
        if (r.Think is { } think)
        {
            body["think"] = think;
        }
        return body;
    }

    private static JsonObject MessageToJson(ChatMessage m)
    {
        var o = new JsonObject { ["role"] = m.Role.ToString().ToLowerInvariant(), ["content"] = m.Content };
        if (m.ToolCalls is { Count: > 0 })
        {
            o["tool_calls"] = new JsonArray(m.ToolCalls.Select(c => (JsonNode?)new JsonObject
            {
                ["function"] = new JsonObject
                {
                    ["name"] = c.Name,
                    ["arguments"] = JsonNode.Parse(c.Arguments.GetRawText()),
                },
            }).ToArray());
        }
        if (m.ToolName is not null)
        {
            o["tool_name"] = m.ToolName;
        }
        return o;
    }

    private static StringContent JsonContent(JsonNode body) =>
        new(body.ToJsonString(), Encoding.UTF8, "application/json");

    private async Task<JsonNode> SendJsonAsync(HttpRequestMessage req, CancellationToken ct)
    {
        using var resp = await SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
        var text = await Mapped(() => resp.Content.ReadAsStringAsync(ct), ct);
        try
        {
            return JsonNode.Parse(text) ?? throw new LlmException(LlmErrorKind.BadResponse, "Empty response.");
        }
        catch (JsonException ex)
        {
            throw new LlmException(LlmErrorKind.BadResponse, $"Invalid JSON: {Trim(text)}", ex);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, HttpCompletionOption mode, CancellationToken ct)
    {
        var resp = await Mapped(() => http.SendAsync(req, mode, ct), ct);
        if (resp.IsSuccessStatusCode)
        {
            return resp;
        }
        try
        {
            var text = await Mapped(() => resp.Content.ReadAsStringAsync(ct), ct);
            var detail = text;
            try
            {
                if (JsonNode.Parse(text) is JsonObject errObj && errObj["error"] is JsonValue e)
                {
                    detail = e.ToString();
                }
            }
            catch (JsonException)
            {
            }
            var kind = resp.StatusCode == HttpStatusCode.NotFound ? LlmErrorKind.ModelNotFound : LlmErrorKind.ServerError;
            throw new LlmException(kind, $"HTTP {(int)resp.StatusCode}: {Trim(detail)}");
        }
        finally
        {
            resp.Dispose();
        }
    }

    /// <summary>Runs an I/O step, mapping transport failures to LlmException. Caller cancellation passes through unwrapped.</summary>
    private static async Task<T> Mapped<T>(Func<Task<T>> step, CancellationToken ct)
    {
        try
        {
            return await step();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            throw new LlmException(LlmErrorKind.Timeout, "Request timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new LlmException(LlmErrorKind.Unreachable, ex.Message, ex);
        }
    }

    private static T Shape<T>(Func<T> parse)
    {
        try
        {
            return parse();
        }
        catch (Exception ex) when (ex is NullReferenceException or InvalidOperationException or FormatException
                                       or JsonException or KeyNotFoundException)
        {
            throw new LlmException(LlmErrorKind.BadResponse, "Unexpected response shape.", ex);
        }
    }

    private static string Trim(string s) => s.Length <= 200 ? s : s[..200] + "...";
}
