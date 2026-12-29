namespace Aiutocad.Ui.Chat;

/// <summary>Lets the user point at a location in the drawing. Implemented by the host.</summary>
public interface IPointPicker
{
    /// <summary>Call on the UI thread. <paramref name="ct"/> is cancelled when the card closes.</summary>
    Task<PickResult> PickPointAsync(string prompt, CancellationToken ct);
}

public enum PickFailure
{
    NoDocument,
    Busy,
    Error,
}

public abstract record PickResult
{
    private PickResult() { }

    /// <summary>Drawing units, WCS.</summary>
    public sealed record Point(double X, double Y) : PickResult;

    public sealed record Cancelled : PickResult;

    public sealed record Failed(PickFailure Reason) : PickResult;
}
