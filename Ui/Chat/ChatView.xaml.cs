using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Aiutocad.Ui.Forms;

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

    public static readonly DependencyProperty FormsProperty = DependencyProperty.Register(
        nameof(Forms), typeof(FormsViewModel), typeof(ChatView));

    private ResourceDictionary? _themeDictionary;
    private string? _appliedSource;

    public ChatView()
    {
        InitializeComponent();
        TrackFocus(SendBtn, StopBtn);
        TrackFocus(StopBtn, SendBtn);
        ApplyTheme();
        Loaded += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
            ApplyTheme();
        };
        Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
    }

    private Button? _focusedAction;

    // A focused Send/Stop that collapses would drop focus to the AutoCAD host: hand it to the other button (or the input).
    private void TrackFocus(Button button, Button other)
    {
        button.GotKeyboardFocus += (_, _) => _focusedAction = button;
        button.LostKeyboardFocus += (_, _) =>
        {
            if (button.IsVisible && _focusedAction == button)
            {
                _focusedAction = null;
            }
        };
        button.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is false && _focusedAction == button)
            {
                _focusedAction = null;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
                    (other.IsVisible && other.IsEnabled ? (UIElement)other : InputBox).Focus());
            }
        };
    }

    /// <summary>View model of the Form tab, set by the host; DataContext stays the chat view model.</summary>
    public FormsViewModel? Forms
    {
        get => (FormsViewModel?)GetValue(FormsProperty);
        set => SetValue(FormsProperty, value);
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
