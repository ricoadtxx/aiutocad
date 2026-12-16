using System.Globalization;
using Aiutocad.Bench;
using Aiutocad.Llm;

const string Usage = "Usage: dotnet run -c Release --project Bench -- --model <name> --suite <name> [--runs N]";

// Same values as OllamaDefaults in Ui/Settings/AppSettings.cs (Bench must not reference Ui). Keep in sync.
const int NumCtx = 8192;
const string KeepAlive = "30m";

string? model = null, suiteName = null;
var runs = 1;
for (var i = 0; i < args.Length; i++)
{
    var next = i + 1 < args.Length ? args[i + 1] : null;
    switch (args[i])
    {
        case "--model" when next is not null: model = next; i++; break;
        case "--suite" when next is not null: suiteName = next; i++; break;
        case "--runs" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0: runs = n; i++; break;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
if (model is null || suiteName is null || suiteName.IndexOfAny(['/', '\\', ':']) >= 0)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

var suitePath = Path.Combine(AppContext.BaseDirectory, "suites", suiteName + ".json");
if (!File.Exists(suitePath))
{
    Console.Error.WriteLine($"Suite not found: {suitePath}");
    return 2;
}
var cases = Suite.Load(suitePath);

var repo = new DirectoryInfo(Directory.GetCurrentDirectory());
while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "AIUTOCAD.slnx")))
{
    repo = repo.Parent;
}
var outDir = Path.Combine(repo?.FullName ?? Directory.GetCurrentDirectory(), "docs", "bench", "results");

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
var llm = new OllamaProvider(http, new OllamaOptions(NumCtx, KeepAlive));
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

Console.WriteLine($"model {model}, suite {suiteName}, {cases.Count} cases x {runs} run(s)");
var results = await Runner.RunAsync(llm, Runner.ProductRegistry(), model, cases, runs,
    r => Console.WriteLine($"{(r.Pass ? "PASS" : "FAIL")} {r.Case.Id} #{r.Run} {r.LatencyMs:F0} ms"), cts.Token);

var today = DateOnly.FromDateTime(DateTime.Now);
var file = Report.Write(outDir, today, model, suiteName, runs, NumCtx, results);
Console.WriteLine(Report.Summary(results));
Console.WriteLine($"report: {file}");
return 0;
