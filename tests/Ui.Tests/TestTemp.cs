namespace Aiutocad.Ui.Tests;

/// <summary>One temp root per test process, deleted after the run, so tests that skip cleanup leave nothing behind.</summary>
public sealed class TestTemp : IDisposable
{
    public static readonly string Root = Path.Combine(Path.GetTempPath(), $"aiutocad-uitests-{Environment.ProcessId}");

    public static string NewDir() => Path.Combine(Root, Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch (IOException)
        {
            // A file still open must not fail the run; the next run uses another process id.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
