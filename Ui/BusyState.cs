namespace Aiutocad.Ui;

/// <summary>Shared by chat and form so only one of them runs at a time. Main thread only.</summary>
public sealed class BusyState
{
    public event EventHandler? Changed;

    public bool IsBusy { get; private set; }

    public bool TryEnter()
    {
        if (IsBusy)
        {
            return false;
        }
        IsBusy = true;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Exit()
    {
        IsBusy = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
