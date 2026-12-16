using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace Aiutocad.Ui.Chat;

/// <summary>Tema warna panel. Host memetakan tema AutoCAD ke nilai ini; kontras tinggi Windows mengalahkan keduanya.</summary>
public enum UiTheme
{
    Light,
    Dark,
}

public partial class ChatView : UserControl
{
    public static readonly DependencyProperty ThemeProperty = DependencyProperty.Register(
        nameof(Theme), typeof(UiTheme), typeof(ChatView),
        new PropertyMetadata(UiTheme.Light, (d, _) => ((ChatView)d).ApplyTheme()));

    private ResourceDictionary? _themeDictionary;
    private string? _appliedSource;

    public ChatView()
    {
        InitializeComponent();
        ApplyTheme();
        Loaded += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
            ApplyTheme();
        };
        Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
    }

    public UiTheme Theme
    {
        get => (UiTheme)GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    private void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            Dispatcher.BeginInvoke(ApplyTheme);
        }
    }

    // Satu kamus tema di Resources; diganti, tidak ditumpuk.
    private void ApplyTheme()
    {
        var name = SystemParameters.HighContrast ? "HighContrast" : Theme.ToString();
        var source = $"/Aiutocad.Ui;component/Themes/{name}.xaml";
        if (source == _appliedSource)
        {
            return;
        }

        var merged = Resources.MergedDictionaries;
        var dictionary = new ResourceDictionary { Source = new Uri(source, UriKind.Relative) };
        if (_themeDictionary is not null)
        {
            merged.Remove(_themeDictionary);
        }
        merged.Add(dictionary);
        _themeDictionary = dictionary;
        _appliedSource = source;
    }

    // Follow new content only when the user is already at the bottom.
    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is ScrollViewer sv && e.ExtentHeightChange > 0
            && sv.VerticalOffset + sv.ViewportHeight >= sv.ExtentHeight - e.ExtentHeightChange - 1)
        {
            sv.ScrollToBottom();
        }
    }
}
