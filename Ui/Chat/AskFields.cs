using System.ComponentModel;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools.Draw;
using Aiutocad.Ui.Resources;

namespace Aiutocad.Ui.Chat;

/// <summary>
/// One question inside an ask_user card. Error texts come from resources (never Core's English, model-facing text).
/// An untouched field shows no error but is still invalid.
/// </summary>
public abstract class AskFieldViewModel : INotifyPropertyChanged
{
    private bool _touched;
    private bool _readOnly;

    private protected AskFieldViewModel(Question question, Texts texts)
    {
        Id = question.Id;
        Prompt = question.Prompt;
        Texts = texts;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal event Action? Modified;

    public string Id { get; }

    /// <summary>The model's question text, shown as is.</summary>
    public string Prompt { get; }

    public Texts Texts { get; }

    public bool IsReadOnly
    {
        get => _readOnly;
        internal set
        {
            _readOnly = value;
            Raise(nameof(IsReadOnly));
            Raise(nameof(IsEditable));
            RefreshState();
        }
    }

    public bool IsEditable => !_readOnly;

    public bool IsValid => Error() is null;

    // A closed card cannot be corrected, so it shows no error.
    public string ErrorText => _touched && !_readOnly ? Error() ?? "" : "";

    public abstract bool TryGetAnswer(out Answer answer);

    /// <summary>Resource text of the current problem, or null when the answer is valid.</summary>
    private protected abstract string? Error();

    /// <summary>Call after applying a user change. Setters must return early when <see cref="IsReadOnly"/>.</summary>
    private protected void Changed()
    {
        _touched = true;
        RefreshState();
        Modified?.Invoke();
    }

    internal void RefreshState()
    {
        Raise(nameof(IsValid));
        Raise(nameof(ErrorText));
        OnRefresh();
    }

    /// <summary>For state that depends on read-only or the UI language.</summary>
    private protected virtual void OnRefresh() { }

    private protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Selectable option; the owner decides what selecting means (single or several).</summary>
public sealed class AskOption(string text, Func<AskOption, bool> isSelected, Action<AskOption, bool> set) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text { get; } = text;

    public bool IsSelected
    {
        get => isSelected(this);
        set => set(this, value);
    }

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
}

public sealed class ChoiceFieldViewModel : AskFieldViewModel
{
    private AskOption? _selected;
    private string _other = "";

    internal ChoiceFieldViewModel(Question q, Texts texts) : base(q, texts) =>
        Options = [.. (q.Options ?? []).Select(o => new AskOption(o, x => x == _selected, Select))];

    public IReadOnlyList<AskOption> Options { get; }

    public string OtherText
    {
        get => _other;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _other = value ?? "";
            Raise(nameof(OtherText));
            // Last input wins, so the screen always shows the answer that is sent.
            if (_other.Trim().Length > 0 && _selected is not null)
            {
                _selected = null;
                RefreshOptions();
            }
            Changed();
        }
    }

    private void Select(AskOption option, bool on)
    {
        // Radio style: unchecking happens only by checking another option.
        if (!on || IsReadOnly)
        {
            return;
        }
        _selected = option;
        _other = "";
        Raise(nameof(OtherText));
        RefreshOptions();
        Changed();
    }

    private void RefreshOptions()
    {
        foreach (var o in Options)
        {
            o.Refresh();
        }
    }

    private string? Value => _other.Trim().Length > 0 ? _other.Trim() : _selected?.Text;

    private protected override string? Error() => Value is null ? Texts["AskRequired"] : null;

    public override bool TryGetAnswer(out Answer answer)
    {
        var v = Value;
        answer = new ChoiceAnswer(v ?? "");
        return v is not null;
    }
}

public sealed class MultiChoiceFieldViewModel : AskFieldViewModel
{
    private readonly HashSet<AskOption> _checked = [];
    private string _other = "";

    internal MultiChoiceFieldViewModel(Question q, Texts texts) : base(q, texts) =>
        Options = [.. (q.Options ?? []).Select(o => new AskOption(o, x => _checked.Contains(x), Toggle))];

    public IReadOnlyList<AskOption> Options { get; }

