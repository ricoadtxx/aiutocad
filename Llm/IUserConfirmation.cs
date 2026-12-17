using Aiutocad.Core.Tools;

namespace Aiutocad.Llm;

/// <summary>
/// Asks the user to confirm a writing tool's plan. true = Run, false = Cancel; Stop throws OperationCanceledException.
/// Implementations must not block the caller's thread and must not hold a DocumentLock while waiting.
/// </summary>
public interface IUserConfirmation
{
    Task<bool> ConfirmAsync(ActionPlan plan, CancellationToken ct);
}
