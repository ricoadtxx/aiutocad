using System.Text.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;

namespace Aiutocad.Llm;

/// <summary>
/// One user turn: LLM round-trips and sequential tool execution. Never uses ConfigureAwait(false):
/// the executor must run on the caller's SynchronizationContext (ADR-002, AutoCAD calls need the main thread).
/// </summary>
public sealed class AgentLoop(ILlmProvider llm, ToolRegistry tools, IToolExecutor executor, AgentOptions options)
{
    /// <summary>Largest tool result JSON given to the model. Chosen for num_ctx 8192: measured with qwen3:14b, JSON is about 1.8 chars per token,
    /// so 7,000 chars is about 3,900 tokens, leaving room for the system prompt + tool schemas (about 2,700 tokens) and the answer.
    /// Ollama silently truncates an overflowing prompt, dropping the instructions and the question.</summary>
    public const int MaxToolResultChars = 7000;

    /// <summary>Budget for all non-system history content, in characters. JSON is about 1.8 chars/token (qwen3:14b), so
    /// 8000 chars is about 4,400 tokens: 2,700 (system prompt + tool schemas) + 4,400 + 1,000 (answer) is under num_ctx 8192.
    /// Older tool results are replaced by <see cref="OmittedJson"/> until the history fits.</summary>
    public const int MaxHistoryChars = 8000;

    private const string OmittedJson = """{"ok":true,"omitted":"older tool result removed to fit the model context"}""";
    private const string CancelledJson = """{"ok":false,"cancelled":true}""";
    private const string InternalJson = """{"ok":false,"error":"internal"}""";
    /// <summary>Appended to a reply cut off by Stop or an error, so the model does not continue it.</summary>
    public const string InterruptedNote = "\n[Reply interrupted. Do not continue it; answer the next user message.]";

    private static readonly string SkippedJson = new JsonObject
    {
        ["ok"] = false,
        ["skipped"] = true,
        ["reason"] = "an earlier tool call in this response did not succeed",
    }.ToJsonString();

