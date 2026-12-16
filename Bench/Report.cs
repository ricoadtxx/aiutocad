using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Aiutocad.Bench;

public static class Report
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string FileName(DateOnly date, string model, string suite, int runs)
    {
        var safe = new StringBuilder();
        foreach (var ch in model + "-" + suite)
        {
            safe.Append(char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-' ? ch : '-');
        }
        return $"{date.ToString("yyyy-MM-dd", Inv)}-{safe}-r{runs}.md";
    }

    /// <summary>Creates the folder if needed and returns the written file path.</summary>
    public static string Write(string dir, DateOnly date, string model, string suite, int runs, int numCtx, IReadOnlyList<CaseResult> results)
    {
        Directory.CreateDirectory(dir);
        // Never overwrite an earlier result: it may be the regression baseline.
        var path = Path.Combine(dir, FileName(date, model, suite, runs));
        for (var n = 2; File.Exists(path); n++)
        {
            path = Path.Combine(dir, Path.GetFileNameWithoutExtension(FileName(date, model, suite, runs)) + $"-{n}.md");
        }
        File.WriteAllText(path, Render(date, model, suite, runs, numCtx, results));
        return path;
    }

    public static string Render(DateOnly date, string model, string suite, int runs, int numCtx, IReadOnlyList<CaseResult> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Benchmark {model} / {suite}").AppendLine();
        sb.AppendLine($"- model: {model}");
        sb.AppendLine($"- suite: {suite}");
        sb.AppendLine($"- runs: {runs}");
        sb.AppendLine($"- date: {date.ToString("yyyy-MM-dd", Inv)}");
        sb.AppendLine($"- num_ctx: {numCtx}");
        sb.AppendLine($"- os: {RuntimeInformation.OSDescription}").AppendLine();
        sb.AppendLine($"Overall: {Pct(results)} ({results.Count(r => r.Pass)}/{results.Count})").AppendLine();

        sb.AppendLine("## By language").AppendLine();
        foreach (var g in results.GroupBy(r => r.Case.Lang).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"- {g.Key}: {Pct(g)} ({g.Count(r => r.Pass)}/{g.Count()})");
        }
        sb.AppendLine().AppendLine("## By expected tool").AppendLine();
        foreach (var g in results.GroupBy(r => Expected(r.Case.Expect, withArgs: false))
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"- {g.Key}: {Pct(g)} ({g.Count(r => r.Pass)}/{g.Count()})");
        }

        var lat = Latencies(results);
        sb.AppendLine().AppendLine("## Latency (ms, after an unscored warm-up, errors excluded)").AppendLine();
        sb.AppendLine(lat.Count == 0
            ? "n/a"
            : $"mean {lat.Average().ToString("F0", Inv)}, p50 {Percentile(lat, 50).ToString("F0", Inv)}, p90 {Percentile(lat, 90).ToString("F0", Inv)}");

        sb.AppendLine().AppendLine("## Failed cases").AppendLine();
        var failed = results.Where(r => !r.Pass).ToList();
        if (failed.Count == 0)
        {
            sb.AppendLine("None.");
        }
        else
        {
            sb.AppendLine("| id | run | prompt | expected | got |").AppendLine("|---|---|---|---|---|");
            foreach (var r in failed)
            {
                var exp = Expected(r.Case.Expect, withArgs: true);
                sb.AppendLine($"| {r.Case.Id} | {r.Run} | {Cell(r.Case.Prompt)} | {Cell(exp)} | {Cell(Why(r))} |");
            }
        }
        return sb.ToString();
    }

    public static string Summary(IReadOnlyList<CaseResult> results) =>
        $"pass {Pct(results)} ({results.Count(r => r.Pass)}/{results.Count}), "
        + (Latencies(results) is { Count: > 0 } lat ? $"p50 {Percentile(lat, 50).ToString("F0", Inv)} ms" : "no latency");

    private static List<double> Latencies(IReadOnlyList<CaseResult> results) =>
        results.Where(r => r.Error is null).Select(r => r.LatencyMs).Order().ToList();

    private static string Expected(Expect e, bool withArgs)
    {
        var parts = new List<string>();
        if (e.Tools is { Count: > 0 } t)
        {
            parts.Add(string.Join("|", t) + (withArgs && e.Args is { } a ? " " + a.GetRawText() : ""));
        }
        if (e.NoTool)
        {
            parts.Add("(no_tool)");
        }
        return string.Join(" or ", parts);
    }

    private static string Why(CaseResult r)
    {
        var flags = new List<string>();
        if (!r.ToolOk) { flags.Add("wrong tool"); }
        if (r.ArgsValid == false) { flags.Add("invalid args"); }
        if (r.ArgsOkOrNull == false) { flags.Add("args mismatch"); }
        return flags.Count == 0 ? r.Got : $"{r.Got} ({string.Join(", ", flags)})";
    }

    private static string Pct(IEnumerable<CaseResult> rs)
    {
        var l = rs.ToList();
        return (l.Count == 0 ? 0 : 100.0 * l.Count(r => r.Pass) / l.Count).ToString("F1", Inv) + "%";
    }

    // Nearest-rank percentile on a sorted list.
    private static double Percentile(List<double> sorted, int p) =>
        sorted.Count == 0 ? 0 : sorted[Math.Max(0, (int)Math.Ceiling(p / 100.0 * sorted.Count) - 1)];

    private static string Cell(string s) => s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
}
