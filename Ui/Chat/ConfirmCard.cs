using System.ComponentModel;
using Aiutocad.Core.Tools;
using Aiutocad.Ui.Resources;

namespace Aiutocad.Ui.Chat;

public enum ConfirmCardState
{
    Open,
    Confirmed,
    Cancelled,
    Stopped,
}

/// <summary>
/// Confirmation card for a writing tool's <see cref="ActionPlan"/>. <see cref="Completion"/> is true after Run, false after Cancel;
/// waiting is just an awaited Task (no lock, no timeout). Run and Cancel work once; Stop closes an open card.
/// </summary>
public sealed class ConfirmCardViewModel : INotifyPropertyChanged
{
    private readonly ActionPlan _plan;
    private readonly TaskCompletionSource<bool> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ConfirmCardState _state = ConfirmCardState.Open;

    public ConfirmCardViewModel(ActionPlan plan, Texts texts)
    {
        _plan = plan;
        Texts = texts;
        RunCommand = new RelayCommand(Run, () => IsOpen);
        CancelCommand = new RelayCommand(Cancel, () => IsOpen);
        texts.PropertyChanged += OnTextsChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts Texts { get; }

    public RelayCommand RunCommand { get; }

    public RelayCommand CancelCommand { get; }

    public Task<bool> Completion => _done.Task;

    public string Title => Texts["ConfirmTitle"];

    public IReadOnlyList<string> Summary => [.. _plan.Facts.Select(Render)];

    public IReadOnlyList<string> Warnings => [.. _plan.Warnings.Select(Render)];

    public bool HasWarnings => _plan.Warnings.Count > 0;

    public string ObjectCountText => Texts.Format("ConfirmObjectCount", _plan.ObjectCount);

    public ConfirmCardState State
    {
        get => _state;
        private set
        {
            _state = value;
            Raise(nameof(State));
            Raise(nameof(IsOpen));
            Raise(nameof(IsClosed));
            Raise(nameof(StateText));
            RunCommand.Raise();
            CancelCommand.Raise();
        }
    }

    public bool IsOpen => _state == ConfirmCardState.Open;

    public bool IsClosed => !IsOpen;

    public string StateText => _state switch
    {
        ConfirmCardState.Confirmed => Texts["ConfirmStateConfirmed"],
        ConfirmCardState.Cancelled => Texts["ConfirmStateCancelled"],
        ConfirmCardState.Stopped => Texts["ConfirmStateStopped"],
        _ => "",
    };

    /// <summary>Closes the card because the user pressed Stop; the awaiting caller sees the cancelled token.</summary>
    public void Stop()
    {
        if (IsOpen)
        {
            State = ConfirmCardState.Stopped;
        }
    }

    // A missing key or bad argument count never throws and never shows a raw key: the generic text is shown instead.
    private string Render(PlanItem item)
    {
        if (Texts[item.Key] == item.Key)
        {
            return Texts["ConfirmUnknownItem"];
        }
        try
        {
            return Texts.Format(item.Key, [.. item.Args]);
        }
        catch (FormatException)
        {
            return Texts["ConfirmUnknownItem"];
        }
    }

    private Task Run()
    {
        if (IsOpen)
        {
            State = ConfirmCardState.Confirmed;
            _done.TrySetResult(true);
        }
        return Task.CompletedTask;
    }

    private Task Cancel()
    {
        if (IsOpen)
        {
            State = ConfirmCardState.Cancelled;
            _done.TrySetResult(false);
        }
        return Task.CompletedTask;
    }

    private void OnTextsChanged(object? sender, PropertyChangedEventArgs e)
    {
        Raise(nameof(Title));
        Raise(nameof(Summary));
        Raise(nameof(Warnings));
        Raise(nameof(ObjectCountText));
        Raise(nameof(StateText));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