    public async IAsyncEnumerable<AgentEvent> RunAsync(
        List<ChatMessage> history, string userText, [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(userText);
        history.Add(new ChatMessage(ChatRole.User, userText));
        var staleRemoved = RemoveStaleResults(history);

        var invalidRounds = 0;
        for (var round = 1; ; round++)
        {
            var content = new StringBuilder();
            var calls = new List<LlmToolCall>();
            CompactHistory(history);
            var request = new ChatRequest(options.Model, WithReminder(history, staleRemoved), tools.All, options.Think);
            var streamed = false;
            try
            {
                await foreach (var ev in llm.ChatStreamAsync(request, ct))
                {
                    switch (ev)
                    {
                        case ThinkingDelta t:
                            yield return new AgentThinking(t.Text);
                            break;
                        case ContentDelta c:
                            content.Append(c.Text);
                            yield return new AgentContent(c.Text);
                            break;
                        case ToolCallsReceived r:
                            calls.AddRange(r.Calls);
                            break;
                    }
                }
                streamed = true;
            }
            finally
            {
                // Stop, error or early disposal mid-stream: close the turn so the next user message is not
                // answered as a continuation of this one. Unexecuted tool calls are dropped.
                if (!streamed)
                {
                    history.Add(new ChatMessage(ChatRole.Assistant, content + InterruptedNote));
                }
            }

            history.Add(new ChatMessage(ChatRole.Assistant, content.ToString(), calls.Count > 0 ? calls : null));
            if (calls.Count == 0)
            {
                yield return new AgentFinished(AgentStopReason.Completed);
                yield break;
            }

            var answered = 0;
            var failed = false;
            var rejected = false;
            var cancelled = false;
            try
            {
                foreach (var call in calls)
                {
                    if (failed)
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, SkippedJson, ToolName: call.Name));
                        answered++;
                        continue;
                    }

                    var parsed = tools.Parse(call.Name, call.Arguments);
                    if (!parsed.Ok)
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, ToolResult.Failure(parsed.Errors).ToJson(), ToolName: call.Name));
                        answered++;
                        failed = rejected = true;
                        yield return new ToolRejected(call.Name, parsed.Errors);
                        continue;
                    }

                    tools.TryGet(call.Name, out var def);
                    yield return new ToolStarted(def!, parsed.Parameters!);

                    ToolOutcome outcome;
                    try
                    {
                        outcome = await executor.ExecuteAsync(def!, parsed.Parameters!, ct);
                    }
                    catch (OperationCanceledException)
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, CancelledJson, ToolName: call.Name));
                        answered++;
                        throw;
                    }
                    catch
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, InternalJson, ToolName: call.Name));
                        answered++;
                        throw;
                    }

                    if (outcome is ToolOutcome.Completed done)
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, ModelFacingJson(call.Name, done.Result), ToolName: call.Name));
                        answered++;
                        failed = !done.Result.Ok;
                        yield return new ToolFinished(def!, done.Result);
                    }
                    else
                    {
                        history.Add(new ChatMessage(ChatRole.Tool, CancelledJson, ToolName: call.Name));
                        answered++;
                        failed = cancelled = true;
                    }
                }
            }
            finally
            {
                // Also covers exceptions and early disposal: keep one Tool message per call.
                for (; answered < calls.Count; answered++)
                {
                    history.Add(new ChatMessage(ChatRole.Tool, SkippedJson, ToolName: calls[answered].Name));
                }
            }

            if (cancelled)
            {
                yield return new AgentFinished(AgentStopReason.UserCancelled);
                yield break;
            }

            invalidRounds = rejected ? invalidRounds + 1 : 0;
            if (invalidRounds > options.MaxInvalidRetries)
            {
                yield return new AgentFinished(AgentStopReason.RetryLimitReached);
                yield break;
            }
            if (round >= options.MaxRounds)
            {
                yield return new AgentFinished(AgentStopReason.RoundLimitReached);
                yield break;
            }
        }
    }

    private static string ModelFacingJson(string tool, ToolResult result)
    {
        var json = result.ToJson();
        return json.Length <= MaxToolResultChars
            ? json
            : ToolResult.Failure([new ToolError("$", $"The result of {tool} is too large to read ({json.Length} characters). Nothing is shown. "
                + "Ask the user to narrow the request (for example one layer or one object type) or explain that the drawing has too many items for one answer.")]).ToJson();
    }

    /// <summary>Replaces read-only tool results of earlier user turns: the user can change the drawing between messages.</summary>
    public const string StaleJson = """{"ok":true,"omitted":"result of an earlier question removed: the drawing may have changed since. Call the tool again for current values."}""";

    /// <summary>Sent with the first request of a turn when <see cref="StaleJson"/> replaced something.</summary>
    public const string StaleReminder = "Earlier read-only tool results were removed because the user can change the drawing at any time. "
        + "Call the read-only tool again for current values; do not repeat a writing tool unless the user asks.";

    // The model answered a repeated question from its earlier result instead of calling the tool again (qwen3:14b probe: 4/9).
    // Only the system prompt line, this removal and StaleReminder together fixed it (0/15). Writing-tool and ask_user results
    // stay: they record what was done and what the user answered.
    private bool RemoveStaleResults(List<ChatMessage> history)
    {
        var removed = false;
        var lastUser = history.FindLastIndex(m => m.Role == ChatRole.User);
        for (var i = 0; i < lastUser; i++)
        {
            var m = history[i];
            if (m.Role == ChatRole.Tool && m.Content != StaleJson && m.ToolName is { } name
                && name != AskUserTool.Definition.Name && tools.TryGet(name, out var def) && !def.Writes)
            {
                history[i] = m with { Content = StaleJson };
                removed = true;
            }
        }
        return removed;
    }

    /// <summary>Longest user text quoted in the language reminder.</summary>
    public const int ReminderQuoteChars = 200;

    /// <summary>A shorter latest message ("ok", "1") gives no language signal, so earlier user messages are quoted too.</summary>
    private const int ReminderMinChars = 40;

    // After tool results (English JSON) the model sometimes answers in English. Quoting the user's text right before the
    // answer fixed it in a probe (qwen3:14b: 2/15 English replies without, 0/15 with). Sent only, never stored in history.
    private static IReadOnlyList<ChatMessage> WithReminder(List<ChatMessage> history, bool staleRemoved)
    {
        if (history.Count > 0 && history[^1].Role == ChatRole.User && staleRemoved)
        {
            return [.. history, new ChatMessage(ChatRole.System, StaleReminder)];
        }
        if (history.Count == 0 || history[^1].Role != ChatRole.Tool)
        {
            return history;
        }
        var text = "";
        for (var i = history.Count - 1; i >= 0 && text.Length < ReminderMinChars; i--)
        {
            if (history[i].Role == ChatRole.User && !string.IsNullOrWhiteSpace(history[i].Content))
            {
                text = text.Length == 0 ? history[i].Content : history[i].Content + "\n" + text;
            }
        }
        if (text.Length == 0)
        {
            return history;
        }
        // The end of the text: a pasted log or code usually comes first and the question last.
        var start = Math.Max(0, text.Length - ReminderQuoteChars);
        if (start > 0 && char.IsLowSurrogate(text[start]))
        {
            start++;
        }
        // JSON-encoded so quotes and newlines in the user's text stay data inside the quote.
        var quote = JsonSerializer.Serialize(text[start..]);
        return [.. history, new ChatMessage(ChatRole.System, $"Tool results are in English, but your reply and any ask_user text must be in the language of the user's last message, translating as needed. User's last message: {quote}")];
    }

    /// <summary>Replaces the oldest tool results, never the most recent one, until the history fits. User and assistant text is never dropped.</summary>
    private static void CompactHistory(List<ChatMessage> history)
    {
        var total = history.Where(m => m.Role != ChatRole.System).Sum(m => m.Content.Length);
        var lastTool = history.FindLastIndex(m => m.Role == ChatRole.Tool);
        for (var i = 0; i < lastTool && total > MaxHistoryChars; i++)
        {
            var m = history[i];
            if (m.Role == ChatRole.Tool && m.Content.Length > OmittedJson.Length)
            {
                total -= m.Content.Length - OmittedJson.Length;
                history[i] = m with { Content = OmittedJson };
            }
        }
    }
}
