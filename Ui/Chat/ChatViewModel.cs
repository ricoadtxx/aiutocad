using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Llm;
using Aiutocad.Ui.Resources;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Chat;

/// <summary>
/// Runs on the WPF/AutoCAD main thread, so nothing here uses ConfigureAwait(false) or blocks:
/// the tool executor must be called on this thread (ADR-002).
/// </summary>
public sealed class ChatViewModel : INotifyPropertyChanged, IUserConfirmation
{
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(75);

    private readonly ILlmProvider _llm;
    private readonly ToolRegistry _tools;
    private readonly IToolExecutor _executor;
    private readonly SettingsStore _store;
    private readonly TimeProvider _time;
    private readonly BusyState _busy;
    private readonly IPointPicker? _picker;
    private readonly List<ChatMessage> _history = [new(ChatRole.System, SystemPrompt.Text)];
    private AppSettings _settings;
    private ChatStatus _status = ChatStatus.Checking;
    private ModelItem? _selectedModel;
    private string _input = "";
    private CancellationTokenSource? _cts;
    private bool _refreshing;

    // Streaming batch state (one run at a time).
    private readonly StringBuilder _pending = new();
    private ChatItem? _assistant;
    private long _lastFlush;

    public ChatViewModel(ILlmProvider llm, ToolRegistry tools, IToolExecutor executor, SettingsStore store, TimeProvider time, BusyState? busy = null, IPointPicker? picker = null)
    {
        _llm = llm;
        _tools = tools;
        _executor = new AskUserExecutor(this, executor);
        _store = store;
        _time = time;
        _busy = busy ?? new BusyState();
        _picker = picker;
        _settings = store.Load();
        Texts = new Texts(CultureInfo.GetCultureInfo(_settings.Language));
        LanguageOptions = [new("id", Texts["LanguageId"]), new("en", Texts["LanguageEn"])];
        SendCommand = new RelayCommand(SendAsync, () => Status == ChatStatus.Ready && !_busy.IsBusy && !string.IsNullOrWhiteSpace(Input));
        _busy.Changed += (_, _) => SendCommand.Raise();
        StopCommand = new RelayCommand(() => { _cts?.Cancel(); return Task.CompletedTask; }, () => Status == ChatStatus.Busy);
        RefreshCommand = new RelayCommand(RefreshModelsAsync, () => Status != ChatStatus.Busy && !_refreshing);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts Texts { get; }

    public ObservableCollection<ChatItem> Messages { get; } = [];

    public ObservableCollection<ModelItem> Models { get; } = [];

    public IReadOnlyList<LanguageOption> LanguageOptions { get; }

    public RelayCommand SendCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public ChatStatus Status
    {
        get => _status;
        private set
        {
            _status = value;
            Raise(nameof(Status));
            Raise(nameof(StatusText));
            SendCommand.Raise();
            StopCommand.Raise();
            RefreshCommand.Raise();
        }
    }

    public string StatusText => Texts[_status switch
    {
        ChatStatus.Checking => "StatusChecking",
        ChatStatus.OllamaUnreachable => "StatusUnreachable",
        ChatStatus.NoToolModel => "StatusNoToolModel",
        ChatStatus.Busy => "StatusBusy",
        _ => "StatusReady",
    }];

    public string Input
    {
        get => _input;
        set
        {
            _input = value;
            Raise(nameof(Input));
            SendCommand.Raise();
        }
    }

    /// <summary>Only tool-capable models can be selected; other values are ignored.</summary>
    public ModelItem? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (value is null || !value.SupportsTools || value == _selectedModel)
            {
                return;
            }
            _selectedModel = value;
            Raise(nameof(SelectedModel));
            if (_settings.Model != value.Name)
            {
                _settings = _settings with { Model = value.Name };
                _store.Save(_settings);
            }
            SendCommand.Raise();
        }
    }

    public string Language
    {
        get => _settings.Language;
        set
        {
            if (!SettingsStore.IsSupported(value) || value == _settings.Language)
            {
                return;
            }
            _settings = _settings with { Language = value };
            Texts.Culture = CultureInfo.GetCultureInfo(value);
            _store.Save(_settings);
            Raise(string.Empty);
        }
    }

    public async Task RefreshModelsAsync()
    {
        if (Status == ChatStatus.Busy || _refreshing)
        {
            return;
        }
        _refreshing = true;
        Status = ChatStatus.Checking;
        var found = new List<ModelItem>();
        try
        {
            foreach (var name in await _llm.ListModelsAsync(CancellationToken.None))
            {
                try
                {
                    found.Add(new ModelItem(name, (await _llm.GetModelInfoAsync(name, CancellationToken.None)).SupportsTools));
                }
                catch (LlmException e) when (e.Kind != LlmErrorKind.Unreachable)
                {
                    // Skip one model Ollama cannot describe; the rest stay usable.
                }
            }
        }
        catch (LlmException e) when (e.Kind == LlmErrorKind.Unreachable)
        {
            _refreshing = false;
            Status = ChatStatus.OllamaUnreachable;
            return;
        }
        catch (LlmException e)
        {
            // Raw detail (e.Message) is for logging later; the user sees only the mapped text.
            AddItem(MessageKind.Error, ErrorText(e.Kind));
        }
        catch (Exception)
        {
            AddItem(MessageKind.Error, Texts["ErrorUnexpected"]);
        }

        Models.Clear();
        foreach (var m in found)
        {
            Models.Add(m);
        }
        _selectedModel = null;
        SelectedModel = found.FirstOrDefault(m => m.SupportsTools && m.Name == _settings.Model)
            ?? found.FirstOrDefault(m => m.SupportsTools);
        Raise(nameof(SelectedModel));
        _refreshing = false;
        Status = _selectedModel is null ? ChatStatus.NoToolModel : ChatStatus.Ready;
    }

    public async Task SendAsync()
    {
        var text = Input.Trim();
        if (text.Length == 0 || Status != ChatStatus.Ready || _selectedModel is null || !_busy.TryEnter())
        {
            return;
        }
        using var cts = _cts = new CancellationTokenSource();
        try
        {
            // Inside the try, so the finally always releases busy.
            Input = "";
            Status = ChatStatus.Busy;
            AddItem(MessageKind.User, text);
            _assistant = null;
            _lastFlush = _time.GetTimestamp();
            try
            {
                var loop = new AgentLoop(_llm, _tools, _executor, new AgentOptions(_selectedModel.Name));
                await foreach (var ev in loop.RunAsync(_history, text, cts.Token))
                {
                    Handle(ev);
                }
            }
            finally
            {
                Flush();
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            AddItem(MessageKind.Info, Texts["StopCancelled"]);
        }
        catch (LlmException e)
        {
            AddItem(MessageKind.Error, ErrorText(e.Kind));
        }
        catch (Exception)
        {
            AddItem(MessageKind.Error, Texts["ErrorUnexpected"]);
        }
        finally
        {
            _cts = null;
            _assistant = null;
            _busy.Exit();
            Status = ChatStatus.Ready;
        }
    }

    private void Handle(AgentEvent ev)
    {
        switch (ev)
        {
            case AgentThinking:
                // Dropped in 5a; a later setting may show it.
                break;
            case AgentContent c:
                _pending.Append(c.Text);
                if (_time.GetElapsedTime(_lastFlush) >= FlushInterval)
                {
                    Flush();
                }
                break;
            case ToolStarted s:
                ToolInfo(MessageKind.Info, "InfoToolStarted", s.Tool.Name);
                break;
            case ToolFinished f:
                ToolInfo(MessageKind.Info, f.Result.Ok ? "InfoToolFinished" : "InfoToolFailed", f.Tool.Name);
                break;
            case ToolRejected r:
                ToolInfo(MessageKind.Info, "InfoToolRejected", r.Name);
                break;
            case AgentFinished { Reason: AgentStopReason.UserCancelled }:
                AddItem(MessageKind.Info, Texts["StopCancelled"]);
                break;
            case AgentFinished { Reason: AgentStopReason.RetryLimitReached }:
                AddItem(MessageKind.Error, Texts["StopRetryLimit"]);
                break;
            case AgentFinished { Reason: AgentStopReason.RoundLimitReached }:
                AddItem(MessageKind.Error, Texts["StopRoundLimit"]);
                break;
        }
    }

    private void ToolInfo(MessageKind kind, string key, string toolName)
    {
        Flush();
        _assistant = null; // text after a tool call starts a new assistant item, keeping order
        AddItem(kind, Texts.Format(key, toolName));
    }

    private void Flush()
    {
        _lastFlush = _time.GetTimestamp();
        if (_pending.Length == 0)
        {
            return;
        }
        if (_assistant is null)
        {
            _assistant = AddItem(MessageKind.Assistant, "");
        }
        // The panel shows plain text, but models still emit Markdown bold despite the system prompt. Stripping the whole
        // text each time also catches a "**" split across chunks. History keeps the raw reply.
        _assistant.Text = (_assistant.Text + _pending).Replace("**", "", StringComparison.Ordinal);
        _pending.Clear();
    }

    /// <summary>Shows the card and waits for it; no lock, no timeout (ADR-008). Stop closes the card and throws.</summary>
    private async Task<ToolOutcome> AskAsync(AskUserParams parameters, CancellationToken ct)
    {
        var card = new AskUserCardViewModel(parameters, Texts, _picker);
        Flush();
        _assistant = null;
        Messages.Add(new ChatItem(MessageKind.Ask, "", card));
        try
        {
            return await card.Completion.WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            card.Stop(); // closes the card (no-op if it was already answered)
            throw;
        }
    }

    /// <summary>Shows the confirmation card and waits for it; no lock, no timeout. Stop closes the card and throws.</summary>
    public async Task<bool> ConfirmAsync(ActionPlan plan, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); // no stopped card for a turn that was already stopped
        var card = new ConfirmCardViewModel(plan, Texts);
        Flush();
        _assistant = null;
        Messages.Add(new ChatItem(MessageKind.Confirm, "", confirm: card));
        try
        {
            return await card.Completion.WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            card.Stop(); // closes the card (no-op if it was already answered)
            throw;
        }
    }

    private sealed class AskUserExecutor(ChatViewModel owner, IToolExecutor inner) : IToolExecutor
    {
        public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct) =>
            tool.Name == AskUserTool.Definition.Name && parameters is AskUserParams p
                ? owner.AskAsync(p, ct)
                : inner.ExecuteAsync(tool, parameters, ct);
    }

    private ChatItem AddItem(MessageKind kind, string text)
    {
        var item = new ChatItem(kind, text);
        Messages.Add(item);
        return item;
    }

    private string ErrorText(LlmErrorKind kind) => Texts[kind switch
    {
        LlmErrorKind.Unreachable => "ErrorUnreachable",
        LlmErrorKind.ModelNotFound => "ErrorModelNotFound",
        LlmErrorKind.ServerError => "ErrorServer",
        LlmErrorKind.BadResponse => "ErrorBadResponse",
        LlmErrorKind.Timeout => "ErrorTimeout",
        _ => "ErrorUnexpected",
    }];

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
