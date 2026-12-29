using System.ComponentModel;
using Aiutocad.Core.AskUser;
using Aiutocad.Llm;
using Aiutocad.Ui.Resources;

namespace Aiutocad.Ui.Chat;

public enum AskCardState
{
    Open,
    Submitted,
    Cancelled,
    Stopped,
}

/// <summary>
/// ask_user card (ADR-008). Answers can change freely until Submit; then the card is read-only.
/// <see cref="Completion"/> completes with the tool outcome; waiting is just an awaited Task and holds no lock.
/// </summary>
public sealed class AskUserCardViewModel : INotifyPropertyChanged
{
    private readonly AskUserParams _params;
    private readonly TaskCompletionSource<ToolOutcome> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AskCardState _state = AskCardState.Open;
    private string _errorText = "";

    // Never disposed: no timer or wait handle is used, and a late pick may still hold the token.
    private readonly CancellationTokenSource _closed = new();

    public AskUserCardViewModel(AskUserParams parameters, Texts texts, IPointPicker? picker = null)
    {
        _params = parameters;
        Texts = texts;
        Questions = [.. parameters.Questions.Select(q => Make(q, texts, picker, _closed.Token))];
        foreach (var f in Questions)
        {
            f.Modified += OnFieldModified;
        }
        SubmitCommand = new RelayCommand(Submit, () => IsOpen && CanSubmit());
        CancelCommand = new RelayCommand(Cancel, () => IsOpen);
        texts.PropertyChanged += OnTextsChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts Texts { get; }

    public IReadOnlyList<AskFieldViewModel> Questions { get; }

    public RelayCommand SubmitCommand { get; }

    public RelayCommand CancelCommand { get; }

    public Task<ToolOutcome> Completion => _done.Task;

    public AskCardState State
    {
        get => _state;
        private set
        {
            _state = value;
            foreach (var f in Questions)
            {
                f.IsReadOnly = value != AskCardState.Open;
            }
            if (value != AskCardState.Open)
            {
                _closed.Cancel();
            }
            Raise(nameof(State));
            Raise(nameof(IsOpen));
            Raise(nameof(IsClosed));
            Raise(nameof(StateText));
            SubmitCommand.Raise();
            CancelCommand.Raise();
        }
    }

    public bool IsOpen => _state == AskCardState.Open;

    public bool IsClosed => !IsOpen;

    public string StateText => _state switch
    {
        AskCardState.Submitted => Texts["AskStateAnswered"],
        AskCardState.Cancelled => Texts["AskStateCancelled"],
        AskCardState.Stopped => Texts["AskStateStopped"],
        _ => "",
    };

    /// <summary>Card-level problem (generic resource text); empty when none.</summary>
    public string ErrorText
    {
        get => _errorText;
        private set
        {
            _errorText = value;
            Raise(nameof(ErrorText));
        }
    }

    /// <summary>Closes the card because the user pressed Stop; the awaiting executor sees the cancelled token.</summary>
    public void Stop()
    {
        if (IsOpen)
        {
            State = AskCardState.Stopped;
        }
    }

    private static AskFieldViewModel Make(Question q, Texts texts, IPointPicker? picker, CancellationToken closed) => q.Type switch
    {
        QuestionType.PickInDrawing => new PointFieldViewModel(q, texts, picker, closed),
        QuestionType.Choice => new ChoiceFieldViewModel(q, texts),
        QuestionType.MultiChoice => new MultiChoiceFieldViewModel(q, texts),
        QuestionType.Number => new NumberFieldViewModel(q, texts),
        QuestionType.Text => new TextFieldViewModel(q, texts),
        _ => new ConfirmFieldViewModel(q, texts),
    };

    private bool TryCollect(out Dictionary<string, Answer> answers)
    {
        answers = [];
        foreach (var f in Questions)
        {
            if (!f.TryGetAnswer(out var a))
            {
                return false;
            }
            answers[f.Id] = a;
        }
        return AskUserAnswers.Validate(_params, answers).Count == 0;
    }

    private bool CanSubmit() => TryCollect(out _);

    private Task Submit()
    {
        if (!IsOpen)
        {
            return Task.CompletedTask;
        }
        if (!TryCollect(out var answers))
        {
            // Should not happen (the button is disabled); never throw, stay open.
            ErrorText = Texts["AskInvalid"];
            return Task.CompletedTask;
        }
        ErrorText = "";
        State = AskCardState.Submitted;
        _done.TrySetResult(new ToolOutcome.Completed(AskUserAnswers.ToResult(_params, answers)));
        return Task.CompletedTask;
    }

    private Task Cancel()
    {
        if (IsOpen)
        {
            State = AskCardState.Cancelled;
            _done.TrySetResult(new ToolOutcome.UserCancelled());
        }
        return Task.CompletedTask;
    }

    private void OnFieldModified()
    {
        if (ErrorText.Length > 0)
        {
            ErrorText = "";
        }
        SubmitCommand.Raise();
    }

    private void OnTextsChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var f in Questions)
        {
            f.RefreshState();
        }
        Raise(nameof(StateText));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
