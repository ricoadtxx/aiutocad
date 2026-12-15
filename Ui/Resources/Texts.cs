using System.ComponentModel;
using System.Globalization;
using System.Resources;
using System.Windows.Data;

namespace Aiutocad.Ui.Resources;

/// <summary>
/// Text lookup for one UI culture (held here, not taken from the host thread: AutoCAD's thread culture is not ours).
/// XAML binds to a Texts indexer entry; changing <see cref="Culture"/> refreshes all those bindings.
/// </summary>
public sealed class Texts(CultureInfo culture) : INotifyPropertyChanged
{
    private static readonly ResourceManager Manager = new("Aiutocad.Ui.Resources.Strings", typeof(Texts).Assembly);
    private CultureInfo _culture = culture;

    public event PropertyChangedEventHandler? PropertyChanged;

    public CultureInfo Culture
    {
        get => _culture;
        set
        {
            _culture = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        }
    }

    /// <summary>A missing key returns the key itself; a test guarantees every referenced key exists.</summary>
    public string this[string key] => Manager.GetString(key, _culture) ?? key;

    public string Format(string key, params object[] args) => string.Format(_culture, this[key], args);
}
