using System.Text.Json;
using Aiutocad.Core.Tools;

namespace Aiutocad.Llm;

public enum ChatRole
{
    System,
    User,
    Assistant,
    Tool,
}

public sealed record LlmToolCall(string Name, JsonElement Arguments);

/// <summary>ToolName is set only for role Tool (name of the tool whose result Content holds).</summary>
public sealed record ChatMessage(
    ChatRole Role,
    string Content,
    IReadOnlyList<LlmToolCall>? ToolCalls = null,
    string? ToolName = null);

public sealed record ModelInfo(string Name, IReadOnlyList<string> Capabilities)
{
    public bool SupportsTools => Capabilities.Contains("tools");
}

public sealed record ChatRequest(
    string Model,
    IReadOnlyList<ChatMessage> Messages,
    IReadOnlyList<ToolDefinition> Tools,
    bool? Think = null);

public abstract record ChatEvent
{
    private protected ChatEvent() { }
}

public sealed record ThinkingDelta(string Text) : ChatEvent;

public sealed record ContentDelta(string Text) : ChatEvent;

public sealed record ToolCallsReceived(IReadOnlyList<LlmToolCall> Calls) : ChatEvent;

public sealed record ChatDone(
    string? DoneReason,
    long? PromptEvalCount,
    long? EvalCount,
    TimeSpan? LoadDuration,
    TimeSpan? TotalDuration) : ChatEvent;

public enum LlmErrorKind
{
    Unreachable,
    ModelNotFound,
    ServerError,
    BadResponse,
    Timeout,
}

/// <summary>Message is raw detail for logs (Ollama's text when available); Host maps Kind to localized text.</summary>
public sealed class LlmException(LlmErrorKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public LlmErrorKind Kind { get; } = kind;
}

public interface ILlmProvider
{
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct);

    Task<ModelInfo> GetModelInfoAsync(string model, CancellationToken ct);

    IAsyncEnumerable<ChatEvent> ChatStreamAsync(ChatRequest request, CancellationToken ct);
}
