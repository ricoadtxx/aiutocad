using System.Diagnostics;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Core.Tools.Survey;
using Aiutocad.Llm;

namespace Aiutocad.Bench;

public static class Runner
{
    /// <summary>Same registry order as Host/Commands.cs.</summary>
    public static ToolRegistry ProductRegistry()
    {
        var r = new ToolRegistry();
        r.Add(AskUserTool.Definition);
        foreach (var t in QueryTools.All.Concat(SurveyTools.All).Concat(DrawTools.All))
        {
            r.Add(t);
        }
        return r;
    }

    /// <summary>One request per case and run, exactly like the first round of the product. Tools are never executed.</summary>
    public static async Task<List<CaseResult>> RunAsync(
        ILlmProvider llm, ToolRegistry registry, string model, IReadOnlyList<SuiteCase> cases, int runs,
        Action<CaseResult>? progress, CancellationToken ct)
    {
        var results = new List<CaseResult>();

        // Unscored warm-up: keeps the cold model load out of the latency numbers. An unreachable Ollama or a
        // missing model throws here, so a broken setup stops before 31 x runs failing requests.
        var warmUp = new ChatRequest(model, [new ChatMessage(ChatRole.System, SystemPrompt.Text), new ChatMessage(ChatRole.User, "hi")], registry.All);
        await foreach (var _ in llm.ChatStreamAsync(warmUp, ct))
        {
        }

        for (var run = 1; run <= runs; run++)
        {
            foreach (var c in cases)
            {
                var request = new ChatRequest(
                    model,
                    [new ChatMessage(ChatRole.System, SystemPrompt.Text), new ChatMessage(ChatRole.User, c.Prompt)],
                    registry.All);
                var sw = Stopwatch.StartNew();
                CaseResult result;
                try
                {
                    var calls = new List<LlmToolCall>();
                    await foreach (var ev in llm.ChatStreamAsync(request, ct))
                    {
                        if (ev is ToolCallsReceived t)
                        {
                            calls.AddRange(t.Calls);
                        }
                    }
                    result = Scoring.Score(registry, c, run, calls, sw.Elapsed.TotalMilliseconds);
                }
                catch (LlmException ex)
                {
                    result = Scoring.Failure(c, run, $"{ex.Kind}: {ex.Message}", sw.Elapsed.TotalMilliseconds);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    result = Scoring.Failure(c, run, $"{ex.GetType().Name}: {ex.Message}", sw.Elapsed.TotalMilliseconds);
                }
                results.Add(result);
                progress?.Invoke(result);
            }
        }
        return results;
    }
}
