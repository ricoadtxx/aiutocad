using System.ComponentModel;
using System.Windows.Input;

namespace Aiutocad.Ui.Chat;

public enum MessageKind
{
    User,
    Assistant,
    Error,
    Info,
    Ask,
    Confirm,
}

/// <summary>A chat line. Kind Ask carries an ask_user <see cref="Card"/>, kind Confirm a <see cref="Confirm"/> card (shown by DataTemplates) instead of text.</summary>
public sealed class ChatItem(MessageKind kind, string text, AskUserCardViewModel? card = null, ConfirmCardViewModel? confirm = null) : INotifyPropertyChanged
{
    private string _text = text;

    public event PropertyChangedEventHandler? PropertyChanged;

    public MessageKind Kind { get; } = kind;

    public AskUserCardViewModel? Card { get; } = card;

    public ConfirmCardViewModel? Confirm { get; } = confirm;

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        }
    }
}

public sealed record ModelItem(string Name, bool SupportsTools);

public sealed record LanguageOption(string Code, string Name);

public enum ChatStatus
{
    Checking,
    OllamaUnreachable,
    NoToolModel,
    Ready,
    Busy,
}

/// <summary>The run delegate must handle its own exceptions: Execute is async void.</summary>
public sealed class RelayCommand(Func<Task> run, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public async void Execute(object? parameter) => await run();

    public void Raise() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