    public string OtherText
    {
        get => _other;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _other = value ?? "";
            Raise(nameof(OtherText));
            Changed();
        }
    }

    private void Toggle(AskOption option, bool on)
    {
        if (IsReadOnly)
        {
            return;
        }
        if (on)
        {
            _checked.Add(option);
        }
        else
        {
            _checked.Remove(option);
        }
        option.Refresh();
        Changed();
    }

    private List<string> Values()
    {
        var values = Options.Where(_checked.Contains).Select(o => o.Text).ToList();
        var other = _other.Trim();
        if (other.Length > 0 && !values.Any(v => v.Trim() == other))
        {
            values.Add(other);
        }
        return values;
    }

    private protected override string? Error() => Values().Count == 0 ? Texts["AskRequired"] : null;

    public override bool TryGetAnswer(out Answer answer)
    {
        var v = Values();
        answer = new MultiChoiceAnswer(v);
        return v.Count > 0;
    }
}

public sealed class NumberFieldViewModel : AskFieldViewModel
{
    private readonly Question _q;
    private string _text = "";
    private string? _unit;

    internal NumberFieldViewModel(Question q, Texts texts) : base(q, texts)
    {
        _q = q;
        Units = UnitsFor(q.Quantity ?? Quantity.Dimensionless);
    }

    /// <summary>Empty for a dimensionless number.</summary>
    public IReadOnlyList<string> Units { get; }

    public bool HasUnits => Units.Count > 0;

    public string Text
    {
        get => _text;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _text = value ?? "";
            Raise(nameof(Text));
            Changed();
        }
    }

    /// <summary>Never preset: a missing unit is an error, not a guess.</summary>
    public string? SelectedUnit
    {
        get => _unit;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _unit = value;
            Raise(nameof(SelectedUnit));
            Changed();
        }
    }

    /// <summary>
    /// Metric units offered per quantity. Rule owner is Core.Units (a test checks every entry resolves there);
    /// Core has no public list yet.
    /// </summary>
    public static IReadOnlyList<string> UnitsFor(Quantity quantity) => quantity switch
    {
        Quantity.Length or Quantity.Elevation => ["mm", "cm", "m", "km"],
        Quantity.Area => ["m2", "ha", "km2"],
        Quantity.Volume => ["m3", "l"],
        Quantity.Angle => ["deg", "rad", "grad"],
        _ => [],
    };

    private protected override string? Error() => Check(out _);

    private string? Check(out NumberAnswer answer)
    {
        answer = new NumberAnswer(0, null);
        if (string.IsNullOrWhiteSpace(_text))
        {
            return Texts["AskRequired"];
        }
        if (!NumberText.TryParse(_text, out var value, out _))
        {
            return Texts["AskNumberInvalid"];
        }
        if (HasUnits && string.IsNullOrWhiteSpace(_unit))
        {
            return Texts["AskUnitRequired"];
        }
        if (_q.Integer && !double.IsInteger(value))
        {
            return Texts["AskIntegerRequired"];
        }
        var culture = Texts.Culture;
        if (_q.Min is { } min && value < min || _q.Max is { } max && value > max)
        {
            return (_q.Min, _q.Max) switch
            {
                ({ } lo, { } hi) => Texts.Format("AskOutOfRange", lo.ToString(culture), hi.ToString(culture)),
                ({ } lo, null) => Texts.Format("AskOutOfRangeMin", lo.ToString(culture)),
                (null, { } hi) => Texts.Format("AskOutOfRangeMax", hi.ToString(culture)),
                _ => Texts["AskInvalid"],
            };
        }
        answer = new NumberAnswer(value, HasUnits ? _unit : null);
        return null;
    }

    public override bool TryGetAnswer(out Answer answer)
    {
        var error = Check(out var n);
        answer = n;
        return error is null;
    }
}

public sealed class PointFieldViewModel : AskFieldViewModel
{
    private readonly IPointPicker? _picker;
    private readonly CancellationToken _closed;
    private string _text = "";
    private string? _statusKey;
    private bool _picking;

    internal PointFieldViewModel(Question q, Texts texts, IPointPicker? picker, CancellationToken closed) : base(q, texts)
    {
        _picker = picker;
        _closed = closed;
        PickCommand = new RelayCommand(PickAsync, () => CanPick && !_picking && IsEditable);
    }

