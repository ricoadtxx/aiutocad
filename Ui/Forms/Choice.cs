using System.ComponentModel;

namespace Aiutocad.Ui.Forms;

/// <summary>A combo box entry: a fixed value with a label that can follow the UI language.</summary>
public sealed class Choice<T>(T value, Func<string> label) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public T Value { get; } = value;

    public string Label => label();

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));

    public override string ToString() => Label; // the accessible name of the combo box item
}
