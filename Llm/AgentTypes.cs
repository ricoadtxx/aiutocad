using Aiutocad.Core.Tools;

namespace Aiutocad.Llm;

/// <summary>Implemented by Host. Preview, confirmation, DocumentLock and main-thread work belong to the executor, not the loop.</summary>
public interface IToolExecutor
{
    Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct);
}

public abstract record ToolOutcome
{
    private protected ToolOutcome() { }

    public sealed record Completed(ToolResult Result) : ToolOutcome;

    /// <summary>The user pressed cancel in a dialog or confirmation card.</summary>
    public sealed record UserCancelled : ToolOutcome;
}

public sealed record AgentOptions(string Model, bool? Think = null, int MaxInvalidRetries = 2, int MaxRounds = 10)
{
    public string Model { get; } = string.IsNullOrWhiteSpace(Model)
        ? throw new ArgumentException("Model is required.", nameof(Model))
        : Model;

    /// <summary>ADR-004: after a rejected call the model may retry at most this many times.</summary>
    public int MaxInvalidRetries { get; } = MaxInvalidRetries < 0
        ? throw new ArgumentOutOfRangeException(nameof(MaxInvalidRetries), "Must be >= 0.")
        : MaxInvalidRetries;

    // shortcut: 10 is a guess; revisit after the first model benchmark.
    public int MaxRounds { get; } = MaxRounds < 1
        ? throw new ArgumentOutOfRangeException(nameof(MaxRounds), "Must be >= 1.")
        : MaxRounds;
}

public enum AgentStopReason
{
    Completed,
    UserCancelled,
    RetryLimitReached,
    RoundLimitReached,
}

public abstract record AgentEvent
{
    private protected AgentEvent() { }
}

public sealed record AgentThinking(string Text) : AgentEvent;

public sealed record AgentContent(string Text) : AgentEvent;

public sealed record ToolRejected(string Name, IReadOnlyList<ToolError> Errors) : AgentEvent;

public sealed record ToolStarted(ToolDefinition Tool, object Parameters) : AgentEvent;

public sealed record ToolFinished(ToolDefinition Tool, ToolResult Result) : AgentEvent;

public sealed record AgentFinished(AgentStopReason Reason) : AgentEvent;