    public bool CanPick => _picker is not null;

    public RelayCommand PickCommand { get; }

    public string Text
    {
        get => _text;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _text = value ?? "";
            _statusKey = null;
            Raise(nameof(Text));
            Raise(nameof(StatusText));
            Changed();
        }
    }

    /// <summary>Outcome of the last pick when it gave no point; empty otherwise.</summary>
    public string StatusText => _statusKey is null ? "" : Texts.Format(_statusKey);

    private async Task PickAsync()
    {
        if (_picker is null || _picking || IsReadOnly)
        {
            return;
        }
        SetPicking(true, null);
        PickResult result;
        try
        {
            result = await _picker.PickPointAsync(Prompt, _closed);
        }
        catch (OperationCanceledException)
        {
            result = new PickResult.Cancelled();
        }
        catch (Exception)
        {
            result = new PickResult.Failed(PickFailure.Error);
        }
        // The card may have been answered, cancelled or stopped while the user was picking.
        if (IsReadOnly)
        {
            _picking = false;
            return;
        }
        if (result is PickResult.Point p)
        {
            SetPicking(false, null);
            Text = PointText.Format(p.X, p.Y);
            return;
        }
        SetPicking(false, result switch
        {
            PickResult.Failed { Reason: PickFailure.NoDocument } => "AskPickNoDocument",
            PickResult.Failed { Reason: PickFailure.Busy } => "AskPickBusy",
            PickResult.Failed => "AskPickFailed",
            _ => "AskPickCancelled",
        });
    }

    private void SetPicking(bool picking, string? statusKey)
    {
        _picking = picking;
        _statusKey = statusKey;
        Raise(nameof(StatusText));
        PickCommand.Raise();
        Changed();
    }

    private protected override void OnRefresh()
    {
        Raise(nameof(StatusText));
        PickCommand.Raise();
    }

    private protected override string? Error() => Check(out _);

    private string? Check(out PointAnswer answer)
    {
        answer = new PointAnswer(0, 0);
        // Submitting while GetPoint still waits would let a write start inside AutoCAD's point prompt.
        if (_picking)
        {
            return Texts["AskPickBusy"];
        }
        if (string.IsNullOrWhiteSpace(_text))
        {
            return Texts["AskRequired"];
        }
        if (!PointText.TryParse(_text, out answer))
        {
            return Texts["AskPointInvalid"];
        }
        return AskUserAnswers.PointError(answer) is null
            ? null
            : Texts.Format("AskPointOutOfRange", DrawRules.MaxCoordinate.ToString(Texts.Culture));
    }

    public override bool TryGetAnswer(out Answer answer)
    {
        var error = Check(out var p);
        answer = p;
        return error is null;
    }
}

public sealed class TextFieldViewModel(Question q, Texts texts) : AskFieldViewModel(q, texts)
{
    private string _text = "";

    public string Text
    {
        get => _text;
        set
        {
            if (IsReadOnly)
            {
                return;
            }
            _text = value ?? "";
            Raise(nameof(Text));
            Changed();
        }
    }

    private protected override string? Error() => string.IsNullOrWhiteSpace(_text) ? Texts["AskRequired"] : null;

    public override bool TryGetAnswer(out Answer answer)
    {
        answer = new TextAnswer(_text.Trim());
        return Error() is null;
    }
}

public sealed class ConfirmFieldViewModel(Question q, Texts texts) : AskFieldViewModel(q, texts)
{
    private bool? _value;

    /// <summary>Null until the user picks; there is no default.</summary>
    public bool? Value => _value;

    public bool IsYes
    {
        get => _value == true;
        set => Pick(true, value);
    }

    public bool IsNo
    {
        get => _value == false;
        set => Pick(false, value);
    }

    private void Pick(bool choice, bool on)
    {
        if (on && !IsReadOnly)
        {
            _value = choice;
            Raise(nameof(Value));
            Raise(nameof(IsYes));
            Raise(nameof(IsNo));
            Changed();
        }
    }

    private protected override string? Error() => _value is null ? Texts["AskRequired"] : null;

    public override bool TryGetAnswer(out Answer answer)
    {
        answer = new ConfirmAnswer(_value == true);
        return _value is not null;
    }
}
